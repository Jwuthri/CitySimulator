Shader "Haven/District" {
SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry" }
    Pass {
        Tags { "LightMode"="ForwardBase" }
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
        #pragma multi_compile_instancing
        #pragma multi_compile_local_fragment _ HAVEN_FOLLOW
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "Harbor.cginc"
        sampler2D _StreetLight;
        float _Floodlight;
        #if defined(HAVEN_FOLLOW)
        float4 _FollowRay, _FollowPoint;
        #endif
        struct app { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct v2f { float4 pos:SV_POSITION; float3 wp:TEXCOORD0; half4 tint:COLOR; half3 norm:TEXCOORD1; SHADOW_COORDS(2) };
        v2f vert(app v){
            UNITY_SETUP_INSTANCE_ID(v);
            v2f o;
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            // Use the same world-space gust for neighbouring crowns. Fade it
            // out well before switching to the distant district mesh.
            if(abs(v.color.a*255-1)<.25){
                float3 delta=o.wp-_WorldSpaceCameraPos;
                float strength=1-dot(delta,delta)/14400;
                UNITY_BRANCH if(strength>0){
                    float phase=dot(o.wp.xz,float2(.56,.35))+_Time.y*1.78;
                    float gust=sin(phase)+.32*sin(phase*2.31+o.wp.y*1.6);
                    o.wp.xz+=float2(.046,.019)*gust*strength;
                }
                v.color.a=0;
            }
            o.pos=mul(UNITY_MATRIX_VP,float4(o.wp,1));
            o.norm=UnityObjectToWorldNormal(v.normal);
            o.tint=v.color;
            TRANSFER_SHADOW(o)
            return o;
        }
        half4 frag (v2f i):SV_Target{
            #if defined(HAVEN_FOLLOW)
            // A soft window through objects in front of the tracked person.
            // Project the radius towards the lens. Keep the subject, road
            // and everything beyond the subject completely opaque.
            float3 delta=_FollowPoint.xyz-i.wp;
            float along=dot(delta,_FollowRay.xyz);
            UNITY_BRANCH if(along>_FollowPoint.w && i.wp.y>.26){
                float radial=dot(delta,delta)-along*along;
                float radius=max(.03,1-along*_FollowRay.w)*(_FollowPoint.w+.94);
                UNITY_BRANCH if(radial<radius*radius){
                    float fade=smoothstep(.27,1.,radial/(radius*radius));
                    float dither=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                    clip(fade-dither-.001);
                }
            }
            #endif
            half3 n=i.norm*rsqrt(max(dot(i.norm,i.norm),.001));
            half shadow=SHADOW_ATTENUATION(i);
            half sky=saturate(.51+n.y*.48+n.x*.055-n.z*.05);
            half ao=lerp(.86,1,saturate(i.wp.y*.32+.40*n.y));
            half3 indirect=lerp(half3(.43,.48,.55),half3(.716,.807,.88),sky)*ao;
            half sun=saturate(dot(n,_WorldSpaceLightPos0.xyz)) * shadow;
            half3 direct=lerp(half3(.58,.49,.37),half3(.86,.38,.16),_Dusk)*sun;
            half3 lit=indirect * lerp(1,half3(.81,.67,.72),_Dusk) + direct;
            half3 color=i.tint.rgb*lerp(lit,indirect*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);
            // Cool glazing picks up a moving sky band above the neighboring roofline.
            half pane=saturate((i.tint.b-i.tint.r-.07)*7)*saturate((i.tint.g-i.tint.r)*8)
                         *saturate(1-abs(n.y)*3)*saturate((i.wp.y-2)*.23);
            if(pane>.01){
                half3 v=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                half3 reflected=reflect(-v,n);
                half rim=1-saturate(dot(v,n));
                half skyBand=smoothstep(-.45,.62,reflected.y+i.wp.y*.012-.22);
                half3 glass=lerp(half3(.18,.30,.39),half3(.81,.927,.99),skyBand);
                color=lerp(color,glass,pane*(.1+.24*rim*rim+.11*skyBand)*(1-_Night));
                half spec=pow(saturate(dot(reflected,_WorldSpaceLightPos0.xyz)),32);
                color+=half3(1,.89,.67)*spec*pane*.49*shadow*(1-_Night);
            }
            half glow=i.tint.a;
            color+=glow*(_Night+_Dusk*.19)*half3(1,.72,.36)*1.02;
            if(_Night+_Dusk>.01){
                float2 lot=i.wp.xz/16.+.5;
                float2 q=frac(lot)-.5;
                float4 light=tex2D(_StreetLight,lot/_Lots);
                float2 pole=light.rg-.5;
                float r=min(length(q-pole),length(q+pole)+1-light.a);
                float pavement=light.b*saturate(1-i.wp.y*.18)*(.075+.88*(1-smoothstep(.03,.41,r)));
                color+=pavement*half3(.64,.36,.105)*(_Night+.24*_Dusk);
            }
            if(_Floodlight>0){
                float strength=saturate(.63+.31*n.y+.12*n.x);
                half3 gold=half3(1,.52,.107)*strength;
                color+=gold*_Floodlight*(_Night+.36*_Dusk)*smoothstep(.1,16,i.wp.y);
            }
            color=planning(color,i.wp);
            return half4(haze(color,i.wp),1);
        }
        ENDCG
    }
    UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
}
}
