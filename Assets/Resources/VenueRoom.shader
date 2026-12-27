Shader "Haven/VenueRoom"
{
    SubShader {
        Tags {"RenderType"="Opaque"}
        Pass {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Origin;
            float _Play, _Live, _Kind;
            struct V { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct F { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float4 paint:COLOR; };
            F vert(V v){
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=mul(unity_ObjectToWorld,v.vertex).xyz-_Origin.xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.paint=v.color;
                return o;
            }
            // An original, looping voyage through a chain of islands.
            float3 voyage(float2 p,float t){
                float day=.5+.5*cos(t*.23);
                float3 sky=lerp(float3(.96,.43,.38),float3(.21,.66,.86),day);
                float3 c=lerp(float3(1,.79,.52),sky,saturate(p.y*.46));
                float2 sun=p-float2(1.8,.45+1.3*day);
                c+=float3(.42,.35,.16)*exp(-dot(sun,sun)*1.2);
                if(length(sun)<.55)c=float3(1,1,.83);
                for(int i=0;i<3;i++){
                    float x=p.x+t*(.15+i*.13);
                    float ridge=(.47+.24*sin(x*2)+.23*cos(x*3.6)+.073*cos(x*8))*(1.25-i*.37);
                    if(p.y<ridge)c=lerp(sky,float3(.05,.13,.28),.42+i*.24);
                }
                if(p.y<0){
                    float x=p.x+.11*sin(32*p.y+t*2)+.05*cos(61*p.y-t*3);
                    float ripple=sin(p.y*58+t*3+cos(x*5))+cos(85*p.y-t*2+x);
                    c=lerp(float3(.16,.64,.72),float3(.04,.13,.31),saturate(-p.y*.42));
                    c+=.04*ripple+float3(1,.64,.32)*saturate(.55+.5*ripple)*exp(-abs(x-1.8)*2);
                }
                float2 q=p-float2(frac(t*.047)*12-6,-.76+.05*sin(t*3));
                q.y+=q.x*.06*sin(t*2);
                if(abs(q.x)<.83+q.y&&q.y<0&&q.y>-.19)c=float3(.27,.08,.13);
                if(q.y>0&&q.y<1.72&&abs(q.x)<.02)c=.14;
                if(q.y>.08&&q.x<-.05&&-q.x<.72-.43*q.y)c=float3(1,.87,.61);
                if(q.y>.08&&q.x>.05&&q.x<.78-.56*q.y)c=float3(1,.34,.18);
                for(int j=0;j<5;j++){
                    float2 b=p-float2(6-frac(t*.073+j*.035)*12,1.9+.25*sin(j*7.3+t));
                    if(abs(b.x)<.17&&abs(b.y-abs(b.x)*sin(t*6+j)*.54)<.019)c=float3(.12,.13,.24);
                }
                return c;
            }
            float4 frag(F i):SV_Target {
                float3 p=i.p;
                if(_Kind==6&&i.paint.a>.99)
                    return float4(_Live>0?voyage(float2(p.x,p.y-3.48),_Play):float3(.17,.2,.28),1);
                float3 n=normalize(i.n);
                float key=saturate(dot(n,float3(.38,.78,-.49)));
                float3 light=.46+key*.67;
                if(_Kind<=6){
                    float side=exp(-abs(abs(p.x)-7.5)*.65-abs(p.y-4)*.45)*(.65+.35*cos(p.z*3.14159));
                    float stage=smoothstep(2,4,p.z);
                    light*=lerp(float3(.56,.53,.72),float3(.98,.88,.82),stage);
                    light+=side*float3(.95,.52,.21);
                    if(_Kind==5&&_Live>0)
                        light+=stage*float3(1,.88,.54)*exp(-.9*pow(abs(p.x-3*sin(_Play)),2));
                    if(_Kind==6&&_Live>0)
                        light+=float3(.28,.36,.57)*saturate(n.z+.21)*(.72+.24*cos(_Play*.8));
                }else if(_Kind==7){
                    float2 d=float2(p.x-4.8*round(p.x/4.8),abs(p.z)-3);
                    light*=float3(.84,.66,.79)+float3(.83,.77,.5)*exp(-.32*dot(d,d));
                    if(p.y<.01)light*=.84+.16*cos(p.x*8)*cos(p.z*8);
                }else{
                    light+=.17;
                    if(p.y<.005)light*=.84+.16*smoothstep(.01,.025,min(frac(p.x),frac(p.z)));
                }
                light*=.79+.21*saturate(p.y*1.4);
                return float4(i.paint.rgb*lerp(light,float3(1.16,1.16,1.16),i.paint.a),1);
            }
            ENDCG
        }
    }
}
