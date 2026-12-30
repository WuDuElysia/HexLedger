using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace HexLedger;

// 锻造器使用后从该等级的属性池里三选一，选中的属性永久加到本人身上。
// 已获得的属性数值按角色保存；联机时本人客户端是权威端，用 op4 把 12 项
// 数值广播给其他玩家，让别人的界面显示（生命上限等）与本人一致。
public sealed class ForgePlayer : ModPlayer
{
    internal readonly int[] Amounts = new int[(int)ForgeStat.Count];
    internal int PendingTier = -1;
    internal readonly List<int> PendingOptions = new();
    internal bool HasPending => PendingTier>=0 && PendingOptions.Count>0;
    private bool Owner => Player.whoAmI==Main.myPlayer && Main.netMode!=NetmodeID.Server;
    internal int LifePercent => ForgeRules.LifePercent(Amounts);

    internal ForgeOption PendingOption(int slot) => ForgeRules.Pool(PendingTier)[PendingOptions[slot]];
    internal bool Open(int tier) {
        if (HasPending) return false;
        PendingTier=tier;
        PendingOptions.Clear();
        PendingOptions.AddRange(ForgeRules.Roll(tier,()=>Main.rand.Next(0,100000)));
        return PendingOptions.Count>0;
    }
    internal bool Choose(int slot) {
        if (!HasPending || slot<0 || slot>=PendingOptions.Count) return false;
        var option=PendingOption(slot);
        Amounts[(int)option.Stat]=Math.Min(1_000_000,Amounts[(int)option.Stat]+option.Value);
        PendingTier=-1;
        PendingOptions.Clear();
        if (Main.netMode==NetmodeID.MultiplayerClient) SyncPlayer(-1,-1,false);
        return true;
    }

    public override void PostUpdateEquips() {
        int lifeFlat=ForgeRules.Stat(Amounts,ForgeStat.LifeFlat);
        int manaFlat=ForgeRules.Stat(Amounts,ForgeStat.ManaFlat);
        int defense=ForgeRules.Stat(Amounts,ForgeStat.Defense);
        int damage=ForgeRules.Stat(Amounts,ForgeStat.DamagePct);
        int crit=ForgeRules.Stat(Amounts,ForgeStat.CritPct);
        int speed=ForgeRules.Stat(Amounts,ForgeStat.AttackSpeedPct);
        int pen=ForgeRules.Stat(Amounts,ForgeStat.ArmorPen);
        int lifeRegen=ForgeRules.Stat(Amounts,ForgeStat.LifeRegen);
        int manaRegen=ForgeRules.Stat(Amounts,ForgeStat.ManaRegen);
        int potion=ForgeRules.Stat(Amounts,ForgeStat.PotionSeconds);
        int minions=ForgeRules.Stat(Amounts,ForgeStat.Minions);
        if (lifeFlat>0) Player.statLifeMax2+=lifeFlat;
        if (manaFlat>0) Player.statManaMax2+=manaFlat;
        if (defense>0) Player.statDefense+=defense;
        if (lifeRegen>0) Player.lifeRegen+=lifeRegen;
        if (manaRegen>0) Player.manaRegenBonus+=manaRegen;
        if (minions>0) Player.maxMinions+=minions;
        if (potion>0) Player.PotionDelayModifier*=ForgeRules.PotionDelayFactor(potion);
        if (damage>0) Player.GetDamage(DamageClass.Generic)+=damage/100f;
        if (crit>0) Player.GetCritChance(DamageClass.Generic)+=crit;
        if (speed>0) Player.GetAttackSpeed(DamageClass.Generic)+=speed/100f;
        if (pen>0) Player.GetArmorPenetration(DamageClass.Generic)+=pen;
    }

    public override void SaveData(TagCompound tag) {
        for (int i=0;i<Amounts.Length;i++) tag["a"+i]=Amounts[i];
        tag["pt"]=PendingTier;
        tag["pc"]=PendingOptions.Count;
        for (int i=0;i<PendingOptions.Count;i++) tag["p"+i]=PendingOptions[i];
    }
    public override void LoadData(TagCompound tag) {
        for (int i=0;i<Amounts.Length;i++) Amounts[i]=Math.Max(0,tag.GetInt("a"+i));
        PendingOptions.Clear();
        int tier=tag.GetInt("pt");
        if (tier<0 || tier>2) tier=-1;
        int count=Math.Clamp(tag.GetInt("pc"),0,3);
        var list=new List<int>();
        if (tier>=0) {
            var pool=ForgeRules.Pool(tier);
            for (int i=0;i<count;i++) {
                int idx=tag.GetInt("p"+i);
                if (idx>=0 && idx<pool.Length) list.Add(idx);
            }
        }
        PendingTier=list.Count>0 ? tier : -1;
        PendingOptions.AddRange(list);
    }
    internal bool Receive(BinaryReader r) {
        var next=new int[Amounts.Length];
        for (int i=0;i<next.Length;i++) {
            next[i]=r.ReadInt32();
            if (next[i]<0 || next[i]>1_000_000) return false;
        }
        Array.Copy(next,Amounts,next.Length);
        return true;
    }
    public override void SyncPlayer(int toWho,int fromWho,bool newPlayer) {
        if (Main.netMode==NetmodeID.MultiplayerClient && !Owner) return;
        var packet=Mod.GetPacket();
        packet.Write((byte)4); packet.Write((byte)Player.whoAmI);
        for (int i=0;i<Amounts.Length;i++) packet.Write(Amounts[i]);
        packet.Send(toWho,fromWho);
    }
}

public abstract class ForgeItem : ModItem
{
    protected abstract int Tier { get; }
    protected virtual int Rarity => ItemRarityID.White;
    public override void SetDefaults() {
        Item.width=28; Item.height=28; Item.maxStack=9999;
        Item.consumable=true;
        Item.useStyle=ItemUseStyleID.HoldUp; Item.useTime=15; Item.useAnimation=15;
        Item.UseSound=SoundID.Item4;
        Item.rare=Rarity;
        Item.value=Item.sellPrice(silver:50);
    }
    // A pending three-choice must be resolved first; the item is not used (or consumed) meanwhile.
    public override bool CanUseItem(Player player) => !player.GetModPlayer<ForgePlayer>().HasPending;
    public override bool? UseItem(Player player) {
        if (Main.netMode==NetmodeID.Server || player.whoAmI!=Main.myPlayer) return false;
        var forge=player.GetModPlayer<ForgePlayer>();
        if (!forge.Open(Tier)) return false;
        return true;
    }
    public override void ModifyTooltips(List<TooltipLine> tooltips) {
        tooltips.Add(new TooltipLine(Mod,"ForgeTier",$"使用后从{ForgeRules.TierName(Tier)}属性池中三选一："));
        foreach (var option in ForgeRules.Pool(Tier))
            tooltips.Add(new TooltipLine(Mod,"ForgeStat","  "+ForgeRules.Name(option)));
        tooltips.Add(new TooltipLine(Mod,"ForgeUse","选中的属性永久生效，可重复叠加。"));
    }
}

public sealed class SilverForge : ForgeItem
{
    public override string Texture => "HexLedger/Assets/Textures/SilverForge";
    protected override int Tier => 0;
}

public sealed class GoldForge : ForgeItem
{
    public override string Texture => "HexLedger/Assets/Textures/GoldForge";
    protected override int Tier => 1;
    protected override int Rarity => ItemRarityID.Orange;
}

public sealed class PrismaticForge : ForgeItem
{
    public override string Texture => "HexLedger/Assets/Textures/PrismaticForge";
    protected override int Tier => 2;
    protected override int Rarity => ItemRarityID.Pink;
}
