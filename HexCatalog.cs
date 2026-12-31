using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader.IO;

namespace HexLedger;

internal enum Signal { Enter, Check, Boss, Respawn, TagChanged }
internal readonly record struct Context(Player Player, Signal Event, string BossId = null, bool Flawless = false) {
    internal bool HasTag(string tag) => Player.GetModPlayer<Engine>().Tags.Has(tag);
}
internal sealed record Definition(Offer<Context> Offer, string Title, string Description, Func<HexEffect> Create, string Icon = null);
internal readonly record struct Entry(string Label, string Value, string Hint = null);
internal sealed record Section(string Label, IReadOnlyList<Entry> Rows, string Empty);

internal static class HexCatalog
{
    // Declaration order determines the card list order, not stat evaluation order.
    // Every stage is a hex pool configured in StageConfig and opened by its nodes.
    internal static readonly Stage<Context>[] Stages = StageConfig.Stages;
    internal static readonly Definition[] All = {
        TankEffect.Definition,
        WarSymphonyEffect.Definition,
        SteelHeartEffect.Definition,
        DiceManiacEffect.Definition,
        CurseCollegeEffect.Definition,
        SkyTyrantEffect.Definition
    };
    internal static Progression<Context> NewProgress() => new(Stages, All.Select(x=>x.Offer));
}

// 一个玩家身上的一个海克斯实例：只管持久状态、存档与图鉴展示，以及激活时授予哪些
// GameplayAbility（GAS 的 GA）。能力逻辑、属性修正、瞬时/限时效果都写在对应的 GA 里。
// Persistent state survives a world exit; transient state, modifiers, tags and
// subscriptions belong to one activation and are released with its Lifetime.
internal abstract class HexEffect
{
    private Lifetime scope;
    internal Engine Host { get; private set; }
    internal string Id { get; private set; }
    internal bool Active => scope != null;
    internal void Bind(Engine host, string id) { Host=host; Id=id; }
    internal void Start(Player player) {
        if (Active) return;
        scope=new Lifetime();
        try { OnStart(player,scope); }
        catch { Stop(player); throw; }
    }
    internal void Stop(Player player) {
        if (!Active) return;
        var ending=scope;
        scope=null;
        try { OnStop(player); } finally { ending.Dispose(); }
    }
    // 授予能力：随这次激活的生命周期自动撤销。
    protected void Grant(Lifetime lifetime, GameplayAbility ability) => Host.GrantAbility(lifetime, ability, Id);
    protected void GrantTag(Lifetime lifetime, string tag) {
        Host.Tags.Set(tag,Id,true);
        lifetime.Own(()=>Host.Tags.Set(tag,Id,false));
    }
    protected virtual void OnStart(Player p,Lifetime lifetime) {}
    protected virtual void OnStop(Player p) {}
    internal virtual TagCompound Save() => new();
    internal virtual void Read(TagCompound data) {}
    internal virtual void Migrate(TagCompound legacy) {}

    internal abstract string Summary {get;}
    internal virtual string Detail(Player p) => "";
    internal virtual string Rule(PlayerTags tags) => "";
    internal virtual IReadOnlyList<Section> Sections => Array.Empty<Section>();
}
