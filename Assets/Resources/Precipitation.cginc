#ifndef HAVEN_PRECIPITATION_INCLUDED
#define HAVEN_PRECIPITATION_INCLUDED

// One equilateral triangle encloses the entire unit disc. The material
// reaches zero opacity before every edge, including at the trailing tip.
float2 showerCorner(uint corner){
    return corner==0u?float2(-1.732051,-1):corner==1u?float2(1.732051,-1):float2(0,2);
}

uint showerHash(uint x){
    x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);
}

struct ShowerPoint {
    float3 delta;
    float snow,fall,size,fade;
};
ShowerPoint showerPoint(uint id,float3 eye,float4 travel,float seconds,float frozen,float count){
    ShowerPoint p;
    uint a=showerHash(id*2u+1u),b=showerHash(id*2u+2u);
    float3 seed=float3(a&65535u,a>>16,b&65535u)*(1.0/65536.0);
    p.size=float((b>>16)&255u)*(1.0/255.0);
    // Mixed weather contains individual droplets and flakes, not giant
    // half-frozen streaks. The population stays stable as intensity changes.
    p.snow=step((float(b>>24)+.5)/256.0,frozen);
    p.fall=.2*floor(lerp(31.0+23.0*p.size,4.0+6.0*p.size,p.snow)+.5);
    float2 wind=lerp(travel.xy,travel.zw,p.snow);
    float flutter=1.0;
    if(p.snow>.5){
        // Periods divide the clock wrap. A shared drift moves the flurry
        // while each crystal settles along a slightly different path.
        float2 wave=sin(seed.xz*31.0+seconds*float2(.83775804,1.25663706));
        wind+=wave*(.13+.15*p.size);
        flutter=.86+.14*wave.y;
    }
    float3 offset=float3(wind.x,-seconds*p.fall,wind.y);
    p.delta=frac(seed+(offset-eye)/36.0+.5)*36.0-18.0;
    float d2=dot(p.delta,p.delta);
    float nearFade=smoothstep(.36,4.0,d2);
    float farFade=1.0-smoothstep(66.0,320.0,d2);
    float threshold=saturate((count-float(id))/max(1.0,count*.045));
    p.fade=nearFade*farFade*threshold*flutter*smoothstep(.03,.16,eye.y+p.delta.y);
    return p;
}

// x is half width, y is half length. Pixel coverage bounds keep thin
// drizzle visible and stop nearby snow from obscuring a whole face.
float2 showerExtent(ShowerPoint p,float metresPerPixel,float projectedSpeed){
    float radius=lerp(.0055,.020,p.size);
    float snowWidth=clamp(radius,.86*metresPerPixel,3.7*metresPerPixel);
    float rainWidth=clamp(.0012+.0014*p.size,.96*metresPerPixel,1.55*metresPerPixel);
    float tail=projectedSpeed*(.005+.0055*p.size);
    float rainLength=clamp(tail,rainWidth,25.0*metresPerPixel);
    return lerp(float2(rainWidth,rainLength),float2(snowWidth,snowWidth*(.92+.25*p.size)),p.snow);
}

float showerAlpha(float2 uv,float snow){
    float r2=dot(uv,uv);
    // A bright centre under a soft halo. No texture reads or alpha test.
    float rim=saturate(1.0-r2);
    float flake=rim*rim*(1.0+.72*r2);
    // Leading drop and narrow, translucent wake. Both profiles are
    // contained in the same circle even when foreshortened from above.
    float lead=saturate(.5+.5*uv.y);
    float taper=saturate(rim-uv.x*uv.x*(2.6-2.2*lead));
    float drop=taper*(.19+.81*lead*lead);
    return lerp(drop,flake,snow);
}
#endif
