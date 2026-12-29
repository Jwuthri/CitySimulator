Shader "Haven/Planting" {
Properties { _BarkTex ("Bark", 2D)="white"{}  _LeafTex ("Leaf", 2D)="white"{} _Grass ("Lawn", 2D)="white"{} _Hedge ("Hedge", 2D)="white"{} }
SubShader {
 Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest"}
 Cull Off
 CGINCLUDE
 #include "UnityCG.cginc"
 sampler2D _BarkTex,_LeafTex,_Grass,_Hedge;
 struct app {float4 vertex:POSITION; float3 normal:NORMAL; float3 uv:TEXCOORD0; half4 tint:COLOR;};
 // Signed cross-frond coordinate and distance along the central rib.
 half palm(float2 uv){
     float x=abs(uv.x), y=uv.y;
     float row=(y-x*(.115-.052*y)-x*x*.023)*23+step(0,uv.x)*.45;
     float tip=saturate(5*y)*saturate((1-y)*5);
     float width=tip*(.88+.115*sin(floor(row)*23.41));
     float rib=.065-.04*y;
     float blade=.46-.23*x-abs(frac(row)-.5);
     clip(max(rib-x,min(width-x,blade)));
     return x<rib ? 1.22 : .7+.5*frac(row);
 }
 float4 wind(app v) {
     float4 p=v.vertex;
     if((v.uv.z>.5 && v.uv.z<1.5) || v.uv.z>3.5) p.xz+=float2(.015,.008)*sin(dot(p.xz,float2(.36,.58))+_Time.y*1.65)*v.uv.y;
     return p;
 }
 ENDCG
 Pass {
  Tags {"LightMode"="ForwardBase"}
  CGPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
  #include "AutoLight.cginc"
  #pragma multi_compile_local_fragment _ HAVEN_FOLLOW
  #include "Harbor.cginc"
  #include "Ground.cginc"
  #include "Follow.cginc"
  struct vary {float4 pos:SV_POSITION;float3 wp:TEXCOORD0;float3 uv:TEXCOORD1;half3 n:TEXCOORD2;half4 tint:COLOR; SHADOW_COORDS(3)};
  vary vert(app v){
      vary o;v.vertex=wind(v);o.pos=UnityObjectToClipPos(v.vertex);
      o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;o.uv=v.uv;o.n=UnityObjectToWorldNormal(v.normal);o.tint=v.tint;
      TRANSFER_SHADOW(o)
      return o;
  }
  half4 frag(vary i):SV_Target{
      FollowCutout(i.wp,i.pos.xy);
      half3 base;
      if(i.uv.z<.5)base=tex2D(_BarkTex,i.uv.xy).rgb*i.tint.rgb*1.33;
      else if(i.uv.z<1.5){
          half4 leaf=tex2D(_LeafTex,i.uv.xy);
          clip(leaf.a-.38);
          base=leaf.rgb*i.tint.rgb*half3(1.06,1.04,1.15);
          base=lerp(base,dot(base,half3(.28,.59,.13)).xxx,.23);
      }else if(i.uv.z<2.5){
          base=tex2D(_Hedge,i.uv.xy).rgb*i.tint.rgb*half3(1.01,1.14,1.09);
      }else if(i.uv.z<3.5){
          base=meadow(_Grass,i.wp,i.tint.rgb);
          // The lawn's original quad UVs locate dry, trampled edges.
          half2 edge=min(i.uv.xy,1-i.uv.xy);
          half border=saturate(1-24*min(edge.x,edge.y));
          base*=1-half3(.06,.19,.16)*border;
          i.n=grassNormal(i.wp,i.n);
      }else if(i.uv.z>4.5){
          half shade=palm(i.uv.xy);
          base=i.tint.rgb*shade*(.66+tex2D(_Grass,i.uv.xy*.36).g*.86);
      }else base=i.tint.rgb;
      half visibility=SHADOW_ATTENUATION(i);
      half alignment=dot(i.n,_WorldSpaceLightPos0.xyz);
      half sun=saturate(alignment*.85+.15)*visibility;
      half3 light=half3(.423,.483,.535)+i.n.y*.16+sun*_Daylight;
      // Light transmitted from behind thin leaves. Keep wood, paving
      // and grass opaque and respect the existing canopy shadow.
      half leafMask=(i.uv.z>.5 && i.uv.z<1.5) || i.uv.z>3.5 ? 1 : 0;
      half through=saturate(-alignment)*visibility*leafMask;
      half deciduous=leafMask*step(i.uv.z,3.5);
      half3 amber=half3(1.72,.89,.56)*base.g;
      base=lerp(base,amber,_Foliage.x*deciduous*.84);
      base*=1-.34*_Foliage.y*deciduous;
      base*=cloudLight(i.wp);
      light+=_Daylight*half3(.78,.84,.39)*through;
      base*=lerp(light,half3(.121,.187,.269),_Night);
      return half4(haze(planningLot(base,i.wp,-1),i.wp),1);
  }
  ENDCG
 }
 Pass {
  Tags {"LightMode"="ShadowCaster"}
  CGPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_shadowcaster
  struct vary {V2F_SHADOW_CASTER; float3 uv:TEXCOORD1;};
  vary vert(app v){
      vary o; v.vertex=wind(v); o.uv=v.uv;
      TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
      return o;
  }
  half4 frag(vary i):SV_Target{
      if(i.uv.z>.5 && i.uv.z<1.5)clip(tex2D(_LeafTex,i.uv.xy).a-.42);
      if(i.uv.z>4.5)palm(i.uv.xy);
      SHADOW_CASTER_FRAGMENT(i)
  }
  ENDCG
 }
}
}
