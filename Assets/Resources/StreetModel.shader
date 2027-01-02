Shader "Haven/StreetModel" {
Properties {
    _BaseMap ("Albedo", 2D)="white"{}
    _SurfaceMap ("Normal XY, roughness, metal", 2D)="white"{}
    _Masonry ("Brick detail", 2D)="gray"{}
    _Render ("Wall detail", 2D)="gray"{}
    _Kind ("Vehicle, resident, building", Float)=0
    _Height ("Height", Float)=1
    // Serialized per-model properties survive Material copies for the
    // reduced mesh, cabin, emergency and station renderers.
    [HideInInspector] _Garment ("Garment cut", Vector)=(.466,.484,.078,8)
    [HideInInspector] _Stubble ("Facial hair fit", Float)=0
    [HideInInspector] _ClothFit ("Checks, flap, short sleeves, coat", Vector)=(0,0,0,0)
    [HideInInspector] _Tailoring ("Clothing detail", Vector)=(0,0,0,0)
    [HideInInspector] _ArmFit ("Arm fit", Vector)=(.14,.47,.01,.14)
    [HideInInspector] _FaceFit ("Head fit", Vector)=(0,0,0,1)
    [HideInInspector] _Eyes ("Eyes", Vector)=(0,0,0,0)
    [HideInInspector] _SkinFit ("Skin fit", Vector)=(1,0,0,0)
    [HideInInspector] _Cheek ("Cheek tone", Vector)=(1,1,1,1)
    [HideInInspector] _Features ("Portrait landmarks", Vector)=(0,1,0,1)
    [HideInInspector] _GaitAge ("Age group", Float)=0
    [HideInInspector] _Cane ("Walking stick", Float)=0
    [HideInInspector] _DoorPivot ("Door hinges", Vector)=(0,0,0,0)
    [HideInInspector] _Boot ("Tailgate hinge", Vector)=(0,0,0,0)
    [HideInInspector] _Windscreen ("Glass bounds", Vector)=(0,0,0,0)
    _Axles ("Rear, front, half track", Vector)=(-1.3,1.3,.75,0)
    _HalfTrack ("Front axle half width", Float)=0.8
    _KitLayer ("Fleet atlas", Float)=0
    _BodyLayer ("Body pigment", Float)=0
    _Livery ("Emergency vehicle markings",2D)="white"{}
    _Response ("Emergency vehicle",Float)=0
    _Delivery ("Delivery paint", Float)=0
    _Stride ("Step, lift phase, moving, stride length", Vector)=(0,0,0,0)
    _Portrait ("Head material",2D)="white"{}
    _Complexion ("Skin relief and features",2D)="white"{}
    _Bones ("Joint palette",2D)="black"{}
    _ActorMotion ("Actor motion",Vector)=(0,0,0,0)
    [HideInInspector] _Src ("Source",Float)=1
    [HideInInspector] _Dst ("Destination",Float)=0
    _Studio ("Portrait", Float)=0
}
SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry" }
    CGINCLUDE
    // Only portrait meshes carry expression weights in UV channel 2.
    // Recorded HAVEN_RIG states include meshes without facial weights.
    // Only new close-up draws opt into the extra vertex stream.
    #ifdef HAVEN_FACE
        #define HAVEN_RIG 1
    #elif defined(HAVEN_RIG)
        // The reduced mesh has no expression stream or portrait hair.
        #define HAVEN_BODY 1
    #endif
// Upgrade NOTE: excluded shader from OpenGL ES 2.0 because it uses non-square matrices
#pragma exclude_renderers gles
    #include "UnityCG.cginc"
    #include "Harbor.cginc"
    #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
    #include "StreetBuffers.cginc"
    StructuredBuffer<uint> _StreetVisible;
    int _StreetOffset;
    static float4 actorStride;
    static float actorModel;
    void SetupStreetInstance(){
        StreetInstance item=_StreetInputs[_StreetVisible[_StreetOffset+unity_InstanceID]];
        actorStride=item.extent;
        actorModel=item.center.w;
        unity_ObjectToWorld=item.world;
        unity_WorldToObject=item.inverseWorld;
    }
    #endif
    float4 _Stride;
    float _RescuePose, _Response;
    #ifdef HAVEN_RIG
    float4 _RescueRows[63];
    #endif
    float4 _Tailoring,_ClothFit;
    float _Stubble;
    float4 _DoorPivot, _Garment, _Windscreen, _Boot, _ArmFit, _FaceFit, _Eyes;
    float4 _SkinFit;
    float _StreetSeconds, _GaitAge, _Cane;
    // One clock for the skinned lid, iris, portrait and tear film.
    // Closing is faster than opening. A staggered onset prevents a
    // commuter group from blinking in lockstep.
    float residentBlink(float seed){
        float period=3.15+2.3*frac(seed*.391+.34);
        float beat=_StreetSeconds/period+seed*.179;
        float onset=.27+.44*frac(floor(beat)*.618034+seed*.521);
        float t=(frac(beat)-onset)*period;
        return smoothstep(-.062,.0,t)*(1-smoothstep(.017,.143,t));
    }
    float4 _Axles;
    float _Height, _Kind, _Studio, _Delivery, _KitLayer, _HalfTrack;
    UNITY_DECLARE_TEX2DARRAY(_CityKits);
    UNITY_DECLARE_TEX2DARRAY(_KitDetails);
    UNITY_DECLARE_TEX2DARRAY(_BodyMasks);
    float _BodyLayer;
    half _HasKitDetails;

    #if defined(HAVEN_RIG) || defined(HAVEN_CAR)
    sampler2D _Bones;
    #ifndef UNITY_PROCEDURAL_INSTANCING_ENABLED
    UNITY_INSTANCING_BUFFER_START(StreetMotion)
        UNITY_DEFINE_INSTANCED_PROP(float4,_ActorMotion)
    UNITY_INSTANCING_BUFFER_END(StreetMotion)
    #endif
    float3x4 jointRows(float bone,float frame){
        float3x4 rows=float3x4(1,0,0,0,0,1,0,0,0,0,1,0);
        #ifdef HAVEN_RIG
        UNITY_BRANCH if(_RescuePose>0){
            int i=clamp(int(bone),0,20)*3;
            rows=float3x4(_RescueRows[i],_RescueRows[i+1],_RescueRows[i+2]);
        }else
        #endif
        {
            float u=(3*bone+.5)/64;
            rows=float3x4(tex2Dlod(_Bones,float4(u,frame,0,0)),
                          tex2Dlod(_Bones,float4(u+1./64,frame,0,0)),
                          tex2Dlod(_Bones,float4(u+2./64,frame,0,0)));
        }
        return rows;
    }
    // Joint indices follow ResidentRig. Rotate forearm about the elbow,
    // then transport that point with the upper arm about the shoulder.
    float2 sleeve(float b){
        float k=b>=13?b-8:b;
        return float2(k>=6 && k<=8 ? 1:0,k>=7 && k<=8 ? 1:0);
    }
    void armPitch(inout appdata_full v,float2 pivot,float angle){
        float s,c; sincos(angle,s,c);
        float2x2 r=float2x2(c,s,-s,c);
        v.vertex.yz=mul(r,v.vertex.yz-pivot)+pivot;
        v.normal.yz=mul(r,v.normal.yz);
        v.tangent.yz=mul(r,v.tangent.yz);
    }
    // Rotate a limb from the scan's rest direction into the solved direction.
    // The elbow pole points slightly outwards, away from the rib cage.
    float3 swingLimb(float3 p,float3 rest,float3 solved){
        float3 axis=cross(rest,solved);
        float3 v=cross(axis,p);
        return p+v+cross(axis,v)/max(.02,1+dot(rest,solved));
    }
    void reachHand(inout appdata_full v,float2 w,float side,float3 target){
        float h=max(1.,_Height);
        float3 shoulder=float3(side*.111,.806,-.006)*h;
        float3 elbow=float3(side*_ArmFit.w,.626,-.011)*h;
        float3 palm=float3(side*_ArmFit.x,_ArmFit.yz)*h;
        float upper=length(elbow-shoulder),lower=length(palm-elbow);
        float3 ray=target-shoulder;
        float dist=max(.001,length(ray));
        ray/=dist;
        dist=clamp(dist,.08,upper+lower-.002);
        float along=(upper*upper-lower*lower+dist*dist)/(2*dist);
        float3 pole=float3(.48*side,-1.,-.38);
        pole=normalize(pole-dot(pole,ray)*ray);
        float3 hinge=shoulder+along*ray+sqrt(max(0.,upper*upper-along*along))*pole;
        float3 u=normalize(elbow-shoulder),b=normalize(palm-elbow);
        float3 a=normalize(hinge-shoulder),f=normalize(shoulder+dist*ray-hinge);
        float3 p=v.vertex.xyz;
        float3 up=shoulder+swingLimb(p-shoulder,u,a);
        float3 lo=hinge+swingLimb(p-elbow,b,f);
        v.vertex.xyz=p+(up-p)*w.x+(lo-up)*w.y;
        float3 n=v.normal,t=v.tangent.xyz;
        v.normal=normalize(n*(1-w.x)+swingLimb(n,u,a)*(w.x-w.y)+swingLimb(n,b,f)*w.y);
        v.tangent.xyz=normalize(t*(1-w.x)+swingLimb(t,u,a)*(w.x-w.y)+swingLimb(t,b,f)*w.y);
    }
    // Both the color and shadow passes use the same bone transforms.
    void pose(inout appdata_full v,out float2 action){
        action=0;
        #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
        float4 state=actorStride;
        #else
        float4 state=UNITY_ACCESS_INSTANCED_PROP(StreetMotion,_ActorMotion);
        if(_Stride.z>0||_Stride.w!=0)state=_Stride;
        #endif
        float4 part=v.texcoord1;
        #ifdef HAVEN_RIG
        // The integral channel identifies a pose. Transit packs a stable
        // resident palette in the fractional part for both batching paths.
        bool featured=state.w>16||_Studio>.5;
        if(state.w>16)state.w-=32;
        float mode=round(state.w);
        float packedLook=(state.w-mode)*16384;
        float identity=round(packedLook);
        float years=saturate((packedLook-identity)*(16./6.));
        float code=max(0,identity-1);
        float dye=identity==0?0:fmod(code,16)+1;
        float headwear=fmod(floor(code/16),8);
        float build=fmod(floor(code/128),4)-1.5;
        // Keep the source texture and bind rig. Fitted pieces have
        // their own finish code and follow the head in every animation.
        UNITY_BRANCH if(part.w>0){
            float piece=floor(part.w*.1+.01);
            bool active=(piece==1&&(headwear==1||headwear==6))||
                (piece==2&&headwear==2)||(piece==3&&(headwear==3||headwear==6))||
                (piece==4&&headwear==4);
            if(_Garment.w==7 && piece!=3)active=false;
            if(piece==6)active=_Studio>1.5||(_Studio<.5&&identity>0&&
                (_Season.z>.26+frac(code*.276)*.53||headwear==5&&_Tailoring.x>.5));
            if(piece==7||piece==8)active=true;
            if(piece==9)active=identity>0&&(headwear==7||headwear==0&&build<0)&&
                ((mode==0&&state.x<.667)||mode==6||mode==7||mode==10||mode==-3);
            if(mode==5 && piece!=7)active=piece==5;else if(piece==5)active=false;
            if(!active){
                v.vertex.xyz=float3(0,.92*_Height,0);
                part=float4(4,4,0,part.w);
            }else if(piece==9){
                // Soft lag from the wearer's stride, anchored at the straps.
                float settle=1-smoothstep(.63,.81,v.vertex.y/_Height);
                v.vertex.z-=settle*(.006+.006*sin(18.84956*state.x+code));
            }
            else if(piece==3&&_Garment.w<8){
                v.vertex.x*=.89;
                v.vertex.y+=_Garment.w==6?.022:.011;
            }else if(piece==6){
                // Collapse unused pieces before skinning. Keep the two raised
                // folds clear of the jaw as the wearer turns.
                v.vertex.z+=.003*sin(_StreetSeconds*2.4+code)*saturate(v.vertex.z*12);
            }else if(piece<3&&_Garment.w<8)v.vertex.y=.955*_Height+(v.vertex.y-.955*_Height)*.83;
        }
        bool steering=mode==-9;
        bool boarding=mode==-10;
        bool railing=mode==-11;
        bool strap=mode==-12;
        float grip=state.y;
        float heightAtGrip=state.z;
        if(strap)state.yz=0;
        float sit=boarding?saturate(state.z):1;
        state.w=steering||boarding?-2:railing||strap?-3:mode;
        // Keep the stick rigid, folding the lower shaft into the handle
        // when the resident needs both hands to ride or drive.
        bool caneHand=_Cane>.5 && part.x==16;
        if(caneHand && ((state.x>.667&&state.w==0)||state.w==5||state.w==-2||state.w==-5)
           && v.vertex.y<.727 && abs(v.vertex.z-.072)<.037)
            v.vertex.xyz=float3(.275,.769,.072);
        float joint=part.x>=13?part.x-8:part.x;
        float torso=v.vertex.y/max(_Height,1);
        bool arm=joint>=5&&joint<=8;
        float sleeveMask=lerp(sleeve(part.x).x,sleeve(part.y).x,part.z);
        float hem=lerp(_Garment.x,_Garment.y,sleeveMask);
        float cloth=smoothstep(hem-.012,hem+.018,torso)*(1-smoothstep(.793,.846,torso));
        if(arm&&joint==8)cloth*=smoothstep(.478,.525,torso);
        if(!arm&&torso<hem)
            cloth=-smoothstep(_Garment.z,_Garment.z+.025,torso)*(1-smoothstep(hem-.038,hem,torso));
        if(identity>0 && !caneHand){
            // Slight independent changes to waist, shoulder span and stature.
            // Leave feet fixed and preserve the grips of riders.
            float width=smoothstep(.28,.55,torso)*(1-smoothstep(.76,.87,torso));
            v.vertex.x*=1+width*build*.054;
            v.vertex.z*=1+width*build*.065;
            if(_Studio<.5 && _Season.z>.05 && _Garment.w<9){
                // Additional insulation in cold weather, tapering into neck
                // and wrists. Wear the same underlying mesh and palette.
                float coat=_Season.z*smoothstep(.39,.52,torso)*(1-smoothstep(.77,.86,torso));
                v.vertex.x*=1+.044*coat;
                v.vertex.z*=1+.106*coat;
                if(arm&&joint!=8&&_ClothFit.z<.5)cloth=lerp(cloth,1,coat);
            }
        }
        // All accents run in bind space before solving hands or applying
        // bones. Both the shadow caster and colour pass see the same pose.
        float speech=0;
        float3 toEye=unity_ObjectToWorld._m03_m13_m23-_WorldSpaceCameraPos;
        UNITY_BRANCH if(dot(toEye,toEye)<1024 && identity>0){
            float pulse=_StreetSeconds*(1.34+frac(code*.787)*.78)+code;
            #ifdef HAVEN_FACE
            if(featured && part.w==0 && torso>.79){
                // Small jaw movement and an asymmetric brow response in
                // conversation. Measurements and fit stay in bind space.
                float3 q=(v.vertex.xyz-_FaceFit.xyz)*1000;
                float front=smoothstep(-90,-29,q.z)*(1-smoothstep(38,75,abs(q.x)));
                float jaw=smoothstep(_SkinFit.x*.5,_SkinFit.x+6,_Eyes.z-q.y);
                float voice=state.w==-3&&!railing?saturate(-state.y*2):0;
                float vowel=.51+.31*sin(pulse*6.2)+.18*sin(pulse*10.1);
                speech=voice*vowel;
                // Repeated casts share a scan but retain a stable individual
                // jaw and nose profile across trips. Fade to the base fit at
                // the portrait boundary. Leave hair, eyewear and collar fixed.
                float closeFit=1-smoothstep(64,225,dot(toEye,toEye));
                float widthBias=frac(code*.618034)-.5;
                float noseBias=frac(code*.381+.27)-.5;
                float lower=smoothstep(9,43,_Eyes.z-q.y)*(1-smoothstep(82,112,_Eyes.z-q.y));
                float cheek=smoothstep(-116,-53,q.z)*(1-smoothstep(64,83,abs(q.x)));
                float nose=(1-smoothstep(4,16,abs(q.x)))*(1-smoothstep(6,22,abs(q.y)));
                v.vertex.x+=closeFit*cheek*lower*widthBias*q.x*.000103;
                v.vertex.z+=closeFit*front*nose*noseBias*.004;
                // Age the soft tissue around the cheekbone and chin. The
                // actual lids and mouth stay on their scanned landmarks.
                float pad=smoothstep(15,34,abs(q.x))*(1-smoothstep(52,70,abs(q.x)));
                float midFace=1-smoothstep(5,22,abs(_Eyes.z-q.y-29));
                v.vertex.y-=closeFit*cheek*years*pad*midFace*.0043;
                float jowl=smoothstep(36,58,_Eyes.z-q.y)*(1-smoothstep(66,95,_Eyes.z-q.y));
                v.vertex.y-=closeFit*cheek*pad*jowl*years*.005;
                v.vertex.x+=closeFit*cheek*pad*jowl*years*q.x*.000061;
                v.vertex.z+=closeFit*cheek*pad*midFace*(.0025-.007*years);
                float chin=smoothstep(8,22,_Eyes.z-q.y-_SkinFit.x);
                v.vertex.z+=closeFit*front*chin*(.005*widthBias+.002*years);
                // Let loose hair follow the shoulders with a shorter,
                // delayed arc. Keep the hairline and helmet fixed.
                if(_SkinFit.y>1.5&&part.x<=4){
                    float loose=smoothstep(25,144,_Eyes.z-q.y)*smoothstep(69,94,abs(q.x))*
                        (1-smoothstep(-70,-33,q.z))*(1-smoothstep(123,168,abs(q.x)));
                    float swing=sin(pulse*2.2+q.y*.012)+.47*sin(pulse*3.1+q.x*.014);
                    v.vertex.xz+=loose*float2(.0047*swing,.0026*sin(pulse*2.4+q.y*.01));
                }
                float brow=(1-smoothstep(6,23,abs(q.y-_Eyes.z-16)))*smoothstep(-20,23,q.x);
                v.vertex.y+=front*voice*(brow*.0023*sin(pulse*1.72)-jaw*vowel*.0046);
            }
            if(torso>.78 && part.w==0 && abs(v.texcoord2.w)<.01){
                float blink=residentBlink(fmod(code,16));
                float talk=state.w==-3&&state.y<-.26?saturate(-state.y)*(.5+.5*sin(_StreetSeconds*18.5+code)):0;
                float smile=state.w==-3?.42+.36*sin(pulse*1.9):.09;
                v.vertex.y+=dot(v.texcoord2,float4(blink,smile,talk,sin(pulse)));
            }
            #endif
            #ifdef HAVEN_FACE
            // Shift weight at rest and glance to one side on free walks.
            // Keep grip targets, working poses and the soles undisturbed.
            if((state.w==-3||state.w==0&&state.x<.667)&&torso>.754){
                float gaze=sin(pulse*.68)*.054+sin(pulse*.29)*.045;
                float angle=gaze*smoothstep(.76,.882,torso);
                float2x2 turn=float2x2(1-.5*angle*angle,angle,-angle,1-.5*angle*angle);
                v.vertex.xz=mul(turn,v.vertex.xz);
                v.normal.xz=mul(turn,v.normal.xz);
                v.tangent.xz=mul(turn,v.tangent.xz);
            }
            if(!arm&&_Tailoring.x>.5&&torso<.51&&torso>_Garment.x-.018&&state.w==0&&state.x<.667){
                float hemMotion=(1-smoothstep(_Garment.x,.515,torso))*saturate(cloth);
                float flutter=sin(pulse*2.1+v.vertex.x*12);
                float2 breeze=mul((float3x3)unity_WorldToObject,float3(_GroveWind.x,0,_GroveWind.y)).xz;
                v.vertex.xz+=hemMotion*(.006+.003*flutter)*breeze;
                v.vertex.z+=hemMotion*(.009*flutter-.016*state.z);
                v.vertex.x+=hemMotion*.007*sin(pulse*1.35);
            }
            #endif
            if(featured&&state.w==0&&state.x<.667&&torso>.29&&!arm&&part.w==0){
                // Compress the fabric on the advancing hip. Follow the
                // bind-space seam so the fold stays attached to the leg.
                float knee=1-smoothstep(.012,.075,abs(torso-.315));
                float waist=1-smoothstep(.018,.082,abs(torso-_Garment.x));
                float wave=state.x*9.42478+step(0,v.vertex.x)*3.14159;
                float tuck=sin(145*torso+2*sin(wave)+abs(v.vertex.x)*9);
                v.vertex.z+=.0036*tuck*(waist*saturate(cloth)+knee*abs(cloth))*
                    (.58+.42*sin(wave))*smoothstep(.028,.092,v.vertex.z);
            }
            if(torso>.5&&torso<.86&&!arm&&state.w!=-5){
                float chest=smoothstep(.5,.71,torso)*(1-smoothstep(.76,.86,torso));
                v.vertex.z+=.005*chest*sin(pulse)*saturate(v.vertex.z*12);
                v.vertex.y+=.0028*chest*sin(pulse);
            }
        }
        // Positive values are accessory codes. The negative range carries
        // the interpolated sleeve weight for material boundaries.
        v.texcoord1.w=part.w>0?part.w:-sleeveMask;
        // Preserve the integral trouser palette. The fractional channel
        // carries the same vowel envelope that moved this resident's jaw.
        v.texcoord1.y=identity>0?floor(code/512)+.375*speech:0;
        // The interaction batches carry a local grip target in metres. -6
        // mirrors it across both palms, -7 drives only the right arm, and
        // -8 puts the second grip farther down a moving broom handle.
        UNITY_BRANCH if(state.w==-12){
            // Move into the embrace over planted feet. A slight offset to
            // the wearer's right leaves room for the other person's cheek.
            float u=saturate(state.y);
            float h=v.vertex.y/max(1,_Height);
            float side=v.vertex.x<0?-1:1;
            float2 weights=lerp(sleeve(part.x),sleeve(part.y),part.z);
            if(weights.x>.001){
                float3 hand=lerp(float3(side*.23,.88,.143),
                    float3(side*.216,1.232+state.x*.092,.31),u);
                reachHand(v,weights,side,hand);
            }
            float lean=smoothstep(.05,.81,h)*u;
            v.vertex.z+=.284*lean;
            v.vertex.x+=.105*smoothstep(.70,.92,h)*u;
            v.vertex.y-=.045*lean;
        }else if(state.w<=-6){
            float2 w=lerp(sleeve(part.x),sleeve(part.y),part.z);
            float side=v.vertex.x<0?-1:1;
            float3 grip=state.xyz;
            if(state.w==-6)grip.x*=side;
            if(state.w==-8&&side<0)grip=lerp(float3(.264,1.42,.094),grip,.32);
            UNITY_BRANCH if(w.x>.001 && (side>0||state.w!=-7)){
                if(state.w==-8&&side>0)grip=lerp(float3(.264,1.42,.094),grip,.097);
                reachHand(v,w,side,grip);
            }
            // Look toward the hands. Both shoes remain on the ground.
            float tilt=clamp((_Height*.76-state.y)*.31,-.08,.19);
            float bend=smoothstep(.75,.89,torso)*tilt;
            armPitch(v,float2(.79*_Height,0),-bend);
        }
        UNITY_BRANCH if(state.w==-4){
            // Stagger both feet on the narrow deck. Hold the bars with the
            // same two-arm solver as the other upright gestures.
            float plant=1-smoothstep(.14,.50,torso);
            v.vertex.z+=sign(v.vertex.x)*.129*plant;
            v.vertex.x*=1-.68*plant;
            state.w=-3;
        }
        UNITY_BRANCH if(state.w==-2 || state.w==-3 || state.w==-5){
            float gesture=steering||railing?0:boarding?.31*sit:state.w==-2?state.z:state.y;
            float2 weights=lerp(sleeve(part.x),sleeve(part.y),part.z);
            float side=v.vertex.x<0?-1:1;
            if(steering&&weights.x>.001){
                float sn,cs;
                sincos(state.z*1.64,sn,cs);
                reachHand(v,weights,side,float3(side*.171*cs,1.196-side*.166*sn,.381+.033*side*sn));
            }
            if(railing&&weights.x>.001)
                reachHand(v,weights*state.y,side,float3(side*.193,.923,.337));
            if(strap&&side*grip>0&&weights.x>.001)
                reachHand(v,weights,side,float3(side*.35,heightAtGrip,.248));
            if(gesture<0&&side<0)gesture=0;
            if(state.w==-2&&side>0)gesture=min(gesture,.68);
            UNITY_BRANCH if(weights.x>0 && abs(gesture)>.001){
                float h=max(1.,_Height);
                float reach=saturate(abs(gesture));
                float bite=saturate(abs(gesture)-1);
                armPitch(v,h*float2(.626,-.011),weights.y*(1.13*reach+.37*bite));
                armPitch(v,h*float2(.806,-.006),weights.x*(.43*reach+.62*bite));
                // Bring the eating hand inward as the elbow rises.
                v.vertex.x-=side*h*.105*bite*weights.y;
            }
        }
        // The rig's neutral mesh faces +Z. Fold the thigh forward and
        // keep the shins vertical, with the hips just above the bench.
        UNITY_BRANCH if(state.w==-2 || state.w==-5){
            bool carSeat=state.w==-5;
            float3 start=v.vertex.xyz;
            float height=max(_Height,1.0);
            float knee=.267*height,hip=.506*height;
            float y=v.vertex.y;
            float thigh=saturate((y-knee)/(hip-knee));
            // A low hand may overlap the thigh in bind height. Keep arm
            // vertices in the upper body frame through the entire sit.
            float body=max(sleeveMask,smoothstep(hip-.064*height,hip+.03*height,y));
            float leg=(1-body)*(1-smoothstep(knee-.05*height,knee+.043*height,y));
            float fold=1-body-leg;
            float z=v.vertex.z;
            float lean=(carSeat?.24:state.y)*body;
            float yaw=(carSeat?0:state.x)*smoothstep(.66,.91,y/height);
            float2x2 seatedTurn=float2x2(1-.5*yaw*yaw,yaw,-yaw,1-.5*yaw*yaw);
            v.vertex.xz=mul(seatedTurn,v.vertex.xz);
            v.normal.xz=mul(seatedTurn,v.normal.xz);
            v.tangent.xz=mul(seatedTurn,v.tangent.xz);
            z=v.vertex.z+lean*(y-hip);
            y-=lean*v.vertex.z;
            // Rotate the front of the trousers upwards. A negative Z
            // coefficient would invert the winding and cull the entire lap.
            v.vertex.y=leg*(y+.46-knee)+fold*(.472+.89*z)+body*(y+.48-hip);
            v.vertex.z=z*(1-.78*fold)+(1-body)*(1-thigh)*(hip-knee);
            float bend=fold*(carSeat?state.x:sit);
            float2x2 kneeTurn=float2x2(1-bend,bend,-bend,1-bend);
            v.normal.yz=mul(kneeTurn,v.normal.yz);
            v.tangent.yz=mul(kneeTurn,v.tangent.yz);
            if(boarding){
                v.vertex.xyz=lerp(start,v.vertex.xyz,sit);
                v.vertex.z+=.114*body*sit*(1-sit)*4;
            }
            if(carSeat){
                v.vertex.y-=.092*body;
                start.z+=state.z*max(0,start.y-hip);
                v.vertex.xyz=lerp(start,v.vertex.xyz,state.x);
            }
        }
        else if(state.w==-3){
            float h=v.vertex.y/max(_Height,1.0);
            float a=state.x*smoothstep(.68,.88,h);
            float2x2 twist=float2x2(1-.5*a*a,a,-a,1-.5*a*a);
            v.vertex.xz=mul(twist,v.vertex.xz);
            v.normal.xz=mul(twist,v.normal.xz);
            v.tangent.xz=mul(twist,v.tangent.xz);
            float sway=state.x*.105;
            float hips=smoothstep(.045,.52,h);
            v.vertex.x+=sway*hips;
            v.vertex.y-=abs(sway)*.51*hips;
            v.vertex.z+=abs(sway)*.72*sin(saturate(h/.52)*3.14159);
            float bow=state.z*smoothstep(.46,.82,h);
            v.vertex.z+=bow*max(0,v.vertex.y-.47*_Height);
            v.vertex.y-=bow*v.vertex.z;
        }
        else if(state.z>0 && state.w> -6){
            UNITY_BRANCH if(state.w==1){
                // Flex the elbow in bind space before transporting the arm
                // with its normal gait, preserving the shoulder pivot.
                float2 weights=lerp(sleeve(part.x),sleeve(part.y),part.z);
                if(weights.y>.001)armPitch(v,_Height*float2(.626,-.011),1.13*weights.y);
            }
            bool waiting=state.w==8&&state.x<0;
            if(waiting)state.x=0;
            float3x4 skin=jointRows(part.x,state.x);
            UNITY_BRANCH if(part.z>0)skin=lerp(skin,jointRows(part.y,state.x),part.z);
            UNITY_BRANCH if(state.w>=6){
                float3x4 still=float3x4(1,0,0,0,0,1,0,0,0,0,1,0);
                if(waiting)skin=still;
                bool pair=state.w==6||state.w==7;
                float turn=pair?state.y*(.24+.19*sin(_StreetSeconds*1.86)):state.y;
                float neck=smoothstep(.77,.89,torso);
                if(neck>.001 && state.w!=9){
                    float c,s;sincos(turn*neck,s,c);
                    float2x2 swivel=float2x2(c,s,-s,c);
                    v.vertex.xz=mul(swivel,v.vertex.xz);
                    v.normal.xz=mul(swivel,v.normal.xz);
                    v.tangent.xz=mul(swivel,v.tangent.xz);
                }
                float side=sign(v.vertex.x);
                float2 weights=lerp(sleeve(part.x),sleeve(part.y),part.z);
                if(state.w==11 && weights.x>.001 && side>0){
                    float wave=sin(_StreetSeconds*8.7+code);
                    reachHand(v,weights*state.z,side,float3(.31+.072*wave,_Height*.877,.291));
                    skin=lerp(skin,still,weights.x*state.z);
                }
                if(weights.x>.001&&((state.w==6&&state.y==side)||(state.w==8&&side>0)||state.w==9)){
                    float3 goal=state.w==6?float3(side*.422,.986+.014*sin(_StreetSeconds*3.8),.067+.072*sin(_StreetSeconds*3.8)):
                        state.w==8?float3(.193,_Height*.723,.278):float3(side*.271,.978,.35);
                    reachHand(v,weights,side,goal);
                    skin=lerp(skin,still,weights.x);
                }
            }
            UNITY_BRANCH if(state.w==3||state.w==4){
                float2 weights=lerp(sleeve(part.x),sleeve(part.y),part.z);
                float side=state.w==4?1:state.y;
                if(weights.x>0&&side*v.vertex.x>0){
                    float3 goal=state.w==3?float3(side*.409,.93,.068):float3(.229,1.13,.37);
                    float amount=state.w==3?1:state.y;
                    reachHand(v,weights*amount,side,goal);
                    skin=lerp(skin,float3x4(1,0,0,0,0,1,0,0,0,0,1,0),weights.x*amount);
                }
            }
            UNITY_BRANCH if(state.w==2){
                // Hold the pushchair while hips, legs and spine keep walking.
                float2 w=lerp(sleeve(part.x),sleeve(part.y),part.z);
                if(w.x>.001){
                    armPitch(v,_Height*float2(.626,-.011),.88*w.y);
                    armPitch(v,_Height*float2(.806,-.006),.34*w.x);
                    skin=lerp(skin,float3x4(1,0,0,0,0,1,0,0,0,0,1,0),w.x);
                }
            }
            v.vertex.xyz=mul(skin,v.vertex);
            // Secondary walk motion only above the pelvis. Preserve the
            // authored foot contacts, partner grips and cyclist poses.
            if(state.w==0 && state.x<.667 && _GaitAge!=0 && !caneHand){
                float stride=sin(state.x*9.424778);
                float upper=smoothstep(.42,.78,torso);
                float lift=_GaitAge<0?.026:-.009;
                v.vertex.y+=lift*upper*stride*stride;
                v.vertex.x+=upper*stride*(_GaitAge<0?.012:.019);
                if(_GaitAge>0)v.vertex.z+=.094*max(0,v.vertex.y-.48*_Height);
            }
            if(featured&&state.w==0&&state.x<.667&&!caneHand){
                // Counter-rotate the upper body with the loaded foot. Keep
                // the planted sole and knee positions exactly as baked.
                float roll=sin(state.x*9.424778+.35)*(.024+.037*frac(code*.331));
                float twist=roll*smoothstep(.49,.71,torso)*(1-.64*smoothstep(.78,.91,torso));
                v.vertex.xz+=twist*float2(v.vertex.z,-v.vertex.x);
                v.normal.xz+=twist*float2(v.normal.z,-v.normal.x);
                v.tangent.xz+=twist*float2(v.tangent.z,-v.tangent.x);
            }
            if(state.w==5){
                // Clear the bodywork on powered scooters, whose footrests sit
                // outboard of the crank line on the pedal rig.
                float lower=1-smoothstep(.48,.88,v.vertex.y);
                v.vertex.x+=sign(v.vertex.x)*lower*.092;
                v.vertex.y+=lower*.061;
            }
            if(state.x>.667 && (state.w==0||state.w==5)){
                // Unweight the left crank at a stop. The hands and planted
                // wheel line are outside the leg mask.
                float foot=(1-smoothstep(.23,.93,v.vertex.y))*step(v.vertex.x,-.025)*saturate(state.y);
                v.vertex.x-=foot*.095;
                v.vertex.y=max(.018,v.vertex.y-foot*.34);
                if(arm&&joint!=8)cloth=lerp(cloth,1,saturate(_CityWeather.z*2));
            }
            if(state.w==1){
                v.vertex.z+=.14*max(0,v.vertex.y-.48*_Height);
                v.vertex.y+=.066*abs(sin(state.x*9.42478));
            }
            v.normal=normalize(mul((float3x3)skin,v.normal));
            v.tangent.xyz=normalize(mul((float3x3)skin,v.tangent.xyz));
        }
        if(identity>0&&state.w>-6&&state.w!=-2&&state.w!=-5&&state.w!=3&&state.w!=4&&state.w<6&&state.x<.667)
            v.vertex.y*=1+(floor(code/1024)-1.5)*.022;
        if(identity>0&&state.w==0&&state.x<.667){
            // Rotate from the hips, keeping planted feet fixed.
            float rise=max(0,v.vertex.y-.47*_Height);
            v.vertex.z+=rise*(.044*years+.012*(frac(code*.367)-.5));
            v.vertex.x+=rise*.009*sin(state.x*9.42478)*step(.01,state.x);
        }
        action=float2(dye+(featured?32:0)+years*.375,cloth);return;
        #else
        // Suppress rigid delivery racks and refrigeration fittings only.
        if(_Response>0 && part.x<0 && v.vertex.y>2.13)v.vertex.xyz=float3(0,1,0);
        // Parked placements carry bounding extents in this stream (w=0).
        // y = +/-4 is reserved for door surfaces, including the glass
        // and interior. The signed angle is computed once per instance.
        if(state.w==4 && part.y==8){
            v.vertex.y=min(_DoorPivot.w,v.vertex.y+state.x*(_DoorPivot.w-_DoorPivot.z));
        }
        if(state.w==7 && part.y==9){
            float2x2 lid=float2x2(state.x,-state.y,state.y,state.x);
            v.vertex.yz=_Boot.xy+mul(lid,v.vertex.yz-_Boot.xy);
            v.normal.yz=mul(lid,v.normal.yz);
            v.tangent.yz=mul(lid,v.tangent.yz);
        }
        // The scanned treads are slightly eccentric. Restore the rolling
        // radius outside the rim so spin cannot open a gap every revolution.
        if(_ReliefScale>0 && _Studio<.5 && part.x>0 && _KitLayer<.5 && _HalfTrack>0 && _Axles.w>0){
            float2 radial=v.vertex.yz-part.xy;
            float r=max(.0001,length(radial));
            v.vertex.yz=part.xy+radial*lerp(1.,part.x/r,saturate((r/part.x-.74)/.12));
        }
        bool rear=state.w==5||state.w==6;
        UNITY_BRANCH if((rear||state.w==2||state.w==3) && part.y==(state.w==2||state.w==5?1:-1)*(rear?5:4)){
            float2 anchor=float2(sign(part.y)*_DoorPivot.x,rear?-.297:_DoorPivot.y);
            float2x2 hinge=float2x2(state.x,-state.y,state.y,state.x);
            v.vertex.xz=anchor+mul(hinge,v.vertex.xz-anchor);
            v.normal.xz=mul(hinge,v.normal.xz);
            v.tangent.xz=mul(hinge,v.tangent.xz);
        }
        // Brush pivots share UV1 with cabin and glazing masks. Consume the
        // pivot here and let the material sample the original fibre texture.
        bool brush=part.x==-1 && part.z==2;
        if(brush)v.texcoord1.xyz=float3(0,0,-1);
        if(state.w<0){
            // Chassis motion is separate from the rotating, grounded hubs.
            float springs=round(frac(state.z)*65536);
            state.z=floor(state.z);
            UNITY_BRANCH if(springs>0 && part.x<=0 && !brush){
                float3 q=fmod(floor(springs/float3(1,32,1024)),32)-15;
                float3 axis=float3(q.x*.001745329,0,q.y*.002181662);
                v.vertex.xyz+=cross(axis,v.vertex.xyz);
                v.vertex.y+=q.z/750.;
                v.normal+=cross(axis,v.normal);
                v.tangent.xyz+=cross(axis,v.tangent.xyz);
            }
            if(brush){
                float s=state.y*sign(part.y);
                float2x2 spin=float2x2(state.x,-s,s,state.x);
                v.vertex.xz=part.yz+mul(spin,v.vertex.xz-part.yz);
                v.normal.xz=mul(spin,v.normal.xz);
                v.tangent.xz=mul(spin,v.tangent.xz);
            }else if(part.x>0){
                float2x2 spin=float2x2(state.x,-state.y,state.y,state.x);
                v.vertex.yz=part.xy+mul(spin,v.vertex.yz-part.xy);
                v.normal.yz=mul(spin,v.normal.yz);
                v.tangent.yz=mul(spin,v.tangent.yz);
                // Steer each front wheel about its own kingpin, after rolling.
                if(part.y>0 && abs(state.w+1)>.0005){
                    float s,c;
                    sincos(state.w+1,s,c);
                    float2x2 steer=float2x2(c,s,-s,c);
                    float2 center=float2(sign(v.vertex.x)*(_KitLayer>.5?abs(part.z):_HalfTrack),part.y);
                    v.vertex.xz=center+mul(steer,v.vertex.xz-center);
                    v.normal.xz=mul(steer,v.normal.xz);
                    v.tangent.xz=mul(steer,v.tangent.xz);
                }
            }
            action=float2(1,state.z);return;
        }
        action=float2(0,_KitLayer>.5?state.z:0);return;
        #endif
    }
    #else
    void pose(inout appdata_full v,out float2 action){action=0;}
    #endif
    #include "VehicleGrade.cginc"
    void gradeVehicle(inout appdata_full v){
        #ifdef HAVEN_CAR
        if(_ReliefScale<=0||_Studio>.5)return;
        float3 part=v.texcoord1.xyz;
        float track=_KitLayer>.5?abs(part.z):_Axles.z;
        float2 wheel=part.x>0?float2(sign(v.vertex.x)*track,part.y):float2(0,0);
        fitWheels(v.vertex,v.normal,_Axles.xyz,wheel);
        #endif
    }
    ENDCG
    Pass {
        Tags { "LightMode"="ForwardBase" }
        Blend [_Src] [_Dst]
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ HAVEN_RIG HAVEN_FACE HAVEN_CAR HAVEN_PROXY
        #pragma target 4.5 PROCEDURAL_INSTANCING_ON
        #pragma instancing_options procedural:SetupStreetInstance
        #pragma multi_compile_local_fragment _ HAVEN_FOLLOW
        #include "AutoLight.cginc"
        #include "Follow.cginc"
        #include "StreetReflection.cginc"
        #if !defined(HAVEN_RIG) && !defined(HAVEN_CAR) && !defined(HAVEN_PROXY)
        #include "RoomProjection.cginc"
        #endif
        sampler2D _Livery;
        #ifdef HAVEN_RIG
        sampler2D _Portrait;
        #include "Complexion.cginc"
        // Bind-space eye sockets. Evaluate a rounded cornea beneath a moving
        // almond-shaped lid. Keep the iris fixed as the upper lid closes.
        half3 portraitEye(half3 base,float2 q,float seed,float coverage){
            float mid=(_Eyes.x+_Eyes.y)*.5;
            float x=q.x>mid?q.x-_Eyes.x:_Eyes.y-q.x;
            float y=q.y-_Eyes.z;
            if(_Eyes.w<1||abs(x)>21||abs(y)>12)return base;
            float u=x/_Eyes.w;
            float aa=clamp(fwidth(y)*.63,.55,2.1);
            float open=saturate(1-u*u);
            float blink=residentBlink(seed);
            float bottom=-3.8*open+.92*u;
            float top=bottom+(1-blink)*8.5*open;
            float edge=1-smoothstep(.86,1.05,abs(u));
            float white=smoothstep(-aa,aa,min(y-bottom,top-y))*edge*(1-blink);
            float2 shift=residentGaze(seed);
            float2 iris=float2(x+(q.x>mid?1.3:-1.3)*shift.x,y-.78+shift.y);
            float r=length(iris);
            float green=frac(seed*.617+_Eyes.x*.143);
            half3 hue=lerp(half3(.275,.165,.11),half3(.16,.307,.355),smoothstep(.53,.92,green));
            half shade=lerp(.67,1,smoothstep(.17,.78,base.r));
            float irisSize=clamp(_Eyes.w*.40,5.15,6.42);
            half3 lens=lerp(half3(.728,.711,.69)*shade,hue*(.88+.13*sin(r*2.3)),1-smoothstep(irisSize-.48-aa,irisSize+aa,r));
            lens*=.52+.48*smoothstep(.08,.88,abs(r-irisSize));
            float pupil=lerp(1.82,2.98,saturate(_Night+.29*_Dusk));
            lens=lerp(half3(.039,.031,.026),lens,smoothstep(pupil-aa,pupil+.69+aa,r));
            lens*=.68+.32*smoothstep(.1,2.4,top-y);
            float2 spot=iris-float2(q.x>mid?1.8:-1.8,1.5);
            lens+=.57*exp(-dot(spot,spot)*.79);
            half3 result=lerp(base,lens,white);
            result*=1-edge*(.49*(1-smoothstep(.16,1.37+aa*.3,abs(y-top)))+
                .13*(1-smoothstep(0,1.65,abs(y-top-3.3)))*open);
            return lerp(base,result,coverage);
        }
        #endif
        sampler2D _BaseMap, _SurfaceMap, _Masonry, _Render;
        #ifdef HAVEN_PROXY
        half4 _ProxyPalette[48];
        #endif
        struct v2f {
            float4 pos:SV_POSITION;
            float3 wp:TEXCOORD0;
            float2 uv:TEXCOORD1;
            half3 n:TEXCOORD2;
            half4 t:TEXCOORD3;
            SHADOW_COORDS(4)
            float height:TEXCOORD5;
            nointerpolation half lot:TEXCOORD6;
            half4 proxy:TEXCOORD7;
            #if !defined(HAVEN_RIG) && !defined(HAVEN_CAR) && !defined(HAVEN_PROXY)
            nointerpolation float buildingOwner:TEXCOORD8;
            #endif
            #ifdef HAVEN_RIG
            float3 bindPos:TEXCOORD8;
            #endif
            #ifdef HAVEN_CAR
            nointerpolation half pigment:TEXCOORD8;
            half3 screenPos:TEXCOORD9;
            #endif
        };
        v2f vert(appdata_full v){
            UNITY_SETUP_INSTANCE_ID(v);
            v2f o;
            #ifdef HAVEN_RIG
            o.bindPos=v.vertex.xyz;
            #endif
            float2 motion;pose(v,motion);gradeVehicle(v);
            o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);
            o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
            o.uv=v.texcoord.xy;
            o.height=v.vertex.y;
            #ifdef HAVEN_PROXY
            o.proxy=v.color;
            #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
            // Tags 32/64/96 select per-instance colours. Keep the glass
            // (3) and actual lamp intensities (170/235) untouched.
            if(v.color.a>.1 && v.color.a<.4){
                int tag=(int)round(v.color.a*(255.0/32.0));
                o.proxy=_ProxyPalette[clamp((int)actorModel*3+tag-1,0,47)];
            }
            #endif
            #elif defined(HAVEN_CAR)
            o.screenPos=v.vertex.xyz;
            o.pigment=(_BodyLayer>.5 || _Response==2)?floor(motion.y*.5):0;
            o.proxy=half4(v.texcoord1.zw,min(0,v.texcoord1.x),motion.x+motion.y-2*floor(motion.y*.5));
            #elif defined(HAVEN_RIG)
            o.proxy=half4(motion,v.texcoord1.w,v.texcoord1.y);
            #else
            o.proxy=v.color;
            #endif
            // Stable palette across both LODs, including the indirect path.
            float2 cell=floor(unity_ObjectToWorld._m03_m23/16+.5);
            #if !defined(HAVEN_RIG) && !defined(HAVEN_CAR) && !defined(HAVEN_PROXY)
            o.buildingOwner=1+cell.x+_InsidePixels.w*cell.y;
            #endif
            o.lot=frac(dot(cell,float2(.75487767,.56984029)));
            o.n=UnityObjectToWorldNormal(v.normal);
            o.t=half4(UnityObjectToWorldDir(v.tangent.xyz),v.tangent.w*unity_WorldTransformParams.w);
            TRANSFER_SHADOW(o)
            return o;
        }
        half4 frag(v2f i):SV_Target {
            if(_Studio<.5)FollowCutout(i.wp,i.pos.xy);
            #ifdef HAVEN_PROXY
            {
                half3 face=normalize(i.n);
                half sky=saturate(.51+face.y*.48+face.x*.055-face.z*.05);
                half3 ambient=lerp(half3(.43,.48,.55),half3(.716,.807,.88),sky)*lerp(.86,1,saturate(i.wp.y*.32+.4*face.y));
                half sun=saturate(dot(face,_WorldSpaceLightPos0.xyz))*SHADOW_ATTENUATION(i);
                half3 lit=ambient*lerp(half3(1,1,1),half3(.81,.67,.72),_Dusk)+lerp(half3(.58,.49,.37),half3(.86,.38,.16),_Dusk)*sun;
                half3 color=i.proxy.rgb*lerp(lit,ambient*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);
                color+=i.proxy.a*half3(1,.72,.36)*(_Night+_Dusk*.19);
                return half4(haze(planning(coastalGrade(color),i.wp),i.wp),1);
            }
            #else
            half3 base=tex2D(_BaseMap,i.uv).rgb;
            #ifdef HAVEN_RIG
            bool featured=i.proxy.x>=32;
            if(featured)i.proxy.x-=32;
            half years=saturate(frac(i.proxy.x)*(8./3.));
            i.proxy.x=floor(i.proxy.x);
            float3 head=(i.bindPos-_FaceFit.xyz)*1000;
            half oil=0;
            float eyeRange=_Studio>.5?0:distance(_WorldSpaceCameraPos.xyz,i.wp);
            float mask=(1-smoothstep(9,22,eyeRange))*(1-smoothstep(58,83,abs(head.x)))*
                (1-smoothstep(69,104,abs(head.y-_Eyes.z)))*smoothstep(-108,-48,head.z)*
                (1-smoothstep(117,127,abs(head.y)))*step(i.proxy.z,.01);
            UNITY_BRANCH if(mask>.001){
                float2 suv=head.xy*float2(-1,1)/256+.5;
                half3 portrait=tex2D(_Portrait,suv).rgb;
                base=lerp(base,portrait,mask);
                float seed=max(0,i.proxy.x-1);
                base=portraitEye(base,head.xy,seed,mask);
                half speech=saturate((i.proxy.w-round(i.proxy.w))*(8./3.));
                base=faceDetail(base,head,seed,mask,speech,years,oil);
                UNITY_BRANCH if(featured&&eyeRange<7&&(years>.01||speech>.01))
                    base=expressionLines(base,head,oil,years,speech,eyeRange,seed,mask);
                // Small warmth changes stay inside the skin mask. Preserve
                // the eye whites, headwear and hair colour.
                half warm=frac(seed*.736+.19)-.5;
                base*=1+half3(.087,.032,-.043)*warm*oil;
                UNITY_BRANCH if(featured&&_Stubble>.5&&eyeRange<8){
                    // In rest space the stubble stays on the cheeks while
                    // lips and jaw move. Leave the lip seam and nostrils clear.
                    float x=abs(head.x-(_Eyes.x+_Eyes.y)*.5);
                    float y=_Eyes.z-head.y;
                    float lower=y-_SkinFit.x;
                    half jaw=smoothstep(12,24,lower+x*.68);
                    half guard=smoothstep(17,26,x+abs(lower)*1.36);
                    half moustache=(1-smoothstep(12,23,x))*smoothstep(-19,-14,lower)*(1-smoothstep(-9,-5,lower));
                    half amount=smoothstep(.38,.94,frac(seed*.361+round(i.proxy.w)*.287));
                    half beard=max(jaw*guard,moustache)*amount*oil*(1-smoothstep(4,8,eyeRange));
                    float2 st=head.xy*float2(.83,1.27);
                    half grain=frac(52.982*frac(dot(floor(st),float2(.06711,.00583))))-.5;
                    grain*=1-smoothstep(.5,1.6,fwidth(st.y));
                    base*=1-beard*(half3(.51,.47,.41)+grain*.42);
                }
            }
            // Paint in bind space so tape follows sleeves and trouser legs.
            UNITY_BRANCH if(_RescuePose>0){
                half3 p=i.bindPos;
                half x=abs(p.x), y=p.y/_Height;
                if(_RescuePose==4)clip(y-.425);
                if((_RescuePose==1||_RescuePose==5) && y<.856){
                    half l=dot(base,half3(.57,.33,.1));
                    half3 coat=half3(.048,.082,.136)*(.34+1.85*l);
                    bool arm=x>.212 && y>.395;
                    half dist=arm?abs(y-.586):y<.38?abs(y-.167):min(abs(y-.519),abs(y-.684));
                    if(y<.103 || (arm && y<.508))coat=half3(.029,.034,.043)*(.5+2*l);
                    if(dist<.022)coat=(dist<.009?half3(.88,.94,.91):half3(.86,1,.038))*(.61+l);
                    if(!arm && y>.437 && y<.82 && x<.006)coat*=.36;
                    if(_RescuePose==5 && y>.103){
                        coat=(y>.48?half3(.025,.35,.40):half3(.018,.141,.13))*(.36+1.7*l);
                        if(dist<.022)coat=half3(.71,.84,.84)*(.58+l);
                        if(arm && y<.509)coat=half3(.031,.27,.52);
                    }
                    base=coat;
                }
                if(_RescuePose==2){
                    if(x>.211 && y>.41 && y<.516)
                        base=half3(.036,.41,.68)*(.48+base.r);
                    else if(y<.836 && base.g>base.r*1.12)
                        base*=half3(.51,1.48,1.83);
                }
            }
            if(i.proxy.x>0&&_Garment.w!=9){
                half seed=i.proxy.x-1;
                half luminance=dot(base,half3(.2126,.7152,.0722));
                // Separate jacket and trouser palettes, preserving source
                // patterns, cuffs, highlights and exposed skin.
                half t=frac(seed*.3125h);
                // Separate indigo, clay, sage and wool tones. Leave the
                // original contrast, bright collars and trim in the scan.
                half3 tint=lerp(half3(.21,.33,.51),half3(.63,.275,.19),saturate(t*4));
                tint=lerp(tint,half3(.215,.395,.32),saturate(t*4-1));
                tint=lerp(tint,half3(.71,.56,.36),saturate(t*4-2));
                tint=lerp(tint,half3(.385,.267,.355),saturate(t*4-3));
                half3 trousers=lerp(half3(.20,.31,.47),half3(.56,.41,.29),round(i.proxy.w)/7);
                half3 pigment=i.proxy.y<0?trousers:tint;
                half lightness=luminance*(seed<5?.95h:seed<10?1.47h:2.03h);
                half skin=smoothstep(.013h,.048h,base.r-base.g)*smoothstep(.002h,.028h,base.g-base.b);
                half fabric=abs(i.proxy.y)*smoothstep(.002,.038,luminance);
                // Keep collar, exposed forearms, hair and white shirt inserts.
                half sleeveAmount=saturate(-i.proxy.z);
                half palm=1-smoothstep(.47,.521,i.bindPos.y/_Height);
                fabric*=(1-skin*max(sleeveAmount,step(.774,i.bindPos.y/_Height)))*
                    (1-sleeveAmount*palm*max(skin,_Tailoring.w));
                if(_Garment.w==0||_Garment.w==3)fabric*=1-smoothstep(.36,.68,luminance);
                half3 dyed=pigment*lightness+base*.24;
                half contrast=saturate(1-abs(base.r-base.b)*.96);
                base=lerp(base,dyed,fabric*contrast*(i.proxy.y<0?.43h:.64h));
                if(i.proxy.z>0){
                    half finish=fmod(i.proxy.z,10);
                    base=finish<1.5?tint*.56:finish<2.5?tint*.27:
                        finish<3.5?half3(.029,.025,.021):finish<4.5?half3(.049,.089,.105):
                        finish<5.5?lerp(half3(.047,.026,.019),half3(.23,.104,.052),t):
                        finish<6.5?half3(.042,.043,.051):half3(.047,.096,.142);
                }
            }
            #ifdef HAVEN_FACE
            // The near accessories share the same draw as the resident.
            UNITY_BRANCH if(i.proxy.z>90){
                half3 canvas=lerp(half3(.13,.20,.235),half3(.48,.255,.12),frac(i.proxy.x*.37));
                base=i.proxy.z<91.5?canvas:i.proxy.z<92.5?canvas*.78:
                    i.proxy.z<93.5?half3(.076,.079,.084):half3(.74,.642,.461);
            }else if(i.proxy.z>80){
                half3 tone=tex2Dlod(_Portrait,float4(.39,.51,0,3)).rgb;
                half bowl=1-smoothstep(.25,.73,length(i.uv-half2(.14,-.04)));
                half rim=1-smoothstep(.05,.18,abs(length(i.uv)-.8));
                half fold=1-smoothstep(.03,.18,abs(length(i.uv*half2(1.17,1))-.61));
                base=tone*half3(.946,.934,.93)*(.97-.32*bowl+.09*rim-.12*fold);
            }else if(i.proxy.z>70)
                base=i.proxy.z<73.5?half3(.16,.14,.12):half3(.46,.44,.412);
            #endif
            #endif
            #ifdef HAVEN_CAR
            UNITY_BRANCH if(_Response>0){
                float3 p=i.screenPos;
                bool fire=_Response==1;
                if(!fire && i.pigment>.5 && p.z< -2.27 && abs(p.x)<.764 && p.y>.544 && p.y<2.043)
                    discard;
                float x=abs(p.x);
                float2 uv=float2(2.75+p.z,p.y);
                // Lettering reads left to right on both sides. Mirror only the
                // print around its own centre, leaving the cab and badge fixed.
                if(p.x<0){
                    if(fire && p.y>2.09 && p.y<2.44 && uv.x<3.62)uv.x=3.78-uv.x;
                    if(!fire && p.y>1.34 && p.y<1.923 && uv.x>1.09 && uv.x<3.61)uv.x=4.70-uv.x;
                    float number=fire?4.34:4.123;
                    if(abs(uv.x-number)<.214 && p.y>1.085 && p.y<1.46)uv.x=2*number-uv.x;
                }
                if(p.z< -2.49 && x<.876)uv.x=6.75+p.x;
                else if(p.z>(fire?2.32:1.86) && x<.733)
                    uv=float2(2.75-p.x,3.5+(fire?p.y-1.14:p.z-2.224));
                else if(!fire && p.y>2.143 && x<.59 && abs(p.z+.68)<.59)
                    uv=float2(6.75+p.x,(p.z+.68)*.84+3.5);
                half3 paint=tex2D(_Livery,uv*float2(.125,.25)).rgb;
                half bright=min(base.r,min(base.g,base.b));
                float axle=p.z>0?(fire?1.75:1.8):(fire?-1.25:-1.66);
                half mask=smoothstep(.14,.51,bright)*step(.387,p.y);
                if(length(p.yz-float2(.36,axle))<.373)mask=0;
                base=lerp(base,paint*(.48+.72*bright),mask);
            }
            // A fixed livery per delivery model, consistent on both meshes.
            // Keep lights, tyres and dark glazing clear.
            if(_Delivery>.5 && _Studio<.5){
                half h=i.height/_Height;
                half white=smoothstep(.48h,.78h,min(base.r,min(base.g,base.b)));
                half paint=white*saturate(1-abs(i.n.y)*3);
                half band=1-smoothstep(.041h,.051h,abs(h-.49h));
                half pin=1-smoothstep(.008h,.016h,abs(h-.56h));
                half3 ink=_Delivery<1.5?half3(.05,.36,.36):half3(.09,.24,.44);
                base=lerp(base,base*(ink*band+half3(.91,.55,.15)*pin),paint*saturate(band+pin));
            }
            #endif
            half4 packed=tex2D(_SurfaceMap,i.uv);
            #ifdef HAVEN_CAR
            UNITY_BRANCH if(_KitLayer>.5){
                half4 kit=UNITY_SAMPLE_TEX2DARRAY(_CityKits,float3(i.uv,_KitLayer-1));
                base=kit.rgb;
                UNITY_BRANCH if(i.pigment>.5){
                    half4 panel=UNITY_SAMPLE_TEX2DARRAY(_BodyMasks,float3(i.uv,_BodyLayer-1));
                    half3 enamel=i.pigment<1.5?half3(.79,.83,.86):
                        i.pigment<2.5?half3(.045,.065,.096):
                        i.pigment<3.5?half3(.39,.44,.48):
                        i.pigment<4.5?half3(.026,.16,.195):
                        i.pigment<5.5?half3(.47,.061,.044):half3(.66,.49,.29);
                    base=lerp(base,panel.rgb*enamel,panel.a);
                }
                i.proxy.y*=saturate(kit.a*3);
                packed=half4(.5,.5,.32,.17);
                if(_HasKitDetails>.5){
                    half4 detail=UNITY_SAMPLE_TEX2DARRAY(_KitDetails,float3(i.uv,_KitLayer-1));
                    packed=half4(detail.ra,1-detail.g,detail.b);
                }
            }
            #endif
            #ifdef HAVEN_RIG
            packed.rg=lerp(packed.rg,half2(.5,.5),mask*.94);
            if(i.proxy.z>0)packed=half4(.5,.5,i.proxy.z==34||i.proxy.z==57?.21:.74,0);
            #endif
            half2 xy=(packed.rg*2-1)*.82h;
            half3 n=normalize(i.n*sqrt(saturate(1-dot(xy,xy)))+i.t.xyz*xy.x+cross(i.n,i.t.xyz)*i.t.w*xy.y);
            half3 view=normalize(_WorldSpaceCameraPos.xyz-i.wp);
            half3 sunDir=_Studio>.5?normalize(half3(-.45,.74,-.56)):_WorldSpaceLightPos0.xyz;
            half light=saturate(dot(n,sunDir))*(_Studio>.5?1:SHADOW_ATTENUATION(i));
            half night=_Studio>.5?0:_Night;
            half dusk=_Studio>.5?0:_Dusk;
            half ambient=saturate(.54h+.46h*n.y);
            half3 sky=lerp(half3(.32,.31,.30),half3(.79,.85,.94),ambient);
            half3 direct=lerp(half3(.57,.51,.435),half3(.81,.39,.16),dusk)*light;
            half3 lit=lerp(sky+direct,sky*half3(.22,.32,.50)+.08*light,night);
            half3 color=base*lit;
            #ifdef HAVEN_RIG
            #ifdef HAVEN_FACE
            UNITY_BRANCH if(i.proxy.z>33.5&&i.proxy.z<34.5&&eyeRange<12){
                // A tinted lens picks up a soft sky gradient across its dome.
                half sheen=smoothstep(-.2,.54,n.y+.18*view.y);
                color+=half3(.083,.122,.156)*(.16+.84*sheen)*(1-.76*night);
                packed.b=.21;
            }
            if(i.proxy.z>70&&i.proxy.z<80)packed.ba=half2(.23,.78);
            UNITY_BRANCH if(i.proxy.z>60 && i.proxy.z<70 && eyeRange<15){
                float2 wool=float2(i.bindPos.x+i.bindPos.z*.64,i.bindPos.y);
                float yarn=wool.y*354+3*sin(wool.x*30);
                half ridge=(1-smoothstep(.7,3.1,fwidth(yarn)))*sin(yarn);
                color=(color+.051*lit)*(.94+.083*ridge+.08*sin(yarn*.21));
                color+=.095*pow(1-saturate(dot(n,view)),3)*(1-night);
                packed.b=.92;
            }
            UNITY_BRANCH if(eyeRange<23 && i.proxy.z<.5){
                float3 f=(i.bindPos-_FaceFit.xyz)/max(.75,_FaceFit.w);
                half skinZone=smoothstep(-.112,-.066,f.y)*smoothstep(-.088,-.025,f.z);
                half skinHue=smoothstep(.015,.085,base.r-base.b)*smoothstep(.03,.16,base.g);
                half skinArea=skinZone*skinHue;
                half wrap=saturate((dot(n,sunDir)+.4)*.71);
                half bounce=saturate(.5-.5*n.y);
                color+=base*half3(.164,.079,.05)*skinArea*(wrap+bounce*.45)*(1-night);
                half eyeBand=(1-smoothstep(6.,13.,abs(head.y-_Eyes.z)))*
                    (1-smoothstep(13.,19.,min(abs(head.x-_Eyes.x),abs(head.x-_Eyes.y))));
                color=lerp(color,base*lerp(lit,half3(.95,.918,.888)*(1-.71*night),.32h+.48h*eyeBand),mask*.81h);
                // Broad warm scattering across the terminator. Keep cool
                // reflections on the outer layer, strongest on the T-zone.
                half soft=saturate((dot(n,sunDir)+.35h)*.74h)-light*.83h;
                half scatter=saturate(soft)*oil*(1-night);
                color+=scatter*base*half3(.23,.108,.062);
                half film=pow(saturate(dot(reflect(-view,n),sunDir)),14)*light;
                color+=oil*(1-night)*(.056h*film+.017h*saturate(n.y));
                UNITY_BRANCH if(featured&&eyeRange<12)
                    color=groom(color,base,head,n,view,sunDir,light,night,eyeRange,i.proxy.x,years);
                UNITY_BRANCH if(featured&&eyeRange<10&&mask>.001){
                    // A narrow tear line under the iris, warm cheeks and
                    // cool fill from above. Obey glasses and the blink clock.
                    float nearWeight=mask*(1-smoothstep(4,10,eyeRange));
                    float xx=min(abs(head.x-_Eyes.x),abs(head.x-_Eyes.y));
                    float yy=head.y-_Eyes.z;
                    half open=1-residentBlink(max(0,i.proxy.x-1));
                    float edge=yy+3.9-.018*xx*xx;
                    half lid=(1-smoothstep(6,11,xx))*(1-smoothstep(.26,.79+fwidth(yy),abs(edge)));
                    half cheeks=(1-smoothstep(9,28,abs(yy+24)))*(1-smoothstep(9,26,xx));
                    color+=nearWeight*(1-.86*night)*(lid*step(1,_Eyes.w)*open*.066+
                        oil*(cheeks*base*half3(.081,-.019,-.021)+.022*half3(.76,.86,1)*saturate(n.y)));
                }
                half textile=saturate(abs(i.proxy.y))*(1-skinArea)*
                    (1-smoothstep(.77,.853,i.bindPos.y/_Height));
                half bareArm=_ClothFit.z*max(saturate(-i.proxy.z),smoothstep(.09,.126,abs(i.bindPos.x)/_Height))*
                    (1-smoothstep(_Garment.y-.02,_Garment.y+.016,i.bindPos.y/_Height));
                textile*=1-bareArm;
                half velvet=pow(1-saturate(dot(n,view)),3);
                color+=textile*velvet*(.062h+.075h*light)*(1-.79*night);
                // Tailoring follows the undeformed surface. A shared pixel
                // footprint fades the thread, then the seam and finally folds.
                UNITY_BRANCH if(textile>.01&&eyeRange<16){
                    float2 clothUV=float2(i.bindPos.x+.41*i.bindPos.z,i.bindPos.y);
                    float footprint=max(.0001,max(fwidth(clothUV.x),fwidth(clothUV.y)));
                    half detail=1-smoothstep(.003,.022,footprint);
                    half sleeveAmount=saturate(-i.proxy.z);
                    float height=i.bindPos.y/_Height;
                    float hem=lerp(_Garment.x,_Garment.y,sleeveAmount);
                    float border=abs(height-(i.proxy.y<0?_Garment.z:hem))*_Height;
                    half seam=1-smoothstep(.001,.003+footprint,abs(border-.012));
                    half rib=1-smoothstep(.009,.038,border);
                    float2 weave=clothUV*lerp(float2(125,148),float2(93,91),_Tailoring.z);
                    half visible=1-smoothstep(.18,.56,footprint*125);
                    // Cotton twill and interlocking knit loops in rest space.
                    // Fade each repeat before it reaches the Nyquist limit.
                    half thread=0;
                    UNITY_BRANCH if(visible>.01){
                        float2 yarn=weave*6.283;
                        half twill=sin(yarn.x+yarn.y*.56)*cos(yarn.y);
                        half knit=cos(yarn.x+.85*sin(yarn.y))*.72+.28*sin(yarn.y*2+cos(yarn.x));
                        thread=lerp(twill,knit,_Tailoring.z);
                    }
                    float bend=height-lerp(i.proxy.y<0?.276:.567,.622,sleeveAmount);
                    half fold=saturate(1-abs(bend)*13);
                    float angle=clothUV.y*157+sin(clothUV.x*26+clothUV.y*29)*1.3;
                    half pleats=sin(angle)*.062*fold;
                    half fasten=(1-sleeveAmount)*smoothstep(.036,.119,i.bindPos.z)*
                        smoothstep(hem,hem+.023,height)*(1-smoothstep(.735,.791,height));
                    float x=abs(i.bindPos.x-_FaceFit.x*.25);
                    half placket=1-smoothstep(.002,.005+footprint,x);
                    half piping=1-smoothstep(.001,.0028+footprint,abs(x-.012));
                    float gap=(frac((i.bindPos.y-.017)*11)-.5)/11;
                    half button=1-smoothstep(.005,.0065+footprint,length(float2(x,gap)));
                    half trim=_Tailoring.y<.5?0:_Tailoring.y<1.5?.17*placket-.06*piping:.23*button+.055*piping;
                    half crease=detail*(.088*seam+.042*rib-pleats+fasten*trim);
                    half rain=_Studio>.5?0:_CityWeather.z*(1-_Season.z)*smoothstep(.48,.97,n.y);
                    color*=1+textile*(.068*visible*thread-crease-.13*rain);
                    UNITY_BRANCH if(featured&&textile>.1&&eyeRange<12){
                        // Field jackets get topstitched pocket flaps. Vary
                        // the fabric by outfit without tinting exposed skin.
                        float2 pocket=float2(abs(x-.104)-.049,abs(i.bindPos.y-_Height*.692)-.022);
                        float pocketEdge=max(pocket.x,pocket.y);
                        half flap=(1-smoothstep(.001,.003+footprint,abs(pocketEdge)))*
                            fasten*_ClothFit.y;
                        // Let a stable subset of knit and woven outfits carry
                        // a knitted rib or subtle windowpane check across seams.
                        half pattern=frac((i.proxy.x-1)*.4375);
                        float2 warp=float2(i.bindPos.x+.63*i.bindPos.z,i.bindPos.y);
                        float2 grid=abs(frac(warp*22)-.5);
                        half check=1-smoothstep(.016,.045+footprint*22,min(grid.x,grid.y));
                        half cable=cos(warp.x*426+sin(warp.y*151)*.91)*(1-smoothstep(.003,.007,footprint));
                        half clothPattern=lerp(-check*.089*step(.57,pattern)*_ClothFit.x,.054*cable,_Tailoring.z);
                        color*=1+detail*textile*step(.05,i.proxy.y)*step(_Garment.w,8)*
                            smoothstep(.43,.54,height)*(1-smoothstep(.72,.81,height))*clothPattern;
                        // A second row of stitches and alternating twill
                        // bands use the scan coordinates, never screen UVs.
                        float across=clothUV.x+clothUV.y*.17;
                        float hemDistance=abs(border-.018);
                        half hems=1-smoothstep(.00065,.0015+footprint,hemDistance);
                        half dash=smoothstep(.2,.56,abs(frac(across*109)-.5)*2);
                        half threadFade=1-smoothstep(.0012,.0042,footprint);
                        half stitches=hems*dash*threadFade;
                        half lapel=smoothstep(.55,.62,height)*(1-smoothstep(.72,.79,height));
                        half jacket=lapel*step(.05,i.proxy.y)*step(_Garment.w,7)*_ClothFit.y;
                        half herringbone=sin(490*(clothUV.y+abs(frac(across*40)-.5)*.016));
                        color*=1+textile*(stitches*.19+threadFade*jacket*herringbone*.049);
                        half denim=(1-_ClothFit.w)*step(i.proxy.y,0)*(1-smoothstep(.001,.004+footprint,abs(x-.108)));
                        half glint=pow(1-saturate(dot(view,n)),4)*smoothstep(.25,.9,n.y);
                        color*=1-textile*detail*(.19*flap+.121*denim);
                        color+=textile*rain*glint*.19*(1-night);
                    }
                    packed.b=lerp(packed.b,.66+.19*_Tailoring.z-.27*rain,textile*.62);
                }
                // Contact shading at the cuffs and the welt of each shoe.
                // Evaluate in rest space so details follow the animated mesh.
                float h=i.bindPos.y/_Height;
                half palms=smoothstep(.09,.122,abs(i.bindPos.x)/_Height)*
                    (1-smoothstep(.042,.068,abs(h-_ArmFit.y))) * skinHue;
                half shoe=1-smoothstep(.037,.068,h);
                half closeUp=1-smoothstep(4.,12.,eyeRange);
                half welt=1-smoothstep(.001,.003+fwidth(h),abs(h-.015));
                color*=1-closeUp*shoe*(.16*(1-smoothstep(.005,.017,h))+.19*welt);
                color+=closeUp*palms*base*half3(.136,.065,.043)*wrap*(1-night);
                packed.b=lerp(packed.b,.61,max(skinArea,palms));
            }
            #endif
            #endif
            half rough=clamp(packed.b,.15h,1);
            half metal=packed.a;
            half3 ray=reflect(-view,n);
            half fresnel=pow(1-saturate(dot(view,n)),4);
            half shine=1-rough;
            #if defined(HAVEN_CAR)
            const bool car=true,wall=false;
            #elif defined(HAVEN_RIG)
            const bool car=false,wall=false;
            #else
            const bool car=false,wall=true;
            #endif
            if(car){
                // A wet roof and bonnet have a smoother clear coat. Reuse
                // the existing reflection and sun samples.
                half water=_Studio>.5?0:_CityWeather.z*saturate(n.y+.13h)*(1-_Season.z);
                rough=lerp(rough,.145h,.62h*water);
                shine=max(.36h,1-rough);
                color*=1-.085h*water;
                // Preserve the pigment under the clear coat.
                color*=.92h;
                metal*=.58h;
                if(i.proxy.z<0){
                    half3 seat=-i.proxy.z*half3(.81,.88,.94)*lit;
                    return half4(haze(planning(seat,i.wp),i.wp),1);
                }
            }
            half spec=pow(saturate(dot(sunDir,ray)),lerp(8,184,shine*shine));
            half3 response=lerp(half3(.052,.052,.052),base,metal);
            #ifdef HAVEN_RIG
            spec*=i.proxy.z>0?.45h:.075h;
            #endif
            color+=spec*light*(.1h+shine*1.9h)*(.2h+response)*(1-night);
            if(car || wall){
                half3 reflection=streetReflection(ray,i.height,.025h+.17h*rough);
                color+=reflection*(response+.44h*fresnel)*shine*(1-.82h*night);
                if(wall){
                    // World-scale grain restores mortar and render detail even
                    // where the source atlas spans a whole apartment facade.
                    float2 meters=float2(abs(i.n.x)>abs(i.n.z)?i.wp.z:i.wp.x,i.wp.y);
                    half brick=smoothstep(.05h,.145h,base.r-base.b)*smoothstep(.015h,.11h,base.r-base.g);
                    half mortar=tex2D(_Masonry,meters/1.23).r;
                    half concrete=tex2D(_Render,meters/3.3).g;
                    half textureWeight=saturate(rough*1.7h)*saturate(1-abs(i.n.y))*smoothstep(.18h,.42h,base.r);
                    color*=lerp(1,lerp(.55h+.89h*concrete,.33h+1.16h*mortar,brick),textureWeight);
                    half window=saturate((.54h-rough)*5)*saturate((.5h-base.r)*4);
                    half3 plaster=lerp(half3(.84,.89,.97),half3(1,.916,.79),i.lot);
                    half neutral=saturate(1-3*(max(base.r,max(base.g,base.b))-min(base.r,min(base.g,base.b))));
                    color*=lerp(half3(1,1,1),plaster,neutral*textureWeight);
                    // Use the same lot seed at both detail levels. Vary
                    // sun-bleached clay and slate on pitched roofs only.
                    half roof=smoothstep(.33h,.73h,i.n.y)*smoothstep(2,4,i.height)*brick;
                    half slate=smoothstep(.53h,.76h,i.lot);
                    half3 stone=dot(color,half3(.30,.59,.11))*half3(.71,.78,.84);
                    color=lerp(color,lerp(color*(.69h+.47h*i.lot),stone,slate),roof);
                    color*=1-.19h*(1-smoothstep(.03h,1.32h,i.height))*textureWeight;
                    // Cool glass on towers picks up the sky between floors.
                    half tower=smoothstep(20,33,_Height)*saturate(1-abs(i.n.y)*4);
                    half blue=smoothstep(.015h,.105h,base.b-base.r);
                    color*=lerp(half3(1,1,1),lerp(half3(.75,.92,1.07),half3(1.03,1,.9),i.lot),tower*blue);
                    // Warm living rooms and occasional cooler work lights.
                    // Skip the occupancy hash completely in daylight.
                    UNITY_BRANCH if(night>0){
                        float3 unit=floor(i.wp/float3(2.8,3.2,2.8));
                        float3 rnd=frac(unit*float3(.1031,.1030,.0973));
                        rnd+=dot(rnd,rnd.yzx+33.33);
                        half room=frac((rnd.x+rnd.y)*rnd.z);
                        half3 lamp=lerp(half3(.91,.55,.255),half3(.53,.68,.81),smoothstep(.80,.97,room));
                        float2 panes=meters/float2(2.8,3.2);
                        float2 cell=abs(frac(panes)-.5);
                        float2 filterWidth=clamp(fwidth(panes)*.5,.012,.26);
                        float2 mask=1-smoothstep(float2(.36,.32)-filterWidth,float2(.36,.32)+filterWidth,cell);
                        half office=tower*blue*mask.x*mask.y*smoothstep(2,5,i.height);
                        window=max(window,office*.74h);
                        color+=lamp*window*night*smoothstep(.44,.54,room)*(.71+.3*i.lot);
                    }
                    #if !defined(HAVEN_RIG) && !defined(HAVEN_CAR) && !defined(HAVEN_PROXY)
                    color=roomProjection(color,0,i.wp,n,i.buildingOwner,window,0,0).rgb;
                    #endif
                }
            }
            half alpha=1;
            if(car){
                // Blend tinted panes over the cabin. Coverage grows at
                // grazing angles, where the reflected skyline dominates.
                if(i.proxy.x>0){
                    half3 glass=streetReflection(ray,i.height,.017h)*half3(.57,.71,.82)*(1-.78h*night);
                    alpha=.42h+.46h*fresnel;
                    color=glass+spec*light*(1-night)*.65h;
                }else if(i.proxy.w>.5h){
                    half front=smoothstep(.4h,.91h,i.proxy.y);
                    half redLens=smoothstep(.05h,.22h,base.r-max(base.g,base.b));
                    half rear=smoothstep(.21h,.8h,-i.proxy.y)*(.18h+.82h*redLens);
                    half beam=max(night,dusk*.75h);
                    color+=half3(1,.969,.84)*front*(.11h+.96h*beam);
                    color+=half3(1,.045,.008)*rear*(.51h*beam+.94h*(i.proxy.w-1));
                }
            }
            #ifdef HAVEN_CAR
            // Project paired blades onto the actual front glazing. They turn
            // through the same plane on low and high meshes. No extra draws.
            UNITY_BRANCH if(_CityWeather.x>.09 && _Windscreen.x>0 && i.proxy.w>.5 &&
                            i.height>_Windscreen.x && i.height<_Windscreen.y &&
                            i.screenPos.z>0 && abs(i.screenPos.x)<.67){
                float h=(i.height-_Windscreen.x)/(_Windscreen.y-_Windscreen.x);
                float glass=lerp(_Windscreen.z,_Windscreen.w,h);
                float3 offset=i.wp-_WorldSpaceCameraPos;
                if(i.screenPos.z>glass-.045 && dot(offset,offset)<35*35){
                    float sweep=.09+.66*(1-cos(_StreetSeconds*(3.2+4.4*_CityWeather.x)));
                    float2 axis=float2(cos(sweep),sin(sweep));
                    float2 d=float2(i.screenPos.x+.62,h*.69);
                    float2 blade=float2(dot(d,axis),dot(d,float2(-axis.y,axis.x)));
                    float2 second=blade+float2(-axis.x,axis.y)*.633;
                    float2 edge=abs(float2(blade.y,second.y));
                    float2 len=abs(float2(blade.x,second.x)-.368);
                    half mask=1-smoothstep(.005,.017,min(max(edge.x,len.x-.259),max(edge.y,len.y-.259)));
                    color=lerp(color,half3(.016,.022,.027),mask);
                    alpha=max(alpha,mask);
                }
            }
            #endif
            color*=lerp(.69h,1,saturate(i.height/(wall?1.45:.28)));
            if(_Studio>.5)return half4(color,alpha);
            if(_Studio<.5&&_TrafficLightCount>0)color+=headlampSpill(i.wp,n)*(.13+base);
            if(_ShopCount>0&&i.wp.y<5.7)color+=shopBounce(i.wp,n)*(.09+base);
            return half4(haze(planning(coastalGrade(color),i.wp),i.wp),alpha);
            #endif
        }
        ENDCG
    }
    Pass {
        Tags { "LightMode"="ShadowCaster" }
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_shadowcaster
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ HAVEN_RIG HAVEN_FACE HAVEN_CAR
        #pragma target 4.5 PROCEDURAL_INSTANCING_ON
        #pragma instancing_options procedural:SetupStreetInstance
        struct output { V2F_SHADOW_CASTER; };
        output vert(appdata_full v){
            UNITY_SETUP_INSTANCE_ID(v);
            float2 ignored;pose(v,ignored);gradeVehicle(v);
            liveCaster(v.vertex);
            output o;
            TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
            return o;
        }
        float4 frag(output i):SV_Target { SHADOW_CASTER_FRAGMENT(i) }
        ENDCG
    }
}
}
