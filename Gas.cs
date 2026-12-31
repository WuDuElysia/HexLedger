using System;
using Terraria;

namespace HexLedger;

// GAS 式能力（GA）基类。海克斯只负责“授予”——在 OnStart 里 Grant(lifetime, ga)：
// 海克斯激活时能力被挂到 Engine.Abilities 上开始工作，海克斯失效/退出世界时随
// Lifetime 自动撤销并清理它在 Grant 期间注册的 Modifier/标签。
// 能力自己监听事件（Tick / Boss / Death / ModifyHit / OnHitNPC…），不再把逻辑写在 HexEffect 里。
internal abstract class GameplayAbility
{
    internal Engine Host { get; private set; }
    internal Lifetime Scope { get; private set; }
    internal string Tag { get; private set; }
    internal abstract string Key { get; }
    internal bool Active => Scope != null;
    internal void Bind(Engine host, Lifetime scope, string key) {
        Host=host; Scope=scope; Tag=key;
    }
    internal void Start(Player p) => OnGranted(p);
    internal void Stop(Player p) {
        Scope=null;
        OnRevoked(p);
    }
    // 注册在海克斯这次激活上的属性修饰与标签，失效时自动移除。
    protected void Modify(Attr attr, ModOp op, Func<int> magnitude) {
        var m=new Modifier(attr,op,magnitude);
        Host.Attributes.Add(m);
        Scope.Own(()=>Host.Attributes.Remove(m));
    }
    protected void GrantTag(string tag) {
        Host.Tags.Set(tag,Tag,true);
        Scope.Own(()=>Host.Tags.Set(tag,Tag,false));
    }
    internal virtual void OnGranted(Player p) {}
    internal virtual void OnRevoked(Player p) {}
    internal virtual void Tick(Player p) {}
    internal virtual bool Boss(string id,string name,bool clean) => false;
    internal virtual bool Death(PlayerTags tags) => false;
    internal virtual void Revive(Player p) {}
    internal virtual void ModifyHit(Player p, ref NPC.HitModifiers modifiers) {}
    internal virtual void OnHitNPC(Player p, NPC target, bool melee) {}
    internal virtual void OnCritHit(Player p, NPC target, in NPC.HitInfo hit, int damageDone) {}
    internal virtual void PostUpdateEquips(Player p) {}
    internal virtual float LifeRegenMultiplier(Player p) => 1f;
    internal virtual float AttackSpeedMultiplier(Player p) => 1f;
}
