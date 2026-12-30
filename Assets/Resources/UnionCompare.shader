Shader "Haven/UnionCompare" {
 Properties { _MainTex("Photogrammetry",2D)="gray"{} }
 SubShader {
  Tags { "Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "UnionClarity.cginc"
   sampler2D _MainTex, _Sun;
   float _Modeled;
   float4 _MainTex_TexelSize;
   float _Clean, _Cut, _Clarity, _Movement;
   struct Out {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float delta:TEXCOORD1;float3 model:TEXCOORD2;};
   Out vert(float4 raw:POSITION,float2 uv:TEXCOORD0,float3 edited:TEXCOORD1){
    Out o;
    o.pos=UnityObjectToClipPos(lerp(raw.xyz,edited,_Clean));
    o.model=edited;
    o.uv=uv;
    o.delta=length(raw.xyz-edited);
    return o;
   }
   half4 frag(Out i):SV_Target{
    clip((i.pos.x/_ScreenParams.x-_Cut)*(_Clean*2-1));
    half3 col=tex2D(_MainTex,i.uv).rgb;
    if(_Movement>0.5){
     half luma=dot(col,half3(.21,.72,.07));
     half3 base=half3(.055,.10,.16)+luma*.58;
     half3 accent=lerp(half3(.17,.98,.86),half3(1,.58,.11),saturate(i.delta/.30));
     col=lerp(base,accent,smoothstep(.003,.046,i.delta)*.89);
    }else if(_Clean*_Clarity>.5){
     col=UnionClarity(_MainTex,i.uv,_MainTex_TexelSize.xy,col);
    }
    if(_Clean>.5 && _Movement<.5 && abs(i.model.x)<130 && abs(i.model.z)<110){
     float3 p=i.model;
     float2 sunUV=(p.xz-float2(.58,-.56)*p.y)/296+.5;
     float shade=0;
     [unroll] for(int a=-1;a<=1;a++){
      [unroll] for(int b=-1;b<=1;b++){
       float caster=tex2Dlod(_Sun,float4(sunUV+float2(a,b)/4096,0,0)).r-50;
       shade+=smoothstep(.18,.38,caster-p.y)/9;
      }
     }
     if(_Modeled>.5){
      // Light grain in the cut stone, and a glass tint that varies with
      // the viewing angle. Small sign and leaf silhouettes stay crisp.
      float grain=frac(52.982*frac(dot(i.pos.xy,float2(.06711,.005837))));
      col+=(grain-.5)*.024;
      float glass=smoothstep(.03,.09,col.b-col.r)*smoothstep(.015,.06,col.g-col.r);
      float3 view=normalize(_WorldSpaceCameraPos.xyz-float3(0,4000,0)-p);
      col+=glass*float3(.075,.116,.151)*saturate(.47-view.y*1.4);
     }
     col*=lerp(float3(1,1,1),float3(.61,.67,.76),shade*lerp(.53,1.,_Modeled));
    }
    return half4(col,1);
   }
   ENDCG
  }
 }
}
