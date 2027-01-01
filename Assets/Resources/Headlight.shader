Shader "Haven/Headlight" {
SubShader {
    Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
    Pass {
        Blend One One
        ZWrite Off Cull Off
        Offset -1,-1
        CGPROGRAM
        #pragma target 3.0
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        #include "LiveRelief.cginc"
        float4 _CityWeather;
        float _Night,_Dusk,_DataLayer,_TransitPlan;
        struct app { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct vary { float4 pos:SV_POSITION; float3 local:TEXCOORD0; };
        vary vert(app v){
            UNITY_SETUP_INSTANCE_ID(v);
            vary o;o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);
            o.local=float3(v.vertex.xz,unity_ObjectToWorld._m11<.2?0:.66);
            return o;
        }
        half4 frag(vary i):SV_Target{
            half z=i.local.y,x=abs(i.local.x);
            half width=.49h+z*.177h;
            half beam=saturate(1-abs(x-i.local.z)/width);
            half fade=smoothstep(0,.95h,z)*(1-smoothstep(1,10,z));
            half light=saturate(max(_Night,.75h*_Dusk)+.25*_CityWeather.x)*(1-saturate(_DataLayer+_TransitPlan));
            half streak=1-smoothstep(.04,.24+z*.055,abs(x-i.local.z));
            half wet=_CityWeather.z*streak*(.34+.067*sin(z*12+x*37));
            return half4(half3(.31,.299,.264)*(beam*beam+wet)*fade*light,0);
        }
        ENDCG
    }
}
}
