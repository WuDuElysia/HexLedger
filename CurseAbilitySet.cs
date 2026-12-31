using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace HexLedger;

// 咒术体系的解锁开关。海克斯「咒术大专」只负责打开它（授予标签），
// 体系内的能力（GA）、效果（GE）、UI 都只认这个标签，不认具体是哪个海克斯给的。
internal static class CurseSystem
{
    internal const string Tag="curse_unlocked";
    internal static bool Unlocked(Player p) => p!=null && p.GetModPlayer<Engine>().Tags.Has(Tag);
}

// ── GAS 式拆分 ───────────────────────────────────────────────────────────────
// AbilitySet = CursePlayer：一个玩家身上的咒术体系。只有开关打开时才运转。
//   GA (GameplayAbility) = 体系拥有的能力，监听事件（如暴击命中）后决定是否发动、发动时施加 GE。
//   GE (GameplayEffect)  = 能力产生的一次性/限时效果，自己管理数值与时长。
// 新咒力海克斯/能力只需往 CursePlayer.Abilities 注册，或者读 CurseSystem.Unlocked。

internal abstract class CurseAbility
{
    internal abstract string Id { get; }
    internal virtual void OnCritHit(CursePlayer set, Player p, NPC target, in NPC.HitInfo hit, int damageDone) { }
    internal virtual void Tick(CursePlayer set, Player p) { }
}

internal abstract class CurseEffect
{
    internal abstract string Id { get; }
    internal virtual int Duration => 0; // 0 = 瞬时效果，施加后立即结束
    internal int Remaining;
    internal bool IsInstant => Duration<=0;
    internal virtual void OnApply(Player p) { }
    internal virtual void OnTick(Player p) { }
    internal virtual void OnRemove(Player p) { }
    internal virtual float LifeRegenMultiplier => 1f;
}

// GE：追加一次等额暴击伤害（黑闪的“再算一次暴击”）。
internal sealed class BlackFlashDamageEffect : CurseEffect
{
    internal override string Id => BlackFlash.DamageEffectId;
    private readonly NPC target;
    private readonly int direction, damage;
    private static bool striking; // 防止追加的这一击再次进入暴击判定
    internal BlackFlashDamageEffect(NPC target, int direction, int damage) {
        this.target=target; this.direction=direction; this.damage=damage;
    }
    internal override void OnApply(Player p) {
        if (striking || damage<=0 || target==null || !target.active) return;
        striking=true;
        try {
            p.StrikeNPCDirect(target,new NPC.HitInfo {
                Damage=damage, SourceDamage=damage, Crit=false, Knockback=0, HitDirection=direction
            });
        } finally { striking=false; }
    }
}

// GE：立刻恢复 30% 咒力（当前就是法力）。
internal sealed class CurseRestoreEffect : CurseEffect
{
    internal override string Id => BlackFlash.RestoreEffectId;
    internal int Restored { get; private set; }
    internal override void OnApply(Player p) {
        int before=p.statMana;
        p.statMana=BlackFlash.Restore(p.statManaMax2,p.statMana);
        Restored=Math.Max(0,p.statMana-before);
        if (p.statMana!=before) {
            p.manaRegenDelay=0;
            if (Main.netMode!=NetmodeID.SinglePlayer) NetMessage.SendData(MessageID.SyncPlayer,-1,-1,null,p.whoAmI);
        }
    }
}

// GE：生命回复 +50%，持续 3 秒（180 tick）。
internal sealed class LifeRegenBoostEffect : CurseEffect
{
    internal override string Id => BlackFlash.RegenEffectId;
    internal override int Duration => BlackFlash.RegenTicks;
    internal override float LifeRegenMultiplier => BlackFlash.RegenMultiplier;
}

// GA：黑闪。暴击命中后 5% 触发，施加伤害/恢复/回血三个 GE 并生成特效。
internal sealed class BlackFlashAbility : CurseAbility
{
    internal override string Id => BlackFlash.AbilityId;
    internal override void OnCritHit(CursePlayer set, Player p, NPC target, in NPC.HitInfo hit, int damageDone) {
        if (target==null || !target.active || damageDone<=0) return;
        if (!BlackFlash.Roll(Main.rand.NextDouble())) return;
        // 4x：暴击已把伤害翻倍，这里再追加一段等额伤害（不再暴击）。
        set.AddEffect(new BlackFlashDamageEffect(target,hit.HitDirection,damageDone),p);
        var restore=new CurseRestoreEffect();
        set.AddEffect(restore,p);
        set.AddEffect(new LifeRegenBoostEffect(),p);
        // 红黑裂口闪电特效，生成在命中点（纯视觉，联机由弹幕同步）。
        Projectile.NewProjectile(new EntitySource_Misc("HexLedger.BlackFlash"),target.Center,Microsoft.Xna.Framework.Vector2.Zero,
            ModContent.ProjectileType<BlackFlashProj>(),0,0f,p.whoAmI);
        p.GetModPlayer<Engine>().Cue(HexCues.BlackFlash,damageDone,
            $"黑闪！暴击伤害再 ×2（+{damageDone}），恢复 {restore.Restored} 咒力");
    }
}

// 咒术体系实例（每个玩家一个）。开关未打开时什么都不跑。
public sealed class CursePlayer : ModPlayer
{
    private readonly List<CurseAbility> abilities=new() { new BlackFlashAbility() };
    private readonly List<CurseEffect> active=new();
    internal bool Unlocked => CurseSystem.Unlocked(Player);
    internal IReadOnlyList<CurseAbility> Abilities => abilities;
    internal IReadOnlyList<CurseEffect> ActiveEffects => active;

    // 施加一个 GE：瞬时的立刻结算；限时的进入列表按时递减。
    internal void AddEffect(CurseEffect effect, Player p) {
        if (effect==null) return;
        if (effect.IsInstant) { effect.OnApply(p); return; }
        effect.Remaining=effect.Duration;
        active.Add(effect);
        effect.OnApply(p);
    }
    // 供 Engine 在暴击命中后调用；未解锁或死亡时不响应。
    internal void NotifyCritHit(NPC target, in NPC.HitInfo hit, int damageDone) {
        if (!Unlocked || Player.dead) return;
        if (Player.GetModPlayer<Engine>().TyrantActive) return; // 天宇暴君激活时没有黑闪
        for (int i=0;i<abilities.Count;i++) abilities[i].OnCritHit(this,Player,target,in hit,damageDone);
    }
    internal float LifeRegenMultiplier {
        get {
            if (!Unlocked || active.Count==0) return 1f;
            float m=1f;
            for (int i=0;i<active.Count;i++) m*=active[i].LifeRegenMultiplier;
            return m;
        }
    }
    internal bool HasEffect(string id) {
        for (int i=0;i<active.Count;i++) if (active[i].Id==id) return true;
        return false;
    }
    internal int Remaining(string id) {
        for (int i=0;i<active.Count;i++) if (active[i].Id==id) return active[i].Remaining;
        return 0;
    }
    public override void PostUpdateMiscEffects() {
        if (!Unlocked) { if (active.Count>0) ClearActive(); return; }
        for (int i=0;i<abilities.Count;i++) abilities[i].Tick(this,Player);
        for (int i=active.Count-1;i>=0;i--) {
            var e=active[i];
            e.OnTick(Player);
            if (--e.Remaining<=0) { e.OnRemove(Player); active.RemoveAt(i); }
        }
    }
    public override void OnRespawn() { if (!Unlocked) ClearActive(); }
    private void ClearActive() {
        for (int i=active.Count-1;i>=0;i--) active[i].OnRemove(Player);
        active.Clear();
    }
}
