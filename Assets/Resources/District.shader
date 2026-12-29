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
        #include "Ground.cginc"
        #include "StreetReflection.cginc"
        #pragma multi_compile_local_fragment __ GARDEN_TURF
        #pragma multi_compile_local __ URBAN_SURFACES
        #ifdef URBAN_SURFACES
        #include "UrbanSurfaces.cginc"
        #include "LaneWear.cginc"
        #endif
        UNITY_DECLARE_TEX2DARRAY(_CityKits);
        UNITY_DECLARE_TEX2DARRAY(_KitDetails);
        half _HasKitDetails;
        sampler2D _LawnMap;
        sampler2D _StreetLight;
        half4 _WindowUse;
        float _Floodlight;
        float _MetroLighting;
        #include "Follow.cginc"
        struct app { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float owner:TEXCOORD1; float3 kit:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct v2f { float4 pos:SV_POSITION; float3 wp:TEXCOORD0; half4 tint:COLOR; half3 norm:TEXCOORD1; float owner:TEXCOORD5; float3 kit:TEXCOORD6; SHADOW_COORDS(2)
            #if defined(UNITY_INSTANCING_ENABLED) && !defined(URBAN_SURFACES)
            half finish:TEXCOORD4;
            #endif
            #ifdef URBAN_SURFACES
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
            o.owner=v.owner;
            o.kit=v.kit;
            // Project each end of a pitched coach onto its rail. The nose
            // enters shade before the tail, in either direction of travel.
            if(_MetroLighting>.5){
                float rail=unity_ObjectToWorld._m13+unity_ObjectToWorld._m12*v.vertex.z;
                half sunlit=smoothstep(-4.3,-.45,rail);
                o.tint.rgb*=lerp(.035h,1.h,sunlit);
                o.tint.a*=lerp(.085h,1.h,sunlit);
            }
            #if defined(UNITY_INSTANCING_ENABLED) && !defined(URBAN_SURFACES)
            half finish=round(v.color.a*255);
            o.finish=(finish==2 || finish==3)?finish:0;
            if(o.finish>0)o.tint.a=0;
            #endif
            #ifdef URBAN_SURFACES
            // Unpack the block's color stream once per vertex. No extra mesh channel.
            half tag=round(v.color.a*255);
            o.surface=0;
            if(tag>=15 && tag<=18 && abs(v.color.r*255-86)<.25 && abs(v.color.b*255-106)<.25){
                // Streets.LaneStrip reuses the pane UV interpolator for the
                // signed distance to the centreline and junction transition.
                o.surface=half3((tag==16 || tag==18)?3.6h:-3.6h,tag<17?1:0,1);
                o.tint.a=0;
            }else if(tag==13 || tag==14){
                o.surface.z=tag-16;
                o.tint.a=0;
            }else if(tag==12){
                o.surface.z=-1;
                o.tint.a=0;
            }else if(tag>=2 && tag<8){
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
        #include "ParisCut.cginc"
        half4 frag (v2f i):SV_Target{
            if(i.wp.y<.1 && i.wp.y>-.4)ParisGround(i.wp);
            FollowCutout(i.wp,i.pos.xy);
            half3 n=i.norm*rsqrt(max(dot(i.norm,i.norm),.001));
            #ifdef URBAN_SURFACES
            if(i.surface.z>=-1)i.tint.rgb=urbanFinish(i.tint.rgb,i.wp,n,i.surface.z);
            n=pavementNormal(i.wp,n,i.surface.z);
            UNITY_BRANCH if(i.surface.z<1.5h && i.surface.y>0 && _DataLayer<.5 && _TransitPlan<.5)
                i.tint.rgb=laneWear(i.tint.rgb,i.wp,i.surface.xy);
            #endif
            #ifdef GARDEN_TURF
            n=grassNormal(i.wp,n);
            #endif
            half polish=0,kitMetal=0;
            UNITY_BRANCH if(i.kit.z>.5){
                half4 tex=UNITY_SAMPLE_TEX2DARRAY(_CityKits,float3(i.kit.xy,i.kit.z-1));
                // White means original art. Preserve polished glass and the
                // texture's light and dark details when repainting masonry.
                half coat=(1-step(.995h,min(i.tint.r,min(i.tint.g,i.tint.b))))*(1-smoothstep(.38h,.86h,tex.a));
                half luma=dot(tex.rgb,half3(.299,.587,.114));
                i.tint.rgb=lerp(tex.rgb,i.tint.rgb*(1.32h*luma),coat*.82h);
                polish=tex.a;
                // Build the tangent basis only for close textured surfaces. Mirrored
                // UV islands and scaled wings use the derivatives of the final mesh.
                float viewDist=distance(i.wp,_WorldSpaceCameraPos.xyz);
                UNITY_BRANCH if(_HasKitDetails>.5 && viewDist<155 && _DataLayer<.5){
                    half4 surface=UNITY_SAMPLE_TEX2DARRAY(_KitDetails,float3(i.kit.xy,i.kit.z-1));
                    float3 u=cross(ddy(i.wp),n),v=cross(n,ddx(i.wp));
                    float2 dx=ddx(i.kit.xy),dy=ddy(i.kit.xy);
                    float3 t=u*dx.x+v*dy.x,b=u*dx.y+v*dy.y;
                    float norm=rsqrt(max(max(dot(t,t),dot(b,b)),1e-12));
                    half fade=1-smoothstep(75,155,viewDist);
                    half2 offset=surface.ra*2-1;
                    n=normalize(n+(t*offset.x+b*offset.y)*norm*.68*fade);
                    kitMetal=fade*surface.b;
                }
                i.tint.a=0;
            }
            half shadow=SHADOW_ATTENUATION(i);
            half sky=saturate(.51+n.y*.48+n.x*.055-n.z*.05);
            half ao=lerp(.86,1,saturate(i.wp.y*.32+.40*n.y));
            half3 indirect=lerp(half3(.365,.356,.342),half3(.619,.714,.844),sky)*ao;
            half sun=saturate(dot(n,_WorldSpaceLightPos0.xyz)) * shadow;
            half3 direct=lerp(half3(.824,.692,.506),half3(1.16,.585,.283),_Dusk)*sun;
            half3 lit=indirect * lerp(1,half3(.81,.67,.72),_Dusk) + direct;
            #ifdef GARDEN_TURF
            half grass=saturate((i.tint.g-i.tint.r)*12);
            i.tint.rgb=lerp(i.tint.rgb,meadow(_LawnMap,i.wp,i.tint.rgb),grass);
            #endif
            half3 bounce=lerp(half3(.38,.344,.313),half3(.594,.702,.812),sky);
            half contact=lerp(.76h,1,saturate(i.wp.y*.49h+max(0,n.y)*.54h));
            half3 key=_Daylight;
            lit=lerp(lit,bounce*contact*lerp(half3(1,1,1),half3(.81,.67,.72),_Dusk)+sun*key,_CoastalLight);
            half3 color=i.tint.rgb*lerp(lit,indirect*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);
            #ifdef URBAN_SURFACES
            half id=i.surface.z;
            half roughness=(id==-1 || (id>=1 && id<=6))?surfaceRoughness(id,i.tint.rgb):0;
            color+=reflectedSun(i.wp,n,roughness,sun);
            #endif
            // Cool glazing picks up a moving sky band above the neighboring roofline.
            half pane=saturate((i.tint.b-i.tint.r-.07)*7)*saturate((i.tint.g-i.tint.r)*8)
                         *saturate(1-abs(n.y)*3)*saturate((i.wp.y-2)*.23);
            if(i.kit.z>.5){
                half glass=smoothstep(.45h,.9h,polish)*saturate(1-abs(n.y)*3)*(1-kitMetal);
                pane=max(pane,glass);
                half3 eye=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                // The kit alpha channel encodes polish. Keep matte masonry
                // broad and window highlights tight, with no sun glints at night.
                half shine=pow(saturate(dot(reflect(-eye,n),_WorldSpaceLightPos0.xyz)),lerp(10,92,polish*polish));
                color+=_Daylight*shine*polish*sun*(.56h+kitMetal*.54h)*(1-_Night);
                half2 windows=floor(float2(i.wp.x+i.wp.z,i.wp.y)/float2(2.2,3.15));
                half fraction=.39h;
                #ifdef URBAN_SURFACES
                if(i.owner>.5){
                    float ownerKey=floor(i.owner+.5)-1;
                    half4 usage=tex2D(_StreetLight,(float2(fmod(ownerKey,_Lots),floor(ownerKey/_Lots))+.5)/_Lots);
                    if(usage.a>0 && usage.b==0){
                        half encoded=round(usage.a*255)-1,kind=floor(encoded/32);
                        fraction=(kind<.5h?_WindowUse.x:kind<1.5h?_WindowUse.y:_WindowUse.z)*sqrt((encoded-kind*32)/31);
                    }
                }
                #endif
                half occupied=smoothstep(-.025,.025,fraction-frac(dot(windows,float2(.75487767,.56984029))));
                i.tint.a=glass*occupied*.49;
            }
            half glow=i.tint.a;
            #ifdef URBAN_SURFACES
            UNITY_BRANCH if(i.surface.z>6.5h)
                color=urbanPane(color,i.surface,i.wp,n,glow);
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

            #if defined(UNITY_INSTANCING_ENABLED) || defined(URBAN_SURFACES)
            #ifdef URBAN_SURFACES
            half finish=-i.surface.z;
            #else
            half finish=i.finish;
            #endif
            UNITY_BRANCH if(finish>1.5h){
                float3 view=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                float3 ray=reflect(-view,n);
                half rim=1-saturate(dot(view,n));
                half fresnel=rim*rim*rim*rim;
                bool glass=finish>2.5h;
                half3 env=streetReflection(ray,i.wp.y,glass?.016h:.055h);
                half gleam=pow(saturate(dot(ray,_WorldSpaceLightPos0.xyz)),glass?180:96);
                half3 coat=glass?color*.61h:color*.88h;
                half reflectance=glass?.31h+.56h*fresnel:.102h+.39h*fresnel;
                color=coat+env*reflectance*(1-.86h*_Night)+gleam*shadow*(1-_Night)*.88h;
            }
            #endif
            if(_Night+_Dusk>.01){
                float2 lot=i.wp.xz/16.+.5;
                float2 q=frac(lot)-.5;
                float2 source=lot;
                if(i.owner>.5){
                    float id=floor(i.owner+.5)-1;
                    source=float2(fmod(id,_Lots),floor(id/_Lots))+.5;
                }
                float4 light=tex2D(_StreetLight,source/_Lots);
                #ifdef URBAN_SURFACES
                // Adjacent windows have distinct, stable thresholds. Softly
                // bring each one up as its use enters the evening peak.
                if(_CoastalLight>.5h && i.surface.z>=7 && i.surface.z<=8 && light.b==0 && light.a>0){
                    half code=round(light.a*255)-1;
                    half use=floor(code/32);
                    half share=(code-use*32)/31;
                    half peak=use<.5h?_WindowUse.x:use<1.5h?_WindowUse.y:_WindowUse.z;
                    half variant=frac((i.surface.z-7)*32*.618h+.14h);
                    half chance=peak*sqrt(share);
                    half on=smoothstep(variant-.035h,variant+.035h,chance);
                    half intensity=lerp(.58h,.88h,frac(variant*3.19h));
                    half2 edge=min(i.surface.xy,1-i.surface.xy);
                    half mask=smoothstep(.02h,.055h,min(edge.x,edge.y));
                    // An occupied lobby stays identifiable after the last office closes.
                    half warmth=i.surface.z>7.75h?.38h:on*intensity;
                    glow=share>0?warmth*mask:0;
                }
                #endif
                float2 pole=light.rg-.5;
                float r=min(length(q-pole),length(q+pole)+1-light.a);
                float pavement=light.b*saturate(1-i.wp.y*.18)*(.075+.88*(1-smoothstep(.03,.41,r)));
                color+=pavement*half3(.64,.36,.105)*(_Night+.24*_Dusk);
            }
            color+=glow*(_Night+_Dusk*.19)*half3(1,.72,.36)*1.02;
            if(_Floodlight>0){
                float strength=saturate(.63+.31*n.y+.12*n.x);
                half3 gold=half3(1,.52,.107)*strength;
                color+=gold*_Floodlight*(_Night+.36*_Dusk)*smoothstep(.1,16,i.wp.y);
            }
            color=planningLot(coastalGrade(color),i.wp,i.owner);
            return half4(haze(color,i.wp),1);
        }
        ENDCG
    }
    UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
}
}
