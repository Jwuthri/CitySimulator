Shader "Haven/Fire embers" {
SubShader {
 Tags { "Queue"="Transparent+19" "RenderType"="Transparent" "DisableBatching"="True" }
 Pass {
  Cull Off ZWrite Off Blend One One
  CGPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  float4 _Fire,_Axis;
  struct vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float heat:TEXCOORD1;};
  vary vert(float4 v:POSITION){
    vary o;
    float3 seed=frac(sin((v.z+_Fire.y)*float3(8.88,37.19,58.63))*4375.58);
    float time=_Fire.x+_Fire.y;
    float age=frac(seed.x+time*(.36+.25*seed.z));
    float h=age*(5.+7.*seed.y);
    float angle=6.283*seed.z+age*1.8;
    float2 p=float2(cos(angle),sin(angle))*(.94+1.43*seed.y+age*.76);
    p+=float2(.23,.09)*h+.36*sin(float2(4.,3.)*time+v.z);
    float3 view=UnityObjectToViewPos(float3(p.x,h,p.y));
    float2 size=float2(.019,.043+.09*seed.x)*clamp(_Axis.w/37.,.78,1.8);
    view.xy+=size*v.xy;
    view.x+=size.y*v.y*.2*sin(3.*time+angle);
    o.pos=mul(UNITY_MATRIX_P,float4(view,1));o.uv=v.xy;
    o.heat=_Fire.z*(1.-age)*(.74+.26*sin(time*16.+angle));
    return o;
  }
  half4 frag(vary i):SV_Target{
    float fade=saturate(1.-dot(i.uv,i.uv));
    return half4(float3(1.3,.54,.045)*fade*i.heat,0);
  }
  ENDCG
 }
}
}
