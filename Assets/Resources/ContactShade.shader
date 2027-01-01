Shader "Haven/Contact shade" {
SubShader {
 Tags { "RenderType"="Transparent" "Queue"="Transparent-50" }
 Pass {
  ZWrite Off Cull Off Blend Zero SrcColor
  CGPROGRAM
  #pragma target 3.5
  #pragma multi_compile_instancing
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
   #include "LiveRelief.cginc"
  struct app {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct vary {float4 pos:SV_POSITION;float2 local:TEXCOORD0; half vehicle:TEXCOORD1;};
  vary vert(app v){
    UNITY_SETUP_INSTANCE_ID(v);
    vary o;o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);o.local=v.vertex.xz;
    float3 width=unity_ObjectToWorld._m00_m10_m20;
    o.vehicle=smoothstep(.55,1.05,dot(width,width));return o;
  }
  half _DataLayer,_TransitPlan,_HousingView;
  half4 frag(vary i):SV_Target{
    half weight=saturate(1-dot(i.local,i.local));
    // Rounded chassis footprint with darker bands just inside the wheels.
    half2 q=abs(i.local);
    half chassis=1-smoothstep(.39,.94,max(q.x*1.24,q.y*1.09)+.14*min(q.x,q.y));
    half tires=1-smoothstep(.025,.18,length(q-half2(.545,.515)));
    weight=lerp(weight*weight,saturate(.83*chassis+.38*tires),i.vehicle);
    weight*=(1-saturate(_DataLayer+_TransitPlan+_HousingView));
    return half4(1-half3(.47,.42,.39)*weight,1);
  }
  ENDCG
 }
}
}
