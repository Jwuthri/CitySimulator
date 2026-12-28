Shader "Haven/MetroCut"
{
    SubShader
    {
        // Only remove ground at the visible lip of the excavation. Buildings,
        // traffic and trees between the camera and the lip retain their depth.
        Tags { "Queue"="Geometry+450" "IgnoreProjector"="True" }
        Cull Back
        ColorMask 0
        CGINCLUDE
        #include "UnityCG.cginc"
        float4 vert(float4 position : POSITION) : SV_POSITION {return UnityObjectToClipPos(position);}
        half4 mark() : SV_Target {return 0;}
        float dig() : SV_Depth {
            #if defined(UNITY_REVERSED_Z)
                return 0;
            #else
                return 1;
            #endif
        }
        ENDCG
        Pass {
            ZTest LEqual ZWrite Off
            Stencil { Ref 1 WriteMask 1 Comp Always Pass Replace }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment mark
            ENDCG
        }
        Pass {
            ZTest Always ZWrite On
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Equal Pass Zero }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment dig
            ENDCG
        }
    }
    Fallback Off
}
