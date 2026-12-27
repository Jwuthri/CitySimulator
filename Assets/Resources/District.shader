Shader "Haven/District" {
Properties {
    _LawnMap ("Lawn", 2D)="white"{}
    _Asphalt ("Weathered asphalt", 2D)="white"{}
    _Aggregate ("Asphalt grain", 2D)="white"{}
    _Pavers ("Paving slabs", 2D)="white"{}
    _Concrete ("Concrete panels", 2D)="white"{}
    _Brick ("Brickwork", 2D)="white"{}
}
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
        #pragma multi_compile_local_fragment __ GARDEN_TURF
        #pragma multi_compile_local __ EASTBANK_SURFACES
        #ifdef EASTBANK_SURFACES
        sampler2D _Asphalt, _Aggregate, _Pavers, _Concrete, _Brick;

        // IDs are assigned by Geo.Finish once per mesh, never by a per-pixel palette search.
        half3 riverside(half3 c,float3 p,half3 n,half id){
            UNITY_BRANCH if(id<.5h || id>6.5h)return c;
            UNITY_BRANCH if(id<1.5h){
                float2 grainUV=float2(.8*p.x+.6*p.z,.8*p.z-.6*p.x);
                half3 grit=tex2D(_Aggregate,grainUV/3.7).rgb;
                half patch=tex2Dbias(_Aggregate,float4(p.zx/27,0,4)).g;
                float2 cracks=p.xz+float2(.36,.23)*sin(p.zx*.59)+float2(.6,.37)*sin(p.zx*.19);
                half3 binder=tex2D(_Asphalt,cracks/5.6).rgb;
                half3 worn=binder*half3(.93,1,1.10)*(.23h+grit*1.51h);
                return saturate(lerp(grit*half3(.61,.69,.76),worn,smoothstep(.455h,.57h,patch)));
            }
            if(id<2.5h)return c*saturate(.34h+tex2D(_Aggregate,p.xz/3.7).g*1.15h);
            if(id<3.5h)return saturate(tex2D(_Pavers,p.xz/2.4).rgb*half3(1.703,1.795,1.874)-.2048h);
            if(id<4.5h)return c*tex2D(_Concrete,p.xz/2).rgb*half3(1.97,2.02,2.32);
            float2 uv=float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y);
            if(id<5.5h)return saturate(tex2D(_Brick,uv/1.16).rgb*half3(1.46,1.35,1.28));
            half3 panel=tex2D(_Concrete,uv/3.2).rgb;
            return saturate(c*(panel*half3(3.996,4.107,4.736)-.92h)*lerp(.79h,1.0h,saturate(p.y*.74)));
        }
        // Small-scale trim fades with the projected pane size. Each glass face
        // keeps its own original lighting and occupancy at night.
        half3 glazing(half3 base,half3 st,float3 p,half3 n,inout half glow){
            half2 uv=st.xy;
            half2 pixel=max(fwidth(uv),.001h);
            half fine=1-smoothstep(.036h,.105h,max(pixel.x,pixel.y));
            if(fine<.001h)return base;
            half2 edge=min(uv,1-uv);
            if(st.z>8.5h){
                half groove=abs(frac(uv.x*5)-.5h);
                return base*(.95h-.42h*fine*smoothstep(.34h,.48h,groove))*(.75h+.25h*uv.y);
            }
            bool door=st.z>7.75h;
            half variant=frac(st.z)*2;
            half3 v=normalize(_WorldSpaceCameraPos.xyz-p);
            half2 shift=half2(dot(v,half3(-n.z,0,n.x)),v.y);
            half2 room=uv-shift*.135h;
            half sky=smoothstep(.04h,.85h,uv.y*.74h-v.y*.56h);
            half3 reflection=lerp(half3(.14,.22,.27),half3(.58,.76,.86),sky);
            half rim=1-saturate(dot(v,n));
            half3 inside=base*.56h;
            if(door){
                // Backlit vestibule, dark floor and warm timber columns behind glass.
                half light=smoothstep(.06h,.36h,room.y)*(.56h+.44h*room.y);
                half post=1-smoothstep(.04h,.10h,abs(room.x-.64h));
                inside+=half3(.53,.33,.16)*light*(1-.72h*post);
                inside+=half3(.65,.52,.33)*smoothstep(.91h,.96h,room.y);
            }else{
                half blind=step(.56h,variant)*smoothstep(.03h,.07h,room.y-.27h-variant*.44h);
                half curtain=step(variant,.38h)*(1-smoothstep(.13h,.19h,min(room.x,1-room.x)));
                half folds=.86h+.14h*cos(room.x*82)*fine;
                half slats=.87h+.13h*cos(room.y*107)*saturate(1-pixel.y*35);
                inside+=half3(.43,.37,.28)*(curtain*folds+blind*slats);
            }
            half3 glass=lerp(inside,reflection,.28h+.38h*rim*rim);
            glass*=1-.35h*_Night;
            half frame=min(edge.x,edge.y);
            if(!door)frame=min(frame,min(abs(uv.x-.5h)*1.9h,abs(uv.y-.76h)*2.4h));
            half aa=min(.035h,max(pixel.x,pixel.y)*.48h);
            half mask=smoothstep(.032h-aa,.032h+aa,frame);
            half3 metal=lerp(half3(.084,.116,.137),half3(.37,.43,.44),smoothstep(.016h,.028h,frame));
            half recess=.68h+.32h*smoothstep(.032h,.13h,frame);
            glow*=lerp(1,mask,fine);
            return lerp(base,lerp(metal*lerp(1,.25h,_Night),glass*recess,mask),fine);
        }
        #endif
        sampler2D _LawnMap;
        sampler2D _StreetLight;
        float _Floodlight;
        #include "Follow.cginc"
        struct app { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct v2f { float4 pos:SV_POSITION; float3 wp:TEXCOORD0; half4 tint:COLOR; half3 norm:TEXCOORD1; SHADOW_COORDS(2)
            #ifdef EASTBANK_SURFACES
            half3 surface:TEXCOORD3;
            #endif
        };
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
            #ifdef EASTBANK_SURFACES
            // Unpack the block's color stream once per vertex. No extra mesh channel.
            half tag=round(v.color.a*255);
            o.surface=0;
            if(tag>=2 && tag<8){
                o.surface.z=tag-1;
                o.tint.a=0;
            }else if(tag>=8 && tag<12){
                half style=round(v.color.r*255);
                o.surface=half3(step(10,tag),step(abs(tag-9.5h),.6h),7+style/32);
                o.tint=half4(v.color.b*half3(.59,.82,1),v.color.g);
                if(style==64)o.tint.rgb=half3(.71,.47,.28);
            }
            #endif
            TRANSFER_SHADOW(o)
            return o;
        }
        half4 frag (v2f i):SV_Target{
            FollowCutout(i.wp,i.pos.xy);
            half3 n=i.norm*rsqrt(max(dot(i.norm,i.norm),.001));
            #ifdef EASTBANK_SURFACES
            i.tint.rgb=riverside(i.tint.rgb,i.wp,n,i.surface.z);
            #endif
            half shadow=SHADOW_ATTENUATION(i);
            half sky=saturate(.51+n.y*.48+n.x*.055-n.z*.05);
            half ao=lerp(.86,1,saturate(i.wp.y*.32+.40*n.y));
            half3 indirect=lerp(half3(.43,.48,.55),half3(.716,.807,.88),sky)*ao;
            half sun=saturate(dot(n,_WorldSpaceLightPos0.xyz)) * shadow;
            half3 direct=lerp(half3(.58,.49,.37),half3(.86,.38,.16),_Dusk)*sun;
            half3 lit=indirect * lerp(1,half3(.81,.67,.72),_Dusk) + direct;
            #ifdef GARDEN_TURF
            half grass=saturate((i.tint.g-i.tint.r)*12);
            half3 lawn=tex2D(_LawnMap,i.wp.xz*.246).rgb;
            i.tint.rgb*=lerp(half3(1,1,1),lawn*half3(1.85,2.05,2.25),grass*.83);
            #endif
            half3 color=i.tint.rgb*lerp(lit,indirect*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);
            // Cool glazing picks up a moving sky band above the neighboring roofline.
            half pane=saturate((i.tint.b-i.tint.r-.07)*7)*saturate((i.tint.g-i.tint.r)*8)
                         *saturate(1-abs(n.y)*3)*saturate((i.wp.y-2)*.23);
            half glow=i.tint.a;
            #ifdef EASTBANK_SURFACES
            UNITY_BRANCH if(i.surface.z>6.5h)
                color=glazing(color,i.surface,i.wp,n,glow);
            else
            #endif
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
