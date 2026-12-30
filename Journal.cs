using Terraria.UI;
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameInput;

namespace HexLedger;

// 任务书里的「海克斯」页面：左栏第三枚页签（纸舌），点开后占用任务书画布区。
// 做法：把 QuestLog.View 设成自定义枚举值 2，并在委托卷宗的内嵌绘制/更新钩子上接管。
public sealed class Journal : ModSystem
{
    private PropertyInfo open, view, host, style, instance;
    private MethodInfo setView;
    private object chart, hexView, log;
    private bool bound, standalone, held, drewPage;
    private int current=-1, section, page, listPage, stageView=-1;
    private static Rectangle tabRect;

    private delegate void DrawOrig(object self, SpriteBatch sb);
    private delegate void UpdateEmbOrig(object self, Rectangle host, bool chromeHovered, int scrollDelta);
    private delegate void DrawEmbOrig(object self, SpriteBatch sb, Rectangle host, float alpha);

    // 「远征纪要」羊皮纸色板
    private static readonly Color Paper=new(232,216,186), PaperDeep=new(203,184,148), PaperEdge=new(150,120,82),
        Ink=new(46,33,26), InkMute=new(86,68,50), InkFaint=new(132,112,86),
        Gold=new(186,146,76), GoldHi=new(242,214,148), GoldDeep=new(112,82,38),
        SealRed=new(146,42,36), Good=new(28,108,88), Warn=new(160,86,30), Candle=new(255,226,176);

    private static Rectangle Tab => tabRect;

    public override void PostSetupContent() {
        if (Main.dedServ || !ModLoader.TryGetMod("CalamityOverhaul",out var cwr)) return;
        var t=cwr.Code.GetType("CalamityOverhaul.Content.QuestLogs.QuestLog");
        const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        var draw=t?.GetMethod("Draw",flags,null,new[]{typeof(SpriteBatch)},null);
        open=t?.GetProperty("IsOpen",flags); view=t?.GetProperty("View",flags); host=t?.GetProperty("ContentHostRect",flags);
        style=t?.GetProperty("CurrentStyle",flags); instance=t?.GetProperty("Instance",BindingFlags.Public|BindingFlags.Static);
        setView=t?.GetMethod("SetView",flags);
        if (draw==null || open==null || view==null || host==null || setView==null) {
            Mod.Logger.Warn("QuestLog interface changed. Use the Hex key."); return;
        }
        try {
            chart=Enum.Parse(view.PropertyType,"Chart");
            hexView=Enum.ToObject(view.PropertyType,2);
            MonoModHooks.Add(draw,(Action<DrawOrig,object,SpriteBatch>)DrawBook);
            var mgr=cwr.Code.GetType("CalamityOverhaul.Content.EntrustManager.QuestManagerUI");
            var updateEmbedded=mgr?.GetMethod("UpdateEmbedded",flags,null,new[]{typeof(Rectangle),typeof(bool),typeof(int)},null);
            var drawEmbedded=mgr?.GetMethod("DrawEmbedded",flags,null,new[]{typeof(SpriteBatch),typeof(Rectangle),typeof(float)},null);
            if (updateEmbedded!=null && drawEmbedded!=null) {
                MonoModHooks.Add(updateEmbedded,(Action<UpdateEmbOrig,object,Rectangle,bool,int>)UpdateEmbedded);
                MonoModHooks.Add(drawEmbedded,(Action<DrawEmbOrig,object,SpriteBatch,Rectangle,float>)DrawEmbedded);
            } else Mod.Logger.Warn("Entrust view hooks missing; Hex page renders without scroll.");
            bound=true;
            Mod.Logger.Info("Hex page attached to QuestLog");
        } catch(Exception ex) { Mod.Logger.Warn("Use the Hex key: "+ex.Message); }
    }
    public override void OnWorldUnload() { standalone=held=false; log=null; ResetPage(); }
    public override void Unload() {
        bound=false; open=view=host=style=instance=null; setView=null; chart=hexView=null; log=null;
        OnWorldUnload();
    }

    private void ResetPage() { current=-1; section=page=listPage=0; stageView=-1; }
    private bool IsHex(object self) => bound && self!=null && view.GetValue(self).Equals(hexView);
    private void ShowHex(object self) => setView.Invoke(self,new[]{hexView});
    internal void ShowHexPage(object self) {
        if (!bound || self==null) return;
        ResetPage();
        ShowHex(self);
        SoundEngine.PlaySound(SoundID.MenuTick);
    }

    // ── 任务书钩子 ─────────────────────────────────────────────

    private void DrawBook(DrawOrig orig, object self, SpriteBatch sb) {
        if (!Main.mouseLeft) held=false;
        log=self;
        bool visible=(bool)open.GetValue(self);
        drewPage=false;
        orig(self,sb);
        if (!visible || !bound) return;
        bool hex=IsHex(self);
        if (hex && !drewPage) {
            var area=(Rectangle)host.GetValue(self);
            DrawHexPage(sb,area,Main.LocalPlayer.GetModPlayer<Engine>());
            drewPage=true;
        }
        // 海克斯入口已移入左栏「章目」；页签只在海克斯页打开时作为当前位置标记显示。
        if (hex) DrawRailTab(sb,self,hex);
    }
    private void UpdateEmbedded(UpdateEmbOrig orig, object self, Rectangle hostRect, bool chromeHovered, int scrollDelta) {
        var l=log ?? (instance?.GetValue(null));
        if (bound && IsHex(l)) {
            if (scrollDelta!=0) {
                int delta=scrollDelta>0?-1:1;
                if (current<0) listPage+=delta; else page+=delta;
            }
            return;
        }
        orig(self,hostRect,chromeHovered,scrollDelta);
    }
    private void DrawEmbedded(DrawEmbOrig orig, object self, SpriteBatch sb, Rectangle hostRect, float alpha) {
        var l=log ?? (instance?.GetValue(null));
        if (bound && IsHex(l)) {
            DrawHexPage(sb,hostRect,Main.LocalPlayer.GetModPlayer<Engine>());
            drewPage=true;
            return;
        }
        orig(self,sb,hostRect,alpha);
    }

    // ── 左栏「海克斯」页签 ─────────────────────────────────────

    private static Rectangle GetRailTab(Rectangle hostRect) {
        int railW=Math.Max(60,hostRect.X);
        return new Rectangle(16,hostRect.Y+16+2*(32+7),Math.Max(40,railW-34),32);
    }
    private bool IsChronicle(object self) {
        var s=style?.GetValue(self);
        return s!=null && s.GetType().Name=="ChronicleQuestLogStyle";
    }
    private void DrawRailTab(SpriteBatch sb, object self, bool hexActive) {
        var tab=GetRailTab((Rectangle)host.GetValue(self));
        tabRect=tab;
        bool hot=tab.Contains(Mouse);
        if (IsChronicle(self)) {
            // 仿「远征纪要」的纸舌：选中向右探出，悬停探一半
            float push=hexActive?10f: hot?5f:0f;
            var body=new Rectangle(tab.X,tab.Y,(int)(tab.Width+push),tab.Height);
            Fill(sb,new Rectangle(body.X+2,body.Y+3,body.Width,body.Height),PaperEdge*.5f);
            Color face=hexActive?Color.Lerp(Paper,Color.White,.2f):Color.Lerp(Paper,PaperDeep,hot?.18f:.34f);
            Fill(sb,body,face);
            for (int yy=body.Y;yy<body.Bottom;yy+=5) {
                float bite=Hash(yy*13+2*71)*3.2f;
                Fill(sb,new Rectangle(body.Right-(int)bite-1,yy,(int)bite+1,5),PaperEdge*.5f);
            }
            Fill(sb,new Rectangle(body.X,body.Y,body.Width,1),Candle*.25f);
            Fill(sb,new Rectangle(body.X,body.Bottom-1,body.Width,1),PaperEdge*.6f);
            if (hexActive) Fill(sb,new Rectangle(body.X+3,body.Y+4,2,body.Height-8),Gold*.9f);
            Text(sb,"海克斯",body.X+12,body.Y+6,hexActive?Ink:InkMute,0.85f,tab.Width-14);
        } else {
            // 其它皮肤走原版通用页签的暗钢风格
            Fill(sb,new Rectangle(tab.X+2,tab.Y+2,tab.Width,tab.Height),Color.Black*.4f);
            Color bg=hexActive?new Color(52,52,60):hot?new Color(40,40,47):new Color(28,28,33);
            Fill(sb,tab,bg);
            Fill(sb,new Rectangle(tab.X,tab.Y,tab.Width,1),(hexActive?new Color(200,200,210):new Color(120,120,130))*.55f);
            Fill(sb,new Rectangle(tab.X,tab.Bottom-1,tab.Width,1),Color.Black*.6f);
            if (hexActive) Fill(sb,new Rectangle(tab.X,tab.Y+2,2,tab.Height-4),new Color(225,225,235)*.8f);
            Text(sb,"海克斯",tab.X+12,tab.Y+7,hexActive?Color.White:new Color(168,168,178),0.78f,tab.Width-18);
        }
        if (!hexActive && Click(tab)) ShowHex(self);
    }

    // ── 独立面板（] 键） ───────────────────────────────────────

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        if (i<0) return;
        layers.Insert(i,new LegacyGameInterfaceLayer("HexLedger: Panel",()=>{
            if (Main.gameMenu) return true;
            if (!Main.mouseLeft) held=false;
            if (!Main.drawingPlayerChat && !Main.editSign && !Main.editChest && HexLedgerMod.Page.JustPressed) {
                standalone=!standalone; ResetPage();
            }
            if (Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape)) standalone=false;
            if (standalone) DrawStandalone(Main.spriteBatch);
            return true;
        },InterfaceScaleType.UI));
    }
    private void DrawStandalone(SpriteBatch sb) {
        int w=Math.Min(860,Width-24), h=Math.Min(660,Height-30);
        var rect=new Rectangle((Width-w)/2,(Height-h)/2,w,h);
        if (rect.Contains(Mouse)) Main.LocalPlayer.mouseInterface=true;
        Fill(sb,new Rectangle(rect.X+4,rect.Y+5,rect.Width,rect.Height),Color.Black*.45f);
        Fill(sb,rect,new Color(46,27,23));
        Fill(sb,new Rectangle(rect.X+2,rect.Y+2,rect.Width-4,1),new Color(150,118,62));
        Text(sb,"海克斯 · 成长图鉴",rect.X+18,rect.Y+9,GoldHi,0.86f,rect.Width-140);
        if (Button(sb,new Rectangle(rect.Right-74,rect.Y+7,58,26),"收起",false)) { standalone=false; return; }
        var sheet=new Rectangle(rect.X+10,rect.Y+38,rect.Width-20,rect.Height-48);
        Fill(sb,sheet,Paper);
        DrawHexPage(sb,sheet,Main.LocalPlayer.GetModPlayer<Engine>());
    }

    // ── 页面绘制 ───────────────────────────────────────────────

    private void DrawHexPage(SpriteBatch sb, Rectangle hostRect, Engine e) {
        if (hostRect.Width<200 || hostRect.Height<160) return;
        Fill(sb,hostRect,Color.Lerp(Paper,PaperDeep,0.12f)*0.97f);
        var inner=hostRect; inner.Inflate(-10,-10);
        Fill(sb,new Rectangle(inner.X,inner.Y,inner.Width,1),Gold*.75f);
        Fill(sb,new Rectangle(inner.X,inner.Bottom-1,inner.Width,1),Gold*.75f);
        Fill(sb,new Rectangle(inner.X,inner.Y,1,inner.Height),Gold*.75f);
        Fill(sb,new Rectangle(inner.Right-1,inner.Y,1,inner.Height),Gold*.75f);
        var area=hostRect; area.Inflate(-30,-24);
        if (current<0 || current>=HexCatalog.All.Length) Index(sb,area,e); else Details(sb,area,e);
    }

    private static string StageTitle(string id) => id switch {
        "stage_1"=>"第一阶段","stage_2"=>"第二阶段","stage_3"=>"第三阶段",_=>id
    };
    private static int DefaultStage(Engine e) {
        var stages=HexCatalog.Stages;
        for (int i=0;i<stages.Length;i++)
            if (e.Progress.Credits(stages[i].Id)>e.Progress.Used(stages[i].Id)) return i;
        for (int i=0;i<stages.Length;i++)
            if (e.Progress.Used(stages[i].Id)>0) return i;
        return 0;
    }

    private void Index(SpriteBatch sb, Rectangle r, Engine e) {
        int x=r.X, y=r.Y, w=r.Width;
        Diamond(sb,x+12,y+19,11,GoldDeep);
        Diamond(sb,x+12,y+17,10,Gold);
        Text(sb,"海克斯",x+32,y-2,Ink,1.35f,w-260);
        Text(sb,"成长图鉴",x+148,y+13,InkFaint,0.82f,200);
        var stages=HexCatalog.Stages;
        if (stageView<0 || stageView>=stages.Length) stageView=DefaultStage(e);
        int total=0;
        foreach (var s in stages) total+=Math.Max(0,e.Progress.Credits(s.Id)-e.Progress.Used(s.Id));
        RightText(sb,total>0?$"可用机会  {total}":"暂无可用机会",x+w,y+12,total>0?GoldDeep:InkFaint,0.88f);
        Rule(sb,x,y+48,w,Gold*.8f);
        Rule(sb,x,y+51,w,Gold*.3f);

        if (e.HasHexOffer) { OfferIndex(sb,r,e); return; }
        int tabY=y+62, tabH=52, gap=10;
        int tabW=Math.Min(260,(w-gap*(stages.Length-1))/Math.Max(1,stages.Length));
        for (int i=0;i<stages.Length;i++) {
            var st=stages[i];
            var rect=new Rectangle(x+i*(tabW+gap),tabY,tabW,tabH);
            bool act=i==stageView, hot=rect.Contains(Mouse);
            int credits=e.Progress.Credits(st.Id), used=e.Progress.Used(st.Id), avail=Math.Max(0,credits-used);
            int nodes=st.Nodes?.Count ?? 0;
            Box(sb,rect,act?new Color(54,42,34):hot?Color.Lerp(PaperDeep,Paper,0.4f):PaperDeep,act?Gold:PaperEdge);
            Text(sb,StageTitle(st.Id),rect.X+12,rect.Y+5,act?GoldHi:Ink,0.95f,tabW-110);
            if (avail>0) RightText(sb,$"机会 {avail}",rect.Right-10,rect.Y+8,act?GoldHi:GoldDeep,0.8f);
            Text(sb,$"节点 {credits}/{nodes}  ·  已选 {used}",rect.X+12,rect.Y+30,act?Candle:InkMute,0.76f,tabW-22);
            if (act) Fill(sb,new Rectangle(rect.X,rect.Bottom-3,rect.Width,3),Gold);
            if (Click(rect)) { stageView=i; listPage=0; return; }
        }

        var pool=new List<int>();
        for (int i=0;i<HexCatalog.All.Length;i++)
            if (HexCatalog.All[i].Offer.StageId==stages[stageView].Id) pool.Add(i);
        int top=tabY+tabH+16, bottom=r.Bottom-40;
        int cols=w>=880?3: w>=560?2:1;
        int cgap=14, cardW=(w-cgap*(cols-1))/cols, cardH=96, rgap=12;
        int rows=Math.Max(1,(bottom-top+rgap)/(cardH+rgap));
        int size=cols*rows, pages=Math.Max(1,(pool.Count+size-1)/size);
        listPage=Math.Clamp(listPage,0,pages-1);
        for (int cell=0;cell<size && listPage*size+cell<pool.Count;cell++) {
            int idx=pool[listPage*size+cell];
            var card=new Rectangle(x+cell%cols*(cardW+cgap),top+cell/cols*(cardH+rgap),cardW,cardH);
            Card(sb,card,idx,e);
            if (Click(card)) { current=idx; section=0; page=0; return; }
        }
        if (pool.Count==0) Text(sb,"这个阶段还没有海克斯。",x,top+10,InkFaint,0.95f,w);
        Pager(sb,r.Right-228,r.Bottom-32,ref listPage,pages);
    }

    // 三选一：只展示本次机会给出的候选海克斯。
    private void OfferIndex(SpriteBatch sb, Rectangle r, Engine e) {
        int x=r.X, y=r.Y+62, w=r.Width;
        Text(sb,"本次机会 · 三选一",x,y,GoldDeep,0.98f,w);
        Text(sb,"选择其中一个后本次机会消耗；未选的以后再出现仍有可能被抽到。",x+196,y+4,InkFaint,0.8f,w-200);
        var offer=e.HexOffer;
        int top=y+36, cols=Math.Min(3,offer.Count), gap=14;
        if (cols<=0) return;
        int cw=(w-gap*(cols-1))/cols, ch=104;
        for (int i=0;i<offer.Count;i++) {
            int idx=-1;
            for (int j=0;j<HexCatalog.All.Length;j++) if (HexCatalog.All[j].Offer.Id==offer[i]) { idx=j; break; }
            if (idx<0) continue;
            var card=new Rectangle(x+i*(cw+gap),top,cw,ch);
            Card(sb,card,idx,e);
            if (Click(card)) { current=idx; section=0; page=0; return; }
        }
    }

    private void Card(SpriteBatch sb, Rectangle c, int index, Engine e) {
        var def=HexCatalog.All[index];
        bool chosen=e.Progress.IsChosen(def.Offer.Id);
        bool can=e.CanChoose(def.Offer.Id);
        bool opened=e.Progress.IsAvailable(def.Offer.Id);
        bool hot=c.Contains(Mouse);
        Fill(sb,new Rectangle(c.X+2,c.Y+3,c.Width,c.Height),PaperEdge*.28f);
        Color face=chosen?Color.Lerp(Paper,GoldHi,0.18f):hot?Color.Lerp(Paper,Color.White,0.35f):Color.Lerp(Paper,PaperDeep,0.25f);
        Box(sb,c,face,hot?Gold:chosen?GoldDeep:PaperEdge);
        if (hot) Fill(sb,new Rectangle(c.X,c.Bottom-2,c.Width,2),Gold);
        int cx=c.X+34, cy=c.Y+c.Height/2;
        Color accent=chosen?Good:can?Gold:InkFaint;
        if (def.Icon!=null) Icon(sb,def.Icon,new Rectangle(cx-20,cy-20,40,40));
        else {
            Diamond(sb,cx,cy+2,17,PaperEdge*.45f);
            Diamond(sb,cx,cy,15,accent);
            Diamond(sb,cx,cy,6,chosen?Paper:Color.Lerp(accent,Paper,.35f));
        }
        int tx=c.X+62, tw=c.Width-118;
        Text(sb,def.Title,tx,c.Y+12,chosen||hot?Ink:Ink,1.05f,tw);
        if (chosen) Text(sb,e.Effect(index).Summary,tx,c.Y+48,Good,0.84f,tw);
        else if (can) Text(sb,"可选择 · 消耗 1 次机会",tx,c.Y+48,GoldDeep,0.84f,tw);
        else if (opened) Text(sb,"本阶段暂无可用的选择机会",tx,c.Y+48,InkFaint,0.82f,tw);
        else Text(sb,"击败本阶段任一节点后解锁",tx,c.Y+48,InkFaint,0.82f,tw);
        if (chosen) Seal(sb,c.Right-50,c.Y+10,"已选",SealRed);
        else if (can) Seal(sb,c.Right-50,c.Y+10,"可选",GoldDeep);
        Text(sb,">",c.Right-20,c.Y+c.Height/2-11,hot?GoldDeep:InkFaint,0.9f,20);
    }

    private void Details(SpriteBatch sb, Rectangle r, Engine e) {
        int x=r.X, y=r.Y, w=r.Width, h=r.Height;
        var def=HexCatalog.All[current];
        var fx=e.Effect(current);
        string id=def.Offer.Id;
        bool chosen=e.Progress.IsChosen(id), can=e.CanChoose(id), opened=e.Progress.IsAvailable(id);
        if (Button(sb,new Rectangle(x,y+2,92,30),"< 返回",false)) { Home(); return; }
        int titleX=x+106;
        if (def.Icon!=null) { Icon(sb,def.Icon,new Rectangle(x+100,y-3,36,36)); titleX=x+144; }
        string stateText=chosen?"已选":can?"可选择":opened?"暂无机会":"未解锁";
        int stateW=Math.Max(34,stateText.Length*13+12);
        Text(sb,def.Title,titleX,y-6,Ink,1.3f,w-(titleX-x)-stateW-14);
        Seal(sb,x+w-stateW,y+6,stateText,chosen?SealRed:can?GoldDeep:InkFaint);

        var lines=Wrap(def.Description,w-4,0.86f);
        int dy=y+46, maxLines=Math.Min(lines.Count,4);
        for (int i=0;i<maxLines;i++) Utils.DrawBorderString(sb,lines[i],new Vector2(x,dy+i*27),InkMute,0.86f);
        int afterDesc=dy+maxLines*27+12;

        if (!chosen) {
            if (can) {
                if (BigButton(sb,new Rectangle(x,afterDesc+4,224,46),"选择此海克斯")) {
                    e.Choose(id); section=0; page=0;
                    return;
                }
                Text(sb,"选择后立即生效，不可更换。",x+240,afterDesc+18,InkFaint,0.82f,w-250);
            } else {
                Fill(sb,new Rectangle(x,afterDesc+4,w,34),Color.Lerp(PaperDeep,Paper,0.3f));
                Fill(sb,new Rectangle(x,afterDesc+4,3,34),GoldDeep);
                string msg=opened?"本阶段暂无可用的选择机会：击败本阶段任一节点可获得 1 次机会。":"击败本阶段任一节点后解锁此海克斯。";
                Text(sb,msg,x+14,afterDesc+11,InkMute,0.86f,w-30);
            }
            return;
        }

        var panel=new Rectangle(x,afterDesc,w,92);
        Fill(sb,new Rectangle(panel.X+2,panel.Y+3,panel.Width,panel.Height),PaperEdge*.35f);
        Box(sb,panel,Ink,GoldDeep);
        Fill(sb,new Rectangle(panel.X,panel.Y,4,panel.Height),Gold);
        Text(sb,fx.Summary,panel.X+18,panel.Y+10,GoldHi,1.05f,panel.Width-36);
        Text(sb,fx.Detail(Main.LocalPlayer),panel.X+18,panel.Y+52,Candle,0.83f,panel.Width-36);

        int ry=panel.Bottom+12;
        Text(sb,fx.Rule(e.Tags),x,ry,InkMute,0.84f,w);
        int tabsY=ry+32;
        var groups=fx.Sections;
        if (groups.Count==0) return;
        section=Math.Clamp(section,0,groups.Count-1);
        int tx=x;
        for (int i=0;i<groups.Count;i++) {
            string label=$"{groups[i].Label}  {groups[i].Rows.Count}";
            int tw=Math.Max(96,TextWidth(label,0.9f)+28);
            var rect=new Rectangle(tx,tabsY,tw,32);
            bool act=i==section, hot=rect.Contains(Mouse);
            Text(sb,label,tx+12,tabsY+6,act?Ink:hot?InkMute:InkFaint,0.9f,tw-18);
            if (act) Fill(sb,new Rectangle(tx,tabsY+30,tw,2),Gold);
            else Fill(sb,new Rectangle(tx,tabsY+30,tw,1),PaperEdge*.5f);
            if (Click(rect)) { section=i; page=0; }
            tx+=tw+6;
        }
        Rule(sb,x,tabsY+33,w,PaperEdge*.5f);

        var group=groups[section];
        int gridTop=tabsY+44;
        int cols=w>=760?2:1, rgap=4, rowH=34;
        int colW=(w-rgap*(cols-1))/cols;
        int rowRows=Math.Max(1,(r.Bottom-38-gridTop+rgap)/(rowH+rgap));
        int size=cols*rowRows, pages=Math.Max(1,(group.Rows.Count+size-1)/size);
        page=Math.Clamp(page,0,pages-1);
        for (int i=0;i<size && page*size+i<group.Rows.Count;i++) {
            var item=group.Rows[page*size+i];
            int col=i%cols, rw=i/cols;
            var row=new Rectangle(x+col*(colW+rgap),gridTop+rw*(rowH+rgap),colW,rowH);
            bool hot=row.Contains(Mouse);
            Fill(sb,row,(col+rw)%2==0?Color.Lerp(Paper,PaperDeep,0.25f):Color.Lerp(Paper,PaperDeep,0.45f));
            if (hot) Fill(sb,new Rectangle(row.X,row.Y,3,row.Height),Gold);
            Text(sb,item.Label,row.X+12,row.Y+8,Ink,0.86f,row.Width-126);
            RightText(sb,item.Value,row.Right-12,row.Y+8,section==0?Good:Warn,0.86f,110);
            if (hot && item.Hint!=null) Main.hoverItemName=item.Hint;
        }
        if (group.Rows.Count==0) Text(sb,group.Empty,x,gridTop+8,InkFaint,0.9f,w);
        Pager(sb,r.Right-228,r.Bottom-32,ref page,pages);
    }
    private void Home() { current=-1; section=page=0; }

    // ── 基础绘制工具 ───────────────────────────────────────────

    private static Point Mouse => Main.MouseScreen.ToPoint();
    private static int Width => (int)(PlayerInput.RealScreenWidth/Main.UIScale);
    private static int Height => (int)(PlayerInput.RealScreenHeight/Main.UIScale);
    private bool Click(Rectangle rect) {
        if (!rect.Contains(Mouse) || held || !Main.mouseLeft || !Main.hasFocus) return false;
        held=true;
        SoundEngine.PlaySound(SoundID.MenuTick);
        return true;
    }
    private static void Fill(SpriteBatch sb,Rectangle r,Color c)=>sb.Draw(TextureAssets.MagicPixel.Value,r,c);
    private static void Icon(SpriteBatch sb,string path,Rectangle dest) {
        var tex=ModContent.Request<Texture2D>(path,ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        Fill(sb,new Rectangle(dest.X+2,dest.Y+3,dest.Width,dest.Height),Color.Black*.22f);
        sb.Draw(tex,dest,null,Color.White,0f,Vector2.Zero,SpriteEffects.None,0f);
    }
    private static void Rule(SpriteBatch sb,int x,int y,int w,Color c)=>Fill(sb,new Rectangle(x,y,w,1),c);
    private static void Box(SpriteBatch sb,Rectangle r,Color face,Color border) {
        Fill(sb,r,border);
        var inner=r; inner.Inflate(-1,-1);
        if (inner.Width>0 && inner.Height>0) Fill(sb,inner,face);
    }
    private static void Text(SpriteBatch sb,string s,int x,int y,Color c,float size=0.85f,int max=10000) {
        float w=FontAssets.MouseText.Value.MeasureString(s).X;
        Utils.DrawBorderString(sb,s,new Vector2(x,y),c,Math.Min(size,max/Math.Max(1f,w)));
    }
    private static int TextWidth(string s,float size)=>(int)(FontAssets.MouseText.Value.MeasureString(s).X*size);
    private static void RightText(SpriteBatch sb,string s,int right,int y,Color c,float size,float max=10000) {
        float w=FontAssets.MouseText.Value.MeasureString(s).X;
        float fit=Math.Min(size,max/Math.Max(1f,w));
        Utils.DrawBorderString(sb,s,new Vector2(right-w*fit,y),c,fit);
    }
    private static void CenterText(SpriteBatch sb,string s,Rectangle r,Color c,float size) {
        var m=FontAssets.MouseText.Value.MeasureString(s)*size;
        float fit=Math.Min(1f,(r.Width-4)/Math.Max(1f,m.X));
        Utils.DrawBorderString(sb,s,new Vector2(r.X+(r.Width-m.X*fit)/2f,r.Y+(r.Height-m.Y*fit)/2f-1),c,size*fit);
    }
    private static void Diamond(SpriteBatch sb,int cx,int cy,int radius,Color c) {
        for (int i=-radius;i<=radius;i++) {
            int span=radius-Math.Abs(i);
            Fill(sb,new Rectangle(cx-span,cy+i,span*2+1,1),c);
        }
    }
    private static void Seal(SpriteBatch sb,int x,int y,string label,Color bg) {
        int w=Math.Max(34,label.Length*13+12);
        var rect=new Rectangle(x,y,w,20);
        Fill(sb,rect,bg);
        Fill(sb,new Rectangle(rect.X+1,rect.Y+1,rect.Width-2,1),Color.Lerp(bg,Color.White,.35f));
        CenterText(sb,label,rect,Color.Lerp(Paper,Color.White,0.55f),0.72f);
    }
    private static List<string> Wrap(string text,float maxWidth,float scale) {
        var lines=new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var font=FontAssets.MouseText.Value;
        string cur="";
        foreach (char ch in text) {
            if (ch=='\n') { lines.Add(cur); cur=""; continue; }
            string next=cur+ch;
            if (cur.Length>0 && font.MeasureString(next).X*scale>maxWidth) { lines.Add(cur); cur=ch.ToString(); }
            else cur=next;
        }
        if (cur.Length>0) lines.Add(cur);
        return lines;
    }
    private static float Hash(int n) {
        unchecked {
            uint x=(uint)n;
            x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; x^=x>>16;
            return (x&0xFFFFFF)/(float)0x1000000;
        }
    }
    private bool Button(SpriteBatch sb,Rectangle r,string label,bool active) {
        bool hot=r.Contains(Mouse);
        Box(sb,r,active?(hot?Color.Lerp(Ink,GoldDeep,.25f):Ink):(hot?Color.Lerp(PaperDeep,Paper,.5f):PaperDeep),
            active?Gold:hot?Gold:PaperEdge);
        CenterText(sb,label,r,active?GoldHi:Ink,0.84f);
        return Click(r);
    }
    private bool BigButton(SpriteBatch sb,Rectangle r,string label) {
        bool hot=r.Contains(Mouse);
        Fill(sb,new Rectangle(r.X+2,r.Y+3,r.Width,r.Height),PaperEdge*.4f);
        Box(sb,r,hot?Color.Lerp(Ink,GoldDeep,.32f):Ink,hot?GoldHi:Gold);
        CenterText(sb,label,r,GoldHi,0.95f);
        return Click(r);
    }
    private void Pager(SpriteBatch sb,int right,int y,ref int index,int pages) {
        if (pages<=1) return;
        var prev=new Rectangle(right-190,y,34,26);
        var next=new Rectangle(right-34,y,34,26);
        if (Button(sb,prev,"<",false)) index=Math.Max(0,index-1);
        CenterText(sb,$"{index+1} / {pages}",new Rectangle(prev.Right,y,next.X-prev.Right,26),Ink,0.8f);
        if (Button(sb,next,">",false)) index=Math.Min(pages-1,index+1);
    }
}
