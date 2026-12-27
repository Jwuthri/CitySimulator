Shader "Haven/MetroRail"
{
    Properties {
        _Opacity("Opacity",Range(0,1))=1
        [Toggle] _DepthWrite("Track depth",Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+22" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite [_DepthWrite]
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct app { float4 vertex:POSITION; half3 normal:NORMAL; half4 tint:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct outline { float4 position:SV_POSITION; half4 tint:COLOR; };
            half _Opacity;
            outline vert(app v){
                UNITY_SETUP_INSTANCE_ID(v);
                outline o;
                o.position=UnityObjectToClipPos(v.vertex);
                // Reserve a shallow slice of depth for the underground cutaway.
                // It stays visible through towers, while cars, platform furniture
                // and passengers still occlude one another in three dimensions.
                float depth=saturate(o.position.w/10000.)*.31;
                #if defined(UNITY_REVERSED_Z)
                    o.position.z=(1-depth)*o.position.w;
                #else
                    o.position.z=(UNITY_NEAR_CLIP_VALUE+depth)*o.position.w;
                #endif
                half3 n=UnityObjectToWorldNormal(v.normal);
                half direct=saturate(dot(n,half3(-.35,.83,-.41)));
                half light=lerp(.62+.42*direct+.06*n.y,1,v.tint.a);
                o.tint=half4(v.tint.rgb*light,_Opacity);
                return o;
            }
            half4 frag(outline i):SV_Target{ return i.tint; }
            ENDCG
        }
    }
}
