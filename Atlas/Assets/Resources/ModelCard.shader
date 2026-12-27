Shader "Haven/ModelCard"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; half3 paint : COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                float3 n=v.normal;
                half key=saturate(dot(n,float3(-.37,.69,-.62)));
                half fill=saturate(dot(n,float3(.78,.55,.3)));
                half ao=lerp(.89,1,saturate(v.vertex.y*.44));
                half3 light=.56+key*half3(.62,.56,.49)+fill*half3(.22,.28,.34);
                o.paint=v.color.rgb*light*ao;
                return o;
            }
            half4 frag(Output i) : SV_Target { return half4(i.paint,1); }
            ENDCG
        }
    }
}
