Shader "Haven/Maritime Sky" {
SubShader {
    Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
    Cull Off ZWrite Off Fog { Mode Off }
    Pass {
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma target 3.5
        #include "UnityCG.cginc"
        float3 _Horizon, _HarborSun;
        half _Night,_Dusk,_AO;
        float4 _CityWeather,_LiveClouds,_LiveDrift;
        struct v2f {float4 pos:SV_POSITION; float3 dir:TEXCOORD0;};
        v2f vert(appdata_base v){
            v2f o;
            o.pos=UnityObjectToClipPos(v.vertex);
            o.dir=v.vertex.xyz;
            return o;
        }
        float seed(float2 p){
            float3 x=frac(p.xyx*float3(.1031,.1030,.0973));
            x+=dot(x,x.yzx+33.33);
            return frac((x.x+x.y)*x.z);
        }
        float vapor(float2 p){
            float2 i=floor(p),u=frac(p);
            u=u*u*(3-2*u);
            return lerp(lerp(seed(i),seed(i+float2(1,0)),u.x),
                        lerp(seed(i+float2(0,1)),seed(i+1),u.x),u.y);
        }
        half4 frag(v2f i):SV_Target {
            float3 dir=normalize(i.dir);
            float h=saturate(dir.y);
            half3 zenith=lerp(half3(.185,.422,.705),half3(.28,.37,.61),_Dusk);
            zenith=lerp(zenith,half3(.027,.048,.124),_Night);
            half3 sky=lerp(_Horizon,zenith,saturate(sqrt(h)*1.12));
            float alignment=saturate(dot(dir,_HarborSun));
            half3 glow=lerp(half3(1,.94,.82),half3(1,.65,.27),_Dusk)*(1-_Night);
            sky+=glow*(_LiveClouds.w>0 ? .14+.86*(_LiveClouds.w-1) : 1)*(.21*pow(alignment,13)+.37*pow(alignment,240)+.72*smoothstep(.99990,.99995,alignment));
            UNITY_BRANCH if((_AO>.5 || _LiveClouds.w>0) && h>.025){
                // Parallax on the low bank, slower high cirrus. Work only
                // on uncovered sky pixels using the existing cloud field.
                float2 ray=dir.xz/(h+.045)*float2(.96,1.51);
                float2 p=ray+_Time.y*float2(.004,.002);
                float2 drift=_LiveDrift.xy*(1+min(1,_LiveDrift.z/70)*.23)*.00029;
                if(_LiveClouds.w>0)p=ray-drift*_LiveDrift.w;
                p+=_WorldSpaceCameraPos.xz*float2(.00079,.00122);
                float a=vapor(p);
                float b=vapor(p*3.27+float2(2.14,3.61));
                float high=vapor(ray*float2(1.4,5.3)+(p-ray)*.32);
                float fold=vapor(p*9.1+float2(b,-a)*.72);
                float body=a*.58+b*.29+fold*.13;
                float cover=smoothstep(.47,.72,body+_CityWeather.y*.18)*smoothstep(.025,.17,h);
                float veil=.29*smoothstep(.61,.9,high)*smoothstep(.045,.19,h);
                if(_LiveClouds.w>0){
                    float3 layers=smoothstep(.87,1.15,float3(.68*a+.32*b,b,high)+_LiveClouds.xyz);
                    cover=(1-(1-layers.x)*(1-.8*layers.y))*smoothstep(.025,.17,h);
                    veil=.48*layers.z*smoothstep(.025,.17,h);
                }
                half3 cloud=lerp(half3(.98,.99,1),half3(.99,.69,.58),_Dusk);
                cloud=lerp(cloud,half3(.16,.20,.30),_Night);
                sky=lerp(sky,cloud,veil);
                // The sun-facing edge and thick base have different temperatures.
                half edge=1-abs(cover*2-1);
                half density=saturate(body*1.55-.49);
                cloud*=lerp(half3(.65,.71,.82),half3(1,.995,.99),
                            saturate(.31+.46*b+.28*fold+edge*.38-.35*density));
                sky=lerp(sky,cloud,cover*.89)+glow*(edge*.16*alignment*alignment);
            }
            half cloud=_CityWeather.y;
            UNITY_BRANCH if(cloud>.001)
                sky=lerp(sky,_Horizon*(.96-.27*h+.045*vapor(dir.xz*5+_Time.y*.013)),cloud*(_LiveClouds.w>0?.52:.74));
            sky+=half3(.112,.054,.018)*_Night*pow(1-h,6);
            return half4(sky,1);
        }
        ENDCG
    }
}
}
