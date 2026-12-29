Shader "Haven/Showers" {
SubShader {
 Tags {"Queue"="Transparent+40" "RenderType"="Transparent"}
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 _CityWeather;
 float _Night,_DataLayer,_TransitPlan;
 struct rainV { float4 pos:SV_POSITION; half fade:TEXCOORD0; };
 rainV vert(float4 vertex:POSITION){
    rainV o;
    float3 seed=frac(vertex.xyz);
    float3 speed=float3(2.8,-12-seed.z*5,.7);
    float3 eye=_WorldSpaceCameraPos.xyz;
    float3 delta=frac(seed+(_Time.y*speed-eye)/36+.5)*36-18;
    float d=length(delta);
    float3 wp=eye+delta+speed*step(2,vertex.y)*.013;
    wp+=UNITY_MATRIX_V[0].xyz*(step(2,vertex.x)-.5)*min(.017,.00175*d);
    o.pos=UnityWorldToClipPos(wp);
    o.fade=step(frac(dot(seed,float3(13,31,17))),_CityWeather.x*(.39+.61*_CityWeather.w))*smoothstep(.7,2,d)*(1-smoothstep(9,18,d))*(1-saturate(_DataLayer+_TransitPlan));
    return o;
 }
 half4 frag(rainV i):SV_Target{return half4(.81,.9,1,i.fade*(.29-.13*_Night));}
 ENDCG
 }
}
}
