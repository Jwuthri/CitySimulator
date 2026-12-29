Shader "Haven/LiveTerrain" {
 Properties { _Wide("Region",2D)="white"{} _Metro("Paris",2D)="white"{} _Core("Centre",2D)="white"{} }
 SubShader {
  Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _Wide,_Metro,_Core;
   float _Night;
   float4 _Horizon;
   struct Out { float4 pos:SV_POSITION; float2 xy:TEXCOORD0; float fog:TEXCOORD1; };
   Out vert(float4 p:POSITION) {
    Out o;
    o.pos=UnityObjectToClipPos(p);
    o.xy=p.xz*460000;
    o.fog=o.pos.w;
    return o;
   }
   half4 frag(Out i):SV_Target {
    float d=max(abs(i.xy.x),abs(i.xy.y));
    half3 c=tex2D(_Wide,i.xy/930000+.5).rgb;
    c=lerp(c,tex2D(_Metro,i.xy/205000+.5).rgb,1-smoothstep(89000,102400,d));
    c=lerp(c,tex2D(_Core,i.xy/54000+.5).rgb,1-smoothstep(23000,26900,d));
    half3 dusk=c*half3(.34,.44,.6)+half3(1,.71,.33)*max(0,c.r-.12)*1.9;
    return half4(lerp(lerp(c*1.42,dusk,_Night),_Horizon.rgb,smoothstep(6500,90000,i.fog)),1);
   }
   ENDCG
  }
 }
}
