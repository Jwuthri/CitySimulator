Shader "Haven/Headlight" {
SubShader {
    Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
    Pass {
        Blend One One
        ZWrite Off Cull Off
        Offset -1,-1
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        float _Night,_Dusk,_DataLayer,_TransitPlan;
        struct app { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct vary { float4 pos:SV_POSITION; float2 local:TEXCOORD0; };
        vary vert(app v){
            UNITY_SETUP_INSTANCE_ID(v);
            vary o;o.pos=UnityObjectToClipPos(v.vertex);
            o.local=v.vertex.xz;
            return o;
        }
        half4 frag(vary i):SV_Target{
            half z=i.local.y,x=abs(i.local.x);
            half width=.49h+z*.177h;
            half beam=saturate(1-abs(x-.66h)/width);
            half fade=smoothstep(0,.95h,z)*(1-smoothstep(1,10,z));
            half light=max(_Night,.75h*_Dusk)*(1-saturate(_DataLayer+_TransitPlan));
            return half4(half3(.41,.399,.35)*beam*beam*fade*light,0);
        }
        ENDCG
    }
}
}
