Shader "Haven/District" {
Properties {
    [HideInInspector] _TerrainRelief ("Terrain", Float)=0
    _Facades ("Studio photos", 2DArray)=""{}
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
        #pragma multi_compile_local_fragment _ HAVEN_GRID
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "Harbor.cginc"
        #include "Ground.cginc"
        UNITY_DECLARE_TEX2DARRAY(_Facades);
        #include "StreetReflection.cginc"
        #pragma multi_compile_local_fragment __ GARDEN_TURF
        #pragma multi_compile_local __ URBAN_SURFACES
        #ifdef URBAN_SURFACES
        #include "UrbanSurfaces.cginc"
        #include "LaneWear.cginc"
        #endif
        UNITY_DECLARE_TEX2DARRAY(_CityKits);
        // Both kit arrays use repeat/trilinear filtering. Share a sampler
        // to leave room for the city illumination maps on Metal.
        UNITY_DECLARE_TEX2DARRAY_NOSAMPLER(_KitDetails);
        half _HasKitDetails;
        sampler2D _LawnMap;
        half _TerrainRelief;
        sampler2D _StreetLight;
        half4 _WindowUse, _CivicUse;
        // The fourth value is the displayed hour, synchronized with the city
        // clock during play and with the selected light in a time preview.
        half windowFraction(float4 data,float height){
            if(data.b>0 && height>round(data.b*255)*3.15+.18)return 0;
            float code=round(data.a*255)-1;
            float kind=floor(code/32);
            half share=saturate((code-kind*32)/31);
            if(share<=0)return 0;
            if(kind==7)kind=height<3.55?1:0;
            if(kind==0)return _WindowUse.x*sqrt(share);
            float hour=_WindowUse.w;
            half open=step(round(data.r*255)*.25,hour)*(1-step(round(data.g*255)*.25,hour));
            if(kind==5){
                float shift=hour<8?1:hour<16?2:4;
                open=fmod(floor(round(data.r*255)/shift),2);
                return lerp(.06h,_CivicUse.z,open)*sqrt(share);
            }
            // Emergency services keep a low standby light between shifts.
            if(kind==6)return lerp(.12h,_CivicUse.w,open)*sqrt(share);
            half peak=kind==1?_WindowUse.y:kind==2?_WindowUse.z:kind==3?_CivicUse.x:_CivicUse.y;
            return open*peak*sqrt(share);
        }
        float _Floodlight;
        float _SiteLightCount;
        float4 _SiteLights[6];
        half3 workLight(float3 world,half3 n){
            half3 light=0;
            [loop] for(int lamp=0;lamp<(int)_SiteLightCount;lamp++){
                float4 source=_SiteLights[lamp];
                float3 delta=source.xyz-world;
                float d2=dot(delta,delta);
                bool welding=source.w<0;
                float falloff=saturate(1-d2*(welding?.47:.036));
                float face=.25+.75*saturate(dot(n,delta)*rsqrt(d2+.02));
                float power=falloff*falloff*abs(source.w)*face;
                light+=welding?half3(.29,.68,1.12)*power:half3(1,.81,.53)*power;
            }
            return light;
        }
        float _MetroLighting;
        #include "Follow.cginc"
        #include "VehicleGrade.cginc"
        struct app { float2 coach:TEXCOORD3; float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float owner:TEXCOORD1; float3 kit:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct v2f { float4 pos:SV_POSITION; float3 wp:TEXCOORD0; half radiance:TEXCOORD7; half4 tint:COLOR; half3 norm:TEXCOORD1; float owner:TEXCOORD5; float3 kit:TEXCOORD6; SHADOW_COORDS(2)
            // Keep one Metal varying layout for instanced streets and district surfaces.
            half3 surface:TEXCOORD3;
        };
        v2f vert(app v){
            UNITY_SETUP_INSTANCE_ID(v);
            v2f o;
            if(_ReliefScale>0 && v.coach.x==-42)
                fitWheels(v.vertex,v.normal,float3(-2.62,2.62,1.125),float2(sign(v.vertex.x)*abs(v.coach.y)*1.125,v.coach.y*2.62));
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            o.radiance=liveLights(o.wp);
            // Use the same world-space gust for neighbouring crowns. Fade it
            // out well before switching to the distant district mesh.
            if(abs(v.color.a*255-1)<.25){
                float3 delta=o.wp-_WorldSpaceCameraPos;
                float strength=1-dot(delta,delta)/14400;
                UNITY_BRANCH if(strength>0){
                    float phase=dot(o.wp.xz,float2(.56,.35))+_GroveWind.z*1.7802358;
                    float gust=sin(phase)+.32*sin(phase*2.31372549+o.wp.y*1.6);
                    o.wp.xz+=_GroveWind.xy*.06*gust*strength;
                }
                v.color.a=0;
            }
            o.pos=liveClip(o.wp);
            o.norm=UnityObjectToWorldNormal(v.normal);
            if(_ReliefScale>0&&o.norm.y>.99&&abs(o.wp.y+.035)<.003)o.norm=surveyNormal(o.wp);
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
            o.surface=0;
            #if defined(UNITY_INSTANCING_ENABLED) && !defined(URBAN_SURFACES)
            half finish=round(v.color.a*255);
            if(finish==2 || finish==3){o.surface.z=-finish;o.tint.a=0;}
            #endif
            #ifdef URBAN_SURFACES
            // Unpack the block's color stream once per vertex. No extra mesh channel.
            half tag=round(v.color.a*255);
            if(tag>=21&&tag<=25){
                o.surface.z=tag==25?11:tag-9;
                o.tint.a=0;
            }else if(tag==19){
                o.surface.z=10;
                o.tint.a=0;
            }else if(tag>=15 && tag<=18 && abs(v.color.r*255-86)<.25 && abs(v.color.b*255-106)<.25){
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
        #ifdef URBAN_SURFACES
        #include "BuiltFabric.cginc"
        #endif
        #include "ParisCut.cginc"
        half4 frag (v2f i):SV_Target{
            // A possible discard inhibits hidden surface removal on tile GPUs.
            // Only mapped cities can cut through the ground during a Paris ride.
            #ifndef HAVEN_GRID
            if(i.wp.y<.1 && i.wp.y>-.4)ParisGround(i.wp);
            #endif
            FollowCutout(i.wp,i.pos.xy);
            half3 n=i.norm*rsqrt(max(dot(i.norm,i.norm),.001));
            #ifdef URBAN_SURFACES
            // Unbatched lawn triangles on surveyed parcels use the same
            // world-space turf as gardens. Restrict to upward ground faces.
            if(i.surface.z==0 && n.y>.97 && i.wp.y<.15 && i.kit.z<.5 &&
               i.tint.g>i.tint.r+.045 && i.tint.r>i.tint.b+.06 && i.tint.g>.45)
                i.tint.rgb=meadow(_LawnMap,i.wp,i.tint.rgb);
            if(i.surface.z>=11){
                // Use the geometric normal for runoff. Mortar bevels would
                // otherwise shift the projected texture between courses.
                if(i.surface.z!=14)i.tint.rgb=facadePatina(i.tint.rgb,i.wp,n,i.owner);
                builtFinish(i.tint.rgb,n,i.wp,i.surface.z);
            }
            else if(i.surface.z==10)i.tint.rgb=membraneRoof(i.tint.rgb,i.wp.xz);
            else if(i.surface.z>=-1)i.tint.rgb=urbanFinish(i.tint.rgb,i.wp,n,i.surface.z);
            if(i.surface.z>=4.5 && i.surface.z<6.5)i.tint.rgb=facadePatina(i.tint.rgb,i.wp,n,i.owner);
            if(i.surface.z>=4.5 && i.surface.z<6.5)
                mineralWall(i.tint.rgb,n,i.wp,i.surface.z<5.5?1:0,1);
            if(i.surface.z==10||i.surface.z==14||i.surface.z==-1)
                i.tint.rgb=roofWeather(i.tint.rgb,i.wp,n,i.owner);
            n=pavementNormal(i.wp,n,i.surface.z);
            UNITY_BRANCH if(i.surface.z<1.5h && i.surface.y>0 && _DataLayer<.5 && _TransitPlan<.5)
                i.tint.rgb=laneWear(i.tint.rgb,i.wp,i.surface.xy);
            #endif
            #ifdef GARDEN_TURF
            n=grassNormal(i.wp,n);
            #endif
            half polish=0,kitMetal=0;
            UNITY_BRANCH if(i.kit.z<-.5){
                bool relief=i.kit.z < -256.5;
                half3 photo=UNITY_SAMPLE_TEX2DARRAY(_Facades,float3(i.kit.xy,-i.kit.z-(relief?257:1))).rgb;
                // Lift baked shadows under the original balconies. The new
                // geometry receives its own directional light and shadows.
                if(relief) photo=lerp(half3(.96,.86,.71),sqrt(max(photo,0))*1.19h,.79h);
                i.tint.rgb*=photo;
            }else if(i.kit.z>.5){
                half4 tex=UNITY_SAMPLE_TEX2DARRAY(_CityKits,float3(i.kit.xy,i.kit.z-1));
                // White means original art. Preserve polished glass and the
                // texture's light and dark details when repainting masonry.
                half coat=(1-step(.995h,min(i.tint.r,min(i.tint.g,i.tint.b))))*(1-smoothstep(.38h,.86h,tex.a));
                half luma=dot(tex.rgb,half3(.299,.587,.114));
                i.tint.rgb=lerp(tex.rgb,i.tint.rgb*(1.32h*luma),coat*.82h);
                polish=tex.a;
                #ifdef URBAN_SURFACES
                mineralWall(i.tint.rgb,n,i.wp,0,.115*(1-smoothstep(.16,.42,polish)));
                #endif
                // Build the tangent basis only for close textured surfaces. Mirrored
                // UV islands and scaled wings use the derivatives of the final mesh.
                float viewDist=distance(i.wp,_WorldSpaceCameraPos.xyz);
                UNITY_BRANCH if(_HasKitDetails>.5 && viewDist<325 && _DataLayer<.5){
                    half4 surface=UNITY_SAMPLE_TEX2DARRAY_SAMPLER(_KitDetails,_CityKits,float3(i.kit.xy,i.kit.z-1));
                    float3 u=cross(ddy(i.wp),n),v=cross(n,ddx(i.wp));
                    float2 dx=ddx(i.kit.xy),dy=ddy(i.kit.xy);
                    float3 t=u*dx.x+v*dy.x,b=u*dx.y+v*dy.y;
                    float norm=rsqrt(max(max(dot(t,t),dot(b,b)),1e-12));
                    half fade=1-smoothstep(130,325,viewDist);
                    half2 offset=surface.ra*2-1;
                    n=normalize(n+(t*offset.x+b*offset.y)*norm*.68*fade);
                    kitMetal=fade*surface.b;
                }
                i.tint.a=0;
            }
            half shadow=SHADOW_ATTENUATION(i)*cloudLight(i.wp);
            half sky=saturate(.51+n.y*.48+n.x*.055-n.z*.05);
            half ao=lerp(.86,1,saturate(i.wp.y*.32+.40*n.y));
            half3 indirect=lerp(half3(.365,.356,.342),half3(.619,.714,.844),sky)*ao;
            half sun=saturate(dot(n,_WorldSpaceLightPos0.xyz)) * shadow;
            half3 direct=lerp(half3(.824,.692,.506),half3(1.16,.585,.283),_Dusk)*sun;
            half3 lit=indirect * lerp(1,half3(.81,.67,.72),_Dusk) + direct;
            #ifdef GARDEN_TURF
            half grass=saturate((i.tint.g-i.tint.r)*12);
            half3 sward=meadow(_LawnMap,i.wp,i.tint.rgb);
            if(_TerrainRelief>.5){
                // Rotate and stagger the existing scan at landscape scale.
                // Slope exposes sediment, while low wet hollows stay green.
                float2 q=float2(.84*i.wp.x-.54*i.wp.z,.54*i.wp.x+.84*i.wp.z);
                half2 grain=tex2D(_LawnMap,q*.0113).rg;
                half2 detail=tex2D(_LawnMap,q*.134+float2(.72,.17)).rg;
                half patch=clamp((grain.g-.372)*3.5,-.5,.5);
                half bank=saturate((i.tint.r-i.tint.g)*14)*(1-smoothstep(.08,1.,i.wp.y));
                half cliff=smoothstep(.13,.37,1-n.y+.13*patch);
                half exposed=max(bank,cliff);
                half3 blades=sward*(half3(.887,.976,1.075)+patch*half3(.35,.24,.09));
                half3 stone=i.tint.rgb*(.78+detail.g*.42+patch*.29);
                stone*=1-.18*_CityWeather.z;
                blades*=1-.095*_CityWeather.z;
                i.tint.rgb=lerp(blades,stone,exposed);
            }else i.tint.rgb=lerp(i.tint.rgb,sward,grass);
            #endif
            // Warm reflected ground light, cool open sky. A sheltered
            // elevation receives less sky than the top of the same wall.
            half shelter=1-smoothstep(.15,7.2,i.wp.y);
            half vertical=1-saturate(abs(n.y));
            half overcast=saturate(_CityWeather.y);
            half3 bounce=lerp(half3(.318,.271,.231),half3(.472,.575,.737),sky);
            bounce=lerp(bounce,half3(.537,.588,.642),overcast*.48);
            bounce+=half3(.078,.039,.012)*vertical*shelter;
            half contact=1-.37*shelter*vertical-.19*saturate(-n.y);
            contact*=1-.055*shelter*max(0,n.y);
            half3 key=_Daylight;
            lit=lerp(lit,bounce*contact*lerp(half3(1,1,1),half3(.81,.67,.72),_Dusk)+sun*key,_CoastalLight);
            half twilight=_Dusk*_Night;
            half3 moon=indirect*half3(.415,.515,.679)+sun*half3(.103,.12,.167);
            // A low horizon keeps a cool diffuse fill after direct sunlight
            // leaves the walls. The shaded face retains its warm ground bounce.
            moon+=twilight*half3(.203,.125,.079)*(.65+.35*n.y);
            half3 color=i.tint.rgb*lerp(lit,moon,_Night);
            #ifdef URBAN_SURFACES
            half id=i.surface.z;
            half roughness=id==10?.62h:(id==-1 || (id>=1 && id<=6))?surfaceRoughness(id,i.tint.rgb):0;
            color+=reflectedSun(i.wp,n,roughness,sun);
            #endif
            // Cool glazing picks up a moving sky band above the neighboring roofline.
            half pane=saturate((i.tint.b-i.tint.r-.07)*7)*saturate((i.tint.g-i.tint.r)*8)
                         *saturate(1-abs(n.y)*3)*saturate((i.wp.y-2)*.23);
            half roomMask=0;
            float2 roomUV=0;
            half3 roomLamp=half3(1,.72,.36);
            if(i.kit.z>.5){
                half glass=smoothstep(.45h,.9h,polish)*saturate(1-abs(n.y)*3)*(1-kitMetal);
                pane=max(pane,glass);
                half3 eye=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                // The kit alpha channel encodes polish. Keep matte masonry
                // broad and window highlights tight, with no sun glints at night.
                half shine=pow(saturate(dot(reflect(-eye,n),_WorldSpaceLightPos0.xyz)),lerp(10,92,polish*polish));
                color+=_Daylight*shine*polish*sun*(.56h+kitMetal*.54h)*(1-_Night);
                // Use unperturbed wall direction for stable room coordinates.
                // Never project the room pattern onto vehicles or a roof.
                float2 tangent=float2(-i.norm.z,i.norm.x);
                tangent*=rsqrt(max(.001,dot(tangent,tangent)));
                float2 cells=float2(dot(i.wp.xz,tangent)/2.55,(i.wp.y-.18)/3.15);
                float variant=frac(dot(floor(cells),float2(.75487767,.56984029))+i.owner*.0037);
                half fraction=.39h;
                if(i.owner>.5){
                    float ownerKey=floor(i.owner+.5)-1;
                    float4 usage=tex2D(_StreetLight,(float2(fmod(ownerKey,_Lots),floor(ownerKey/_Lots))+.5)/_Lots);
                    if(usage.a>0 && usage.b<.17){
                        fraction=windowFraction(usage,i.wp.y);
                        // Two adjacent rooms share a household's lamp temperature.
                        // Only managed homes participate. Preserve civic and vehicle lighting.
                        float use=floor((round(usage.a*255)-1)/32);
                        if(use==0 || (use==7 && i.wp.y>=3.55)){
                            // Residential atlases tag almost every pane as both
                            // reflective metal and high gloss. The detail-map metal
                            // channel fades with LOD, so it cannot gate room light.
                            glass=smoothstep(.49h,.91h,polish)*saturate(1-abs(i.norm.y)*3);
                            pane=max(pane,glass);
                            float unitHash=frac(dot(floor(cells*float2(.5,1)),float2(.3487,.618)) + i.owner*.137);
                            roomLamp=lerp(half3(1,.59,.27),half3(.94,.86,.71),smoothstep(.25,.96,unitHash));
                            variant=frac(unitHash+.11*frac(variant*7.3));
                        }
                        if(usage.b>0 && i.wp.y>round(usage.b*255)*3.15+.18)
                            color=lerp(color,half3(.25,.27,.28)*(.7+.15*frac(i.wp.y*8))*(1-.8*_Night),glass*.82);
                    }
                }
                half occupied=fraction>0?smoothstep(-.025,.025,fraction-variant):0;
                i.tint.a=glass*occupied*lerp(.29h,.56h,frac(variant*8.7));
                #ifdef URBAN_SURFACES
                // Fade from view-space cell size as well as distance so zoom and
                // oblique camera views never pop from a room to a flat pane.
                float2 footprint=fwidth(cells);
                half closeness=(1-smoothstep(95.,228.,distance(i.wp,_WorldSpaceCameraPos.xyz)))
                               *(1-smoothstep(.028,.11,max(footprint.x,footprint.y)));
                if(i.owner>.5 && glass>.03h && closeness>0 && _DataLayer<.5){
                    roomMask=glass*closeness;roomUV=frac(cells);
                    half insideGlow=i.tint.a;
                    half3 interior=urbanPane(color,half3(frac(cells),7+variant*.49),i.wp,n,insideGlow);
                    half2 uv=frac(cells);
                    half2 inset=min(uv,1-uv);
                    half reveal=smoothstep(.018h,.095h,min(inset.x,inset.y));
                    half shade=smoothstep(.32h,.61h,variant);
                    half blind=smoothstep(.04h,.09h,uv.y-.95h+.49h*shade);
                    interior*=lerp(.46h,1.h,reveal);
                    half linen=.77h+.19h*cos(uv.y*86)*saturate(1-footprint.y*24);
                    interior=lerp(interior,color*.67h+linen*half3(.18,.158,.134)*(1-.91h*_Night),blind*.68h);
                    color=lerp(color,interior,glass*closeness*.80h);
                    i.tint.a=occupied>0?lerp(i.tint.a,insideGlow*reveal*(1-.64h*blind),closeness):0;
                }
                #endif
            }
            half glow=i.tint.a;
            #ifdef URBAN_SURFACES
            UNITY_BRANCH if(i.surface.z>6.5h && i.surface.z<10)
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
            half finish=-i.surface.z;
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
                if(i.owner>.5 && light.b<.17 && light.a>0){
                    half chance=windowFraction(light,i.wp.y);
                    float use=floor((round(light.a*255)-1)/32);
                    // A common strip of cool office lighting per floor, warmer
                    // storefronts below mixed-use homes and neutral ward lamps.
                    // Keep occupancy, blinds and opening hours as the light mask.
                    if(use==2 || use==5){
                        half floorTone=frac(floor(i.wp.y/3.15)*.38197+i.owner*.137);
                        roomLamp=lerp(half3(1,.87,.68),half3(.72,.88,1),use==5?.44h:.36h+.56h*floorTone);
                    }else if(use==1 || (use==7 && i.wp.y<3.55)){
                        roomLamp=half3(1,.77,.51);
                    }
                    // Shop window spill stays on the hardscape of the lit
                    // address and leaves roads and neighboring parcels alone.
                    if((use==1 || use==7) && chance>0 && n.y>.72 && i.wp.y<.55){
                        float2 edge=abs(q);
                        float band=1-smoothstep(.02,.16,abs(max(edge.x,edge.y)-.364));
                        float pool=band*(1-smoothstep(.12,.43,min(edge.x,edge.y)));
                        color+=pool*chance*half3(.63,.34,.12)*(_Night+.65*_Dusk);
                    }
                    #ifdef URBAN_SURFACES
                    if(i.surface.z>=7 && i.surface.z<=8){
                        half variant=frac((i.surface.z-7)*32*.618h+.14h);
                        half on=smoothstep(variant-.035h,variant+.035h,chance);
                        half intensity=lerp(.48h,.78h,frac(variant*3.19h));
                        // Distant panes share a two-storey lighting zone. Keep
                        // the same occupancy and opening-hour ceiling at every LOD.
                        half groupMix=smoothstep(105.,245.,distance(i.wp,_WorldSpaceCameraPos.xyz));
                        half zone=frac(dot(floor(float3(i.wp.x/9.,i.wp.y/6.6,i.wp.z/9.)),float3(.371,.613,.427)));
                        on=lerp(on,smoothstep(zone-.12h,zone+.12h,chance),groupMix*.78h);
                        half2 edge=min(i.surface.xy,1-i.surface.xy);
                        half mask=smoothstep(.02h,.055h,min(edge.x,edge.y));
                        // Light the recessed room through the same glazing,
                        // keeping the crossbars, shaded reveals and blinds dark.
                        half door=step(7.75h,i.surface.z);
                        half2 uv=i.surface.xy;
                        half bars=min(abs(uv.x-.5h)*1.9h,abs(uv.y-.76h)*2.4h);
                        half shade=step(.56h,frac(i.surface.z)*2)*smoothstep(.54h,.7h,uv.y);
                        half detail=lerp(smoothstep(.016h,.049h,bars)*(1-.45h*shade),1,door);
                        half close=1-smoothstep(40.,105.,distance(i.wp,_WorldSpaceCameraPos.xyz));
                        half room=.58h+.42h*smoothstep(.02h,.43h,uv.y);
                        glow=chance<=0?0:(door>.5h?.38h:on*intensity)*mask*lerp(1,detail*room,close);
                    }
                    #endif
                    if(chance<=0 && i.kit.z<.5 && abs(n.y)<.8)glow=0;
                    if(light.b>0 && i.wp.y>round(light.b*255)*3.15+.18){
                        glow=0;
                        if(i.kit.z<.5)color=lerp(color,half3(.16,.18,.19)*(1-.78*_Night),pane*.8);
                    }
                    light.b=0;
                }
                float2 pole=light.rg-.5;
                // A downward cone, measured in metres from the lamp head.
                // Keep the reflected pool inside the sampled road tile.
                float2 offset=light.a>.99 && dot(q,pole)<0?q+pole:q-pole;
                float3 toLamp=float3(-offset.x*16,5.1-i.wp.y,-offset.y*16);
                float d2=dot(toLamp,toLamp);
                half cosine=saturate(dot(n,toLamp)*rsqrt(max(.05,d2)));
                half down=saturate(toLamp.y*.24);
                half fade=1-smoothstep(.397,.502,max(abs(q.x),abs(q.y)));
                half spread=1-smoothstep(.045,.57,length(offset));
                half pavement=light.b*fade*down*spread*(.18+.82*cosine)*min(1.,30./max(1.,d2));
                half tone=frac(dot(floor(source/5.),float2(.137,.871)));
                half3 lampTint=lerp(half3(.718,.421,.17),half3(.594,.551,.43),smoothstep(.35,.78,tone));
                // A pool of light must retain pavement texture. Dark asphalt
                // scatters less light than concrete or stone.
                half3 albedo=lerp(.164h,i.tint.rgb,.67h);
                color+=pavement*lampTint*albedo*(_Night+.31*_Dusk);
                // Stretch each real lamp toward the eye on rain-soaked pavement.
                UNITY_BRANCH if(_CityWeather.z>.05 && light.b>0 && i.wp.y<.35 && n.y>.7 && _DataLayer<.5){
                    float2 eyeDelta=_WorldSpaceCameraPos.xz-i.wp.xz;
                    float2 heading=eyeDelta*rsqrt(max(.01,dot(eyeDelta,eyeDelta)));
                    float2 rel=offset;
                    float along=dot(rel,heading);
                    float across=abs(dot(rel,float2(-heading.y,heading.x))+.037*n.x);
                    half streak=(1-smoothstep(.007,.085,across))*(1-smoothstep(.02,.53,abs(along-.16)));
                    color+=lampTint*streak*light.b*_CityWeather.z*(_Night+.44*_Dusk);
                }
            }
            #ifdef URBAN_SURFACES
            if(i.surface.z>=7 && i.surface.z<8.5){roomUV=i.surface.xy;roomMask=1;}
            if(pane>.1 && roomMask<.03 && interiorOwner(i.owner)){
                roomUV=frac(float2(dot(i.wp.xz,float2(-n.z,n.x))/2.55,i.wp.y/3.15));
                roomMask=pane;
            }
            UNITY_BRANCH if(roomMask>.03 && i.owner>.5)
                {half4 activity=roomLife(color,glow,i.wp,n,i.owner,roomUV,roomMask);color=activity.rgb;glow=activity.a;}
            #endif
            color+=glow*i.radiance*(_Night+_Dusk*.19)*roomLamp*1.38;
            if(_Floodlight>0){
                float strength=saturate(.63+.31*n.y+.12*n.x);
                half3 gold=half3(1,.52,.107)*strength;
                color+=gold*_Floodlight*(_Night+.36*_Dusk)*smoothstep(.1,16,i.wp.y);
            }
            #ifdef URBAN_SURFACES
            if(id>=.5 && id<4.5 && n.y>.7)color=rainedStreet(color,i.wp,n,id);
            #endif
            UNITY_BRANCH if(_Season.w>.01 && i.wp.y>2.7 && n.y>.58 && _DataLayer<.5 && _TransitPlan<.5 && _HousingView<.5){
                half snowCover=smoothstep(.58,.96,n.y)*_Season.w;
                half3 frost=half3(.74,.81,.89)*lerp(lit,indirect*half3(.18,.27,.45),_Night);
                color=lerp(color,frost,snowCover*.78);
            }
            UNITY_BRANCH if(_SiteLightCount>0 && _DataLayer<.5)
                color+=workLight(i.wp,n)*(.14h+.77h*i.tint.rgb);
            color=planningLot(coastalGrade(color),i.wp,i.owner);
            if(_TrafficLightCount>0)color+=headlampSpill(i.wp,n)*(.12+min(color,.46));
            if(i.wp.y<5.7 && _ShopCount>0)
                color+=shopBounce(i.wp,n)*(.16+min(color,.48))*(1+.48*_CityWeather.z);
            return half4(haze(color,i.wp),1);
        }
        ENDCG
    }
    Pass {
        Name "SHADOWCASTER"
        Tags { "LightMode"="ShadowCaster" }
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_shadowcaster
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        #include "LiveRelief.cginc"
        #include "VehicleGrade.cginc"
        struct coachInput { float4 vertex:POSITION; float3 normal:NORMAL; float2 coach:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct output { V2F_SHADOW_CASTER; };
        output vert(coachInput v){
            UNITY_SETUP_INSTANCE_ID(v);
            if(_ReliefScale>0 && v.coach.x==-42)
                fitWheels(v.vertex,v.normal,float3(-2.62,2.62,1.125),float2(sign(v.vertex.x)*abs(v.coach.y)*1.125,v.coach.y*2.62));
            liveCaster(v.vertex);
            output o;
            TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
            return o;
        }
        float4 frag(output i):SV_Target { SHADOW_CASTER_FRAGMENT(i) }
        ENDCG
    }
}
}
