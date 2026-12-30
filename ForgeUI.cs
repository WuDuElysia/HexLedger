using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace HexLedger;

// 使用锻造器后的三选一面板。打开时挂在界面层上，必须选择其中一项。
public sealed class ForgeUI : ModSystem
{
    private static bool held;
    private static readonly Color Back=new(30,24,32), Edge=new(196,150,72), EdgeHi=new(255,226,150),
        Card=new(52,44,58), CardHot=new(84,68,46), Title=new(255,226,150), Text=new(242,232,210), Muted=new(170,158,140);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        var layer=new LegacyGameInterfaceLayer("HexLedger: ForgeChoice",()=>{
            if (Main.gameMenu || Main.dedServ) return true;
            if (!Main.mouseLeft) held=false;
            var forge=Main.LocalPlayer.GetModPlayer<ForgePlayer>();
            if (forge.HasPending) Draw(Main.spriteBatch,forge);
            return true;
        },InterfaceScaleType.UI);
        if (i<0) layers.Add(layer); else layers.Insert(i,layer);
    }

    private static void Draw(SpriteBatch sb, ForgePlayer forge) {
        int w=Math.Min(820,(int)(PlayerInput_Width())-40), h=332;
        var rect=new Rectangle((PlayerInput_Width()-w)/2,(PlayerInput_Height()-h)/2,w,h);
        Fill(sb,new Rectangle(rect.X+5,rect.Y+6,rect.Width,rect.Height),Color.Black*.5f);
        Fill(sb,rect,Back);
        Fill(sb,rect,Color.White*0f);
        Outline(sb,rect,Edge);
        var mouse=Main.MouseScreen.ToPoint();
        if (rect.Contains(mouse)) Main.LocalPlayer.mouseInterface=true;
        Center(sb,$"锻造器 · {ForgeRules.TierName(forge.PendingTier)}",new Rectangle(rect.X,rect.Y+12,rect.Width,36),Title,1.15f);
        Center(sb,"三选一：选择一项永久生效",new Rectangle(rect.X,rect.Y+48,rect.Width,24),Muted,0.82f);
        int count=forge.PendingOptions.Count;
        int gap=18, margin=26;
        int cw=(rect.Width-margin*2-gap*(count-1))/Math.Max(1,count), ch=206, cy=rect.Y+86;
        for (int i=0;i<count;i++) {
            var option=forge.PendingOption(i);
            var card=new Rectangle(rect.X+margin+i*(cw+gap),cy,cw,ch);
            bool hot=card.Contains(mouse);
            Fill(sb,new Rectangle(card.X+3,card.Y+4,card.Width,card.Height),Color.Black*.35f);
            Fill(sb,card,hot?CardHot:Card);
            Outline(sb,card,hot?EdgeHi:Edge);
            if (hot) Fill(sb,new Rectangle(card.X,card.Bottom-3,card.Width,3),EdgeHi);
            string head=$"{i+1}";
            Center(sb,head,new Rectangle(card.X,card.Y+8,card.Width,18),Muted,0.72f);
            Center(sb,ForgeRules.Name(option),new Rectangle(card.X+8,card.Y+64,card.Width-16,30),Title,1.0f);
            var lines=Wrap(ForgeRules.Describe(option),card.Width-26,0.74f);
            int ty=card.Y+108;
            foreach (var line in lines) {
                if (ty>card.Bottom-14) break;
                Center(sb,line,new Rectangle(card.X+8,ty,card.Width-16,20),Text,0.74f);
                ty+=20;
            }
            if (hot && Main.mouseLeft && !held && Main.hasFocus) {
                held=true;
                SoundEngine.PlaySound(SoundID.MenuTick);
                forge.Choose(i);
                break;
            }
        }
    }

    private static int PlayerInput_Width() => (int)(Terraria.GameInput.PlayerInput.RealScreenWidth/Main.UIScale);
    private static int PlayerInput_Height() => (int)(Terraria.GameInput.PlayerInput.RealScreenHeight/Main.UIScale);
    private static void Fill(SpriteBatch sb,Rectangle r,Color c)=>sb.Draw(TextureAssets.MagicPixel.Value,r,c);
    private static void Outline(SpriteBatch sb,Rectangle r,Color c) {
        Fill(sb,new Rectangle(r.X,r.Y,r.Width,2),c);
        Fill(sb,new Rectangle(r.X,r.Bottom-2,r.Width,2),c);
        Fill(sb,new Rectangle(r.X,r.Y,2,r.Height),c);
        Fill(sb,new Rectangle(r.Right-2,r.Y,2,r.Height),c);
    }
    private static void Center(SpriteBatch sb,string s,Rectangle r,Color c,float size) {
        var font=FontAssets.MouseText.Value;
        var m=font.MeasureString(s)*size;
        float fit=Math.Min(1f,(r.Width-4)/Math.Max(1f,m.X));
        Utils.DrawBorderString(sb,s,new Vector2(r.X+(r.Width-m.X*fit)/2f,r.Y+(r.Height-m.Y*fit)/2f-1),c,size*fit);
    }
    private static List<string> Wrap(string text,float maxWidth,float scale) {
        var lines=new List<string>();
        var font=FontAssets.MouseText.Value;
        string cur="";
        foreach (char ch in text) {
            string next=cur+ch;
            if (cur.Length>0 && font.MeasureString(next).X*scale>maxWidth) { lines.Add(cur); cur=ch.ToString(); }
            else cur=next;
        }
        if (cur.Length>0) lines.Add(cur);
        return lines;
    }
}
