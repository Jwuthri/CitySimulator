Shader "Haven/MetroLamps"
{
    SubShader
    {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            half _Night, _Dusk;
            struct app {float4 vertex:POSITION; half4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION; half4 color:COLOR;};
            v2f vert(app v){
                v2f o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                half tunnel=1-smoothstep(-3,0,p.y);
                half glow=saturate(_Night+.38*_Dusk+tunnel);
                o.color=half4(v.color.rgb*v.color.a*glow,1);
                o.pos=UnityObjectToClipPos(v.vertex);
                return o;
            }
            half4 frag(v2f i):SV_Target{return i.color;}
            ENDCG
        }
    }
}
