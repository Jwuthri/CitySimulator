Shader "Haven/Tire mist" {
 SubShader {
  Tags { "RenderType"="Transparent" "Queue"="Transparent-40" }
  Pass {
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "LiveRelief.cginc"
   struct app {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct vary {float4 pos:SV_POSITION;float3 mist:TEXCOORD0;};
   float _StreetSeconds;
   half _DataLayer,_TransitPlan,_HousingView,_Night;
   vary vert(app v){
       UNITY_SETUP_INSTANCE_ID(v);
       vary o;
       float t=.5-.5*v.vertex.z;
       o.mist=float3(v.vertex.x,t,unity_ObjectToWorld._m11);
       v.vertex.y=.08+.54*t;
       v.vertex.x*=.34+.9*t;
       o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);
       return o;
   }
   half4 frag(vary i):SV_Target{
       half a=saturate(1-i.mist.x*i.mist.x);
       half t=i.mist.y;
       a*=a*i.mist.z*saturate(t*9)*(1-t)*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
       float2 parcel=floor(float2(i.mist.x*21,t*32-_StreetSeconds*21));
       half dew=frac(52.982*frac(dot(parcel,float2(.06711,.005837))));
       a*=.53+.56*dew+step(.92,dew)*.88;
       return half4(half3(.72,.81,.84)*(1-.74*_Night),a*.46);
   }
   ENDCG
  }
 }
}
