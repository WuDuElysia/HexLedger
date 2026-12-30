using System;
using System.Collections.Generic;

namespace HexLedger;

internal enum ForgeStat
{
    LifeFlat=0, ManaFlat=1, Defense=2, DamagePct=3, CritPct=4, AttackSpeedPct=5,
    ArmorPen=6, LifeRegen=7, ManaRegen=8, LifePct=9, PotionSeconds=10, Minions=11, Count=12
}

internal readonly record struct ForgeOption(ForgeStat Stat,int Value);

// Pure stat tables for the three 锻造器 tiers. Using one shows three random
// distinct options from its tier table; picking one adds that value permanently.
// No game types so Checks can cover it.
internal static class ForgeRules
{
    internal const int OptionsPerRoll=3;
    internal static readonly ForgeOption[] Silver = {
        new(ForgeStat.LifeFlat,5), new(ForgeStat.ManaFlat,5), new(ForgeStat.Defense,3),
        new(ForgeStat.DamagePct,2), new(ForgeStat.CritPct,4), new(ForgeStat.AttackSpeedPct,2),
        new(ForgeStat.ArmorPen,2)
    };
    internal static readonly ForgeOption[] Gold = {
        new(ForgeStat.LifeFlat,10), new(ForgeStat.ManaFlat,10), new(ForgeStat.Defense,6),
        new(ForgeStat.DamagePct,4), new(ForgeStat.CritPct,8), new(ForgeStat.AttackSpeedPct,4),
        new(ForgeStat.ArmorPen,4), new(ForgeStat.LifeRegen,2), new(ForgeStat.ManaRegen,2)
    };
    internal static readonly ForgeOption[] Prism = {
        new(ForgeStat.LifePct,10), new(ForgeStat.LifeRegen,10),
        new(ForgeStat.PotionSeconds,1), new(ForgeStat.Minions,1)
    };
    internal static ForgeOption[] Pool(int tier) => tier==0 ? Silver : tier==1 ? Gold : Prism;
    internal static string TierName(int tier) => tier==0 ? "白银" : tier==1 ? "黄金" : "棱彩";
    internal static List<int> Roll(int tier, Func<int> nextInt) {
        var pool=Pool(tier);
        return Pick.Indexes(pool.Length,OptionsPerRoll,nextInt);
    }
    internal static int Stat(int[] amounts, ForgeStat stat) =>
        amounts!=null && (int)stat>=0 && (int)stat<amounts.Length ? amounts[(int)stat] : 0;
    // Percent max life shares the mod-wide bucket: applied after fixed life is summed.
    internal static int LifePercent(int[] amounts) => Math.Clamp(Stat(amounts,ForgeStat.LifePct),0,1_000_000);
    // Healing potion base delay is 60 s (3600 ticks); each point cuts 1 s.
    internal static float PotionDelayFactor(int seconds) {
        float left=60f-seconds;
        return Math.Max(0f,left/60f);
    }
    internal static string Name(ForgeOption o) => o.Stat switch {
        ForgeStat.LifeFlat => $"最大生命 +{o.Value}",
        ForgeStat.ManaFlat => $"最大魔力 +{o.Value}",
        ForgeStat.Defense => $"防御 +{o.Value}",
        ForgeStat.DamagePct => $"伤害加成 +{o.Value}%",
        ForgeStat.CritPct => $"暴击率 +{o.Value}%",
        ForgeStat.AttackSpeedPct => $"攻击速度 +{o.Value}%",
        ForgeStat.ArmorPen => $"盔甲穿透 +{o.Value}",
        ForgeStat.LifeRegen => $"生命恢复 +{o.Value}",
        ForgeStat.ManaRegen => $"魔力回复 +{o.Value}",
        ForgeStat.LifePct => $"最大生命 +{o.Value}%",
        ForgeStat.PotionSeconds => $"治疗药水冷却 -{o.Value} 秒",
        ForgeStat.Minions => $"召唤栏 +{o.Value}",
        _ => "?"
    };
    internal static string Describe(ForgeOption o) => o.Stat switch {
        ForgeStat.LifeFlat => "固定最大生命上限提高。",
        ForgeStat.ManaFlat => "最大魔力上限提高。",
        ForgeStat.Defense => "防御力提高。",
        ForgeStat.DamagePct => "对所有伤害类型生效。",
        ForgeStat.CritPct => "所有武器的暴击率提高。",
        ForgeStat.AttackSpeedPct => "所有伤害类型的攻击速度提高。",
        ForgeStat.ArmorPen => "所有伤害类型的盔甲穿透提高。",
        ForgeStat.LifeRegen => "生命回复速度提高。",
        ForgeStat.ManaRegen => "魔力回复速度提高。",
        ForgeStat.LifePct => "与本 mod 其他生命百分比同一乘区，固定生命确定后统一结算。",
        ForgeStat.PotionSeconds => "治疗药水冷却时间缩短。",
        ForgeStat.Minions => "可同时存在的召唤物上限提高。",
        _ => ""
    };
}
