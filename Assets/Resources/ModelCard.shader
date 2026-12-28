Shader "Haven/ModelCard"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            UNITY_DECLARE_TEX2DARRAY(_CityKits);
            struct Input { float3 kit:TEXCOORD0; float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Output { float3 kit:TEXCOORD0; float4 pos : SV_POSITION; half3 paint : COLOR; half3 coat:TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                o.kit=v.kit;
                o.pos=UnityObjectToClipPos(v.vertex);
                float3 n=v.normal;
                half key=saturate(dot(n,float3(-.37,.69,-.62)));
                half fill=saturate(dot(n,float3(.78,.55,.3)));
                half ao=lerp(.89,1,saturate(v.vertex.y*.44));
                half3 light=.56+key*half3(.62,.56,.49)+fill*half3(.22,.28,.34);
                o.coat=v.color.rgb;
                o.paint=(v.kit.z>.5?half3(1,1,1):v.color.rgb)*light*ao;
                return o;
            }
            half4 frag(Output i) : SV_Target {
                if(i.kit.z>.5){
                    half4 tex=UNITY_SAMPLE_TEX2DARRAY(_CityKits,float3(i.kit.xy,i.kit.z-1));
                    half coat=(1-step(.995h,min(i.coat.r,min(i.coat.g,i.coat.b))))*(1-smoothstep(.38h,.86h,tex.a));
                    i.paint*=lerp(tex.rgb,i.coat*1.32h*dot(tex.rgb,half3(.299,.587,.114)),coat*.82h);
                }
                return half4(i.paint,1);
            }
            ENDCG
        }
    }
}
