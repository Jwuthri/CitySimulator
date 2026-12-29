Shader "Tidehaven/StackVapor" {
 SubShader {
    Tags { "Queue"="Transparent" "RenderType"="Transparent" }
    Pass {
      Blend SrcAlpha OneMinusSrcAlpha
      ZWrite Off
      Cull Off
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #include "UnityCG.cginc"
      float _Opacity, _Night;
      struct v2f { float4 pos:SV_POSITION; float2 offset:TEXCOORD0; };
      v2f vert(float4 vertex:POSITION) {
          v2f o;
          o.pos=UnityObjectToClipPos(vertex);
          o.offset=vertex.xy;
          return o;
      }
      half4 frag(v2f i):SV_Target {
          float alpha=saturate(1-dot(i.offset,i.offset));
          return half4(lerp(half3(.82,.87,.88),half3(.15,.19,.23),_Night),alpha*alpha*_Opacity);
      }
      ENDCG
    }
 }
}
