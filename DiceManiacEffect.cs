using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace HexLedger;

// 掷骰狂人（海克斯）：保存保底计数与展示；掉落判定由它授予的 GA 负责。
// 击杀任意敌方单位时 3% 概率掉落一个锻造器（10% 棱彩、20% 黄金、70% 白银），
// 连续 50 次未掉落则下一次击杀必定掉落。保底进度随角色保存。
internal sealed class DiceManiacEffect : HexEffect
{
    internal static readonly Definition Definition = new(
        new Offer<Context>("dice_maniac","stage_1",_=>true),
        "掷骰狂人","击杀任意敌方单位时有 3% 概率获得一个锻造器：10% 棱彩、20% 黄金、70% 白银。连续 50 次未触发时，下一次击杀必定获得。",
        ()=>new DiceManiacEffect(),"HexLedger/Assets/Textures/DiceManiac");

    private readonly DiceManiac dice=new();
    internal DiceManiac Dice => dice;

    internal override string Summary => $"锻造器掉率 3%    ·    保底 {dice.Failures}/{DiceManiac.PityKills}";
    internal override string Detail(Player p) => $"连续未触发 {dice.Failures} 次    距保底还差 {dice.RemainingToPity} 次击杀    棱彩 10% · 黄金 20% · 白银 70%";
    internal override string Rule(PlayerTags tags) => "击杀任意敌方单位计数；保底进度永久保留，死亡不清空。";
    internal override IReadOnlyList<Section> Sections => new[] {
        new Section("掉落", new[] {
            new Entry("触发概率", "3%", "每次击杀敌方单位"),
            new Entry("棱彩", "10%", "锻造器 · 棱彩"),
            new Entry("黄金", "20%", "锻造器 · 黄金"),
            new Entry("白银", "70%", "锻造器 · 白银")
        }, "尚未击杀敌方单位。"),
        new Section("保底", new[] {
            new Entry("连续未触发", $"{dice.Failures} / {DiceManiac.PityKills}", "达到 50 次后下一次击杀必掉"),
            new Entry("距保底", $"{dice.RemainingToPity} 次击杀", "保底触发后计数清零")
        }, "")
    };

    protected override void OnStart(Player p,Lifetime lifetime) => Grant(lifetime,new DiceManiacAbility(this));
    internal override TagCompound Save() => new() {
        ["version"]=1, ["failures"]=dice.Failures
    };
    internal override void Read(TagCompound data) => dice.Load(data.GetInt("failures"));
}

// GA：掷骰狂人。监听命中，仅在击杀敌方单位时做概率/保底判定并掉落锻造器。
internal sealed class DiceManiacAbility : GameplayAbility
{
    internal override string Key => "dice_maniac";
    private static readonly string[] TierName={"白银","黄金","棱彩"};
    private readonly DiceManiacEffect owner;
    internal DiceManiacAbility(DiceManiacEffect owner) { this.owner=owner; }

    // Killing blows only: Engine forwards every hit, so check life <= 0 here.
    internal override void OnHitNPC(Player p, NPC target, bool melee) {
        if (!IsEnemyKill(target)) return;
        int tier=owner.Dice.Kill(Main.rand.NextDouble(),Main.rand.NextDouble());
        if (tier==DiceManiac.None) return;
        int itemType=tier==DiceManiac.Prismatic ? ModContent.ItemType<PrismaticForge>()
            : tier==DiceManiac.Gold ? ModContent.ItemType<GoldForge>()
            : ModContent.ItemType<SilverForge>();
        p.QuickSpawnItem(new EntitySource_Misc("HexLedger.DiceManiac"),itemType);
        Host.Cue(HexCues.DiceDrop,tier,$"掷骰狂人 · 获得锻造器 · {TierName[tier]}");
    }
    // OnHit runs after StrikeNPC; in single player checkDead has already set
    // active=false on the killing blow, so only life is checked here.
    private static bool IsEnemyKill(NPC t) {
        if (t==null || t.friendly || t.townNPC) return false;
        if (t.type==NPCID.TargetDummy || t.lifeMax<=5) return false;
        // Segmented NPCs share life with their owner; the blow that empties it counts once.
        NPC owner=t.realLife>=0 && t.realLife<Main.maxNPCs ? Main.npc[t.realLife] : t;
        return owner.life<=0;
    }
}
