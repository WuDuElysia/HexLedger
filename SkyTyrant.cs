using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace HexLedger;

// 天宇暴君（咒力系海克斯）：纯数值规则，可单测，不依赖游戏类型。
// - 激活时把全部咒力按 1/4 转化为暴击伤害，咒力清零；之后不再有黑闪。
// - 战斗中每 1 秒觉醒条 +1，满 30 秒觉醒；觉醒期间获得全部 +30% 增益。
// - 脱离战斗 5 秒后增益消失并清空觉醒条。
internal sealed class SkyTyrant
{
    internal const int BarsMax=30;
    internal const int TicksPerBar=60;
    internal const int AwakenTicks=BarsMax*TicksPerBar;
    internal const int LingerTicks=300; // 5 seconds
    internal const int BuffPercent=30;
    internal const int CritDenominator=4; // 4 点咒力 -> 1% 暴击伤害
    internal const int HitCombatTicks=300; // 命中敌人后 5 秒内视为战斗中

    internal int CombatTicks {get; private set;}
    internal int Linger {get; private set;}
    internal int HitTicks {get; private set;}
    internal bool Awakened {get; private set;}
    internal int Bars => Math.Min(BarsMax,CombatTicks/TicksPerBar);
    // 觉醒条按时间百分比连续填充：30 秒 = 100%。
    internal float Fill => Awakened ? 1f : Math.Clamp(CombatTicks/(float)AwakenTicks,0f,1f);
    internal int Percent => Awakened ? 100 : (int)MathF.Round(Fill*100f);
    internal bool InCombat => HitTicks>0;

    // 4 点咒力转化 1% 暴击伤害，向下取整。
    internal static int CritBonusFromCurse(int curse) => Math.Max(0,curse)/CritDenominator;
    // 暴击本身为 2 倍；额外 +bonus% 暴击伤害相当于在已暴击伤害上再追加 bonus/2 %。
    internal static int CritExtraDamage(int damageDone,int bonusPercent) {
        if (damageDone<=0 || bonusPercent<=0) return 0;
        return (int)((long)damageDone*bonusPercent/200);
    }

    internal void Hit() => HitTicks=HitCombatTicks;
    // inCombat 由调用方综合命中、Boss 存活等判断；命中记录本身也计入战斗。
    internal void Update(bool bossCombat) {
        if (HitTicks>0) HitTicks--;
        bool fighting=bossCombat || HitTicks>0;
        if (Awakened) {
            Linger = fighting ? LingerTicks : Math.Max(0,Linger-1);
            if (Linger<=0) Reset();
            return;
        }
        if (fighting) {
            if (CombatTicks<AwakenTicks) CombatTicks++;
            if (CombatTicks>=AwakenTicks) { Awakened=true; Linger=LingerTicks; }
        } else if (CombatTicks>0) {
            CombatTicks=Math.Max(0,CombatTicks-1);
        }
    }
    internal void Reset() { CombatTicks=0; Linger=0; Awakened=false; }
}

// 近战套装判定：看头盔（armor[0]）。
// 头盔物品本身是近战伤害类型，或头盔说明文本里带近战加成（"melee"/"近战"，覆盖原版与灾厄/大修等本地化文本）即算近战套装。
// 另外保留 set.melee 标签入口，供外部套装/职业系统显式授予。
internal static class MeleeSet
{
    internal const string Tag="set.melee";
    private static readonly string[] Keywords={"melee","近战"};
    internal static bool Active(Player p) {
        if (p==null) return false;
        var tags=p.GetModPlayer<Engine>().Tags;
        if (tags.Has(Tag) || tags.HasUnder(Tag+".")) return true;
        Item helm=p.armor[0];
        if (helm==null || helm.IsAir) return false;
        if (helm.DamageType!=null && helm.DamageType.CountsAsClass(DamageClass.Melee)) return true;
        var lines=helm.ToolTip?.Lines;
        if (lines==null) return false;
        for (int i=0;i<lines.Count;i++) {
            string text=lines[i]?.Text;
            if (string.IsNullOrEmpty(text)) continue;
            for (int k=0;k<Keywords.Length;k++)
                if (text.IndexOf(Keywords[k],StringComparison.OrdinalIgnoreCase)>=0) return true;
        }
        return false;
    }
}

internal sealed class SkyTyrantEffect : HexEffect
{
    internal static readonly Definition Definition = new(
        new Offer<Context>("sky_tyrant","stage_2",ctx=>ctx.HasTag(CurseSystem.Tag)),
        "天宇暴君","需要先解锁咒术体系，且仅在近战套装效果下激活。激活时把全部最大咒力按 4:1 一次性转化为暴击伤害，转化后咒力清零；此后无法触发黑闪。战斗中每 1 秒觉醒条 +1，30 秒后觉醒：移动速度、防御、生命上限、暴击率、近战伤害、生命回复、攻击速度各 +30%。脱离战斗 5 秒后增益消失。",
        ()=>new SkyTyrantEffect());

    private readonly SkyTyrant state=new();
    private int critBonus; // 已转化的暴击伤害百分比（仅天宇暴君激活期间存在）
    private bool converted; // 当前是否处于已转化状态（最大咒力 → 暴击伤害）
    internal SkyTyrant State => state;
    internal int CritBonus => critBonus;
    internal bool Awakened => state.Awakened;
    internal bool Converted => converted;
    internal bool Enabled(Player p) => Active && CurseSystem.Unlocked(p) && MeleeSet.Active(p);

    internal override string Summary => converted ? $"暴击伤害 +{critBonus}%    ·    觉醒 {state.Percent}%" : "未激活（需要近战头盔）";
    internal override string Detail(Player p) {
        if (!converted) return "未激活：需要佩戴近战头盔（套装效果为近战）才转化咒力。";
        string buff=state.Awakened ? $"已觉醒（剩余 {state.Linger/60f:0.0} 秒）" : $"未觉醒（{state.Percent}%）";
        return $"已转化咒力 {critBonus}% 暴击伤害    {buff}";
    }
    internal override string Rule(PlayerTags tags) => "需要咒术体系与近战套装效果。激活期间最大咒力转为暴击伤害、咒力清零且无法触发黑闪；未激活时咒力照常使用。脱离战斗 5 秒后觉醒增益消失。";
    internal override IReadOnlyList<Section> Sections => new[] {
        new Section("咒力转化", new[] {
            new Entry("转化比例", "4 最大咒力 → 1% 暴击伤害", "按最大咒力一次性转化，向下取整"),
            new Entry("已获得暴击伤害", converted ? $"+{critBonus}%" : "+0%", "仅激活期间生效；未激活时咒力照常可用"),
            new Entry("咒力", converted ? "已清零" : "正常", "激活期间不保留咒力")
        }, "尚未转化咒力。"),
        new Section("觉醒", new[] {
            new Entry("觉醒条", $"{state.Percent}%", "按战斗时间计算，每 1 秒约 +3.33%，30 秒满"),
            new Entry("状态", state.Awakened ? "已觉醒" : "未觉醒", state.Awakened ? $"脱离战斗 5 秒后结束（剩余 {state.Linger/60f:0.0} 秒）" : "30 秒后觉醒"),
            new Entry("觉醒增益", "全属性 +30%", "移速、防御、生命、暴击率、近战伤害、生命回复、攻速")
        }, "尚未开始积累觉醒条。")
    };

    protected override void OnStart(Player p,Lifetime lifetime) {
        state.Reset();
        if (Enabled(p)) { if (!converted) Convert(p); }
        else Revert(p);
        Grant(lifetime,new SkyTyrantAbility(this));
    }
    protected override void OnStop(Player p) {
        Revert(p);
        state.Reset();
    }
    // 把全部最大咒力按 1/4 转为暴击伤害（一次性），转化后当前咒力为 0。
    internal void Convert(Player p) {
        int max=Math.Max(0,p.statManaMax2);
        critBonus=SkyTyrant.CritBonusFromCurse(max);
        converted=true;
        p.statMana=0;
        p.manaRegenDelay=Math.Max(p.manaRegenDelay,600);
        if (Main.netMode!=NetmodeID.SinglePlayer) NetMessage.SendData(MessageID.SyncPlayer,-1,-1,null,p.whoAmI);
    }
    // 失去激活条件：撤销转化、暴击伤害归零，咒力恢复为未激活时的样子（回满）。
    internal void Revert(Player p) {
        if (!converted) return;
        converted=false;
        critBonus=0;
        p.statMana=Math.Max(p.statMana,p.statManaMax2);
        if (Main.netMode!=NetmodeID.SinglePlayer) NetMessage.SendData(MessageID.SyncPlayer,-1,-1,null,p.whoAmI);
    }

    internal override TagCompound Save() => new() {
        ["version"]=2, ["crit_bonus"]=critBonus, ["converted"]=converted
    };
    internal override void Read(TagCompound data) {
        critBonus=Math.Max(0,data.GetInt("crit_bonus"));
        converted=data.GetBool("converted") || critBonus>0;
    }
}

// GA：天宇暴君。觉醒计时、属性增益、暴击追加伤害都在这里。
internal sealed class SkyTyrantAbility : GameplayAbility
{
    internal override string Key => "sky_tyrant";
    private readonly SkyTyrantEffect owner;
    private static bool striking; // 防止追加的暴击伤害再次进入暴击判定
    internal SkyTyrantAbility(SkyTyrantEffect owner) { this.owner=owner; }

    internal override void OnGranted(Player p) {
        Modify(Attr.MaxLifePct,ModOp.AddPercent,()=>owner.Awakened && owner.Enabled(p) ? SkyTyrant.BuffPercent : 0);
    }
    internal override void OnRevoked(Player p) { owner.State.Reset(); owner.Revert(p); }
    internal override bool Death(PlayerTags tags) { owner.State.Reset(); return true; }
    internal override void OnHitNPC(Player p,NPC target,bool melee) => owner.State.Hit();
    internal override void Tick(Player p) {
        if (!owner.Enabled(p)) { owner.Revert(p); owner.State.Reset(); return; }
        if (!owner.Converted) owner.Convert(p);
        else if (p.statMana>0) p.statMana=0; // 激活期间咒力已全部转化，保持为 0
        owner.State.Update(HasBoss());
    }
    private static bool HasBoss() {
        for (int i=0;i<Main.maxNPCs;i++) {
            NPC npc=Main.npc[i];
            if (npc!=null && npc.active && npc.boss && npc.life>0) return true;
        }
        return false;
    }
    // 暴击命中：按转化得到的暴击伤害百分比追加伤害。
    internal override void OnCritHit(Player p,NPC target,in NPC.HitInfo hit,int damageDone) {
        if (!owner.Enabled(p) || owner.CritBonus<=0 || target==null || !target.active) return;
        int extra=SkyTyrant.CritExtraDamage(damageDone,owner.CritBonus);
        if (extra<=0 || striking) return;
        striking=true;
        try {
            p.StrikeNPCDirect(target,new NPC.HitInfo {
                Damage=extra, SourceDamage=extra, Crit=false, Knockback=0, HitDirection=hit.HitDirection
            });
        } finally { striking=false; }
    }
    internal override float AttackSpeedMultiplier(Player p) =>
        owner.Enabled(p) && owner.Awakened ? 1f+SkyTyrant.BuffPercent/100f : 1f;
    internal override float LifeRegenMultiplier(Player p) =>
        owner.Enabled(p) && owner.Awakened ? 1f+SkyTyrant.BuffPercent/100f : 1f;
    internal override void PostUpdateEquips(Player p) {
        if (!owner.Enabled(p) || !owner.Awakened) return;
        float mul=1f+SkyTyrant.BuffPercent/100f;
        p.moveSpeed*=mul;
        p.statDefense=(int)(p.statDefense*mul);
        p.GetCritChance(DamageClass.Melee)+=SkyTyrant.BuffPercent;
        p.GetDamage(DamageClass.Melee)*=mul;
    }
}
