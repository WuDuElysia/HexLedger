using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace HexLedger;

// 获得海克斯选择机会时自动弹出的三选一面板（LoL 式）。可点「稍后选择」收起，
// 之后在任务书「章目 · 海克斯」里继续选；新的候选出现时会再次弹出。
public sealed class HexPickUI : ModSystem
{
    private static bool held;
    private static string dismissed;
    private static readonly Color Back=new(26,20,34), Edge=new(196,150,72), EdgeHi=new(255,226,150),
        Card=new(46,38,60), CardHot=new(78,62,44), Title=new(255,226,150), Body=new(236,226,206), Muted=new(168,154,136);

    public override void OnWorldUnload() { dismissed=null; held=false; }
    internal static void Reopen() => dismissed=null;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        var layer=new LegacyGameInterfaceLayer("HexLedger: HexChoice",()=>{
            if (Main.gameMenu || Main.dedServ) return true;
            if (!Main.mouseLeft) held=false;
            var p=Main.LocalPlayer;
            if (p==null || !p.active || p.dead) return true;
            if (p.GetModPlayer<ForgePlayer>().HasPending) return true; // forge choice first
            var e=p.GetModPlayer<Engine>();
            if (!e.HasHexOffer) return true;
            string key=string.Join("|",e.HexOffer);
            if (key==dismissed) return true;
            Draw(Main.spriteBatch,e,key);
            return true;
        },InterfaceScaleType.UI);
        if (i<0) layers.Add(layer); else layers.Insert(i,layer);
    }

    private static void Draw(SpriteBatch sb, Engine e, string key) {
        int sw=(int)(PlayerInput.RealScreenWidth/Main.UIScale), sh=(int)(PlayerInput.RealScreenHeight/Main.UIScale);
        int w=Math.Min(900,sw-40), h=380;
        var rect=new Rectangle((sw-w)/2,(sh-h)/2,w,h);
        var mouse=Main.MouseScreen.ToPoint();
        if (rect.Contains(mouse)) Main.LocalPlayer.mouseInterface=true;
        Fill(sb,new Rectangle(rect.X+5,rect.Y+6,rect.Width,rect.Height),Color.Black*.5f);
        Fill(sb,rect,Back);
        Outline(sb,rect,Edge);
        Center(sb,"海克斯 · 三选一",new Rectangle(rect.X,rect.Y+12,rect.Width,36),Title,1.2f);
        Center(sb,"选择其中一个海克斯，立即生效且不可更换",new Rectangle(rect.X,rect.Y+48,rect.Width,24),Muted,0.82f);
        var offer=e.HexOffer;
        int count=offer.Count, gap=18, margin=26;
        int cw=(rect.Width-margin*2-gap*(count-1))/Math.Max(1,count), ch=230, cy=rect.Y+84;
        for (int i=0;i<count;i++) {
            Definition def=null;
            foreach (var d in HexCatalog.All) if (d.Offer.Id==offer[i]) { def=d; break; }
            if (def==null) continue;
            var card=new Rectangle(rect.X+margin+i*(cw+gap),cy,cw,ch);
            bool hot=card.Contains(mouse);
            Fill(sb,new Rectangle(card.X+3,card.Y+4,card.Width,card.Height),Color.Black*.35f);
            Fill(sb,card,hot?CardHot:Card);
            Outline(sb,card,hot?EdgeHi:Edge);
            if (def.Icon!=null) {
                var tex=ModContent.Request<Texture2D>(def.Icon,ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
                sb.Draw(tex,new Rectangle(card.Center.X-24,card.Y+14,48,48),Color.White);
            }
            Center(sb,def.Title,new Rectangle(card.X+8,card.Y+70,card.Width-16,30),Title,1.0f);
            int ty=card.Y+106;
            foreach (var line in Wrap(def.Description,card.Width-24,0.72f)) {
                if (ty>card.Bottom-22) break;
                Center(sb,line,new Rectangle(card.X+8,ty,card.Width-16,19),Body,0.72f);
                ty+=19;
            }
            if (hot && Main.mouseLeft && !held && Main.hasFocus) {
                held=true;
                SoundEngine.PlaySound(SoundID.MenuTick);
                e.Choose(def.Offer.Id);
                return;
            }
        }
        var later=new Rectangle(rect.Center.X-70,rect.Bottom-40,140,28);
        bool lh=later.Contains(mouse);
        Fill(sb,later,lh?CardHot:Card);
        Outline(sb,later,lh?EdgeHi:Edge);
        Center(sb,"稍后选择",later,Body,0.82f);
        if (lh && Main.mouseLeft && !held && Main.hasFocus) {
            held=true;
            SoundEngine.PlaySound(SoundID.MenuClose);
            dismissed=key;
            Main.NewText("海克斯 · 可在任务书「章目 · 海克斯」中继续三选一。",new Color(242,214,148));
        }
    }

    private static void Fill(SpriteBatch sb,Rectangle r,Color c)=>sb.Draw(TextureAssets.MagicPixel.Value,r,c);
    private static void Outline(SpriteBatch sb,Rectangle r,Color c) {
        Fill(sb,new Rectangle(r.X,r.Y,r.Width,2),c);
        Fill(sb,new Rectangle(r.X,r.Bottom-2,r.Width,2),c);
        Fill(sb,new Rectangle(r.X,r.Y,2,r.Height),c);
        Fill(sb,new Rectangle(r.Right-2,r.Y,2,r.Height),c);
    }
    private static void Center(SpriteBatch sb,string s,Rectangle r,Color c,float size) {
        var m=FontAssets.MouseText.Value.MeasureString(s)*size;
        float fit=Math.Min(1f,(r.Width-4)/Math.Max(1f,m.X));
        Utils.DrawBorderString(sb,s,new Vector2(r.X+(r.Width-m.X*fit)/2f,r.Y+(r.Height-m.Y*fit)/2f-1),c,size*fit);
    }
    private static List<string> Wrap(string text,float maxWidth,float scale) {
        var lines=new List<string>();
        var font=FontAssets.MouseText.Value;
        string cur="";
        foreach (char ch in text ?? "") {
            string next=cur+ch;
            if (cur.Length>0 && font.MeasureString(next).X*scale>maxWidth) { lines.Add(cur); cur=ch.ToString(); }
            else cur=next;
        }
        if (cur.Length>0) lines.Add(cur);
        return lines;
    }
}
