Shader "Haven/LiveRunway" {
 SubShader { Pass {
  Cull Off
  CGPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  float _Night;
  struct Out {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
  Out vert(float4 v:POSITION){
    Out o;o.pos=UnityObjectToClipPos(v);o.uv=v.xz;return o;
  }
  half4 frag(Out i):SV_Target{
    float2 p=abs(i.uv);
    float paint=(p.x<.027&&frac(p.y*22)<.52)||(p.x>.91&&p.x<.94)||
        (p.y>.91&&p.y<.97&&frac(p.x*8)<.62)||(p.y>.72&&p.y<.78&&abs(p.x-.52)<.1);
    float lights=smoothstep(.91,.96,p.x)*smoothstep(.31,.46,abs(frac(p.y*32)-.5));
    half3 c=lerp(half3(.25,.255,.27),half3(.87,.85,.78),paint)*(1-.79*_Night);
    return half4(c+lights*half3(1,.91,.78)*_Night*2,1);
  }
  ENDCG
 } }
}
