Shader "Haven/Runoff" {
SubShader {
    Tags { "Queue"="Transparent-50" "RenderType"="Transparent" }
    Pass {
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #include "UnityCG.cginc"
        #include "Harbor.cginc"
        #include "ParisCut.cginc"
        struct v2f {float4 pos:SV_POSITION; float3 wp:TEXCOORD0; float2 state:TEXCOORD1;};
        v2f vert(appdata_base v) {
            v2f o;
            o.pos=UnityObjectToClipPos(v.vertex);
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            o.state=v.texcoord.xy;
            return o;
        }
        float ripple(float2 p) {
            float2 lane=floor(p), f=frac(p);
            f=f*f*(3-2*f);
            float4 h=dot(lane,float2(119,31))+float4(0,119,31,150);
            float4 n=frac(sin(h)*43758.54);
            return lerp(lerp(n.x,n.y,f.x),lerp(n.z,n.w,f.x),f.y);
        }
        half4 frag(v2f i):SV_Target {
            ParisGround(i.wp);
            float2 p=i.wp.xz;
            float t=_Time.y;
            float2 waves=float2(sin(dot(p,float2(.27,.69))+1.5*t)+sin(p.x*1.74-.68*t),
                                cos(dot(p,float2(.84,-.57))-.8*t)+sin(p.y*1.65+t));
            float2 drift=float2(t*.19,-t*.13);
            float wind=ripple(p*.83+drift)+.47*ripple(p*2.2-drift*1.7)-.72;
            float shoal=ripple(p*.18+drift*.032);
            float3 n=normalize(float3(waves.x*.028+wind*.14,1,waves.y*.029+wind*.17));
            float3 v=normalize(_WorldSpaceCameraPos-i.wp);
            half fresnel=pow(1-saturate(dot(n,v)),3);
            half gleam=pow(saturate(dot(reflect(-v,n),_HarborSun)),92);
            half depth=saturate(i.state.x*.74+.11*shoal);
            half3 c=lerp(half3(.16,.51,.43),half3(.026,.22,.295),depth);
            c+=.06*(shoal-.5)+wind*.055;
            c=lerp(c,_Horizon,.14+.58*fresnel);
            c+=gleam*.78+waves.x*.004;
            c+=smoothstep(.47,.8,wind+.18*waves.x)*.18;
            half rim=1-smoothstep(.03,.16,i.state.x);
            c=lerp(c,half3(.60,.74,.58),rim*saturate(.18+shoal*.6+wind*.35));
            c+=.14*saturate(i.state.y)*sin(t*5-length(frac((p+8)/16)-.5)*59);
            c*=lerp(half3(1,1,1),half3(.21,.34,.48),_Night);
            return half4(haze(c,i.wp),(.66+.28*depth+.05*fresnel)*smoothstep(.0,.043,i.state.x));
        }
        ENDCG
    }
}
}
