using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace HexLedger;

// 坦克引擎（海克斯）：只保存 Boss 来源账本与展示；+10%/层的属性、Boss 拾取、死亡掉层
// 都由它授予的 GA「坦克引擎」负责。
internal sealed class TankEffect : HexEffect
{
    internal static readonly Definition Definition = new(
        new Offer<Context>("tank_engine","stage_1",_=>true),
        "坦克引擎","参与击败每种 Boss 各加 10% 生命，无需尾刀。无死亡再战可夺回。",()=>new TankEffect());

    private readonly Ledger ledger = new();
    private Section[] cache;
    internal int Count => ledger.Held.Count;
    private static bool Loss(PlayerTags tags) => ModContent.GetInstance<Rules>().LoseOnDeath && !tags.Has(PlayerTags.ProtectDeath);
    internal override string Summary => $"生命上限 +{Count*10}%    ·    {Count} 层";
    internal override string Detail(Player p) => $"独立倍率 ×{1m+Count/10m:0.0}      额外生命 +{Host.BonusLife}      当前上限 {p.statLifeMax2}";
    internal override string Rule(PlayerTags tags) => Loss(tags) ? $"死亡随机失去 {Count/2} 层（向下取整）" : "死亡保护已开启，保留所有层数";
    internal override IReadOnlyList<Section> Sections => cache ??= new[] {
        Group(true,"已获得","+10%","击败第一种 Boss，获得第一层。"),
        Group(false,"待夺回","待夺回","暂无需要夺回的来源。")
    };
    private Section Group(bool held,string title,string value,string empty) => new(title,
        ledger.Names.Where(x=>ledger.Held.Contains(x.Key)==held).OrderBy(x=>x.Value)
            .Select(x=>new Entry(x.Value,value,x.Key)).ToArray(),empty);

    protected override void OnStart(Player p,Lifetime lifetime) => Grant(lifetime,new TankAbility(this));
    protected override void OnStop(Player p) { cache=null; }
    internal bool Earn(string id,string name,bool clean) {
        bool recover=ledger.Names.ContainsKey(id);
        if (!ledger.Earn(id,name,clean)) return false;
        cache=null;
        Host.Cue(HexCues.TankGain,ledger.Held.Count,$"坦克引擎 · {(recover?"夺回":"获得")} {name}   |   {Summary}");
        return true;
    }
    internal bool Lost(PlayerTags tags) {
        string[] lost=ledger.Lose(Loss(tags),Main.rand.Next);
        if (lost.Length==0) return false;
        cache=null;
        string names=string.Join("、",lost.Take(4).Select(k=>ledger.Names[k]))+(lost.Length>4?"…":"");
        Host.Cue(HexCues.TankLose,lost.Length,$"坦克引擎 · 失去 {lost.Length} 层   {names}");
        return true;
    }
    internal override TagCompound Save() => new() {
        ["version"]=1,
        ["sources"]=ledger.Names.Select(p=>new TagCompound {
            ["id"]=p.Key, ["name"]=p.Value, ["held"]=ledger.Held.Contains(p.Key)
        }).ToList()
    };
    internal override void Migrate(TagCompound legacy) => Restore(legacy.GetList<TagCompound>("TankEngine"));
    internal override void Read(TagCompound data) => Restore(data.GetList<TagCompound>("sources"));
    private void Restore(IList<TagCompound> rows) {
        ledger.Names.Clear(); ledger.Held.Clear(); cache=null;
        foreach (var row in rows) {
            string id=row.GetString("id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            ledger.Names[id]=row.GetString("name");
            if (row.GetBool("held")) ledger.Held.Add(id);
        }
    }
}

// GA：坦克引擎。激活期间每层 +10% 最大生命（动态读层数），监听 Boss 击败与死亡。
internal sealed class TankAbility : GameplayAbility
{
    internal override string Key => "tank";
    private readonly TankEffect owner;
    internal TankAbility(TankEffect owner) { this.owner=owner; }
    internal override void OnGranted(Player p)
        => Modify(Attr.MaxLifePct,ModOp.AddPercent,()=>owner.Count*10);
    internal override bool Boss(string id,string name,bool clean) => owner.Earn(id,name,clean);
    internal override bool Death(PlayerTags tags) => owner.Lost(tags);
}
