Shader "Haven/StreetModel" {
Properties {
    _BaseMap ("Albedo", 2D)="white"{}
    _SurfaceMap ("Normal XY, roughness, metal", 2D)="white"{}
    _Masonry ("Brick detail", 2D)="gray"{}
    _Render ("Wall detail", 2D)="gray"{}
    _Kind ("Vehicle, resident, building", Float)=0
    _Height ("Height", Float)=1
    _HalfTrack ("Front axle half width", Float)=0.8
    _KitLayer ("Fleet atlas", Float)=0
    _Delivery ("Delivery paint", Float)=0
    _Stride ("Step, lift phase, moving, stride length", Vector)=(0,0,0,0)
    _Bones ("Joint palette",2D)="black"{}
    _ActorMotion ("Actor motion",Vector)=(0,0,0,0)
    [HideInInspector] _Src ("Source",Float)=1
    [HideInInspector] _Dst ("Destination",Float)=0
    _Studio ("Portrait", Float)=0
}
SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry" }
    CGINCLUDE
// Upgrade NOTE: excluded shader from OpenGL ES 2.0 because it uses non-square matrices
#pragma exclude_renderers gles
    #include "UnityCG.cginc"
    #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
    #include "StreetBuffers.cginc"
    StructuredBuffer<uint> _StreetVisible;
    int _StreetOffset;
    static float4 actorStride;
    static float actorModel;
    void SetupStreetInstance(){
        StreetInstance item=_StreetInputs[_StreetVisible[_StreetOffset+unity_InstanceID]];
        actorStride=item.extent;
        actorModel=item.center.w;
        unity_ObjectToWorld=item.world;
        unity_WorldToObject=item.inverseWorld;
    }
    #endif
    float4 _Stride;
    float _Height, _Kind, _Studio, _Delivery, _KitLayer, _HalfTrack;
    UNITY_DECLARE_TEX2DARRAY(_CityKits);
    UNITY_DECLARE_TEX2DARRAY(_KitDetails);
    half _HasKitDetails;

    #if defined(HAVEN_RIG) || defined(HAVEN_CAR)
    sampler2D _Bones;
    #ifndef UNITY_PROCEDURAL_INSTANCING_ENABLED
    UNITY_INSTANCING_BUFFER_START(StreetMotion)
        UNITY_DEFINE_INSTANCED_PROP(float4,_ActorMotion)
    UNITY_INSTANCING_BUFFER_END(StreetMotion)
    #endif
    float3x4 jointRows(float bone,float frame){
        float u=(3*bone+.5)/64;
        return float3x4(tex2Dlod(_Bones,float4(u,frame,0,0)),
                        tex2Dlod(_Bones,float4(u+1./64,frame,0,0)),
                        tex2Dlod(_Bones,float4(u+2./64,frame,0,0)));
    }
    // Both the color and shadow passes use the same bone transforms.
    float2 pose(inout appdata_full v){
        #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
        float4 state=actorStride;
        #else
        float4 state=UNITY_ACCESS_INSTANCED_PROP(StreetMotion,_ActorMotion);
        if(_Stride.z>0)state=_Stride;
        #endif
        float4 part=v.texcoord1;
        #ifdef HAVEN_RIG
        // The rig's neutral mesh faces +Z. Fold the thigh forward and
        // keep the shins vertical, with the hips just above the bench.
        UNITY_BRANCH if(state.w==-2){
            float height=max(_Height,1.0);
            float knee=.267*height,hip=.506*height;
            float y=v.vertex.y;
            float thigh=saturate((y-knee)/(hip-knee));
            float body=smoothstep(hip-.05*height,hip,y);
            float leg=1-smoothstep(knee-.04*height,knee+.025*height,y);
            float fold=1-body-leg;
            float z=v.vertex.z;
            v.vertex.y=leg*(y+.46-knee)+fold*(.472-.62*z)+body*(y+.48-hip);
            v.vertex.z=z*(1-.65*fold)+(1-thigh)*(hip-knee);
        }
        else if(state.w==-3){
            float h=v.vertex.y/max(_Height,1.0);
            float a=state.x*smoothstep(.68,.88,h);
            float2x2 twist=float2x2(1-.5*a*a,a,-a,1-.5*a*a);
            v.vertex.xz=mul(twist,v.vertex.xz);
            v.normal.xz=mul(twist,v.normal.xz);
            v.tangent.xz=mul(twist,v.tangent.xz);
            v.vertex.x+=state.y*smoothstep(.06,.58,h);
        }
        else if(state.z>0){
            float3x4 skin=jointRows(part.x,state.x);
            UNITY_BRANCH if(part.z>0)skin=lerp(skin,jointRows(part.y,state.x),part.z);
            v.vertex.xyz=mul(skin,v.vertex);
            v.normal=normalize(mul((float3x3)skin,v.normal));
            v.tangent.xyz=normalize(mul((float3x3)skin,v.tangent.xyz));
        }
        #else
        // Parked placements carry bounding extents in this stream (w=0).
        if(state.w<0){
            if(part.x>0){
                float2x2 spin=float2x2(state.x,-state.y,state.y,state.x);
                v.vertex.yz=part.xy+mul(spin,v.vertex.yz-part.xy);
                v.normal.yz=mul(spin,v.normal.yz);
                v.tangent.yz=mul(spin,v.tangent.yz);
                // Steer each front wheel about its own kingpin, after rolling.
                if(part.y>0 && abs(state.w+1)>.0005){
                    float s,c;
                    sincos(state.w+1,s,c);
                    float2x2 steer=float2x2(c,s,-s,c);
                    float2 center=float2(sign(v.vertex.x)*(_KitLayer>.5?abs(part.z):_HalfTrack),part.y);
                    v.vertex.xz=center+mul(steer,v.vertex.xz-center);
                    v.normal.xz=mul(steer,v.normal.xz);
                    v.tangent.xz=mul(steer,v.tangent.xz);
                }
            }
            return float2(1,state.z);
        }
        #endif
        return 0;
    }
    #else
    float2 pose(inout appdata_full v){return 0;}
    #endif
    ENDCG
    Pass {
        Tags { "LightMode"="ForwardBase" }
        Blend [_Src] [_Dst]
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ HAVEN_RIG HAVEN_CAR HAVEN_PROXY
        #pragma target 4.5 PROCEDURAL_INSTANCING_ON
        #pragma instancing_options procedural:SetupStreetInstance
        #pragma multi_compile_local_fragment _ HAVEN_FOLLOW
        #include "AutoLight.cginc"
        #include "Harbor.cginc"
        #include "Follow.cginc"
        #include "StreetReflection.cginc"
        sampler2D _BaseMap, _SurfaceMap, _Masonry, _Render;
        #ifdef HAVEN_PROXY
        half4 _ProxyPalette[48];
        #endif
        struct v2f {
            float4 pos:SV_POSITION;
            float3 wp:TEXCOORD0;
            float2 uv:TEXCOORD1;
            half3 n:TEXCOORD2;
            half4 t:TEXCOORD3;
            SHADOW_COORDS(4)
            float height:TEXCOORD5;
            nointerpolation half lot:TEXCOORD6;
            half4 proxy:TEXCOORD7;
        };
        v2f vert(appdata_full v){
            UNITY_SETUP_INSTANCE_ID(v);
            float2 motion=pose(v);
            v2f o;
            o.pos=UnityObjectToClipPos(v.vertex);
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            o.uv=v.texcoord.xy;
            o.height=v.vertex.y;
            #ifdef HAVEN_PROXY
            o.proxy=v.color;
            #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
            // Tags 32/64/96 select per-instance colours. Keep the glass
            // (3) and actual lamp intensities (170/235) untouched.
            if(v.color.a>.1 && v.color.a<.4){
                int tag=(int)round(v.color.a*(255.0/32.0));
                o.proxy=_ProxyPalette[clamp((int)actorModel*3+tag-1,0,47)];
            }
            #endif
            #elif defined(HAVEN_CAR)
            o.proxy=half4(v.texcoord1.zw,min(0,v.texcoord1.x),motion.x+motion.y);
            #else
            o.proxy=v.color;
            #endif
            // Stable palette across both LODs, including the indirect path.
            float2 cell=floor(unity_ObjectToWorld._m03_m23/16+.5);
            o.lot=frac(dot(cell,float2(.75487767,.56984029)));
            o.n=UnityObjectToWorldNormal(v.normal);
            o.t=half4(UnityObjectToWorldDir(v.tangent.xyz),v.tangent.w*unity_WorldTransformParams.w);
            TRANSFER_SHADOW(o)
            return o;
        }
        half4 frag(v2f i):SV_Target {
            if(_Studio<.5)FollowCutout(i.wp,i.pos.xy);
            #ifdef HAVEN_PROXY
            {
                half3 face=normalize(i.n);
                half sky=saturate(.51+face.y*.48+face.x*.055-face.z*.05);
                half3 ambient=lerp(half3(.43,.48,.55),half3(.716,.807,.88),sky)*lerp(.86,1,saturate(i.wp.y*.32+.4*face.y));
                half sun=saturate(dot(face,_WorldSpaceLightPos0.xyz))*SHADOW_ATTENUATION(i);
                half3 lit=ambient*lerp(half3(1,1,1),half3(.81,.67,.72),_Dusk)+lerp(half3(.58,.49,.37),half3(.86,.38,.16),_Dusk)*sun;
                half3 color=i.proxy.rgb*lerp(lit,ambient*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);
                color+=i.proxy.a*half3(1,.72,.36)*(_Night+_Dusk*.19);
                return half4(haze(planning(coastalGrade(color),i.wp),i.wp),1);
            }
            #else
            half3 base=tex2D(_BaseMap,i.uv).rgb;
            #ifdef HAVEN_CAR
            // A fixed livery per delivery model, consistent on both meshes.
            // Keep lights, tyres and dark glazing clear.
            if(_Delivery>.5 && _Studio<.5){
                half h=i.height/_Height;
                half white=smoothstep(.48h,.78h,min(base.r,min(base.g,base.b)));
                half paint=white*saturate(1-abs(i.n.y)*3);
                half band=1-smoothstep(.041h,.051h,abs(h-.49h));
                half pin=1-smoothstep(.008h,.016h,abs(h-.56h));
                half3 ink=_Delivery<1.5?half3(.05,.36,.36):half3(.09,.24,.44);
                base=lerp(base,base*(ink*band+half3(.91,.55,.15)*pin),paint*saturate(band+pin));
            }
            #endif
            half4 packed=tex2D(_SurfaceMap,i.uv);
            #ifdef HAVEN_CAR
            UNITY_BRANCH if(_KitLayer>.5){
                half4 kit=UNITY_SAMPLE_TEX2DARRAY(_CityKits,float3(i.uv,_KitLayer-1));
                base=kit.rgb;
                i.proxy.y*=saturate(kit.a*3);
                packed=half4(.5,.5,.32,.17);
                if(_HasKitDetails>.5){
                    half4 detail=UNITY_SAMPLE_TEX2DARRAY(_KitDetails,float3(i.uv,_KitLayer-1));
                    packed=half4(detail.ra,1-detail.g,detail.b);
                }
            }
            #endif
            half2 xy=(packed.rg*2-1)*.82h;
            half3 n=normalize(i.n*sqrt(saturate(1-dot(xy,xy)))+i.t.xyz*xy.x+cross(i.n,i.t.xyz)*i.t.w*xy.y);
            half3 view=normalize(_WorldSpaceCameraPos.xyz-i.wp);
            half3 sunDir=_Studio>.5?normalize(half3(-.45,.74,-.56)):_WorldSpaceLightPos0.xyz;
            half light=saturate(dot(n,sunDir))*(_Studio>.5?1:SHADOW_ATTENUATION(i));
            half night=_Studio>.5?0:_Night;
            half dusk=_Studio>.5?0:_Dusk;
            half ambient=saturate(.54h+.46h*n.y);
            half3 sky=lerp(half3(.32,.31,.30),half3(.79,.85,.94),ambient);
            half3 direct=lerp(half3(.57,.51,.435),half3(.81,.39,.16),dusk)*light;
            half3 lit=lerp(sky+direct,sky*half3(.22,.32,.50)+.08*light,night);
            half3 color=base*lit;
            half rough=clamp(packed.b,.15h,1);
            half metal=packed.a;
            half3 ray=reflect(-view,n);
            half fresnel=pow(1-saturate(dot(view,n)),4);
            half shine=1-rough;
            #if defined(HAVEN_CAR)
            const bool car=true,wall=false;
            #elif defined(HAVEN_RIG)
            const bool car=false,wall=false;
            #else
            const bool car=false,wall=true;
            #endif
            if(car){
                shine=max(.36h,shine);
                // Preserve the pigment under the clear coat.
                color*=.92h;
                metal*=.58h;
                if(i.proxy.z<0){
                    half3 seat=-i.proxy.z*half3(.81,.88,.94)*lit;
                    return half4(haze(planning(seat,i.wp),i.wp),1);
                }
            }
            half spec=pow(saturate(dot(sunDir,ray)),lerp(8,184,shine*shine));
            half3 response=lerp(half3(.052,.052,.052),base,metal);
            color+=spec*light*(.1h+shine*1.9h)*(.2h+response)*(1-night);
            if(car || wall){
                half3 reflection=streetReflection(ray,i.height,.025h+.17h*rough);
                color+=reflection*(response+.44h*fresnel)*shine*(1-.82h*night);
                if(wall){
                    // World-scale grain restores mortar and render detail even
                    // where the source atlas spans a whole apartment facade.
                    float2 meters=float2(abs(i.n.x)>abs(i.n.z)?i.wp.z:i.wp.x,i.wp.y);
                    half brick=smoothstep(.05h,.145h,base.r-base.b)*smoothstep(.015h,.11h,base.r-base.g);
                    half mortar=tex2D(_Masonry,meters/1.23).r;
                    half concrete=tex2D(_Render,meters/3.3).g;
                    half textureWeight=saturate(rough*1.7h)*saturate(1-abs(i.n.y))*smoothstep(.18h,.42h,base.r);
                    color*=lerp(1,lerp(.55h+.89h*concrete,.33h+1.16h*mortar,brick),textureWeight);
                    half window=saturate((.54h-rough)*5)*saturate((.5h-base.r)*4);
                    half3 plaster=lerp(half3(.84,.89,.97),half3(1,.916,.79),i.lot);
                    half neutral=saturate(1-3*(max(base.r,max(base.g,base.b))-min(base.r,min(base.g,base.b))));
                    color*=lerp(half3(1,1,1),plaster,neutral*textureWeight);
                    // Use the same lot seed at both detail levels. Vary
                    // sun-bleached clay and slate on pitched roofs only.
                    half roof=smoothstep(.33h,.73h,i.n.y)*smoothstep(2,4,i.height)*brick;
                    half slate=smoothstep(.53h,.76h,i.lot);
                    half3 stone=dot(color,half3(.30,.59,.11))*half3(.71,.78,.84);
                    color=lerp(color,lerp(color*(.69h+.47h*i.lot),stone,slate),roof);
                    color*=1-.19h*(1-smoothstep(.03h,1.32h,i.height))*textureWeight;
                    // Cool glass on towers picks up the sky between floors.
                    half tower=smoothstep(20,33,_Height)*saturate(1-abs(i.n.y)*4);
                    half blue=smoothstep(.015h,.105h,base.b-base.r);
                    color*=lerp(half3(1,1,1),lerp(half3(.75,.92,1.07),half3(1.03,1,.9),i.lot),tower*blue);
                    // Warm living rooms and occasional cooler work lights.
                    // Skip the occupancy hash completely in daylight.
                    UNITY_BRANCH if(night>0){
                        float3 unit=floor(i.wp/float3(2.8,3.2,2.8));
                        float3 rnd=frac(unit*float3(.1031,.1030,.0973));
                        rnd+=dot(rnd,rnd.yzx+33.33);
                        half room=frac((rnd.x+rnd.y)*rnd.z);
                        half3 lamp=lerp(half3(.91,.55,.255),half3(.53,.68,.81),smoothstep(.80,.97,room));
                        float2 panes=meters/float2(2.8,3.2);
                        float2 cell=abs(frac(panes)-.5);
                        float2 filterWidth=clamp(fwidth(panes)*.5,.012,.26);
                        float2 mask=1-smoothstep(float2(.36,.32)-filterWidth,float2(.36,.32)+filterWidth,cell);
                        half office=tower*blue*mask.x*mask.y*smoothstep(2,5,i.height);
                        window=max(window,office*.74h);
                        color+=lamp*window*night*smoothstep(.44,.54,room)*(.71+.3*i.lot);
                    }
                }
            }
            half alpha=1;
            if(car){
                // Blend tinted panes over the cabin. Coverage grows at
                // grazing angles, where the reflected skyline dominates.
                if(i.proxy.x>0){
                    half3 glass=streetReflection(ray,i.height,.017h)*half3(.57,.71,.82)*(1-.78h*night);
                    alpha=.42h+.46h*fresnel;
                    color=glass+spec*light*(1-night)*.65h;
                }else if(i.proxy.w>.5h){
                    half front=smoothstep(.4h,.91h,i.proxy.y);
                    half redLens=smoothstep(.05h,.22h,base.r-max(base.g,base.b));
                    half rear=smoothstep(.21h,.8h,-i.proxy.y)*(.18h+.82h*redLens);
                    half beam=max(night,dusk*.75h);
                    color+=half3(1,.969,.84)*front*(.11h+.96h*beam);
                    color+=half3(1,.045,.008)*rear*(.51h*beam+.94h*(i.proxy.w-1));
                }
            }
            color*=lerp(.69h,1,saturate(i.height/(wall?1.45:.28)));
            if(_Studio>.5)return half4(color,alpha);
            return half4(haze(planning(coastalGrade(color),i.wp),i.wp),alpha);
            #endif
        }
        ENDCG
    }
    Pass {
        Tags { "LightMode"="ShadowCaster" }
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_shadowcaster
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ HAVEN_RIG HAVEN_CAR
        #pragma target 4.5 PROCEDURAL_INSTANCING_ON
        #pragma instancing_options procedural:SetupStreetInstance
        struct output { V2F_SHADOW_CASTER; };
        output vert(appdata_full v){
            UNITY_SETUP_INSTANCE_ID(v);
            pose(v);
            output o;
            TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
            return o;
        }
        float4 frag(output i):SV_Target { SHADOW_CASTER_FRAGMENT(i) }
        ENDCG
    }
}
}
