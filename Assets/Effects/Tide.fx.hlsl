// Tide: screen-space liquid. Distances are in logical UI pixels, positive Y up.
float4 Tide; // time, fraction, column height, impulse
float Soft(float x,float width) { return 1.0/(1.0+x*x/(width*width)); }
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
    return (ring+Soft(d,2.6)*.17)*float3(.68,.94,1)*(.7-.26*sin(h*15+time*2.4));
}
float4 TidePS(float4 tint:COLOR0, float2 uv:TEXCOORD0) : COLOR0 {
    float t=Tide.x, fill=Tide.y, height=Tide.z, kick=Tide.w;
    float2 p=float2((uv.x-.5)*80, (1-uv.y)*(height+50)-18);
    float y=p.y, level=height*fill;
    float full=saturate(level*.085);
    // The sheet bends in a slow current. Its two banks move independently.
    float x=p.x-.95*sin(y*.042+t*1.31)-.55*sin(y*.09-t*1.94);
    float side=17.4+.66*cos(y*.094+t*1.65)+.35*sin(y*.18-t*2.62)+.63*cos(y*.032-t);
    float X=x/side;
    float crest=(2.5+4*kick)*sin(X*2.51-t*3.1)+1.45*sin(X*4.42+t*2.18)+.63*cos(X*7.7-t*4.2);
    float front=level+crest*full;
    float z=front-y;
    float span=sqrt(saturate(1-X*X));
    float back=front+full*(5.0*span+1.45*sin(5*X+2.85*t));
    float bottom=6.4*(1-span)*full;
    float2 bounds=float2(abs(x)-side,max(bottom-y,y-back));
    float dist=length(max(bounds,0.0))+min(max(bounds.x,bounds.y),0.0);
    float mask=saturate(.5-dist)*saturate(level*1.4);
    float edge=abs(x)-side;
    // Domain-warped standing waves produce crossing, moving caustics.
    float2 q=float2(x*.061,y*.045);
    q.x+=.38*sin(q.y*1.76+t*.88)+.27*cos(q.y*3.2-t*1.28);
    q.y+=.39*sin(q.x*1.8+t*.91)-.49*t;
    float a=sin(q.x*2.6+q.y*1.52+.86*cos(2.82*q.y-t*.5));
    float b=cos(q.y*2.48-q.x*2.1+.82*sin(q.x*3.02+t*.94));
    float c=sin(q.y*4.7+q.x*3.8+1.7*b-t*.87);
    float vein=abs(a+.57*b+.22*c);
    float f=saturate(.46+.22*a+.25*b+.09*c);
    float violet=.5+.5*sin(q.y*1.5-q.x*1.5+t*.14);
    float3 abyss=lerp(float3(.035,.05,.27),float3(.18,.049,.37),violet);
    float3 light=lerp(float3(.06,.72,1),float3(.64,.38,1),violet);
    float3 water=lerp(abyss,light,.09+.84*f*f);
    float3 pearl=lerp(float3(.18,.79,1),float3(1,.48,.86),violet);
    water+=pearl*(.32*Soft(vein,.12)+.13*Soft(vein,.41)+.21*Soft(c+a,.052));
    water+=float3(.25,.61,1)*Soft(b+.49*c,.085)*(.33+.21*a);
    water+=Drops(p,t,12,.31)+.45*Drops(p,t,19,5.9);
    water*=.73+.28*span;
    water+=pearl*(.55*Soft(edge+1.5,1.0)+.3*Soft(edge+3.1,3.8));
    water+=float3(.34,.8,1)*(.64*Soft(z,8)+.51*Soft(y-bottom,2.1));
    water+=float3(.39,.69,1)*Soft(dist+.72,.72)*(.65+.34*cos(y*.24+t*3));
    // Both rims are visible even at maximum power.
    float surface=saturate(.62-z)*full;
    water=lerp(water,lerp(float3(.045,.48,.84),float3(.65,.38,.93),.52+.45*X),surface*.83);
    water+=float3(.77,.98,1)*(.72*Soft(z,.74)+.59*Soft(y-back,.71));
    water+=float3(.38,.77,1)*Soft(z,3.1)*kick;
    float glow=Soft(max(dist,0),5.1)*saturate(level*.44)*saturate((18.0-max(0.0,dist))*.15);
    float3 halo=lerp(float3(.14,.29,.95),float3(.58,.19,1),violet);
    float alpha=mask*.95+glow*(1-mask)*.29;
    float3 rgb=saturate(water)*mask*.95+halo*glow*(1-mask)*.34;
    // Small droplets separate from the meniscus as it rises and settles.
    float phase=frac(t*.64+.23);
    float2 dr=float2(x-10*sin(t*2.3),y-level-(5+16*sin(3.14159*phase))*full);
    float drop=Soft(length(dr),1.36)*sin(3.14159*phase)*full;
    float crestLight=full*Soft(z,1.25)*Soft(x-10.0*sin(t*2.3),4.0);
    rgb+=float3(.28,.54,.65)*crestLight;
    rgb+=float3(.6,1,1)*drop;
    alpha+=.75*drop;
    return float4(saturate(rgb),saturate(alpha))*tint;
}
technique TideFlow { pass P0 { PixelShader = compile ps_3_0 TidePS(); } }
