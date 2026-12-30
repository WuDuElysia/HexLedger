using System;

namespace HexLedger;

// 海克斯选取阶段（池子）配置表。要调整节点或分池，只改这里。
// 每个阶段是一个池子：一批「节点」（Node），击败节点里的任意一个 Boss 就获得 1 次选择机会，
// 只能从本阶段（StageId 相同）的海克斯里选。每个节点只算一次。
// 节点组内多个 Boss 表示任选其一（如 5 世界吞噬者/克苏鲁之脑、16 机械三王）。
// Boss id 使用 Encounters.cs 的稳定 ID：
//   原版  "Terraria/<NPCID 名>"，例如 Terraria/EyeofCthulhu、Terraria/SkeletronHead
//   灾厄  "CalamityMod/<ModNPC 类名>"，例如 CalamityMod/CalamitasClone
// 只有本人参战并击败的 Boss 才会记入；安装模组之前打过的不会回填。
// 击败记录随角色存档跨世界保存。
internal static class StageConfig
{
    internal static readonly Stage<Context>[] Stages = {
        // stage_1：编号 2–11
        new("stage_1", _=>true, null, new[] {
            new Node("Terraria/EyeofCthulhu"),                                    // 2  克苏鲁之眼
            new Node("Terraria/Eater","Terraria/BrainofCthulhu"),                 // 5  世界吞噬者 / 克苏鲁之脑
            new Node("Terraria/QueenBee"),                                        // 7  蜂王
            new Node("Terraria/SkeletronHead"),                                   // 9  骷髅王
            new Node("Terraria/WallofFlesh")                                      // 11 血肉墙
        }),
        // stage_2：编号 15–27
        new("stage_2", _=>true, null, new[] {
            new Node("CalamityMod/CalamitasClone"),                               // 15 灾厄克隆体
            new Node("Terraria/Twins","Terraria/TheDestroyer","Terraria/SkeletronPrime"), // 16 机械三王（任意一个）
            new Node("Terraria/Golem"),                                           // 20 石巨人
            new Node("Terraria/LunaticCultist"),                                  // 26 拜月教邪教徒
            new Node("Terraria/MoonLord")                                         // 27 月亮领主
        }),
        // stage_3：其余（30 及以后）
        new("stage_3", _=>true, null, new[] {
            new Node("CalamityMod/Providence"),                                   // 30 亵渎天神
            new Node("CalamityMod/CeaselessVoid"),                                // 31 无尽虚空
            new Node("CalamityMod/StormWeaverHead"),                              // 32 风暴编织者
            new Node("CalamityMod/Signus"),                                       // 33 西格纳斯
            new Node("CalamityMod/DevourerofGodsHead"),                           // 36 吞噬神祇
            new Node("CalamityMod/Yharon"),                                       // 37 亚哈隆
            new Node("CalamityMod/SupremeCalamitas")                              // 39 至高灾厄
        })
    };
}
