Shader "Hidden/Haven/SurveyID"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Marker;
            float4 vert(float4 v:POSITION):SV_POSITION
            {
                float2 xy=mul(unity_ObjectToWorld,v).xy;
                return float4(xy,0.5,1);
            }
            float4 frag():SV_Target {return _Marker;}
            ENDCG
        }
    }
}
