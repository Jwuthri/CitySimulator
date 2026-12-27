Shader "Haven/FloorContact" {
    SubShader {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Feet[32];
            struct Input { float4 vertex:POSITION; };
            struct Output { float4 pos:SV_POSITION; float2 local:TEXCOORD0; };
            Output vert(Input v)
            {
                Output o;
                // The immutable quad stores its roster index in local y.
                float4 spot=_Feet[(int)v.vertex.y];
                o.local=v.vertex.xz;
                float3 delta=float3(o.local.x*.43,0,o.local.y*.35)*spot.w;
                o.pos=UnityObjectToClipPos(float4(spot.xyz+delta,1));
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half d=saturate(1-dot(i.local,i.local));
                return half4(.043,.093,.12,.47*d*d);
            }
            ENDCG
        }
    }
}
