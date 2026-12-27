Shader "Haven/BusGuide"
{
    Properties { _Opacity("Opacity", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "IgnoreProjector"="True" "RenderType"="Transparent" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        CGINCLUDE
        #include "UnityCG.cginc"
        struct Input { float4 vertex : POSITION; half4 color : COLOR; };
        struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; };
        half _Opacity;
        Varyings vert(Input i)
        {
            Varyings o;
            o.pos=UnityObjectToClipPos(i.vertex);
            o.color=i.color;
            return o;
        }
        half4 front(Varyings i) : SV_Target { return half4(i.color.rgb,_Opacity); }
        half4 behind(Varyings i) : SV_Target { return half4(i.color.rgb,_Opacity*.34); }
        ENDCG
        // Silhouettes through towers let the player follow a hidden street.
        Pass
        {
            ZTest Greater
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment behind
            ENDCG
        }
        Pass
        {
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment front
            ENDCG
        }
    }
}
