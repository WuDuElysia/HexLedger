using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace HexLedger;

// 咒术大专（stage_2）：只是一个开关。选取后授予咒术体系标签 curse_unlocked，
// 体系内的能力（GA，如黑闪）、效果（GE）、咒力 UI 都在 CurseAbilitySet.cs / CurseUI.cs 里，
// 只认这个标签，不依赖本海克斯。以后咒力类海克斯同样用 CurseSystem.Unlocked / ctx.HasTag。
internal sealed class CurseCollegeEffect : HexEffect
{
    internal static readonly Definition Definition = new(
        new Offer<Context>("curse_college","stage_2",_=>true),
        "咒术大专","解锁咒术体系。你的法力值变为咒力值；暴击后 5% 触发黑闪：此次伤害在暴击伤害之上再计算一次暴击（约 4 倍伤害），并恢复 30% 咒力、生命回复提高 50%，持续 3 秒。后续咒力类海克斯需先解锁咒术体系。",
        ()=>new CurseCollegeEffect(),"HexLedger/Assets/Textures/CurseCollege");

    internal override string Summary => "咒术体系已解锁    ·    黑闪 5%";
    internal override string Detail(Player p) {
        var c=p.GetModPlayer<CursePlayer>();
        string regen=c.HasEffect(BlackFlash.RegenEffectId) ? $"+50% 剩余 {c.Remaining(BlackFlash.RegenEffectId)/60f:0.0} 秒" : "未触发";
        return $"咒力值（法力）{p.statMana}/{p.statManaMax2}    黑闪概率 5%    生命回复 {regen}";
    }
    internal override string Rule(PlayerTags tags) => "本海克斯只负责打开咒术体系开关；黑闪等能力属于咒术体系。";
    internal override IReadOnlyList<Section> Sections => new[] {
        new Section("咒力", new[] {
            new Entry("咒力值", $"{Main.LocalPlayer?.statMana ?? 0} / {Main.LocalPlayer?.statManaMax2 ?? 0}", "法力值即咒力值"),
            new Entry("上限来源", "最大法力", "提升最大法力即提升咒力上限"),
            new Entry("解锁", "咒术体系已解锁", "后续咒力类海克斯需先解锁咒术体系")
        }, "咒术体系已解锁。"),
        new Section("黑闪（咒术体系能力）", new[] {
            new Entry("基础概率", "5%", "固定，仅在伤害暴击后判定"),
            new Entry("效果", "暴击伤害再 ×2（约 4 倍伤害）", "在本次暴击伤害之上再计算一次暴击"),
            new Entry("恢复咒力", "30%", "触发后立刻恢复最大咒力的 30%"),
            new Entry("生命回复", "+50%", "持续 3 秒"),
            new Entry("当前状态", RegenState(Main.LocalPlayer), null)
        }, "尚未触发黑闪。")
    };
    private static string RegenState(Player p) {
        if (p==null) return "未触发";
        var c=p.GetModPlayer<CursePlayer>();
        return c.HasEffect(BlackFlash.RegenEffectId) ? $"回复强化中 {c.Remaining(BlackFlash.RegenEffectId)/60f:0.0} 秒" : "未触发";
    }

    // 只打开开关：其余交给咒术体系（CursePlayer）按标签驱动。
    protected override void OnStart(Player p, Lifetime lifetime) {
        GrantTag(lifetime, CurseSystem.Tag);
    }
}
