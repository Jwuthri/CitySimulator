Shader "Haven/Building fire" {
Properties { _Noise ("Turbulence", 3D) = "white" {} }
SubShader {
 Tags { "Queue"="Transparent+18" "RenderType"="Transparent" "DisableBatching"="True" }
 Pass {
  Cull Front ZWrite Off ZTest Always
  Blend One OneMinusSrcAlpha
  CGPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
  sampler3D _Noise;
  float4 _Fire, _Axis, _Water;
  float _Night;
  float3 _HarborSun;
  struct vary {float4 pos:SV_POSITION; float3 local:TEXCOORD0; float4 screen:TEXCOORD1;};
  vary vert(float4 v:POSITION){
    vary o;
    o.pos=UnityObjectToClipPos(v);
    o.local=v.xyz;
    o.screen=ComputeScreenPos(o.pos);
    return o;
  }
  float3 eddy(float3 p){
    return tex3Dlod(_Noise,float4(p*(1./64.),0)).xyz*2.-1.;
  }
  float3 twist(float3 p){
    return float3(.8*p.x-.6*p.z,.6*p.x+.8*p.z,p.y);
  }
  half4 frag(vary i):SV_Target{
    float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
    float3 ray=normalize(i.local-eye);
    float3 inv=rcp(ray+1e-7);
    float3 a=(float3(-8,-4,-8)-eye)*inv, b=(float3(14,22,10)-eye)*inv;
    float3 nearT=min(a,b), farT=max(a,b);
    float start=max(0.,max(nearT.x,max(nearT.y,nearT.z)));
    float end=min(farT.x,min(farT.y,farT.z));
    float raw=SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,i.screen.xy/i.screen.w);
    float depth=LinearEyeDepth(raw)/max(.001,-mul((float3x3)UNITY_MATRIX_MV,ray).z);
    end=min(end,depth);
    clip(end-start);
    float t=_Fire.x+_Fire.y;
    float heat=_Fire.z;
    float haze=_Fire.w;
    float flicker=.94+.075*sin(8.2*t)+.06*sin(13.*t+1.1);
    float3 surface=eye+ray*depth;
    // Warm reflected light follows the real roof, walls and parapets.
    float3 r=surface-float3(0,1.2,0);
    float bounce=exp2(-.115*dot(r,r))*flicker*heat*(.46+_Night*.65);
    float3 rgb=0;
    float transmit=1.;
    float stride=lerp(.131,.45,saturate((_Axis.w-38.)/170.))*(1.+.44*_Axis.z);
    float j=frac(52.982*frac(dot(i.pos.xy,float2(.06711056,.00583715))));
    float d=start;
    float2 across=_Axis.xy;
    float2 along=float2(-across.y,across.x);
    [loop] for(int k=0;k<164;k++){
        if(d>=end||transmit<.012)break;
        float3 p=eye+ray*d;
        float stepLen=min(end-d,stride*(1.+.14*max(0.,p.y-4.)));
        p+=ray*(stepLen*(.25+.5*j));
        d+=stepLen;
        float h=p.y;
        if(h< -1.4||h>21.)continue;
        // The hot column rises almost vertically. As it cools it rolls
        // downwind, widening and losing opacity at its upper edge.
        float y=max(0.,h);
        float2 wind=float2(.29,.105)*y*smoothstep(0.,10.,y);
        float2 q=p.xz-wind;
        float radius=2.35+y*.215;
        if(dot(q,q)>radius*radius*2.2)continue;
        float3 flow=float3(q.x,h,q.y);
        float billow=saturate((h-2.)*.18);
        float3 u=flow*float3(.56,.44,.56);
        u.y-=1.32*t;
        u.xz+=_Fire.y*float2(.41,.73);
        float3 swirl=eddy(u*.61);
        float3 v=u+swirl*.89;
        float3 n=eddy(v);
        float3 w=twist(v)*2.11;
        float3 fine=eddy(w+float3(.31*t,0,0));
        float3 micro=eddy(twist(w)*2.18);
        float f=.64*n.x+.39*fine.x+.24*micro.x+.46*swirl.x;
        float2 off=q+swirl.zy*(.4+y*.125)+n.yz*(.39+y*.046);
        float plume=1.46+y*.216;
        float radial=length(off)/plume;
        float soot=smoothstep(-.05,.50,.82-radial+f*.96);
        soot*=smoothstep(.7,4.,h)* (1.-smoothstep(9.,20.,h));
        soot*=haze*(.86-.028*y);
        // Cool skylight on the outside and a darker, denser core.
        float light=saturate(.39+.26*radial-.44*f+.2*billow+.27*dot(float3(n.z,swirl.y,fine.y),_HarborSun));
        float3 ash=lerp(float3(.055,.05,.052),float3(.49,.49,.51),light*light);
        ash*=1.-_Night*.68;
        ash+=float3(.43,.126,.025)*exp2(-.62*max(0.,h-2.))*heat*flicker;
        float flame=0;
        float3 emission=0;
        if(h<8.&&heat>.001){
            float2 base=float2(dot(q,across)*.68,dot(q,along));
            float3 fuel=float3(base.x,h*.64,base.y);
            fuel.y-=t*2.45;
            float3 licks=eddy(fuel*1.76+n*.76);
            // Split the flame sheet into jets along the eaves. Fine noise
            // stretches with the updraft and breaks up the luminous edges.
            float3 filaments=eddy(fuel*float3(5.4,2.4,5.4)+1.19*licks+micro*.64);
            float channel=sin(4.7*base.x+_Fire.y+1.5*n.x+.85*licks.z);
            float wrinkle=licks.x*.31+fine.z*.23+micro.y*.174+.22*filaments.x+.135*channel;
            float2 warped=base+(.25+y*.075)*(licks.zy+.74*n.yz)+fine.yx*.175;
            float core=.82-length(warped)*.60-max(0.,h)*.147+wrinkle+.18*f;
            core-=.6*(1.-heat);
            float root=smoothstep(-1.4,-.12,h);
            flame=smoothstep(.018,.157,core)*root*heat*(1.-smoothstep(5.4,8.,h));
            float hot=saturate(core*1.85+.21*licks.x+.21*filaments.z);
            float3 fire=lerp(float3(.94,.089,.008),float3(1.46,.49,.021),smoothstep(.02,.55,hot));
            fire=lerp(fire,float3(1.60,1.33,.64),smoothstep(.44,1.,hot));
            emission=fire*flame*2.04*flicker*(1.-.23*_Night);
            float aura=exp2(-.64*dot(base,base)-.22*(h-1.55)*(h-1.55));
            emission+=float3(.14,.031,.003)*aura*heat;
        }
        float steam=0.;
        if(_Water.w>0.){
            // Steam rolls out from the wet roof into the same turbulent updraft.
            float rise=h-_Water.y;
            float2 wet=q-_Water.xz+swirl.zy*.57+n.yz*.28;
            float width=.97+.28*max(0.,rise);
            float reach=length(wet)/width;
            float impact=saturate(_Water.w*.81);
            float cooled=impact*exp2(-.88*reach*reach-.23*rise*rise);
            flame*=1.-cooled;
            emission*=1.-cooled;
            steam=impact*smoothstep(-.54,.7,rise)*(1.-smoothstep(1.1,6.8,rise));
            steam*=smoothstep(-.32,.7,1.1-reach-.36*f-.23*swirl.x)*.68;
            soot*=1.-saturate(steam*.78);
        }
        float3 vapor=lerp(float3(.61,.67,.74),float3(.92,.94,.95),light)*(1.-_Night*.58);
        float density=soot+flame*1.92+steam;
        float absorb=exp2(-1.443*density*stepLen);
        float weight=density>.001?(1.-absorb)/density:stepLen;
        rgb+=transmit*weight*(ash*soot+emission+vapor*steam);
        transmit*=absorb;
    }
    rgb+=transmit*bounce*float3(1.,.32,.05);
    return half4(rgb,1.-transmit);
  }
  ENDCG
 }
}
}
