Shader "Haven/StreetFlood"
{
    SubShader {
        Tags { "Queue"="Transparent-12" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZTest LEqual ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "LiveRelief.cginc"
            sampler2D _StreetMirror;
            float4x4 _StreetMirrorVP;
            float _StreetMirrorWeight,_Rise,_Rain,_Night;
            float4 _Horizon;
            int _WakeCount;
            float4 _Wakes[8];
            struct app { float4 pos:POSITION; float4 level:TEXCOORD0; };
            struct pixel { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float2 water:TEXCOORD1; };
            pixel vert(app v){
                pixel o;
                float3 p=v.pos.xyz;
                float depth=lerp(v.level.x,v.level.y,_Rise);
                float surge=sin(dot(p.xz,float2(1.83,2.57))+2.3*_Time.y);
                p.y+=liveRise(p)+.002+v.level.w*depth*(1+.032*surge);
                o.pos=UnityWorldToClipPos(p);
                o.world=p;
                o.water=float2(depth,v.level.z);
                return o;
            }
            float2 noise2(float2 x){
                float3 a=frac(float3(x.xyx)*float3(.1031,.11369,.13787));
                a+=dot(a,a.yzx+19.19);
                return frac((a.xx+a.yz)*a.zy);
            }
            float2 drops(float2 p,float t){
                float2 h=noise2(floor(p));
                float2 v=frac(p)-.24-.52*h;
                float d=length(v);
                float age=frac(t*1.5+h.x*5+h.y);
                float r=d-age*.32;
                return v*(cos(r*108)*saturate(1-abs(r)*13)*(1-age)*saturate(1.6-6*d));
            }
            half4 frag(pixel i):SV_Target{
                float depth=i.water.x;
                clip(depth-.002);
                float2 x=i.world.xz;
                float3 ray=_WorldSpaceCameraPos-i.world;
                float dist=length(ray);
                float3 eye=ray/max(.01,dist);
                float t=_Time.y;
                float detail=1-smoothstep(13,58,dist);
                float2 wave=sin(x*float2(6.1,4.7)+x.yx*float2(3.3,-2.7)+t*float2(1.8,-2.1));
                wave+=.48*sin(x.yx*float2(17.3,19.4)+x*9.3+t*3.7);
                wave*=.024+.018*detail;
                float foam=0;
                if(detail>0){
                    wave+=detail*_Rain*(drops(x*2.4,t)+drops(x.yx*3.6,t*.84))*.67;
                    [loop]for(int j=0;j<_WakeCount;j++){
                        float4 wake=_Wakes[j];
                        float2 delta=x-wake.xy;
                        float speed=length(wake.zw);
                        float2 dir=wake.zw/max(.01,speed);
                        float2 q=float2(abs(dot(delta,float2(dir.y,-dir.x))),dot(delta,dir));
                        float crest=q.x-.82-max(0,1.2-q.y)*.31;
                        float weight=saturate(1-abs(crest)*3)*saturate(1-abs(q.y+.8)*.28)*speed;
                        wave+=weight*.26*sin(crest*34-t*8);
                        foam+=weight*(.55+.4*cos(crest*48-t*9));
                    }
                }
                float3 normal=normalize(float3(wave.x,1,wave.y));
                float facing=saturate(dot(eye,normal));
                half fresnel=pow(1-facing,3);
                half3 day=lerp(half3(1,1,1),half3(.19,.3,.47),_Night);
                half3 sky=lerp(half3(.31,.48,.61)*day,_Horizon.rgb,.39);
                half3 reflected=sky*(.95+wave.x*1.4+wave.y);
                if(_StreetMirrorWeight>.001){
                    float4 projected=mul(_StreetMirrorVP,float4(x.x,.068,x.y,1));
                    float2 uv=projected.xy*(.5/max(.01,projected.w))+.5;
                    float2 edge=min(uv,1-uv);
                    float weight=_StreetMirrorWeight*smoothstep(.01,.09,min(edge.x,edge.y));
                    reflected=lerp(reflected,tex2D(_StreetMirror,uv+wave*.19).rgb,weight*.88);
                }
                half deep=saturate(depth/.15);
                half3 body=lerp(half3(.15,.32,.36),half3(.045,.17,.23),deep)*day;
                half3 color=lerp(body,reflected,.29+.62*fresnel);
                float rim=smoothstep(.87,1,abs(i.water.y)+wave.y*.3);
                float glint=pow(saturate(dot(reflect(-eye,normal),normalize(float3(.35,.47,.81)))),100);
                color+=day*(.8*foam+.13*rim+.58*glint+wave.y*.33);
                half alpha=smoothstep(.002,.016,depth)*(.37+.38*deep+.19*fresnel+.2*foam);
                return half4(color,saturate(alpha));
            }
            ENDCG
        }
    }
}
