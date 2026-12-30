Shader "Haven/SeineFleet"
{
    SubShader
    {
        Tags { "Queue"="Geometry+15" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Harbor.cginc"
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; half4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:COLOR; };
            float _Waterline;
            Output vert(Input i){
                Output o;
                o.world=mul(unity_ObjectToWorld,i.vertex).xyz;
                o.pos=UnityWorldToClipPos(o.world);
                // The road decks in the regional mesh clear the water by only
                // 1.6 m. Fit the vessel's depth below them without flattening
                // its visible silhouette or moving the camera.
                float3 ray=o.world-_WorldSpaceCameraPos;
                if(ray.y<-.05){
                    float3 p=o.world+ray*(.79*(o.world.y-_Waterline)/-ray.y);
                    float4 deck=UnityWorldToClipPos(p);
                    o.pos.z=deck.z*o.pos.w/max(.01,deck.w);
                }
                o.color=i.color;
                o.normal=UnityObjectToWorldNormal(i.normal);
                return o;
            }
            half4 frag(Output i):SV_Target{
                half3 n=normalize(i.normal);
                half3 eye=normalize(_WorldSpaceCameraPos-i.world);
                half3 color=i.color.rgb;
                half sun=saturate(dot(n,_HarborSun));
                half3 ambient=half3(.56,.60,.66)+.128*n.y;
                half3 result=color*lerp(ambient+_Daylight*(.12+.61*sun),half3(.22,.29,.37)+.075*n.y,_Night);
                if(i.color.a>.85)result=lerp(result,color,saturate(.32+_Night+_Dusk));
                else if(i.color.a>.2){
                    half3 sky=reflect(-eye,n);
                    half shine=saturate(dot(sky,_HarborSun));
                    result+=half3(.16,.25,.32)*(saturate(sky.y)+pow(1-saturate(dot(n,eye)),3))*(1-_Night);
                    result+=pow(shine,32)*.46*(1-_Night);
                    result+=half3(.73,.42,.15)*(_Night+.45*_Dusk)*(.85-.5*saturate(n.y));
                }
                return half4(haze(coastalGrade(result),i.world),1);
            }
            ENDCG
        }
    }
}
