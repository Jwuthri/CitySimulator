Shader "Haven/LiveAircraft" {
 Properties {
    _Hull("Hull paint", Color)=(.045,.18,.34,1)
    _Stripe("Stripe", Color)=(.08,.76,.75,1)
    _Cabin("Cabin layout", Float)=0
 }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "UnityCG.cginc"
   float _Night,_Dusk,_Cabin;
   float3 _HarborSun,_Horizon,_Hull,_Stripe;
   struct Input {float4 pos:POSITION; float3 n:NORMAL; float4 col:COLOR;};
   struct Data {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float3 eye:TEXCOORD2;float4 col:COLOR;};
   Data vert(Input v){
      Data o;
      o.pos=UnityObjectToClipPos(v.pos);o.p=v.pos.xyz;
      o.eye=WorldSpaceViewDir(v.pos);
      o.n=UnityObjectToWorldNormal(v.n);o.col=v.col;
      return o;
   }
   float box(float2 p,float2 dim,float radius){
       float2 d=abs(p)-dim+radius;
       return length(max(d,0))+min(max(d.x,d.y),0)-radius;
   }
   float ink(float d,float w){return 1-smoothstep(-w,w,d);}
   half4 frag(Data i):SV_Target {
      float3 n=normalize(i.n),v=normalize(i.eye);
      n=dot(v,n)<0?-n:n;
      float3 p=i.p;
      float x=abs(p.x),y=p.y,z=p.z;
      float code=floor(i.col.a*255+.5);
      float3 base=i.col.rgb;
      float glass=0,metal=0,windows=0,ao=1;
      float aa=clamp(length(fwidth(p))*.36,.009,.16);
      if(code==1){
         // The curved waterline sweeps up to meet the tail. A metallic
         // champagne pinline separates it from the ceramic top coat.
         float band=y+.82-.006*(z-1)*(z-1)-2.18*smoothstep(9,16,-z);
         base=lerp(base,_Hull,ink(band,aa));
         base=lerp(base,_Stripe,ink(abs(band-.13)-.119,aa));
         base=lerp(base,float3(.98,.74,.35),ink(abs(band-.338)-.027,aa));
         // Cabin windows use metre coordinates on the curved skin, with
         // a silver trim, a gasket, and a separate inner pane.
         float spacing=_Cabin>1.5?.484:(_Cabin>.5?.59:.755);
         float row=_Cabin>1.5?min(abs(y-.08),abs(y-.89)):abs(y-.304);
         float cell=(frac(z/spacing+.5)-.5)*spacing;
         float door=min(abs(z-13.07),abs(z+10.62));
         float gap=min(door,abs(z-.24));
         float cabin=ink(abs(z-1.26)-11.48,aa)*smoothstep(.47,.55,gap)*step(1.21,x);
         float window=box(float2(cell,row),float2(.157,.215)*min(1,spacing*1.78),.123);
         base=lerp(base,float3(.51,.61,.68),ink(window-.039,aa)*cabin);
         windows=ink(window,aa)*cabin;
         float gate=box(float2(gap,y-.08),float2(.405,.967),.152);
         base=lerp(base,float3(.31,.42,.51),ink(abs(gate)-.019,aa)*step(1.29,x));
         float port=length(float2(gap,y-.39))-.117;
         windows=max(windows,ink(port,aa)*step(1.45,x));
         float handle=box(float2(gap,y+.22),float2(.136,.031),.025);
         base=lerp(base,float3(.65,.25,.16),ink(handle,aa)*step(1.5,x));
         // Wraparound windshield with raked centre post and side pillars.
         float a=atan2(x,max(.002,z-14.9));
         float pane=max(max(.216+.06*a-y,y-(.947-.056*a)),max(.018-a,15.07-z+.26*y));
         pane=max(pane,.021-abs(a-.416-.074*y));
         pane=max(pane,.02-abs(a-.849+.04*y));
         base=lerp(base,float3(.27,.35,.43),ink(pane-.035,aa*.62));
         glass=max(windows,ink(pane,aa*.5));
         float seam=abs(z-(17.79-.15*y))-.014;
         base*=1-.22*ink(seam,aa);
         ao=1-.21*exp(-.08*z*z-1.55*(y+1.1)*(y+1.1));
      }else if(code==2){
         // Diagonal motif on both sides of the stabilizer.
         float arc=z+11.85+.455*y+.025*y*y;
         base=lerp(_Hull,_Stripe,ink(abs(arc+.53)-.55,aa));
         base=lerp(base,float3(.99,.74,.35),ink(abs(arc+1.42)-.125,aa));
         base=lerp(base,float3(.94,.98,1),ink(abs(y-6.99)-.055,aa));
      }else if(code==3){
         base=_Hull;
         base=lerp(base,_Stripe,ink(abs(y-2.85)-.136,aa)*step(16,x));
      }else if(code==4)metal=1;
      else if(code==5)glass=1;
      else if(code==6)return half4(base*1.7,1);
      else if(code==7)return half4(1,.1+.56*pow(saturate(cos(_Time.y*6.7)),40),.06,1);
      float3 l=normalize(_HarborSun);
      float sun=saturate(dot(n,l)),sky=n.y*.5+.5;
      float fres=pow(1-saturate(dot(n,v)),3);
      float3 refl=reflect(-v,n);
      float3 env=lerp(float3(.12,.23,.31),float3(.83,.92,1),smoothstep(-.26,.07,refl.y));
      env=lerp(env,float3(.15,.43,.71),smoothstep(.06,.97,refl.y));
      float3 ambient=lerp(float3(.33,.4,.49),float3(.78,.855,.94),sky);
      float3 daylight=ambient+sun*lerp(float3(.44,.394,.312),float3(.55,.255,.15),_Dusk);
      float3 light=lerp(daylight,ambient*float3(.43,.53,.74)+sun*.13,_Night);
      float3 c=base*light*ao;
      c=lerp(c,env*lerp(1,.46,_Night),.062+metal*.48+fres*.23);
      c=lerp(c,float3(.014,.038,.07)+env*(.205+fres*.39),glass);
      c+=float3(1,.73,.398)*windows*_Night*.92;
      c+=float3(1,.937,.81)*(.35+.51*metal)*pow(saturate(dot(refl,l)),80)*(1-_Night*.89);
      // Soft highlight roll-off preserves white paint in full sun.
      c=min(c,.864)+.136*(1-exp(-max(c-.864,0)*7.15));
      return half4(lerp(c,_Horizon,smoothstep(1200,14600,length(i.eye))),1);
   }
   ENDCG
  }
 }
}
