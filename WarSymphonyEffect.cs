using System.Collections.Generic;
using Terraria;

namespace HexLedger;

// 战争交响乐（海克斯）：保存展示状态；叠层/伤害/攻速由它授予的 GA 负责。
// 层数是本次生命的临时状态，死亡或退出世界清空；不进入存档，也不进入属性快照。
internal sealed class WarSymphonyEffect : HexEffect
{
    internal static readonly Definition Definition = new(
        new Offer<Context>("war_symphony","stage_1",_=>true),
        "战争交响乐","获得征服者与致命节奏。每次命中敌人：征服者 +1 层（每层伤害 +2%，至多 40 层）；致命节奏 +1 层（每层攻击速度 +2%，至多 20 层）。死亡清空层数。",
        ()=>new WarSymphonyEffect());

    private readonly WarStacks stacks = new();

    internal override string Summary => $"伤害 +{stacks.ConquerorBonus}%    ·    攻速 +{stacks.TempoBonus}%";
    internal override string Detail(Player p) => $"征服者 {stacks.Conqueror}/{WarStacks.MaxConqueror} 层（伤害 +{stacks.ConquerorBonus}%）    致命节奏 {stacks.Tempo}/{WarStacks.MaxTempo} 层（攻速 +{stacks.TempoBonus}%）";
    internal override string Rule(PlayerTags tags) => "命中敌人叠层；死亡清空全部层数。";
    internal override IReadOnlyList<Section> Sections => new[] {
        new Section("征服者", new[] {
            new Entry("当前层数", $"{stacks.Conqueror} / {WarStacks.MaxConqueror}", "每次命中敌人 +1 层"),
            new Entry("伤害增幅", $"+{stacks.ConquerorBonus}%", "每层 +2%")
        }, "尚未叠加。命中敌人后开始叠层。"),
        new Section("致命节奏", new[] {
            new Entry("当前层数", $"{stacks.Tempo} / {WarStacks.MaxTempo}", "每次命中敌人 +1 层"),
            new Entry("攻击速度", $"+{stacks.TempoBonus}%", "每层 +2%")
        }, "尚未叠加。命中敌人后开始叠层。")
    };

    protected override void OnStart(Player p,Lifetime lifetime) => Grant(lifetime,new WarSymphonyAbility(this));
    protected override void OnStop(Player p) => Reset();
    internal bool Reset() {
        return stacks.Reset();
    }
    internal WarStacks Stacks => stacks;
}

// GA：战争交响乐。监听命中叠层、命中前按征服者加伤害、按致命节奏乘攻速、死亡/撤销清空。
internal sealed class WarSymphonyAbility : GameplayAbility
{
    internal override string Key => "war_symphony";
    private readonly WarSymphonyEffect owner;
    internal WarSymphonyAbility(WarSymphonyEffect owner) { this.owner=owner; }

    internal override void OnRevoked(Player p) => owner.Reset();
    internal override bool Death(PlayerTags tags) => owner.Reset();
    // Damage amplification uses the stacks held before this hit connects.
    internal override void ModifyHit(Player p, ref NPC.HitModifiers modifiers) {
        int bonus=owner.Stacks.ConquerorBonus;
        if (bonus>0) modifiers.FinalDamage*=1f+bonus/100f;
    }
    // Attack speed multiplier for every damage class; Engine applies it after equips.
    internal override float AttackSpeedMultiplier(Player p) => 1f+owner.Stacks.TempoBonus/100f;
    // A successful hit adds one stack to both; the killing blow still counts.
    internal override void OnHitNPC(Player p, NPC target, bool melee) => owner.Stacks.Add();
}
