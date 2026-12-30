using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace HexLedger;

// 钢化你心（海克斯）：发放饰品「心之钢」并保存层数；层数属性、钢的刷新/收集由它授予的 GA 负责。
// 装备后最大生命 +200、基础生命回复 +50%。Boss 战中距 Boss 100 格内每 10 秒刷新一层钢，
// 近战命中 Boss 收集：+2 最大生命并重置冷却；超过 500 层时当前层数 ×3，此后每次 +6。
internal sealed class SteelHeartEffect : HexEffect
{
    internal const int AccessoryLife=200;
    internal const float Range=100f*16f; // 100 tiles, 1 tile = 16 px
    private static readonly float RangeSq=Range*Range;
    internal static readonly Definition Definition = new(
        new Offer<Context>("steel_heart","stage_1",_=>true),
        "钢化你心","仅限近战。选择后获得饰品「心之钢」：最大生命 +200，基础生命回复 +50%。Boss 战中距 Boss 100 格内每 10 秒刷新一层钢；用近战伤害命中 Boss 收集：最大生命 +2 并重置 10 秒冷却。层数超过 500 时当前层数翻三倍，此后每次收集 +6。",
        ()=>new SteelHeartEffect(),"HexLedger/Assets/Textures/SteelHeart");

    private readonly SteelHeart steel=new();
    private bool granted;
    internal SteelHeart Steel => steel;
    internal int Stacks => steel.Stacks;
    internal int Gain => steel.Gain;
    internal bool Ascended => steel.Ascended;
    internal bool Equipped(Player p) => p.GetModPlayer<Engine>().HeartsteelEquipped;

    internal override string Summary => $"心之钢 {steel.Stacks} 层    ·    每次 +{steel.Gain}";
    internal override string Detail(Player p) => Equipped(p)
        ? $"额外最大生命 +{steel.Stacks}    下次收集 +{steel.Gain}    钢：{(steel.Ready ? "已就绪" : $"{steel.Cooldown/60f:0.0} 秒后刷新")}"
        : "未装备「心之钢」：最大生命与钢层数暂不生效";
    internal override string Rule(PlayerTags tags) => "仅近战伤害可收集钢；层数永久保留，死亡不清空。";
    internal override IReadOnlyList<Section> Sections => new[] {
        new Section("心之钢", new[] {
            new Entry("钢层数", steel.Stacks.ToString(), "层数即收集到的全部最大生命"),
            new Entry("额外最大生命", $"+{steel.Stacks}", "装备心之钢时生效"),
            new Entry("每次收集", $"+{steel.Gain}", steel.Ascended ? "三重后每次 +6" : "层数超过 500 后三重"),
            new Entry("钢的状态", steel.Ready ? "已就绪" : $"冷却 {steel.Cooldown/60f:0.0} 秒", "Boss 战中距 Boss 100 格内刷新")
        }, "尚未收集钢。在 Boss 战中用近战命中 Boss 即可收集。"),
        new Section("三重", new[] {
            new Entry("状态", steel.Ascended ? "已三重" : "未触发", "层数超过 500 时触发一次"),
            new Entry("距离三重", steel.Ascended ? "已超越" : $"{steel.RemainingToTriple} 层", "超过 500 层的瞬间当前层数 ×3"),
            new Entry("三重效果", "当前层数 ×3，此后每次 +6", null)
        }, "已触发三重。")
    };

    protected override void OnStart(Player p, Lifetime lifetime) {
        if (!granted) {
            granted=true;
            if (!p.HasItem(ModContent.ItemType<HeartsteelItem>()))
                p.QuickSpawnItem(new EntitySource_Misc("HexLedger.SteelHeart"),ModContent.ItemType<HeartsteelItem>());
        }
        Grant(lifetime,new SteelHeartAbility(this));
    }
    protected override void OnStop(Player p) => steel.ClearTransient();

    internal static bool NearBoss(Player p) {
        for (int i=0;i<Main.maxNPCs;i++) {
            NPC npc=Main.npc[i];
            if (npc==null || !npc.active || !npc.boss || npc.life<=0) continue;
            if (Vector2.DistanceSquared(p.Center,npc.Center)<=RangeSq) return true;
        }
        return false;
    }

    internal override TagCompound Save() => new() {
        ["version"]=1, ["stacks"]=steel.Stacks, ["ascended"]=steel.Ascended, ["granted"]=granted
    };
    internal override void Read(TagCompound data) {
        steel.Load(data.GetInt("stacks"),data.GetBool("ascended"));
        granted=data.GetBool("granted");
    }
}

// GA：钢化你心。激活期间按装备状态提供最大生命、每秒刷新钢、近战命中 Boss 收集。
internal sealed class SteelHeartAbility : GameplayAbility
{
    internal override string Key => "steel_heart";
    private readonly SteelHeartEffect owner;
    internal SteelHeartAbility(SteelHeartEffect owner) { this.owner=owner; }

    internal override void OnGranted(Player p)
        => Modify(Attr.MaxLifeFlat,ModOp.AddFlat,()=>owner.Equipped(p) ? owner.Stacks : 0);
    internal override void OnRevoked(Player p) => owner.Steel.ClearTransient();
    // Tick only on the owner. The cooldown runs while a boss is within 100 tiles.
    internal override void Tick(Player p) {
        if (!owner.Equipped(p)) return;
        owner.Steel.Tick(SteelHeartEffect.NearBoss(p));
    }
    internal override void OnHitNPC(Player p, NPC target, bool melee) {
        if (!owner.Equipped(p) || !melee || target==null || !target.boss) return;
        if (Vector2.DistanceSquared(p.Center,target.Center)>SteelHeartEffect.Range*SteelHeartEffect.Range) return;
        if (!owner.Steel.Collect(true,out bool tripled)) return;
        string text=tripled
            ? $"心之钢 · 钢层突破 500，当前层数 ×3 → {owner.Stacks}！"
            : $"心之钢 · 收集钢 +{owner.Gain} 最大生命（当前 {owner.Stacks} 层）";
        Host.Cue(HexCues.HeartsteelGain,owner.Stacks,text);
    }
}
