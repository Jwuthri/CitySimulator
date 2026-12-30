Shader "Haven/TrafficLamps"
{
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Harbor.cginc"
            struct app
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 tint : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };
            v2f vert(app v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);
                o.uv=v.uv;
                o.tint=v.tint;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                // Round Fresnel lens or rounded rectangular brake strip. Keep
                // the bright center antialiased when it spans only a few pixels.
                float2 a=abs(i.uv);
                float radius=length(a);
                float edge=lerp(radius,length(max(a-.24,0))+.24,i.tint.a);
                float feather=clamp(fwidth(edge)*.52,.016,.31);
                half core=1-smoothstep(.37-feather,.37+feather,edge);
                half halo=1-smoothstep(.27,1.0,radius);
                half light=saturate(_Night+.43*_Dusk);
                half strength=halo*halo*lerp(.38,.92,light);
                half3 color=i.tint.rgb*(core*1.16+strength)+core*.14*saturate(1-radius*3.1);
                return half4(color,saturate(core+strength*.26));
            }
            ENDCG
        }
    }
}
