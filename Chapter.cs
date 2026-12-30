using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;

namespace HexLedger;

// 把「海克斯」登记为灾厄大修任务书的一个章目（章目枢纽节点）。左栏章目列表里点
// 「海克斯」或在图谱上点这个节点，都直接翻到海克斯页（三选一 / 已选海克斯）。
public sealed class Chapter : ModSystem
{
    internal const string NodeId = "HexLedger_Hex";
    private delegate void NodeOrig(object self, object node);

    public override void PostSetupContent() {
        // Registered on every side like CalamityOverhaul's own nodes; only the UI hooks are client-only.
        if (!ModLoader.TryGetMod("CalamityOverhaul",out var cwr)) return;
        try {
            var args=new Dictionary<string,object> {
                ["id"]=NodeId,
                ["chapterHub"]=true,
                ["chapterOrder"]=60,
                ["title"]="海克斯",
                ["summary"]="击败阶段节点 Boss 获得海克斯三选一机会。",
                ["detailed"]="击败阶段节点 Boss 获得一次海克斯三选一机会，点开本章目进入海克斯页选择或查看已选海克斯。",
                ["objective"]="选择第一个海克斯",
                ["complete"]=(Func<Player,bool>)(p=>p.GetModPlayer<Engine>().Progress?.Choices.Any()==true),
                ["parents"]="FirstQuest",
                ["position"]=new Microsoft.Xna.Framework.Vector2(600,-1000),
                ["icon"]="HexLedger/Assets/Textures/Hex",
                ["type"]="Main",
            };
            object ok=cwr.Call("QuestLogs.RegisterNode",args);
            if (ok is not true) { Mod.Logger.Warn("QuestLogs chapter registration rejected"); return; }
            if (Main.dedServ) return;

            var t=cwr.Code.GetType("CalamityOverhaul.Content.QuestLogs.QuestLog");
            const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            var openDetail=t?.GetMethod("OpenDetail",flags);
            var focusNode=t?.GetMethod("FocusNode",flags);
            if (openDetail!=null) MonoModHooks.Add(openDetail,(Action<NodeOrig,object,object>)Redirect);
            if (focusNode!=null) MonoModHooks.Add(focusNode,(Action<NodeOrig,object,object>)Redirect);
            Mod.Logger.Info("Hex chapter registered in QuestLog");
        } catch(Exception ex) { Mod.Logger.Warn("Hex chapter registration failed: "+ex.Message); }
    }

    // Clicking the 海克斯 chapter (rail row or chart node) opens the hex page instead.
    private static void Redirect(NodeOrig orig, object self, object node) {
        if (node!=null && node.GetType().GetProperty("ID")?.GetValue(node) as string==NodeId) {
            ModContent.GetInstance<Journal>().ShowHexPage(self);
            return;
        }
        orig(self,node);
    }
}
