Shader "Haven/Speech" {
    SubShader {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Bubbles[16];
            float _BubbleSize;
            struct Input { float4 vertex:POSITION; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float phase:TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                float4 chat=_Bubbles[(int)v.vertex.y];
                o.uv=v.vertex.xz*float2(.54,.38);
                o.phase=chat.w;
                float3 local=float3(chat.xy+o.uv*_BubbleSize,chat.z-150);
                o.pos=UnityObjectToClipPos(float4(chat.z>0?local:float3(0,0,0),1));
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 p=i.uv;
                float aa=max(fwidth(p.x),.002);
                float d=length(float2(max(abs(p.x)-.22,0),p.y-.043))-.227;
                d=min(d,max(abs(p.x)*.83-.26-p.y*.88,p.y+.094));
                half edge=saturate(.5+(.018-d)/aa);
                half fill=saturate(.5+(-.012-d)/aa);
                float k=clamp(floor(p.x/.217+.5),-1,1);
                float beat=.5+.5*sin(i.phase-k*1.22);
                float dotR=length(p-float2(k*.217,.014+beat*.058));
                half ink=saturate(.5+(.059+.018*beat-dotR)/aa);
                half3 tint=lerp(half3(.073,.211,.31),half3(.033,.585,.55),beat);
                half3 paint=lerp(half3(.071,.186,.229),lerp(half3(.988,.999,.953),tint,ink),fill);
                return half4(paint,edge);
            }
            ENDCG
        }
    }
}
