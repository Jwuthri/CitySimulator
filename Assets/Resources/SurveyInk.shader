Shader "Haven/SurveyInk"
{
    SubShader
    {
        Tags { "Queue"="Transparent+55" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "LiveRelief.cginc"
            struct Input { float4 vertex:POSITION; half4 color:COLOR; float3 mark:TEXCOORD0; };
            struct Data { float4 pos:SV_POSITION; half4 color:COLOR; float3 mark:TEXCOORD0; };
            Data vert(Input i){
                Data o;
                o.pos=liveClip(i.vertex.xyz);
                o.color=i.color;
                o.mark=i.mark;
                return o;
            }
            half4 frag(Data i):SV_Target{
                if(i.mark.z<.5)return i.color;
                bool post=i.mark.z>1.5;
                float2 uv=i.mark.xy;
                if(post)uv.y=max(abs(uv.y)-1.25,0);
                float d=length(uv);
                float aa=clamp(fwidth(d)*.55,.015,.32);
                half coverage=1-smoothstep(.93-aa,.93+aa,d);
                half face=1-smoothstep(.77-aa,.77+aa,d);
                if(!post)face*=smoothstep(.46-aa,.46+aa,d);
                half3 shade=post?i.color.rgb*(.96-.10*uv.x):i.color.rgb;
                return half4(lerp(half3(.035,.065,.088),shade,face),coverage*i.color.a);
            }
            ENDCG
        }
    }
}
