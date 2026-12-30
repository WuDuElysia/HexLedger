using System;
using System.Collections.Generic;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;

namespace HexLedger;

// One-time migration for characters saved before personal boss records existed
// (no "defeated" key in the save): the node bosses already down in the current
// world are credited once, so an upgrade does not lose picks the player earned.
internal static class Backfill
{
    private static readonly Dictionary<string,Func<bool>> vanilla = new() {
        ["Terraria/EyeofCthulhu"]=()=>NPC.downedBoss1,
        ["Terraria/Eater"]=()=>NPC.downedBoss2,
        ["Terraria/BrainofCthulhu"]=()=>NPC.downedBoss2,
        ["Terraria/QueenBee"]=()=>NPC.downedQueenBee,
        ["Terraria/SkeletronHead"]=()=>NPC.downedBoss3,
        ["Terraria/WallofFlesh"]=()=>Main.hardMode,
        ["Terraria/TheDestroyer"]=()=>NPC.downedMechBoss1,
        ["Terraria/Twins"]=()=>NPC.downedMechBoss2,
        ["Terraria/SkeletronPrime"]=()=>NPC.downedMechBoss3,
        ["Terraria/Golem"]=()=>NPC.downedGolemBoss,
        ["Terraria/LunaticCultist"]=()=>NPC.downedAncientCultist,
        ["Terraria/MoonLord"]=()=>NPC.downedMoonlord,
    };
    private static readonly Dictionary<string,string> calamity = new() {
        ["CalamityMod/CalamitasClone"]="downedCalamitasClone",
        ["CalamityMod/Providence"]="downedProvidence",
        ["CalamityMod/CeaselessVoid"]="downedCeaselessVoid",
        ["CalamityMod/StormWeaverHead"]="downedStormWeaver",
        ["CalamityMod/Signus"]="downedSignus",
        ["CalamityMod/DevourerofGodsHead"]="downedDoG",
        ["CalamityMod/Yharon"]="downedYharon",
        ["CalamityMod/SupremeCalamitas"]="downedCalamitas",
    };

    internal static bool WorldDowned(string id) {
        if (vanilla.TryGetValue(id,out var flag)) return flag();
        if (!calamity.TryGetValue(id,out var prop)) return false;
        if (!ModLoader.TryGetMod("CalamityMod",out var cal)) return false;
        try {
            var t=cal.Code.GetType("CalamityMod.DownedBossSystem");
            var p=t?.GetProperty(prop,BindingFlags.Public|BindingFlags.Static);
            return p?.GetValue(null) is bool b && b;
        } catch { return false; }
    }

    internal static int Apply<T>(Progression<T> progress) {
        int added=0;
        foreach (var stage in HexCatalog.Stages) {
            if (stage.Nodes==null) continue;
            foreach (var node in stage.Nodes)
                foreach (var id in node.Bosses)
                    if (!progress.HasDefeated(id) && WorldDowned(id)) { progress.Defeat(id); added++; }
        }
        return added;
    }
}
