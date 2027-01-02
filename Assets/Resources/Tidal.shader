Shader "Haven/Tidal" {
Properties { _Mirror ("Reflections", 2D) = "white" {} _Coast ("Depth", 2D) = "white" {} _Excavation ("Dry cuts", 2D) = "black" {} }
SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
    Pass {
        Tags { "LightMode"="ForwardBase" }
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_local _ UNCUT_WATER
        #pragma multi_compile_local _ MAPPED_WATER HAVEN_GRID
        #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "Harbor.cginc"
        struct v2f { float4 pos:SV_POSITION; float3 wp:TEXCOORD0; float4 screen:TEXCOORD1; SHADOW_COORDS(2) };
        float _Cinema;
        float4 _LiveWave,_LiveCurrent;
        float4x4 _MirrorVP;
        v2f vert(appdata_base v){
            v2f o;
            v.vertex.y+=_LiveConditions.z;
            #if defined(MAPPED_WATER)
                v.vertex.xyz-=mul((float3x3)unity_WorldToObject,float3(0,_TerrainDatum,0));
            #endif
            o.pos=UnityObjectToClipPos(v.vertex);
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            float4 q=mul(_MirrorVP,float4(o.wp,1));
            o.screen=float4(.5*(q.xy+q.w),0,q.w);
            TRANSFER_SHADOW(o)
            return o;
        }
        sampler2D _Coast,_Mirror,_Excavation;
        float _Reflect;
        float hash(float2 p){
            float3 v=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
            v+=dot(v,v.yzx+33.33);
            return frac((v.x+v.y)*v.z);
        }
        float wave(float2 p){
            float2 cell=floor(p),f=frac(p);
            f=f*f*(3.-2.*f);
            return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                        lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
        }
        #include "ParisCut.cginc"
        half4 frag(v2f i):SV_Target{
            // The estuary quad extends under the whole city. Let the GPU
            // reject covered water before shading waves on regular maps.
            #if !defined(HAVEN_GRID)
            ParisGround(i.wp);
            #endif
            #if !defined(UNCUT_WATER)
            float2 cutUV=(i.wp.xz+8)/(_Lots*16);
            if(all(cutUV>=0)&&all(cutUV<1))clip(.5-tex2D(_Excavation,cutUV).r);
            #endif
            #if defined(MAPPED_WATER)
            // Keep the water and the retaining wall on the same filtered contour.
            // Depth here measures horizontal distance from the waterline in metres.
            float2 p=i.wp.xz;
            float2 uv=(p+8)/(_Lots*16);
            float d=(tex2D(_Coast,uv).r*255-32)/4.5;
            float edge=max(abs(uv.x-.5),abs(uv.y-.5));
            d=lerp(max(0,d),48,smoothstep(.499,.501,edge));
            float bank=smoothstep(.08,2.7,d);
            float t=_Time.y;
            float waveStrength=saturate(_LiveWave.z*.58)*smoothstep(2,24,d);
            if(_LiveWave.w>0){
                t=_LiveCurrent.w;
                p-=_LiveCurrent.xy*t*smoothstep(1,18,d)*.3;
            }
            float2 flow=float2(dot(p,float2(.92,-.392)),dot(p,float2(.392,.92)));
            float footprint=max(length(ddx(p)),length(ddy(p)));
            float fine=1-smoothstep(.14,.86,footprint);
            float mid=1-smoothstep(.62,3.25,footprint);
            float swell=wave(flow*.046+float2(t*.04,t*.025))*2-1;
            float period=max(1.0,_LiveWave.w);
            float phase=dot(p,_LiveWave.xy)/max(3,1.56*period*period)-t/period;
            swell+=waveStrength*sin(6.283185*phase)*(.7+.35*saturate(_LiveCurrent.z));
            flow+=_LiveWave.xy*t*min(.15,_LiveWave.z*.12);
            // Neighbouring water pixels have similar footprints. Skip whole
            // noise octaves once their analytic filter reaches zero.
            float a=0,b=0,c=0;
            UNITY_BRANCH if(mid>0)
                a=(wave(flow*float2(.159,.474)+float2(swell*.52,t*.16))*2-1)*mid;
            UNITY_BRANCH if(fine>0){
                b=(wave(flow*float2(.36,1.12)+float2(-t*.12,swell*.45+t*.27))*2-1)*fine;
                c=(wave(p*float2(1.32,.58)+float2(a*.66,t*.37))*2-1)*fine;
            }
            float2 slope=float2(.49*a+.27*c,.22*swell+.64*b+.35*a);
            float3 eye=normalize(_WorldSpaceCameraPos.xyz-i.wp);
            float3 normal=normalize(float3(slope.x*.109,1,slope.y*.093));
            float rim=1-saturate(dot(eye,normal));
            float fresnel=rim*rim;
            float3 reflected=reflect(-eye,normal);
            half shade=SHADOW_ATTENUATION(i);
            float3 body=lerp(float3(.156,.639,.569),float3(.058,.401,.487),smoothstep(2,38,d));
            body+=float3(.63,.85,1)*(.028*swell+.028*a+.018*b+.012*c);
            body*=lerp(float3(1,1,1),float3(.21,.30,.45),_Night);
            body*=.67+.33*shade;
            float3 light=_Horizon*float3(.66,.79,.88);
            UNITY_BRANCH if(_Reflect>0){
                float2 screen=i.screen.xy/max(i.screen.w,.001);
                float2 distortion=(slope+float2(c*.19,b*.21))*float2(.0035,.0095)*(.37+.63*bank);
                float3 mirror=tex2D(_Mirror,saturate(screen+distortion)).rgb;
                light=lerp(light,mirror*float3(.84,.90,.94),_Reflect);
            }
            float3 col=lerp(body,light,.18+.49*fresnel);
            // A shaded contact band under masonry replaces the stylized surf.
            col*=lerp(float3(.63,.71,.74),float3(1,1,1),bank);
            float sun=pow(saturate(dot(reflected,_WorldSpaceLightPos0.xyz)),92);
            float glint=smoothstep(.87,1.34,a+.52*b+.29*swell);
            col+=(float3(1,.91,.76)*sun*.24+glint*float3(.64,.94,.97)*.68)*shade*(1-_Night)*bank;
            return half4(haze(planning(col,i.wp),i.wp),1);
            #else
            float d=tex2D(_Coast,((i.wp.xz/16+32)*2+.5)/((_Lots+64)*2+1)).r*11-2;
            float t=_Time.y;
            float2 p=i.wp.xz;
            float2 rip=p*float2(.39,.92);
            float f=wave(p*.085+float2(t*.11,t*.06))*2-1;
            float a=wave(rip*.46+float2(f,t*.44))*2-1;
            float b=wave(rip*.84+float2(-t*.29,f*1.24))*2-1;
            float v=wave(rip*1.46+float2(t*.24,a+t*.49))*2-1;
            float2 ripple=float2(b+f*.6,a+v*.6);
            float3 view=normalize(_WorldSpaceCameraPos-i.wp);
            float fresnel=pow(1-saturate(view.y),2);
            half shadow=SHADOW_ATTENUATION(i);
            float3 col=lerp(float3(.30,.53,.48),float3(.098,.348,.387),saturate(d*.44));
            col=lerp(col,float3(.059,.232,.315),saturate((d-1.5)*.15));
            col=lerp(col,lerp(float3(.283,.438,.398),float3(.092,.233,.271),saturate(d*.24)),_CoastalLight*.67);
            col+=.023*f + .023*(a+b)+.017*v;
            col*=lerp(float3(1,1,1),float3(.13,.27,.42),_Night);
            col*=.64+.36*shadow;
            float3 light=_Horizon;
            UNITY_BRANCH if(_Reflect>0){
                float3 reflectColor=tex2D(_Mirror,i.screen.xy/max(i.screen.w,.001)+ripple*float2(.002,.005)).rgb;
                UNITY_BRANCH if(_Cinema>.5){
                    float2 uv=i.screen.xy/max(i.screen.w,.001)+ripple*float2(.002,.005);
                    float2 spread=float2(.0007,.0026)*(1.2-.7*fresnel);
                    reflectColor=.5*reflectColor+.25*(tex2D(_Mirror,uv+spread).rgb+tex2D(_Mirror,uv-spread).rgb);
                    float3 n=normalize(float3(ripple.x*.066,1,ripple.y*.062));
                    float highlight=pow(saturate(dot(reflect(-view,n),_WorldSpaceLightPos0.xyz)),164.);
                    reflectColor+=highlight*shadow*(1-_Night)*float3(.84,.74,.55);
                }
                light=lerp(light,reflectColor,_Reflect);
            }
            col=lerp(col,light,.21+.43*fresnel);
            float foam=1-smoothstep(.05,.18,abs(d-.098-f*.018-a*.026));
            float glint=smoothstep(1.19,1.91,a+b+v)*.54;
            col+= (foam*(.12+.08*a)+glint*.53*shadow)*float3(.82,.96,1)*(1-.78*_Night);
            col=planning(coastalGrade(col),i.wp);
            return half4(haze(col,i.wp),1);
            #endif
        }
        ENDCG
    }
    // The camera depth texture is used by the city contact shadows. Give it
    // the flat river surface instead of sampling scattered geometry below it.
    Pass {
        Tags { "LightMode"="ShadowCaster" }
        CGPROGRAM
        #pragma target 3.5
        float _TerrainDatum;
        #pragma vertex vertDepth
        #pragma fragment fragDepth
        #pragma multi_compile_shadowcaster
        #pragma multi_compile_local _ MAPPED_WATER
        #include "UnityCG.cginc"
        struct depthOut { V2F_SHADOW_CASTER; };
        depthOut vertDepth(appdata_base v){
            depthOut o;
            v.vertex.xyz-=mul((float3x3)unity_WorldToObject,float3(0,_TerrainDatum,0));
            TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
            return o;
        }
        float4 fragDepth(depthOut i):SV_Target{
            #if !defined(MAPPED_WATER)
                clip(-1);
            #endif
            SHADOW_CASTER_FRAGMENT(i)
        }
        ENDCG
    }
}
}
