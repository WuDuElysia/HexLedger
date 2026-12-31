using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.ResourceSets;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;

namespace HexLedger;

// Only the unlocked player exchanges the vanilla mana display for the current.
public sealed class CurseOverlay : ModResourceOverlay
{
    public override bool PreDrawResourceDisplay(PlayerStatsSnapshot snapshot, IPlayerResourcesDisplaySet displaySet, bool drawingLife, ref Color textColor, out bool drawText) {
        drawText=true;
        if (drawingLife) return true;
        if (!CurseUIVisible(Main.LocalPlayer)) return true;
        drawText=false;
        return false;
    }
    internal static bool CurseUIVisible(Player p) {
        if (Main.dedServ || Main.gameMenu || p==null || !p.active) return false;
        return CurseSystem.Unlocked(p) && p.statManaMax2>0;
    }
}

public sealed class CurseUISystem : ModSystem
{
    private Asset<Effect> tide;
    private bool fallback;
    private int owner=-1;
    private uint lastTick;
    private float level, previous, kick;
    private int oldMana=-1, oldMax;
    private string amount="";

    public override void Load() {
        if (!Main.dedServ)
            tide=ModContent.Request<Effect>("HexLedger/Assets/Effects/Tide",AssetRequestMode.AsyncLoad);
    }
    public override void Unload() { tide=null; Reset(); }
    public override void OnWorldUnload() => Reset();
    private void Reset() { owner=-1; kick=0; oldMana=-1; }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        var layer=new LegacyGameInterfaceLayer("HexLedger: CursePower",()=>{
            var p=Main.LocalPlayer;
            if (!CurseOverlay.CurseUIVisible(p)) { Reset(); return true; }
            Draw(Main.spriteBatch,p);
            return true;
        },InterfaceScaleType.UI);
        if (i<0) layers.Add(layer); else layers.Insert(i,layer);
    }

    private void Draw(SpriteBatch sb, Player p) {
        int sw=(int)(PlayerInput.RealScreenWidth/Main.UIScale), sh=(int)(PlayerInput.RealScreenHeight/Main.UIScale);
        int h=Math.Clamp((int)(sh*.36f),100,310);
        // 原版魔力条在右上角：贴着屏幕右上角，而非右下角。
        int top=44;
        int bottom=top+h+32;
        var rect=new Rectangle(sw-86,top,80,h+50);
        var tyrant=p.GetModPlayer<Engine>().Effect<SkyTyrantEffect>();
        bool showTyrant=tyrant!=null && tyrant.Enabled(p);
        int max=Math.Max(1,p.statManaMax2), cur=Math.Clamp(p.statMana,0,max);
        float target=showTyrant ? tyrant.State.Fill : cur/(float)max;
        uint now=Main.GameUpdateCount, dt=now-lastTick;
        if (owner!=p.whoAmI || dt>30 || p.dead) {
            owner=p.whoAmI; previous=level=target; kick=0;
        } else if (dt!=0) {
            // Frame-rate independent response. Leave the surface moving when full.
            kick=Math.Min(1f,kick*MathF.Exp(-.054f*dt)+MathF.Abs(target-previous)*2.8f);
            level=target+(level-target)*MathF.Exp(-.29f*dt);
            if (MathF.Abs(target-level)<.0005f) level=target;
            previous=target;
        }
        lastTick=now;
        float time=Main.GlobalTimeWrappedHourly;
        if (level>0f && !fallback && tide!=null && tide.IsLoaded) {
            sb.End();
            try {
                var effect=tide.Value;
                effect.Parameters["Tide"].SetValue(new Vector4(time,level,h,kick));
                sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,
                    DepthStencilState.None,RasterizerState.CullNone,effect,Main.UIScaleMatrix);
                try { sb.Draw(TextureAssets.MagicPixel.Value,rect,Color.White); }
                finally { sb.End(); }
            } catch(Exception ex) {
                fallback=true;
                Mod.Logger.Warn("Tide effect unavailable. Using liquid strips. "+ex.Message);
            } finally {
                sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,
                    DepthStencilState.None,RasterizerState.CullNone,null,Main.UIScaleMatrix);
            }
        }
        if(level>0f && (fallback || tide==null || !tide.IsLoaded)) {
            for(int i=-17;i<=17;i++) {
                int rise=Math.Max(1,(int)(level*h+Math.Min(1,level*20)*3*MathF.Sin(i*.2f-3*time)));
                int x=rect.Center.X+i;
                sb.Draw(TextureAssets.MagicPixel.Value,new Rectangle(x,bottom-rise,1,rise),
                    Color.Lerp(new Color(94,78,220),new Color(57,193,255),.5f+.46f*MathF.Sin(i*.22f+time))*.9f);
                sb.Draw(TextureAssets.MagicPixel.Value,new Rectangle(x,bottom-rise,1,2),Color.LightCyan);
            }
        }
        // 天宇暴君激活时，咒力条改为天宇暴君觉醒条。
        string label=showTyrant
            ? (tyrant.State.Awakened ? "已觉醒" : $"{tyrant.State.Bars}/{SkyTyrant.BarsMax}")
            : $"{cur}/{max}";
        if (label!=amount) amount=label;
        float scale=Math.Min(.8f,81f/MathF.Max(1,FontAssets.MouseText.Value.MeasureString(amount).X));
        Utils.DrawBorderString(sb,amount,new Vector2(rect.Center.X,bottom+18),
            new Color(213,239,255),scale,.5f,.5f);
        if (rect.Contains(Main.MouseScreen.ToPoint()))
            Main.hoverItemName=(showTyrant ? "天宇暴君 · 觉醒  " : "咒力  ")+amount;
    }
}
