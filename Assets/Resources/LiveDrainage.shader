Shader "Haven/LiveDrainage"
{
    Properties { _Span("Camera range",Float)=100 }
    SubShader
    {
        Tags { "Queue"="Transparent+65" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "LiveRelief.cginc"
            float _Span;
            struct app { float4 p:POSITION; float3 side:NORMAL; float2 uv:TEXCOORD0; float3 water:TEXCOORD1; half4 tint:COLOR; };
            struct pixel { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float3 water:TEXCOORD1; half4 tint:COLOR; };
            pixel vert(app v){
                pixel o;
                float marker=abs(v.uv.y);
                float detail=1-smoothstep(160,2200,_Span);
                float width=max(.05,_Span*.0011)*(1.55+1.6*detail);
                o.pos=liveClip(v.p.xyz+v.side*width);
                float size=v.water.x>2.5?10+15*detail+2*sin(5*_Time.y):7+10*detail;
                o.pos.xy+=marker*v.uv*size*o.pos.w/_ScreenParams.xy;
                o.water=v.water;
                o.uv=float3(v.uv,marker);
                o.tint=v.tint;
                return o;
            }
            half4 frag(pixel i):SV_Target{
                float d=length(i.uv.xy);
                if(i.water.x>2.5){
                    half3 ring=lerp(i.tint.rgb,half3(1,.97,.87),smoothstep(.51,.65,d));
                    return half4(lerp(ring,half3(.55,.04,.07),smoothstep(.71,.82,d)),1-smoothstep(.84,1,d));
                }
                if(i.water.x>1.5){
                    float depth=saturate(i.water.z/.15);
                    half3 pool=lerp(half3(.08,.77,1),half3(.04,.2,.88),sqrt(depth));
                    return half4(lerp(pool,half3(.64,.94,1),smoothstep(.84,1,d)),.73+.19*depth);
                }
                half3 dark=half3(.035,.075,.12);
                half3 color=lerp(i.tint.rgb,dark,smoothstep(.6,.78,d));
                color=lerp(color,dark,i.uv.z*(1-smoothstep(.18,.32,d)));
                if(i.water.x>.5 && i.uv.z<.5 && i.water.z>.001){
                    float along=i.water.y/max(.6,_Span*.006);
                    float phase=frac((along+.9*d)/6-_Time.y*(.35+.45*i.water.z));
                    color=lerp(color,half3(1,1,1),1-smoothstep(.039,.086,abs(phase-.5)));
                }
                return half4(color,.96*(1-smoothstep(.84,1,d)));
            }
            ENDCG
        }
    }
}
