Shader "Haven/ParisUtilities"
{
    Properties { _Flow("Scale, seconds, water, power",Vector)=(1,0,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+65" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZTest Always
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            struct Stroke { float4 endpoints,style; };
            StructuredBuffer<Stroke> _Routes;
            float4 _Flow;
            float _First, _Overview, _FocusRange;
            struct pixel { float4 pos:SV_POSITION; float4 route:TEXCOORD0; half2 strength:TEXCOORD1; };
            pixel vert(uint id:SV_VertexID){
                pixel o;
                Stroke stroke=_Routes[(uint)_First+id/6];
                uint corner=id%6;
                float end=corner==2||corner==4||corner==5?1:0;
                float side=corner==1||corner==2||corner==4?1:-1;
                float4 route=stroke.style;
                float water=step(2.5,route.y);
                float factor=lerp(_Flow.w,_Flow.z,water);
                float load=route.z*lerp(1,factor,.4);
                float major=step(3.5,route.y);
                float2 dir=(stroke.endpoints.zw-stroke.endpoints.xy)/max(.001,route.w);
                float2 p=lerp(stroke.endpoints.xy,stroke.endpoints.zw,end);
                float depth=-mul(UNITY_MATRIX_V,float4(p.x,.8,p.y,1)).z;
                float metres=max(.035,depth*_Flow.x);
                float width=lerp(1.65+load*3.5+major,.44+.6*load+.24*major,_Overview);
                // Maintain fractional coverage even for very short links.
                float radius=max(.84,width);
                p+=metres*(side*radius*float2(-dir.y,dir.x)+(end-.5)*dir*.65);
                o.pos=mul(UNITY_MATRIX_VP,float4(p.x,.8,p.y,1));
                o.route=float4(side,(route.x+end*route.w)/max(.045,_Flow.x*max(1,_FocusRange)),route.y,factor);
                o.strength=half2(route.z,width/radius);
                return o;
            }
            half4 frag(pixel i):SV_Target{
                float side=abs(i.route.x),x=i.route.y,kind=i.route.z;
                float water=step(2.5,kind),strength=i.strength.x;
                float inferred=step(1.5,kind)*(1-step(3.5,kind));
                float phase=frac((x-_Flow.y*24*i.route.w)/48);
                float arrow=1-smoothstep(.03,.065,abs(phase-.61+side*.11));
                float active=step(.00001,strength);
                float dash=1-inferred*step(.77,frac(x/14))*.90;
                half3 cable=lerp(half3(1,.84,.24),half3(1,.49,.055),step(.5,kind));
                half3 pipe=lerp(half3(.045,.78,1),half3(.14,1,.77),step(3.5,kind));
                half3 tint=lerp(cable,pipe,water);
                tint=lerp(tint,half3(1,1,.97),active*arrow*lerp(1,.15+.65*strength,_Overview));
                half3 color=lerp(tint,half3(.015,.085,.14),smoothstep(.64,.82,side)*(1-_Overview));
                float opacity=lerp(.37,.94,active)*i.strength.y*(1-smoothstep(lerp(.86,.44,_Overview),1,side));
                return half4(color,dash*opacity);
            }
            ENDCG
        }
    }
}
