Shader "Haven/StreetModel" {
Properties {
    _BaseMap ("Albedo", 2D)="white"{}
    _SurfaceMap ("Normal XY, roughness, metal", 2D)="white"{}
    _Masonry ("Brick detail", 2D)="gray"{}
    _Render ("Wall detail", 2D)="gray"{}
    _Kind ("Vehicle, resident, building", Float)=0
    _Height ("Height", Float)=1
    _Stride ("Step, lift phase, moving, stride length", Vector)=(0,0,0,0)
    _Arms ("Swing by side", Vector)=(1,1,0,0)
    _Studio ("Portrait", Float)=0
}
SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry" }
    CGINCLUDE
    #include "UnityCG.cginc"
    #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
    #include "StreetBuffers.cginc"
    StructuredBuffer<uint> _StreetVisible;
    int _StreetOffset;
    static float4 actorStride;
    void SetupStreetInstance(){
        StreetInstance item=_StreetInputs[_StreetVisible[_StreetOffset+unity_InstanceID]];
        actorStride=item.extent;
        unity_ObjectToWorld=item.world;
        unity_WorldToObject=item.inverseWorld;
    }
    #endif
    float4 _Stride, _Arms;
    float _Height, _Kind, _Studio;

    // The source figures stand at rest. Bend the forward knee on the
    // recovery step, with a planted sole on the opposite side.
    void pose(inout float4 posLocal, inout float3 normal){
        float4 stride=_Stride;
        #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
        stride=(_Kind>.5 && _Kind<1.5)?actorStride:float4(0,0,0,0);
        #endif
        if(stride.z<.5)return;
        float y=posLocal.y/_Height;
        float side=clamp(posLocal.x/(_Height*.026),-1,1);
        float leg=1-smoothstep(.06,.54,y);
        float swing=side*stride.x;
        float lift=max(0,-side*stride.y);
        float knee=saturate(1-abs(y-.27)*4.4);
        float shoulder=smoothstep(.52,.81,y)*(1-smoothstep(.83,.97,y));
        float arm=smoothstep(.088,.136,abs(posLocal.x)/_Height)*(1-smoothstep(.39,.81,y));
        arm*=posLocal.x>0?_Arms.x:_Arms.y;
        leg*=1-arm;
        posLocal.z+=stride.w*(leg*swing+.31*knee*lift-.57*arm*swing-.09*shoulder*swing);
        posLocal.y+=_Height*(.046*lift*leg+.014*arm*swing*swing+.012*stride.y*stride.y*(1-leg));
        posLocal.x+=_Height*(.011*stride.y*(1-leg)-.023*side*leg);
        float angle=.35*swing*(leg-arm);
        normal.yz=normalize(float3(normal.y-angle*normal.z,normal.z+angle*normal.y,.0001)).xy*length(normal.yz);
    }
    ENDCG
    Pass {
        Tags { "LightMode"="ForwardBase" }
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
        #pragma multi_compile_instancing
        #pragma target 4.5 PROCEDURAL_INSTANCING_ON
        #pragma instancing_options procedural:SetupStreetInstance
        #pragma multi_compile_local_fragment _ HAVEN_FOLLOW
        #include "AutoLight.cginc"
        #include "Harbor.cginc"
        #include "Follow.cginc"
        #include "StreetReflection.cginc"
        sampler2D _BaseMap, _SurfaceMap, _Masonry, _Render;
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
            pose(v.vertex,v.normal);
            v2f o;
            o.pos=UnityObjectToClipPos(v.vertex);
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            o.uv=v.texcoord.xy;
            o.height=v.vertex.y;
            o.proxy=v.color;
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
            UNITY_BRANCH if(_Kind<-.5){
                half3 face=normalize(i.n);
                half sky=saturate(.51+face.y*.48+face.x*.055-face.z*.05);
                half3 ambient=lerp(half3(.43,.48,.55),half3(.716,.807,.88),sky)*lerp(.86,1,saturate(i.wp.y*.32+.4*face.y));
                half sun=saturate(dot(face,_WorldSpaceLightPos0.xyz))*SHADOW_ATTENUATION(i);
                half3 lit=ambient*lerp(half3(1,1,1),half3(.81,.67,.72),_Dusk)+lerp(half3(.58,.49,.37),half3(.86,.38,.16),_Dusk)*sun;
                half3 color=i.proxy.rgb*lerp(lit,ambient*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);
                color+=i.proxy.a*half3(1,.72,.36)*(_Night+_Dusk*.19);
                return half4(haze(planning(color,i.wp),i.wp),1);
            }
            half3 base=tex2D(_BaseMap,i.uv).rgb;
            half4 packed=tex2D(_SurfaceMap,i.uv);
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
            bool car=_Kind<.5;
            bool wall=_Kind>1.5;
            if(car){
                shine=max(.36h,shine);
                // Preserve the pigment under the clear coat.
                color*=.92h;
                metal*=.58h;
                half tail=saturate((base.r-max(base.b,base.g)-.36h)*5)*saturate(abs(i.n.z)*4-2.7h);
                color+=night*tail*half3(.68,.04,.014);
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
            color*=lerp(.69h,1,saturate(i.height/(wall?1.45:.28)));
            if(_Studio>.5)return half4(color,1);
            return half4(haze(planning(color,i.wp),i.wp),1);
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
        #pragma target 4.5 PROCEDURAL_INSTANCING_ON
        #pragma instancing_options procedural:SetupStreetInstance
        struct output { V2F_SHADOW_CASTER; };
        output vert(appdata_full v){
            UNITY_SETUP_INSTANCE_ID(v);
            pose(v.vertex,v.normal);
            output o;
            TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
            return o;
        }
        float4 frag(output i):SV_Target { SHADOW_CASTER_FRAGMENT(i) }
        ENDCG
    }
}
}
