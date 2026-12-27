Shader "Haven/Cutaway" {
    Properties { _Heights ("Floor heights", 2D) = "black" {} }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Inputs { float4 vertex:POSITION; float3 normal:NORMAL; half4 color:COLOR; float3 joints:TEXCOORD0; };
            struct Outputs { float4 screenPos:SV_POSITION; float3 localPos:TEXCOORD0; half3 n:TEXCOORD1; half4 color:COLOR; };
            sampler2D _Heights;
            float4 _Anchor, _RoomBounds, _Visitor, _SunAngle;
            float _Evening, _Passage;
            // Per-resident gesture. A zero height leaves all ordinary meshes
            // on the unmodified path, including outdoor shared walking poses.
            float4 _Conversation;
            float2 bend(float2 p, float angle) {
                float sn,cs; sincos(angle,sn,cs);
                return float2(cs*p.x-sn*p.y,sn*p.x+cs*p.y);
            }
            void pose(inout float3 p,inout float3 n,float3 joints) {
                float h=_Conversation.w;
                if(abs(joints.x)>.0001) {
                    float side=sign(joints.x);
                    float amount=(side>0?_Conversation.x:_Conversation.y)*abs(joints.x);
                    float2 elbow=float2(1.001*h,-.05*h);
                    float2 shoulder=float2(1.274*h,.004*h);
                    // Flex forearm first. Then lift the upper arm and swing it
                    // slightly out, rotating the normals with both links.
                    float flex=-1.52*amount*joints.y;
                    float lift=-.64*amount;
                    p.yz=elbow+bend(p.yz-elbow,flex);
                    p.yz=shoulder+bend(p.yz-shoulder,lift);
                    n.yz=bend(n.yz,lift+flex);
                    float2 pivot=float2(.203*h*side,shoulder.x);
                    p.xy=pivot+bend(p.xy-pivot,side*.41*amount);
                    n.xy=bend(n.xy,side*.41*amount);
                } else if(joints.z>0) {
                    float angle=_Conversation.z*joints.z;
                    float2 neck=float2(1.38*h,.017*h);
                    p.yz=neck+bend(p.yz-neck,angle);
                    n.yz=bend(n.yz,angle);
                }
            }
            Outputs vert(Inputs i) {
                Outputs o;
                if(_Conversation.w>0)pose(i.vertex.xyz,i.normal,i.joints);
                o.screenPos=UnityObjectToClipPos(i.vertex);
                o.localPos=mul(unity_ObjectToWorld,i.vertex).xyz-_Anchor.xyz;
                o.n=UnityObjectToWorldNormal(i.normal);
                o.color=i.color;
                return o;
            }
            half occ(float2 uv,float y,float2 shift) {
                half h=tex2D(_Heights,uv+shift*_RoomBounds.xy).r*6.;
                return saturate((h-y-.07)*4);
            }
            half4 frag(Outputs i):SV_Target {
                float3 p=i.localPos;
                if(i.color.a>.998) {
                    float grid=min(abs(frac(p.x*.5)-.5),abs(frac(p.z*.5)-.5));
                    half edge=saturate(1-length(p.xz*_RoomBounds.xy)*.98);
                    half3 bg=lerp(half3(.038,.09,.14),half3(.147,.253,.298),edge);
                    return half4(bg+saturate(1-grid/max(.003,fwidth(grid)))*.019,1);
                }
                half3 n=i.n;
                float2 uv=(p.xz+n.xz*.09)*_RoomBounds.xy+.5;
                float y=p.y;
                half cover=occ(uv,y,float2(.21,.05))+occ(uv,y,float2(-.21,-.05))+
                           occ(uv,y,float2(-.05,.21))+occ(uv,y,float2(.05,-.21));
                float2 d=_SunAngle.xy;
                half shadow=occ(uv,y+.19,d*.23)*.36+occ(uv,y+.45,d*.48)*.29+
                            occ(uv,y+.84,d*.86)*.23+occ(uv,y+1.38,d*1.35)*.12;
                half3 normalLight=half3(.71,.765,.825)+.11*n.y+.065*n.z;
                half key=saturate(dot(n,normalize(float3(d.x,.84,d.y))));
                half3 lit=normalLight+key*half3(.53,.43,.33)*(1-shadow*.89);
                lit*=1-.059*cover-.12*shadow;
                float2 feet=p.xz-_Visitor.xz;
                half contact=saturate(1-dot(feet,feet)*5)*saturate(1-abs(y-_Visitor.y)*2.6)*_Visitor.w;
                float slide=saturate(dot(feet,-d)*1.25);
                float2 projectedFeet=feet+d*(slide*.8);
                half trail=saturate(1-dot(projectedFeet,projectedFeet)*7)*saturate(1-abs(y-_Visitor.y)*3.8);
                lit*=1-contact*.46-trail*.17*_Visitor.w;
                float2 lamps=(frac(p.xz/float2(4,3.65)+.5)-.5)*2;
                half pool=saturate(1-dot(lamps,lamps));
                lit=lerp(lit,lit*half3(.62,.66,.77)+half3(.37,.225,.065)*pool,_Evening);
                // In the below-grade gallery the visible light rails, wall
                // washers and lift markers are the main sources of light.
                if(_Passage>.5){
                    half falloff=saturate(1-abs(p.z)*.66);
                    half bank=saturate(1-abs(p.y-1.21)*.71);
                    half sky=dot(n,half3(-.32,.76,-.47));
                    half3 tungsten=half3(1,.72,.41);
                    half3 light=half3(.72,.793,.827)+.28*sky+.18*bank*tungsten;
                    light+=half3(.07,.19,.17)*(1-falloff);
                    half field=saturate(1-dot(feet,feet)*.32)*_Visitor.w;
                    light+=half3(.13,.12,.092)*field;
                    lit=light*(1-.063*cover-.136*shadow-.48*contact-.157*trail*_Visitor.w);
                }
                half3 rgb=i.color.rgb*lit;
                rgb=lerp(rgb,i.color.rgb*(1.08+.35*_Evening),i.color.a);
                return half4(rgb,1);
            }
            ENDCG
        }
    }
}
