Shader "Hidden/Haven/UnionShade" {
 SubShader {
  Pass {
   Cull Off ZWrite Off ZTest Always
   Blend One One
   BlendOp Max
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct Out {float4 pos:SV_POSITION;float height:TEXCOORD0;};
   Out vert(float3 edited:TEXCOORD1){
    Out o;
    float2 xy=(edited.xz-float2(.58,-.56)*edited.y)/148;
    #if UNITY_UV_STARTS_AT_TOP
    xy.y=-xy.y;
    #endif
    o.pos=float4(xy,.5,1);
    o.height=edited.y+50;
    return o;
   }
   float frag(Out i):SV_Target{return i.height;}
   ENDCG
  }
 }
}
