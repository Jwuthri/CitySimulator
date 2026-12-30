Shader "Haven/GuideInk"
{
    Properties { _Through("Opacity behind structures",Range(0,1))=.52 }
    SubShader
    {
        Tags { "Queue"="Transparent+40" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "LiveRelief.cginc"
        struct Input { float4 vertex:POSITION; half4 color:COLOR; };
        struct Data { float4 pos:SV_POSITION; half4 color:COLOR; };
        half _Through;
        Data vert(Input i)
        {
            Data o;
            o.pos=liveClip(mul(unity_ObjectToWorld,i.vertex).xyz);
            o.color=i.color;
            return o;
        }
        half4 covered(Data i):SV_Target { return half4(i.color.rgb,i.color.a*_Through); }
        half4 visible(Data i):SV_Target { return i.color; }
        ENDCG
        Pass
        {
            ZTest Greater
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment covered
            ENDCG
        }
        Pass
        {
            ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment visible
            ENDCG
        }
    }
}
