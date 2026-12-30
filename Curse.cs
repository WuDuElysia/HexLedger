namespace HexLedger;

// 黑闪（纯数值，可单测）：只在伤害暴击之后判定，基础概率固定 5%。
// 触发后暴击伤害再翻倍（合计约 4 倍），恢复 30% 咒力，并使生命回复提高 50%，持续 3 秒。
// 这里只有“数值定义”，真正执行由咒术体系（CurseAbilitySet.cs）里的 GA/GE 负责。
internal static class BlackFlash
{
    internal const double Chance=0.05;
    internal const int RestorePercent=30;
    internal const int RegenBonusPercent=50;
    internal const int RegenTicks=180; // 3 seconds at 60 ticks/s
    internal const string AbilityId="curse.black_flash";
    internal const string DamageEffectId="curse.black_flash.damage";
    internal const string RestoreEffectId="curse.black_flash.restore";
    internal const string RegenEffectId="curse.black_flash.regen";

    // roll is the 0..1 result of a random draw. True when black flash triggers.
    internal static bool Roll(double roll) => roll>=0 && roll<Chance;
    // Curse power restored: 30% of max, rounded up, never above max.
    internal static int Restore(int max, int current) {
        if (max<=0) return current;
        long add=(max*(long)RestorePercent+99)/100;
        long next=current+add;
        return (int)(next>max?max:next);
    }
    internal static float RegenMultiplier => 1f+(RegenBonusPercent/100f);
}
