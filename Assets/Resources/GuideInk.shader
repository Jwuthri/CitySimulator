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
        #if defined(LANE_ARROWS)
        struct Arrow { float4 origin,heading,color; };
        StructuredBuffer<Arrow> _Arrows;
        Data vert(uint id:SV_VertexID)
        {
            Arrow item=_Arrows[id/9];
            float3 f=item.heading.xyz,side=cross(float3(0,1,0),f);
            float len=length(side);
            side=len>.00001?side/len:0;
            uint k=id%9;
            float3 p=item.origin.xyz;
            if(k==7)p+=f*3.6;
            else if(k>=6)p+=f+side*(k==6?-1.8:1.8);
            else if(k==0||k==1||k==3)p=p-f*item.origin.w+side*(k==1?.44:-.44);
            else p=p+side*(k==5?-.44:.44)+f;
            Data o;
            o.pos=liveClip(p);
            o.color=item.color;
            return o;
        }
        #else
        Data vert(Input i)
        {
            Data o;
            o.pos=liveClip(mul(unity_ObjectToWorld,i.vertex).xyz);
            o.color=i.color;
            return o;
        }
        #endif
        half4 covered(Data i):SV_Target { return half4(i.color.rgb,i.color.a*_Through); }
        half4 visible(Data i):SV_Target { return i.color; }
        ENDCG
        Pass
        {
            ZTest Greater
            CGPROGRAM
            #pragma target 3.5
            #pragma multi_compile_local _ LANE_ARROWS
            #pragma target 4.5 LANE_ARROWS
            #pragma vertex vert
            #pragma fragment covered
            ENDCG
        }
        Pass
        {
            ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma multi_compile_local _ LANE_ARROWS
            #pragma target 4.5 LANE_ARROWS
            #pragma vertex vert
            #pragma fragment visible
            ENDCG
        }
    }
}
