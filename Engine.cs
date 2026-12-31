using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.IO;

namespace HexLedger;

public sealed class Rules : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ServerSide;
    [DefaultValue(true)] public bool LoseOnDeath = true;
}

public sealed class HexLedgerMod : Mod
{
    internal static ModKeybind Page;
    public override void Load() => Page = KeybindLoader.RegisterKeybind(this,"HexPage","OemCloseBrackets");
    public override void Unload() { Page = null; HexWorld.End(); }

    // Legacy unqualified calls only address the local player. On a server the
    // caller must name the recipient. A client cannot target anyone else.
    public override object Call(params object[] args) {
        if (args is ["ProtectDeath", string local, bool on] && Main.netMode!=NetmodeID.Server)
            return Protect(Main.LocalPlayer,local,on);
        if (args is ["ProtectDeath", Player player, string source, bool active])
            return Protect(player,source,active);
        throw new ArgumentException("Expected ProtectDeath, [Player], source, active");
    }
    private bool Protect(Player player,string source,bool active) {
        if (player==null || !player.active || player.whoAmI>=Main.maxPlayers || string.IsNullOrWhiteSpace(source)) return false;
        if (Main.netMode==NetmodeID.Server) {
            var packet=GetPacket();
            packet.Write((byte)2); packet.Write(source); packet.Write(active);
            packet.Send(player.whoAmI);
            return true;
        }
        return player==Main.LocalPlayer && player.GetModPlayer<Engine>().Protect("local/"+source,active);
    }
    // Channel layout. Every writer and reader of an opcode lives in this file.
    // 0: award, server -> one client
    // 1: attribute snapshot, owner -> server (relayed) -> other clients and server
    // 2: death protection, server -> one client
    // 3: cue, owner -> server (relayed) -> other clients; presentation only
    // 4: forge counts, owner -> server (relayed) -> other clients; [byte who][int silver][int gold][int prism]
    public override void HandlePacket(BinaryReader r, int sender) {
        byte op=r.ReadByte();
        if (op==0) {
            if (Main.netMode!=NetmodeID.MultiplayerClient) return;
            string id=r.ReadString(), name=r.ReadString(); bool clean=r.ReadBoolean();
            Main.LocalPlayer.GetModPlayer<Engine>().Award(id,name,clean);
            return;
        }
        if (op==1) {
            int index=r.ReadByte();
            if (Main.netMode==NetmodeID.Server) index=sender;
            if (index<0 || index>=Main.maxPlayers || index==Main.myPlayer) return;
            var engine=Main.player[index].GetModPlayer<Engine>();
            if (engine.Receive(r) && Main.netMode==NetmodeID.Server) engine.SyncPlayer(-1,index,false);
            return;
        }
        if (op==2) {
            if (Main.netMode!=NetmodeID.MultiplayerClient) return;
            string source=r.ReadString(); bool active=r.ReadBoolean();
            Main.LocalPlayer.GetModPlayer<Engine>().Protect("server/"+source,active);
            return;
        }
        if (op==4) {
            int index=r.ReadByte();
            if (Main.netMode==NetmodeID.Server) index=sender;
            if (index<0 || index>=Main.maxPlayers || index==Main.myPlayer) return;
            var forge=Main.player[index].GetModPlayer<ForgePlayer>();
            if (forge.Receive(r) && Main.netMode==NetmodeID.Server) forge.SyncPlayer(-1,index,false);
            return;
        }
        if (op==3) {
            if (Main.netMode==NetmodeID.Server) {
                int cue=r.ReadByte(), value=r.ReadInt32();
                string text=r.ReadString();
                if (sender<0 || sender>=Main.maxPlayers || !HexCues.Replicate(cue)) return;
                if (text.Length>200) text=text.Substring(0,200);
                var relay=GetPacket();
                relay.Write((byte)3); relay.Write((byte)sender); relay.Write((byte)cue);
                relay.Write(value); relay.Write(text);
                relay.Send(-1,sender);
                return;
            }
            if (Main.netMode==NetmodeID.MultiplayerClient) {
                int who=r.ReadByte(), cue=r.ReadByte(), value=r.ReadInt32();
                string text=r.ReadString();
                if (who>=Main.maxPlayers || !HexCues.Replicate(cue) || text.Length>200) return;
                var target=Main.player[who];
                if (target==null || !target.active) return;
                HexCues.Play(cue,target,value,text);
            }
            return;
        }
    }
}

// Only this system owns world-scoped state. No dependency on the book being open or installed.
public sealed class HexWorld : ModSystem
{
    private static readonly HashSet<Engine> sessions=new();
    internal static void Register(Engine e) => sessions.Add(e);
    internal static void Forget(Engine e) => sessions.Remove(e);
    internal static void End() {
        foreach (var e in sessions.ToArray()) e.Leave();
        sessions.Clear();
        Encounters.Reset();
        HexCues.Reset();
    }
    public override void OnWorldUnload() => End();
    public override void PostUpdateNPCs() => Encounters.Cleanup();
}

public sealed class Engine : ModPlayer
{
    internal Progression<Context> Progress {get; private set;}
    internal PlayerTags Tags {get; private set;}
    internal AttributeSet Attributes {get; private set;}
    private HexEffect[] effects;
    private readonly List<GameplayAbility> abilities=new();
    private readonly List<string> hexOffer=new();
    private string hexOfferStage;
    internal IReadOnlyList<string> HexOffer => hexOffer;
    internal bool HasHexOffer => hexOffer.Count>0;
    private TagCompound payload;
    private int[] snapshot;
    private bool joined, died, needsBackfill;
    private int poll;
    private bool Owner => Player.whoAmI==Main.myPlayer && Main.netMode!=NetmodeID.Server;
    internal HexEffect Effect(int i) => effects[i];
    internal IReadOnlyList<GameplayAbility> Abilities => abilities;
    // 海克斯授予能力：登记到本玩家的能力表，生命周期结束时自动撤销。
    internal void GrantAbility(Lifetime lifetime, GameplayAbility ability, string ownerId) {
        ability.Bind(this, lifetime, ownerId+"."+ability.Key);
        abilities.Add(ability);
        lifetime.Own(()=>{ abilities.Remove(ability); ability.Stop(Player); });
        ability.Start(Player);
    }
    internal bool TyrantActive => Effect<SkyTyrantEffect>()?.Enabled(Player)==true;
    internal T Effect<T>() where T:HexEffect {
        foreach (var e in effects) if (e is T t) return t;
        return null;
    }
    // Set every ResetEffects by HeartsteelItem.UpdateAccessory while equipped.
    internal bool HeartsteelEquipped {get; set;}
    internal int BaseLifeMax2 {get; private set;}
    internal int BonusLife => BaseLifeMax2>0 ? Player.statLifeMax2-BaseLifeMax2 : 0;

    public override void Initialize() {
        Tags=new PlayerTags();
        Attributes=new AttributeSet();
        Progress=HexCatalog.NewProgress();
        abilities.Clear();
        effects=HexCatalog.All.Select(d=>d.Create()).ToArray();
        for (int i=0;i<effects.Length;i++) effects[i].Bind(this,HexCatalog.All[i].Offer.Id);
        payload=new TagCompound();
        hexOffer.Clear();
        hexOfferStage=null;
        snapshot=null;
        joined=died=needsBackfill=false;
        poll=0;
    }
    public override void SaveData(TagCompound tag) {
        tag["schema"]=1;
        tag["stages"]=Progress.Stages.ToList();
        tag["unlocks"]=Progress.Unlocked.ToList();
        tag["choices"]=Progress.Choices.Select(x=>new TagCompound {
            ["id"]=x.Key,["stage"]=x.Value
        }).ToList();
        tag["defeated"]=Progress.Defeated.ToList();
        tag["hexOffer"]=hexOffer.ToList();
        tag["hexOfferStage"]=hexOfferStage ?? "";
        var output=new TagCompound();
        foreach (var pair in payload) output[pair.Key]=pair.Value;
        for (int i=0;i<effects.Length;i++)
            output[HexCatalog.All[i].Offer.Id]=effects[i].Save();
        tag["effects"]=output;
    }
    public override void LoadData(TagCompound tag) {
        if (joined) Leave();
        Initialize();
        if (tag.GetInt("schema")>1) throw new InvalidDataException("HexLedger save requires a newer version.");
        Progress.Restore(tag.GetList<string>("stages"),tag.GetList<string>("unlocks"),
            tag.GetList<TagCompound>("choices").Select(t=>new KeyValuePair<string,string>(t.GetString("id"),t.GetString("stage"))),
            tag.GetList<string>("defeated"));
        // Saves from before 0.5.0 carry no personal boss record: backfill once on entering a world.
        needsBackfill=!tag.ContainsKey("defeated");
        hexOffer.Clear();
        hexOfferStage=tag.GetString("hexOfferStage");
        foreach (var id in tag.GetList<string>("hexOffer"))
            if (!string.IsNullOrEmpty(id) && Progress.IsAvailable(id) && !Progress.IsChosen(id)) hexOffer.Add(id);
        if (hexOffer.Count==0) hexOfferStage=null;
        payload=tag.GetCompound("effects");
        for (int i=0;i<effects.Length;i++) {
            string id=HexCatalog.All[i].Offer.Id;
            if (payload.ContainsKey(id)) effects[i].Read(payload.GetCompound(id));
            else effects[i].Migrate(tag);
        }
    }
    private void Join() {
        if (joined) return;
        joined=true;
        died=Owner && Player.dead;
        HexWorld.Register(this);
    }
    public override void OnEnterWorld() {
        if (!Owner || joined) return;
        Join();
        if (needsBackfill) {
            needsBackfill=false;
            int n=Backfill.Apply(Progress);
            if (n>0) Main.NewText($"海克斯 · 已补记本世界已击败的 {n} 个节点 Boss，可在任务书「章目 · 海克斯」中三选一。",new Microsoft.Xna.Framework.Color(242,214,148));
        }
        Progress.Advance(new Context(Player,Signal.Enter));
        ActivateChosen();
        EnsureHexOffer();
        Changed();
    }
    private void ActivateChosen() {
        for (int i=0;i<effects.Length;i++)
            if (Progress.IsChosen(HexCatalog.All[i].Offer.Id)) effects[i].Start(Player);
    }
    internal void Leave() {
        if (!joined) return;
        joined=false;
        HexWorld.Forget(this);
        for (int i=effects.Length-1;i>=0;i--) {
            try { effects[i].Stop(Player); }
            catch (Exception ex) { Mod.Logger.Error($"Stopping {HexCatalog.All[i].Offer.Id}",ex); }
        }
        abilities.Clear();
        Tags.Clear();
        Attributes.Clear();
        snapshot=null;
        HexCues.Forget(Player.whoAmI);
        died=false; poll=0;
    }
    public override void PlayerDisconnect() {
        Leave();
        Encounters.Forget(Player.whoAmI);
    }
    internal bool Protect(string token,bool active) {
        if (!Owner || !joined) return false;
        Tags.Set(PlayerTags.ProtectDeath,token,active);
        if (!died && Evaluate(Signal.TagChanged)) Changed();
        return true;
    }
    // 三选一：每次选择机会只给 3 个候选，选完一个再为下一次机会（若有）重新滚。
    internal void EnsureHexOffer() {
        if (hexOffer.Count>0 || Progress==null) return;
        foreach (var stage in HexCatalog.Stages) {
            if (Progress.Credits(stage.Id)<=Progress.Used(stage.Id)) continue;
            var pool=new List<string>();
            foreach (var def in HexCatalog.All)
                if (def.Offer.StageId==stage.Id && Progress.IsAvailable(def.Offer.Id) && !Progress.IsChosen(def.Offer.Id))
                    pool.Add(def.Offer.Id);
            if (pool.Count==0) continue;
            foreach (int i in Pick.Indexes(pool.Count,3,()=>Main.rand.Next(0,100000))) hexOffer.Add(pool[i]);
            hexOfferStage=stage.Id;
            return;
        }
    }
    internal bool CanChoose(string id) => hexOffer.Contains(id) && Progress.CanChoose(id);
    internal bool Choose(string id) {
        if (!Owner || !joined || died || Player.dead) return false;
        EnsureHexOffer();
        if (!CanChoose(id) || !Progress.Choose(id)) return false;
        hexOffer.Clear();
        hexOfferStage=null;
        ActivateChosen();
        EnsureHexOffer();
        Changed();
        return true;
    }
    // Effect-facing entry point for cosmetic feedback. Unknown ids and throttled
    // calls are dropped; replicated cues travel as one small server-relayed packet.
    internal void Cue(string id,int value=0,string text=null) {
        if (!HexCues.TryIndex(id,out int index)) return;
        if (!HexCues.Allow(index,Player,Main.GameUpdateCount)) return;
        HexCues.Play(index,Player,value,text);
        if (HexCues.Replicate(index) && Main.netMode!=NetmodeID.SinglePlayer) {
            var packet=Mod.GetPacket();
            packet.Write((byte)3); packet.Write((byte)index); packet.Write(value); packet.Write(text??"");
            packet.Send();
        }
    }
    private bool Evaluate(Signal signal,string id=null,bool clean=false) {
        if (!Progress.Advance(new Context(Player,signal,id,clean))) return false;
        ActivateChosen();
        EnsureHexOffer();
        return true;
    }
    internal void Award(string id,string name,bool clean) {
        if (!Owner || !joined) return;
        Progress.Defeat(id);
        clean &= !died && !Player.dead;
        bool changed=false;
        // An unlock triggered by a boss never retroactively receives that boss's reward.
        foreach (var a in abilities) changed |= a.Boss(id,name,clean);
        if (Evaluate(Signal.Boss,id,clean) || changed) Changed();
        // A new node credit in an already-open stage changes nothing in Progress.Advance,
        // so the three-choice offer must be rolled here explicitly.
        EnsureHexOffer();
    }
    public override void PostUpdateMiscEffects() {
        if (!joined || died || Player.dead) return;
        if (!Owner) { ApplyAttributes(); return; }
        if (++poll>=60) {
            poll=0;
            if (Evaluate(Signal.Check) || !Same(Attributes.Snapshot(),snapshot)) Changed();
            EnsureHexOffer();
        }
        foreach (var a in abilities) a.Tick(Player);
        ApplyAttributes();
    }
    public override void ResetEffects() => HeartsteelEquipped=false;
    // Heartsteel: +50% base life regen. lifeRegen is still the sum prepared by
    // UpdateEquips here, before Terraria turns it into actual healing.
    public override void PostUpdateEquips() {
        if (HeartsteelEquipped && Player.lifeRegen>0) Player.lifeRegen+=Player.lifeRegen/2;
        foreach (var a in abilities) a.PostUpdateEquips(Player);
        float speed=1f;
        foreach (var a in abilities) speed*=a.AttackSpeedMultiplier(Player);
        float regen=1f;
        foreach (var a in abilities) regen*=a.LifeRegenMultiplier(Player);
        regen*=Player.GetModPlayer<CursePlayer>().LifeRegenMultiplier;
        if (regen!=1f && Player.lifeRegen>0) Player.lifeRegen=(int)(Player.lifeRegen*regen);
        if (speed==1f) return;
        // Scale every damage class after UpdateEquips has summed the equipment bonuses.
        for (int i=0;i<DamageClassLoader.DamageClassCount;i++) {
            var dc=DamageClassLoader.GetDamageClass(i);
            if (dc!=null) Player.GetAttackSpeed(dc)*=speed;
        }
    }
    private void ApplyAttributes() {
        BaseLifeMax2=Player.statLifeMax2;
        int pct=Owner ? Attributes.NetPercent(Attr.MaxLifePct)
            : snapshot!=null ? snapshot[(int)Attr.MaxLifePct] : 0;
        int flat=Owner ? Attributes.NetFlat(Attr.MaxLifeFlat)
            : snapshot!=null ? snapshot[(int)Attr.MaxLifeFlat] : 0;
        // 固定生命先算完：原版装备/饰品 + 本 mod 的固定生命（如心之钢层数）。
        if (flat!=0) Player.statLifeMax2+=flat;
        // 本 mod 统一的生命百分比乘区：坦克引擎、锻造器棱彩等所有百分比加成先加算，
        // 再对固定生命统一乘算一次（不是锻造器专属，也不再分第二个乘区）。
        int forgePct=Player.GetModPlayer<ForgePlayer>().LifePercent;
        int totalPct=Math.Clamp(pct+forgePct,0,1_000_000);
        if (totalPct!=0) Player.statLifeMax2=AttrMath.Scale(Player.statLifeMax2,totalPct);
    }
    private static bool Same(int[] a,int[] b) {
        if (a==null || b==null || a.Length!=b.Length) return false;
        for (int i=0;i<a.Length;i++) if (a[i]!=b[i]) return false;
        return true;
    }
    // Combat hooks are forwarded only to this player's own active effects.
    private bool Fighting => Owner && joined && !died && !Player.dead;
    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers) {
        if (!Fighting) return;
        foreach (var a in abilities) a.ModifyHit(Player, ref modifiers);
    }
    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers) {
        if (!Fighting) return;
        foreach (var a in abilities) a.ModifyHit(Player, ref modifiers);
    }
    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) {
        if (!Fighting) return;
        bool melee=item.DamageType.CountsAsClass(DamageClass.Melee);
        foreach (var a in abilities) a.OnHitNPC(Player, target, melee);
        if (hit.Crit) { foreach (var a in abilities) a.OnCritHit(Player, target, in hit, damageDone); Player.GetModPlayer<CursePlayer>().NotifyCritHit(target, in hit, damageDone); }
    }
    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone) {
        if (!Fighting) return;
        bool melee=proj.DamageType.CountsAsClass(DamageClass.Melee);
        foreach (var a in abilities) a.OnHitNPC(Player, target, melee);
        if (hit.Crit) { foreach (var a in abilities) a.OnCritHit(Player, target, in hit, damageDone); Player.GetModPlayer<CursePlayer>().NotifyCritHit(target, in hit, damageDone); }
    }
    public override void Kill(double damage,int hitDirection,bool pvp,PlayerDeathReason source) {
        if (Main.netMode!=NetmodeID.MultiplayerClient) Encounters.MarkDeath(Player.whoAmI);
        if (!Owner || !joined || died) return;
        died=true;
        bool changed=false;
        foreach (var a in abilities) changed |= a.Death(Tags);
        if (changed) Changed();
    }
    public override void OnRespawn() {
        if (!joined || !Owner || !died) return;
        died=false;
        foreach (var a in abilities) a.Revive(Player);
        Evaluate(Signal.Respawn);
        Changed();
    }

    // Identical mod version required by tML. The payload is only the declared
    // attribute snapshot (net percent per Attr, clamped); no names or save blobs.
    public override void SyncPlayer(int toWho,int fromWho,bool newPlayer) {
        if (Main.netMode==NetmodeID.MultiplayerClient && !Owner) return;
        if (Owner) snapshot=Attributes.Snapshot();
        var data=snapshot ?? new int[AttributeSet.KeyCount];
        var packet=Mod.GetPacket();
        packet.Write((byte)1); packet.Write((byte)Player.whoAmI);
        packet.Write((byte)data.Length);
        for (int i=0;i<data.Length;i++) packet.Write(data[i]);
        packet.Send(toWho,fromWho);
    }
    internal bool Receive(BinaryReader r) {
        if (Owner) return false;
        int len=r.ReadByte();
        if (len!=AttributeSet.KeyCount) return false;
        var next=new int[len];
        for (int i=0;i<len;i++) next[i]=r.ReadInt32();
        if (!SnapshotRules.Valid(next)) return false;
        snapshot=next;
        Join();
        return true;
    }
    private void Changed() {
        if (Main.netMode==NetmodeID.MultiplayerClient) SyncPlayer(-1,-1,false);
    }
}
