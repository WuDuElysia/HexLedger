using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace HexLedger;

// 黑闪的视觉：一道红黑裂口闪电（Assets/Textures/BlackFlash.png）在命中点撕开、抖动、收束消散，
// 附加烘焙好的细电弧贴图（BlackFlashArc.png，4×3 帧）和余烬/黑渣贴图（BlackFlashEmber.png，2 帧）。
// 所有随机量在生成时一次算好（方向、寿命、每帧用哪格电弧），绘制时只做加减乘；
// 缓动曲线用静态查表，不在帧内做 pow/三角函数/矩阵。
public sealed class BlackFlashProj : ModProjectile
{
    internal const int Lifetime=66; // 1.1s
    private static Asset<Texture2D> tex, arcTex, emberTex;
    private static readonly float[] Ease=new float[65];
    static BlackFlashProj() {
        for (int i=0;i<Ease.Length;i++) { float t=i/64f; Ease[i]=1f-MathF.Pow(1f-t,2.2f); }
    }
    private struct Ember {
        public float Ux, Uy, Speed, Size, Life, Spin, OffX, OffY; public bool Hot; public float Rot;
    }
    private Ember[] embers;
    private sbyte[] arcs; // 10 个闪烁帧 × 3 槽：贴图格序号（0..11），-1 表示该帧不画
    private float target;
    public override string Texture => "HexLedger/Assets/Textures/BlackFlash";

    public override void SetStaticDefaults() {
        ProjectileID.Sets.DrawScreenCheckFluff[Type]=1400;
    }
    public override void SetDefaults() {
        Projectile.width=4; Projectile.height=4;
        Projectile.friendly=true; Projectile.hostile=false;
        Projectile.damage=0; Projectile.knockBack=0;
        Projectile.penetrate=-1; Projectile.timeLeft=Lifetime;
        Projectile.tileCollide=false; Projectile.ignoreWater=true;
        Projectile.aiStyle=-1; Projectile.hide=true;
    }
    public override bool? CanDamage() => false;
    public override void AI() {
        if (Projectile.localAI[0]==0) {
            Projectile.localAI[0]=1;
            target=Main.rand.NextFloat(330f,400f)/256f;
            Projectile.scale=1f;
            Bake();
        }
        Projectile.rotation+=Main.rand.NextFloat(-0.012f,0.012f);
    }
    private void Bake() {
        var rng=new Random(unchecked((int)(Main.rand.Next() ^ (long)Projectile.whoAmI*2654435761L)));
        embers=new Ember[64];
        for (int i=0;i<embers.Length;i++) {
            double a=rng.NextDouble()*Math.PI*2, env=rng.NextDouble();
            embers[i]=new Ember {
                Ux=(float)Math.Cos(a), Uy=(float)Math.Sin(a),
                Speed=(float)(80+env*340), Size=(float)(1+env*1.8),
                Life=(float)(14+rng.NextDouble()*40), Spin=(float)((rng.NextDouble()-0.5)*16),
                OffX=(float)((rng.NextDouble()-0.5)*160), OffY=(float)((rng.NextDouble()-0.5)*36),
                Hot=rng.NextDouble()<0.4, Rot=(float)(rng.NextDouble()*Math.PI*2)
            };
        }
        arcs=new sbyte[10*3];
        for (int f=0;f<10;f++)
            for (int k=0;k<3;k++)
                arcs[f*3+k]=rng.NextDouble()<0.3 ? (sbyte)-1 : (sbyte)rng.Next(0,11);
    }
    public override bool PreDraw(ref Color lightColor) {
        tex??=ModContent.Request<Texture2D>(Texture,AssetRequestMode.ImmediateLoad);
        arcTex??=ModContent.Request<Texture2D>("HexLedger/Assets/Textures/BlackFlashArc",AssetRequestMode.ImmediateLoad);
        emberTex??=ModContent.Request<Texture2D>("HexLedger/Assets/Textures/BlackFlashEmber",AssetRequestMode.ImmediateLoad);
        float age=Lifetime-Projectile.timeLeft;
        float open=age<6f ? age/6f : 1f;
        float fade=age<8f ? 1f : Math.Max(0f,1f-(age-8f)/(Lifetime-8f));
        if (fade<=0f || embers==null) return false;
        var sb=Main.spriteBatch;
        bool hot=(Main.GameUpdateCount&1)==0;
        float flick=hot?1f:0.82f;
        float c=MathF.Cos(Projectile.rotation), s=MathF.Sin(Projectile.rotation);
        var pos=Projectile.Center-Main.screenPosition;

        // 烘焙细电弧：10 个闪烁帧 × 3 槽，每 2 tick 换一帧
        if (age<40f && fade>0.15f) {
            int f=(int)(age*0.5f); if (f>9) f=9;
            var at=arcTex.Value;
            for (int k=0;k<3;k++) {
                int cell=arcs[f*3+k]; if (cell<0) continue;
                int cx=cell%4, cy=cell/4;
                float offY=(k-1)*26f;
                float lx=-150f*open, ly=offY;
                var p=pos+new Vector2(lx*c-ly*s,lx*s+ly*c);
                var src=new Rectangle(cx*64,cy*24,64,24);
                float a=fade*0.75f;
                // 每条电弧沿裂口方向拉伸到约 300 像素
                sb.Draw(at,p,src,Color.White*a,Projectile.rotation,new Vector2(0f,12f),
                    new Vector2(5f*open,1f), (f+k)%2==0?SpriteEffects.None:SpriteEffects.FlipHorizontally,0f);
            }
        }

        // 裂口本体（贴图）
        var t=tex.Value;
        var origin=new Vector2(t.Width*0.5f,t.Height*0.5f);
        float sx=target*open, sy=target;
        var src0=new Rectangle(0,0,t.Width,t.Height);
        sb.Draw(t,pos,src0,Color.White*fade*flick,Projectile.rotation,origin,new Vector2(sx,sy),SpriteEffects.None,0f);
        sb.Draw(t,pos-new Vector2(0,1),src0,Color.White*fade*0.35f*flick,Projectile.rotation,origin,new Vector2(sx*1.02f,sy*1.02f),SpriteEffects.None,0f);

        // 烘焙余烬贴图：两格（0 暖红火屑，1 黑渣）
        var et=emberTex.Value;
        for (int i=0;i<embers.Length;i++) {
            var e=embers[i];
            float lt=age/e.Life; if (lt>=1f) continue;
            float d=e.Speed*Ease[(int)(lt*64f)];
            float lx=e.OffX+e.Ux*d, ly=e.OffY+e.Uy*d;
            var ep=pos+new Vector2(lx*c-ly*s,lx*s+ly*c);
            float a=1f-lt;
            sb.Draw(et,ep,new Rectangle(e.Hot?0:8,0,8,8),Color.White*a,e.Rot+e.Spin*lt,new Vector2(4f,4f),
                new Vector2(e.Size*0.6f*open,e.Size*0.6f*open),SpriteEffects.None,0f);
        }
        return false;
    }
}
