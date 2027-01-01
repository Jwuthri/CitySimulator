Shader "Haven/Planting" {
Properties { _BarkTex ("Bark", 2D)="white"{}  _LeafTex ("Leaf", 2D)="white"{} _Grass ("Lawn", 2D)="white"{} _Hedge ("Hedge", 2D)="white"{} }
SubShader {
 Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest"}
 Cull Off
 CGINCLUDE
 #include "UnityCG.cginc"
 sampler2D _BarkTex,_LeafTex,_Grass,_Hedge,_SurveyMask;
 #define GROVE_WIND
 float4 _GroveWind;
 float _SurveyActive;
 float4 _SurveyMask_TexelSize;
 void surveyClear(float2 xz){
     UNITY_BRANCH if(_SurveyActive>.5)
         clip(.5-tex2D(_SurveyMask,(xz/16+.5)*_SurveyMask_TexelSize.xy).r);
 }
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
     if((v.uv.z>.5 && v.uv.z<1.5) || v.uv.z>3.5){
         float gust=sin(dot(p.xz,float2(.17,.24))+_GroveWind.z*.87266463);
         float ripple=sin(dot(p.xz,float2(.36,.58))+_GroveWind.z*1.6406095);
         p.xz+=_GroveWind.xy*.021*(ripple+gust*(v.uv.z<1.5?2.4:1))*saturate(v.uv.y);
     }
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
  float _Cinema;
  #include "Ground.cginc"
  #include "Follow.cginc"
  struct vary {float4 pos:SV_POSITION;float3 wp:TEXCOORD0;float3 uv:TEXCOORD1;half3 n:TEXCOORD2;half4 tint:COLOR; SHADOW_COORDS(3)};
  vary vert(app v){
      vary o;v.vertex=wind(v);o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);
      o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;o.uv=v.uv;o.n=UnityObjectToWorldNormal(v.normal);o.tint=v.tint;
      TRANSFER_SHADOW(o)
      return o;
  }
  half4 frag(vary i):SV_Target{
      surveyClear(i.wp.xz);
      FollowCutout(i.wp,i.pos.xy);
      half3 base;
      half translucency=1;
      if(i.uv.z<.5)base=tex2D(_BarkTex,i.uv.xy).rgb*i.tint.rgb*1.33;
      else if(i.uv.z<1.5){
          half4 leaf=tex2D(_LeafTex,i.uv.xy);
          clip(leaf.a-.38);
          base=leaf.rgb*i.tint.rgb*half3(1.06,1.04,1.15);
          // The photo is yellow-green. Keep its veins and blades while
          // separating shaded olive foliage from fresh sun-facing shoots.
          half fresh=smoothstep(.31,.78,leaf.g);
          half tip=saturate(i.uv.y);
          half curl=i.uv.x*2-1;
          half3 across=half3(-i.n.z,0,i.n.x);
          i.n=normalize(i.n+across*(curl*.43+(fresh-.5)*.32)
                      +half3(0,(tip-.39)*.41,0));
          translucency=.53+.59*fresh+.21*tip;
          base=lerp(base,dot(base,half3(.28,.59,.13)).xxx,.18);
          base*=lerp(half3(.69,.87,.97),half3(1.06,1.14,.93),.64*fresh+.36*tip);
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
      // Evergreen sprays use the same leaf texture at UV layer 1.25.
      half deciduous=leafMask*step(i.uv.z,1.12);
      half3 amber=half3(1.72,.89,.56)*base.g;
      base=lerp(base,amber,_Foliage.x*deciduous*.84);

      base*=lerp(half3(1,1,1),half3(1.13,1.22,.94),_Season.x*deciduous);

      base*=1-.34*_Foliage.y*deciduous;
      base=lerp(base,half3(.72,.78,.84),_Season.w*saturate(i.n.y)*(.63*deciduous));
      base*=cloudLight(i.wp);
      // Thin leaves scatter sunlight toward the viewer. Branches on
      // the shaded side still receive skylight through gaps in the crown.
      half back=saturate(dot(normalize(i.wp-_WorldSpaceCameraPos.xyz),_HarborSun));
      half rim=back*back*back*back;
      light+=_Daylight*half3(.98,.93,.43)*through*translucency*(1+rim*.52);
      light+=leafMask*(half3(.123,.125,.078)+sun*half3(.115,.082,.025));
      light+=_Cinema*leafMask*(1-sun)*saturate(-i.n.y+.26)*half3(.082,.068,.036);
      // A waxy sheen on wet blades, strongest along grazing edges.
      half3 viewDir=normalize(_WorldSpaceCameraPos.xyz-i.wp);
      half wet=saturate(_CityWeather.z)*(leafMask+.48*step(1.5,i.uv.z)*step(i.uv.z,2.5));
      half edgeLight=1-saturate(abs(dot(i.n,viewDir)));
      half sheen=saturate(dot(reflect(-viewDir,i.n),_HarborSun));
      half sky=saturate(.44+.56*i.n.y);
      base*=1-.17*wet;
      base*=lerp(light,half3(.121,.187,.269),_Night);
      base+=wet*(1-_Night)*sky*(half3(.04,.057,.074)*edgeLight*edgeLight+
                         .28*_Daylight*visibility*pow(sheen,24));
      return half4(haze(planningLot(base,i.wp,-1),i.wp),1);
  }
  ENDCG
 }
 Pass {
  Tags {"LightMode"="ShadowCaster"}
  CGPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_shadowcaster
  #include "LiveRelief.cginc"
  struct vary {V2F_SHADOW_CASTER; float3 uv:TEXCOORD1; float2 xz:TEXCOORD2;};
  vary vert(app v){
      vary o; v.vertex=wind(v); o.uv=v.uv;
      o.xz=mul(unity_ObjectToWorld,v.vertex).xz;
      liveCaster(v.vertex);
      TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
      return o;
  }
  half4 frag(vary i):SV_Target{
      surveyClear(i.xz);
      if(i.uv.z>.5 && i.uv.z<1.5)clip(tex2D(_LeafTex,i.uv.xy).a-.42);
      if(i.uv.z>4.5)palm(i.uv.xy);
      SHADOW_CASTER_FRAGMENT(i)
  }
  ENDCG
 }
}
}
