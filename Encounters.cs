using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using System.Collections.Generic;
using System.Linq;

namespace HexLedger;

public sealed class Encounters : GlobalNPC
{
    private static readonly Dictionary<string,Participation> fights=new();
    private static readonly HashSet<string> live=new();
    // Do not inherit an earlier connection's still-set vanilla interaction flag.
    private static readonly HashSet<(NPC Part,int Slot)> stale=new();
    internal static void Reset() { fights.Clear(); live.Clear(); stale.Clear(); }
    internal static void Forget(int who) {
        foreach (var fight in fights.Values) fight.Disconnect(who);
        foreach (var n in Main.ActiveNPCs)
            if (n.playerInteraction[who] && Source(n)!=null) stale.Add((n,who));
    }
    private static Participation Fight(string id) {
        if (!fights.TryGetValue(id,out var fight)) fights.Add(id,fight=new());
        return fight;
    }
    private static string Key(NPC n, out string name) {
        name=null;
        switch (n.type) {
            case NPCID.Retinazer: case NPCID.Spazmatism: name="双子魔眼"; return "Terraria/Twins";
            case NPCID.EaterofWorldsHead: case NPCID.EaterofWorldsBody: case NPCID.EaterofWorldsTail:
                name="世界吞噬者"; return "Terraria/Eater";
            case NPCID.GolemFistLeft: case NPCID.GolemFistRight: case NPCID.SkeletronHand:
            case NPCID.PrimeCannon: case NPCID.PrimeLaser: case NPCID.PrimeSaw: case NPCID.PrimeVice:
            case NPCID.TheDestroyerBody: case NPCID.TheDestroyerTail: case NPCID.WallofFleshEye:
            case NPCID.MoonLordHead: case NPCID.MoonLordHand: case NPCID.GolemHead: case NPCID.GolemHeadFree:
                return null;
            case NPCID.MoonLordCore: name="月亮领主"; return "Terraria/MoonLord";
        }
        if (n.ModNPC?.Mod.Name == "CalamityMod") {
            switch (n.ModNPC.Name) {
                case "Leviathan": case "Anahita": name="利维坦与阿娜希塔"; return "CalamityMod/LeviathanDuo";
                case "AresBody": case "Artemis": case "Apollo": case "ThanatosHead":
                    name="星流巨械"; return "CalamityMod/ExoMechs";
                case "CrimulanPaladin": case "EbonianPaladin": case "ProfanedGuardianDefender":
                case "ProfanedGuardianHealer": case "Cataclysm": case "Catastrophe": case "SupremeCataclysm":
                case "SupremeCatastrophe": case "DevourerofGodsBody": case "DevourerofGodsTail": return null;
                case "SlimeGodCore": name="史莱姆之神"; return "CalamityMod/SlimeGodCore";
            }
        }
        if (!n.boss || n.friendly || n.townNPC || (n.realLife>=0 && n.realLife!=n.whoAmI)) return null;
        return n.ModNPC?.FullName ?? "Terraria/"+NPCID.Search.GetName(n.type);
    }
    private static bool Alive(string id,NPC except = null) {
        foreach (var n in Main.ActiveNPCs)
            if (n != except && n.life>0 && Key(n,out _) == id) return true;
        return false;
    }
    private static string Source(NPC n) {
        if (n.realLife>=0 && n.realLife<Main.maxNPCs && n.realLife!=n.whoAmI) {
            var owner=Main.npc[n.realLife];
            if (owner.active && Key(owner,out _) is string key) return key;
        }
        int root=n.type switch {
            NPCID.TheDestroyerBody or NPCID.TheDestroyerTail => NPCID.TheDestroyer,
            NPCID.WallofFleshEye => NPCID.WallofFlesh,
            NPCID.MoonLordHead or NPCID.MoonLordHand => NPCID.MoonLordCore,
            NPCID.GolemHead or NPCID.GolemHeadFree or NPCID.GolemFistLeft or NPCID.GolemFistRight => NPCID.Golem,
            NPCID.SkeletronHand => NPCID.SkeletronHead,
            NPCID.PrimeCannon or NPCID.PrimeLaser or NPCID.PrimeSaw or NPCID.PrimeVice => NPCID.SkeletronPrime,
            NPCID.Creeper => NPCID.BrainofCthulhu,
            _=>-1
        };
        if (root>=0) return root==NPCID.MoonLordCore?"Terraria/MoonLord":"Terraria/"+NPCID.Search.GetName(root);
        if (n.ModNPC?.Mod.Name=="CalamityMod") {
            switch(n.ModNPC.Name) {
                case "CrimulanPaladin": case "EbonianPaladin": return "CalamityMod/SlimeGodCore";
                case "ProfanedGuardianDefender": case "ProfanedGuardianHealer": return "CalamityMod/ProfanedGuardianCommander";
                case "ThanatosBody1": case "ThanatosBody2": case "ThanatosTail":
                case "AresLaserCannon": case "AresPlasmaFlamethrower": case "AresTeslaCannon": case "AresGaussNuke":
                    return "CalamityMod/ExoMechs";
            }
        }
        return Key(n,out _);
    }
    private static void Observe(NPC part,string id) {
        foreach (var p in Main.ActivePlayers) {
            int i=p.whoAmI;
            if (part.playerInteraction[i] && !stale.Contains((part,i))) Fight(id).Hit(i);
        }
    }
    private static void Credit(NPC n,int who) {
        if(Main.netMode==NetmodeID.MultiplayerClient || who<0 || who>=Main.maxPlayers || !Main.player[who].active) return;
        if(Source(n) is not string id) return;
        stale.Remove((n,who));
        Fight(id).Hit(who);
    }
    public override void OnHitByItem(NPC npc,Player player,Item item,NPC.HitInfo hit,int damageDone)
        => Credit(npc,player.whoAmI);
    public override void OnHitByProjectile(NPC npc,Projectile projectile,NPC.HitInfo hit,int damageDone) {
        if (projectile.friendly && !projectile.hostile) Credit(npc,projectile.owner);
    }
    internal static void MarkDeath(int who) {
        foreach(var n in Main.ActiveNPCs)
            if (Key(n,out _) is string id) Fight(id).Died(who);
    }
    internal static void Cleanup() {
        if (Main.netMode==NetmodeID.MultiplayerClient) return;
        live.Clear();
        foreach(var n in Main.ActiveNPCs) {
            if (Key(n,out _) is string id) live.Add(id);
            if (Source(n) is string part) Observe(n,part);
        }
        if (stale.Count>0) stale.RemoveWhere(s=>!s.Part.active || Main.npc[s.Part.whoAmI]!=s.Part || !s.Part.playerInteraction[s.Slot]);
        // An escape or despawn clears contributions but never pays a reward.
        foreach(var id in fights.Keys) if(!live.Contains(id)) fights.Remove(id);
    }
    public override void OnKill(NPC npc) {
        if (Main.netMode==NetmodeID.MultiplayerClient) return;
        if (Source(npc) is string part) Observe(npc,part);
        string id=Key(npc,out string name);
        if (id==null || Alive(id,npc)) return;
        foreach(var n in Main.ActiveNPCs) if (Source(n)==id) Observe(n,id);
        if (!fights.Remove(id,out var fight)) return;
        name??=npc.TypeName;
        foreach(var p in Main.ActivePlayers) {
            if (!fight.Participated(p.whoAmI)) continue;
            bool clean=!p.dead && !p.ghost && fight.Clean(p.whoAmI);
            if (Main.netMode==NetmodeID.SinglePlayer) p.GetModPlayer<Engine>().Award(id,name,clean);
            else {
                var packet=Mod.GetPacket();
                packet.Write((byte)0); packet.Write(id); packet.Write(name); packet.Write(clean);
                packet.Send(p.whoAmI);
            }
        }
    }
}
