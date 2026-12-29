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
  struct app {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct vary {float4 pos:SV_POSITION;float2 local:TEXCOORD0;};
  vary vert(app v){
    UNITY_SETUP_INSTANCE_ID(v);
    vary o;o.pos=UnityObjectToClipPos(v.vertex);o.local=v.vertex.xz;return o;
  }
  half _DataLayer,_TransitPlan,_HousingView;
  half4 frag(vary i):SV_Target{
    half weight=saturate(1-dot(i.local,i.local));
    weight*=weight*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
    return half4(1-half3(.47,.42,.39)*weight,1);
  }
  ENDCG
 }
}
}
