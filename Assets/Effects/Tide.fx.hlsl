// Tide: screen-space liquid. Distances are in logical UI pixels, positive Y up.
float4 Tide; // time, fraction, column height, impulse
float Theme; // 0 = 咒力（蓝紫）, 1 = 天宇暴君（红）
float Awaken; // 0 = 未觉醒, 1 = 已觉醒（深红 + 锯齿纹路）
float Soft(float x,float width) { return 1.0/(1.0+x*x/(width*width)); }
float3 TC(float3 cool,float3 warm) { return lerp(cool,warm,Theme); }
// 锯齿三角波，值域 [-1, 1]
float Tri(float x) { return abs(frac(x)-.5)*2.0-1.0; }
float3 Drops(float2 p, float time, float lift, float seed) {
    float2 g = float2(p.x*.080, (p.y-time*lift)*.029) + seed;
    float2 id = floor(g);
    float h = frac(sin(dot(id,float2(19.89,75.715)))*323.51);
    float2 s = (frac(g)-.5)*float2(12.5,34.48);
    s.x += 2.4*sin(time*1.37+id.y*3.2+h*5.7);
    s.y += (h-.5)*23;
    float r = .5+h*h*1.45;
    float d = length(s);
    float ring = Soft(d-r,.38)*.42+Soft(length(s-float2(-.3,.52)*r),.68);
    return (ring+Soft(d,2.6)*.17)*TC(float3(.68,.94,1),float3(1,.82,.48))*(.7-.26*sin(h*15+time*2.4));
}
float4 TidePS(float4 tint:COLOR0, float2 uv:TEXCOORD0) : COLOR0 {
    float t=Tide.x, fill=Tide.y, height=Tide.z, kick=Tide.w;
    float awake=Awaken*Theme;
    float2 p=float2((uv.x-.5)*80, (1-uv.y)*(height+50)-18);
    float y=p.y, level=height*fill;
    float full=saturate(level*.085);
    // 红色主题：流速更快、摆动更大、纹路更碎更亮（汹涌感）。
    float churn=1.0+1.5*Theme;
    float tt=t*churn;
    // The sheet bends in a slow current. Its two banks move independently.
    float x=p.x-(.95+.5*Theme)*sin(y*.042+tt*1.31)-(.55+.35*Theme)*sin(y*.09-tt*1.94);
    float side=17.4+(.66+.18*Theme)*cos(y*.094+tt*1.65)+(.35+.22*Theme)*sin(y*.18-tt*2.62)+.63*cos(y*.032-tt);
    float X=x/side;
    float crest=(2.5+4*kick+1.2*Theme)*sin(X*2.51-tt*3.1)+1.45*sin(X*4.42+tt*2.18)+.63*cos(X*7.7-tt*4.2);
    float front=level+crest*full;
    float z=front-y;
    float span=sqrt(saturate(1-X*X));
    float back=front+full*(5.0*span+1.45*sin(5*X+2.85*tt));
    float bottom=6.4*(1-span)*full;
    float2 bounds=float2(abs(x)-side,max(bottom-y,y-back));
    float dist=length(max(bounds,0.0))+min(max(bounds.x,bounds.y),0.0);
    float mask=saturate(.5-dist)*saturate(level*1.4);
    float edge=abs(x)-side;
    // Domain-warped standing waves produce crossing, moving caustics.
    float2 q=float2(x*.061,y*.045);
    q.x+=(.38+.5*Theme)*sin(q.y*1.76+tt*.88)+(.27+.4*Theme)*cos(q.y*3.2-tt*1.28);
    q.y+=(.39+.5*Theme)*sin(q.x*1.8+tt*.91)-(.49+.25*Theme)*tt;
    float a=sin(q.x*(2.6+1.6*Theme)+q.y*(1.52+1.3*Theme)+.86*cos(2.82*q.y-tt*.5));
    float b=cos(q.y*(2.48+1.9*Theme)-q.x*(2.1+1.5*Theme)+.82*sin(q.x*(3.02+1.8*Theme)+tt*.94));
    float c=sin(q.y*(4.7+2.4*Theme)+q.x*(3.8+2.1*Theme)+1.7*b-tt*.87);
    // 觉醒：把圆滑的正余弦纹路换成锯齿（三角波）折线，层层相咬。
    float j1=Tri(q.y*1.15+q.x*.75+.5*Tri(q.x*2.1-tt*.35)+tt*.6);
    float j2=Tri(q.x*1.55-q.y*.95+.55*Tri(q.y*2.5+tt*.3)-tt*.45);
    float j3=Tri(q.y*2.8+q.x*2.1+1.3*Tri(j2*1.7)-tt*.7);
    a=lerp(a,j1,awake); b=lerp(b,j2,awake); c=lerp(c,j3,awake);
    float vein=abs(a+.57*b+.22*c);
    float f=saturate(.46+.22*a+.25*b+.09*c);
    f=pow(f,1.0+1.1*Theme);
    float violet=.5+.5*sin(q.y*1.5-q.x*1.5+tt*.14);
    float3 abyss=lerp(TC(float3(.035,.05,.27),float3(.17,.015,.02)),TC(float3(.18,.049,.37),float3(.34,.04,.03)),violet);
    float3 light=lerp(TC(float3(.06,.72,1),float3(.95,.45,.08)),TC(float3(.64,.38,1),float3(1,.16,.12)),violet);
    float3 water=lerp(abyss,light,.09+.84*f*f);
    float3 pearl=lerp(TC(float3(.18,.79,1),float3(1,.82,.45)),TC(float3(1,.48,.86),float3(1,.42,.30)),violet);
    water+=pearl*(.32*Soft(vein,.12*(1-.4*Theme)*(1-.45*awake))+.13*Soft(vein,.41)+.21*Soft(c+a,.052));
    water+=TC(float3(.25,.61,1),float3(1,.35,.10))*Soft(b+.49*c,.085)*(.33+.21*a);
    // 红色主题叠一层高频翻涌的亮纹，像岩浆/风暴一样撕开暗部；觉醒时让位给锯齿。
    float s1=sin(q.y*9.1+q.x*5.7+1.3*sin(q.x*6.1+tt*2.3)-tt*2.4);
    float s2=cos(q.x*8.3-q.y*6.9+1.1*cos(q.y*7.2-tt*1.7)+tt*3.1);
    water+=TC(float3(.25,.61,1),float3(1,.78,.30))*Theme*(1-.75*awake)*(.34*Soft(abs(s1+.4*s2),.075)+.26*Soft(abs(s2+.3*s1),.1))*(.45+.55*f);
    water+=Drops(p,t,12,.31)+.45*Drops(p,t,19,5.9);
    water*=.73+.28*span;
    water+=pearl*(.55*Soft(edge+1.5,1.0)+.3*Soft(edge+3.1,3.8));
    water+=TC(float3(.34,.8,1),float3(1,.62,.16))*(.64*Soft(z,8)+.51*Soft(y-bottom,2.1));
    water+=TC(float3(.39,.69,1),float3(1,.45,.14))*Soft(dist+.72,.72)*(.65+.34*cos(y*.24+tt*3));
    // Both rims are visible even at maximum power.
    float surface=saturate(.62-z)*full;
    water=lerp(water,lerp(TC(float3(.045,.48,.84),float3(.75,.06,.04)),TC(float3(.65,.38,.93),float3(1,.28,.10)),.52+.45*X),surface*.83);
    water+=TC(float3(.77,.98,1),float3(1,.96,.78))*(.72*Soft(z,.74)+.59*Soft(y-back,.71));
    water+=TC(float3(.38,.77,1),float3(1,.55,.14))*Soft(z,3.1)*(kick+.35*Theme*abs(sin(tt*4.3)));
    float glow=Soft(max(dist,0),5.1)*saturate(level*.44)*saturate((18.0-max(0.0,dist))*.15);
    float3 halo=lerp(TC(float3(.14,.29,.95),float3(.85,.07,.05)),TC(float3(.58,.19,1),float3(1,.22,.06)),violet);
    float alpha=mask*.95+glow*(1-mask)*.29;
    // 觉醒：整体压成深红色调——按亮度映射到暗红→血红的渐变，光晕也转深红。
    float lum=dot(saturate(water),float3(.3,.5,.2));
    float3 deep=lerp(float3(.12,.004,.008),float3(1,.14,.10),saturate(lum*1.15));
    water=lerp(water,deep,awake);
    halo=lerp(halo,float3(.72,.03,.04),awake);
    float3 rgb=saturate(water)*mask*.95+halo*glow*(1-mask)*.34;
    // Small droplets separate from the meniscus as it rises and settles.
    float phase=frac(t*.64+.23);
    float2 dr=float2(x-10*sin(t*2.3),y-level-(5+16*sin(3.14159*phase))*full);
    float drop=Soft(length(dr),1.36)*sin(3.14159*phase)*full;
    float crestLight=full*Soft(z,1.25)*Soft(x-10.0*sin(t*2.3),4.0);
    rgb+=TC(float3(.28,.54,.65),float3(.95,.45,.2))*crestLight;
    rgb+=TC(float3(.6,1,1),float3(1,.92,.7))*drop;
    alpha+=.75*drop;
    return float4(saturate(rgb),saturate(alpha))*tint;
}
technique TideFlow { pass P0 { PixelShader = compile ps_3_0 TidePS(); } }
