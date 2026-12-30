Shader "Haven/Showers" {
SubShader {
 Tags {"Queue"="Transparent+40" "RenderType"="Transparent"}
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 _CityWeather,_Season,_ParisWind;
 float _Night,_DataLayer,_TransitPlan;
 struct rainV { float4 pos:SV_POSITION; half fade:TEXCOORD0; };
 rainV vert(float4 vertex:POSITION){
    rainV o;
    float3 seed=frac(vertex.xyz);
    float3 speed=float3(2.8,-12-seed.z*5,.7);
    float snow=_Season.z;
    speed=lerp(speed,float3(.64,-1.3-seed.z,.25),snow);
    speed.xz=lerp(speed.xz,_ParisWind.xy*lerp(.76,.29,snow),_ParisWind.z);
    float seconds=lerp(_Time.y,_ParisWind.w,_ParisWind.z);
    float3 eye=_WorldSpaceCameraPos.xyz;
    float3 delta=frac(seed+(seconds*speed-eye)/36+.5)*36-18;
    if(snow>.01)delta.xz+=snow*.29*sin(seed.xy*26+seconds*float2(1.1,.81));
    float d=length(delta);
    float3 wp=eye+delta+speed*step(2,vertex.y)*lerp(.013,.029,snow);
    wp+=UNITY_MATRIX_V[0].xyz*(step(2,vertex.x)-.5)*min(.017,.00175*d)*(1+snow*2);
    o.pos=UnityWorldToClipPos(wp);
    o.fade=step(frac(dot(seed,float3(13,31,17))),_CityWeather.x*(.39+.61*_CityWeather.w))*smoothstep(.7,2,d)*(1-smoothstep(9,18,d))*(1-saturate(_DataLayer+_TransitPlan));
    return o;
 }
 half4 frag(rainV i):SV_Target{return half4(.81,.9,1,i.fade*(.29-.13*_Night+.36*_Season.z));}
 ENDCG
 }
}
}
