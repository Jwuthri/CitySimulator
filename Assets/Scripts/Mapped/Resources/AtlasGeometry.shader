Shader "Haven/AtlasGeometry"
{
    Properties {
    _LawnMap ("Grass", 2D)="white"{}
    _Asphalt ("Weathered asphalt", 2D)="white"{}
    [HideInInspector] _RoadSurvey ("Road textures", Float)=0
    _Aggregate ("Asphalt grain", 2D)="white"{}
    _Pavers ("Paving slabs", 2D)="white"{}
    _Concrete ("Concrete panels", 2D)="white"{}
    _Brick ("Brickwork", 2D)="white"{}
    _Facades ("Survey photos", 2DArray)=""{}
    _Fabric ("Stone, plaster, slate and clay", 2DArray)=""{}
}
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "../../../Resources/Harbor.cginc"

            #pragma multi_compile_local_fragment __ GARDEN_TURF
            sampler2D _LawnMap;
            UNITY_DECLARE_TEX2DARRAY(_Facades);
            #pragma multi_compile_local_fragment __ URBAN_SURFACES
            #include "../../../Resources/StreetReflection.cginc"
            float _RoadSurvey;
            #include "../../../Resources/UrbanSurfaces.cginc"
            #ifdef URBAN_SURFACES
            #include "../../../Resources/Ground.cginc"
            UNITY_DECLARE_TEX2DARRAY(_Fabric);
            // Scans sit around mid grey, so each keeps the building's own colour
            // and fades to it in the distance. Tools/fabric-sheet.py packs them.
            half3 fabric(float2 metres,float slice){
                float2 size=slice<.5?float2(2.3,2.3):slice<1.5?float2(4,4):slice<2.5?float2(3,2.69):float2(2.6,2.6);
                return UNITY_SAMPLE_TEX2DARRAY(_Fabric,float3(metres/size,slice)).rgb*2;
            }
            #endif

            sampler2D _LiveHeat;
            float _LiveWarm;
            float _StreetPaging;
            float4 _StreetPages[16];
            struct app { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float lot:TEXCOORD1; };
            struct v2f
            {
                float4 pos:SV_POSITION;
                float3 wp:TEXCOORD0; half radiance:TEXCOORD7;
                half3 norm:TEXCOORD1;
                SHADOW_COORDS(2)
                float3 tag:TEXCOORD3;
                float lot:TEXCOORD4;
                float2 wallMetres:TEXCOORD5;
                float along:TEXCOORD6;
                half4 tint:COLOR;
            };
            v2f vert(app v)
            {
                v2f o;
                o.pos=liveClip(mul(unity_ObjectToWorld,v.vertex).xyz);
                o.lot=v.lot;
                o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.radiance=liveLights(o.wp);
                if(_LiveWarm>0){
                    float hot=saturate((tex2Dlod(_LiveHeat,float4((o.wp.xz+8)/8192,0,0)).r-.50)*4);
                    o.pos.x+=hot*_LiveWarm*smoothstep(85,310,o.pos.w)*sin(o.wp.y*.9+_Time.y*3.3)*o.pos.w*.00035;
                }
                o.norm=UnityObjectToWorldNormal(v.normal);
                // Project once at full precision. A quantised interpolated
                // normal multiplied by kilometre coordinates can skip bays.
                float3 axis=UnityObjectToWorldNormal(v.normal);
                o.wallMetres=float2(dot(o.wp.xz,float2(-axis.z,axis.x)),o.wp.y);
                if(_ReliefScale>0&&abs(axis.y)<.05)o.wallMetres.y+=liveRise(o.wp)+_TerrainDatum;
                // Measure pitched roofs along the eave and up the slope.
                float lean=length(axis.xz);
                if(axis.y>.05)o.wallMetres=lean>.08?o.wallMetres/lean:o.wp.xz;
                // Measured from the camera, so its pixel steps stay exact far
                // from the map origin. Dormers count their bays with it.
                o.along=dot(o.wp.xz-_WorldSpaceCameraPos.xz,float2(-axis.z,axis.x))/max(lean,.08);
                float payload=floor(v.color.a*255+.5);
                float code=floor(payload*.25);
                if(_ReliefScale>0&&code>=16&&code<=22&&o.norm.y>.95)o.norm=surveyNormal(o.wp);
                float uv=payload-code*4;
                o.tag=float3(frac(uv*.5)*2,floor(uv*.5),payload>=104 ? 0:code);
                // Plain paint uses 0. Tags 2 and 3 carry photo UV and slice
                // in the existing RGB stream for masonry and inset glazing.
                if(payload==1)o.tag.z=28;
                if(payload==2 || payload==3) o.tag.z=payload+24;
                o.tint=half4(v.color.rgb,payload>=104 ? v.color.a:0);
                // RoadPatch stores interior lateral coordinates in spare repeat codes.
                float packedLane=round(v.color.b*255);
                if(code>=17 && code<=20 && v.color.r<.03 && packedLane>=16 && packedLane<128){
                    float column=floor(packedLane/16);
                    o.tag.x=column*.125;
                    float finish=packedLane-column*16;
                    o.tint.b=(finish>0?240+finish:1)/255.;
                }
                // The material pilot remaps logical wall IDs in the vertex
                // stage. A page table selects a packed fallback or a close tile.
                if(_StreetPaging>.5 && (payload==2 || payload==3)){
                    uint slice=(uint)round(v.color.b*255);
                    if(slice<32){
                        float4 page=_StreetPages[slice/2];
                        o.tint.rgb=half3(page.xy+v.color.rg*page.z,(page.w+(slice%2))/255.0);
                    }else o.tint.b=(slice-30)/255.0;
                }
                // RGB signature prevents a legacy lamp intensity from being
                // confused with a stone course or a piece of surveyed glass.
                if((payload>=106 && payload<=111 && payload!=108) || payload==113 || payload==114){
                    float3 bits=frac(floor(v.color.rgb*255+.5)*.25);
                    if(all(bits==float3(.25,.75,.5))){
                        o.tag.z=payload-77;
                        o.tint.a=0;
                    }
                }
                TRANSFER_SHADOW(o)
                return o;
            }

            float salt(float2 p)
            {
                float3 t=frac(p.xyx*float3(.1031,.1030,.0973));
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }

            // Analytic profile avoids hard edges as the camera moves across a
            // facade. Beyond a pixel per pane the pattern fades to its mean.
            half rule(float distanceFromCenter,float radius,float pixelWidth)
            {
                return saturate((radius-abs(distanceFromCenter))/max(.0001,pixelWidth)+.5);
            }

            // Glazed bays between stone piers, with a stall riser, transom and a
            // painted timber front for each business. Every measure is in metres.
            half3 shopfront(float3 wp,half3 n,float2 meters,float2 raw,half3 stone,float key,
                            out half glazing,out half glow)
            {
                const float width=3.4;
                float bay=meters.x/width,unit=floor(bay*.5);
                float x=(frac(bay)-.5)*width,y=meters.y;
                float trade=salt(float2(unit,key));
                bool entry=frac(bay*.5)<.5;
                half3 timber=trade<.15?half3(.12,.24,.20):trade<.30?half3(.14,.19,.28):trade<.43?half3(.33,.13,.14):
                    trade<.57?half3(.15,.155,.165):trade<.70?half3(.40,.29,.18):trade<.82?half3(.20,.31,.33):
                    trade<.91?half3(.71,.66,.55):half3(.45,.23,.15);
                timber*=1.18;
                half crisp=1-smoothstep(.16,.62,max(raw.x,raw.y));
                half leaf=entry?rule(x,.56,raw.x):0;
                half display=rule(x,1.45,raw.x)*rule(y-1.56,1.0,raw.y);
                half opening=max(display,leaf*rule(y-1.33,1.23,raw.y));
                half frame=rule(y-2.18,.035,raw.y);
                frame=max(frame,entry?rule(abs(x)-.56,.045,raw.x):rule(x,.03,raw.x));
                frame=max(frame,leaf*rule(y-.98,.03,raw.y));
                half pane=opening*(1-frame*crisp);
                half3 glass=half3(.17,.23,.25);
                half light=.3;
                #ifdef URBAN_SURFACES
                if(opening>.01 && crisp>.05)
                    glass=urbanPane(glass,half3(x/2.9+.5,(y-.1)/2.46,8.02+trade*.47),wp,n,light);
                #endif
                // Sunk panels on the stall riser and a shadow below the fascia.
                half panel=rule(abs(abs(x)-.98)-.3,.022,raw.x)*rule(y-.3,.17,raw.y);
                half3 paint=timber*(1-.24*panel*crisp);
                paint=lerp(paint,timber*1.22,rule(y-2.94,.25,raw.y)*.8);
                half party=rule(abs(frac(bay*.5+.5)-.5)*2*width,.2,raw.x);
                paint=lerp(paint,stone,party);
                pane*=1-party;
                // Shops keep their lights on by day.
                paint=lerp(paint,glass*1.5+half3(.05,.036,.018),pane);
                paint*=1-.34*rule(y-2.6,.075,raw.y)*crisp;
                paint=lerp(paint,stone*1.05,rule(y-3.26,.07,raw.y));
                glazing=pane;
                glow=pane*(.24+.5*light);
                return paint;
            }

            // The lowest bit of green picks the second material of a family:
            // plaster instead of cut stone, slate instead of zinc.
            bool second(half green){ return frac(floor(green*255+.5)*.5)>.25; }

            void facade(float3 wp,half3 n,float2 meters,float2 uv,float style,
                        inout half3 paint,out half glazing,out half glow)
            {
                // Derivatives only filter edges. Rounding a ratio of screen
                // derivatives per pixel used to alternate window counts on
                // one face when the estimated width was near a half bay.
                float2 raw=fwidth(meters);
                // Close walls carry 0..1 across the face. Recover its size in
                // metres to dress the corners and the top of the wall.
                float2 coverage=fwidth(uv);
                float2 face=coverage.y>.0000001 ? raw/max(coverage,.0000001) : 0;
                // The lowest bit of blue marks a wall with shops at street level.
                float blue=floor(paint.b*255+.5);
                bool shops=frac(blue*.5)>.25;
                blue=floor(blue*.5)*2;
                float2 pitch=float2(2.78,3.12);
                float2 aperture=float2(.272,.301);
                half3 lining=half3(.94,.882,.775);
                if(style==1) { pitch=float2(2.87,3.26); aperture=float2(.252,.348); }
                else if(style==2) { pitch=float2(2.31,2.93); aperture=float2(.299,.287); }
                else if(style==3 || style==4) { pitch=float2(2.56,3.08); aperture=float2(.246,.29); }
                else if(style==5) { pitch=float2(3.48,3.57); aperture=float2(.37,.303); }
                else if(style==6) { pitch=float2(2.83,3.24); aperture=float2(.281,.35); }
                else if(style==7) { pitch=float2(3.18,3.31); aperture=float2(.344,.302); }
                else if(style==8) { pitch=float2(3.05,3.95); aperture=float2(.429,.347); }
                else if(style==9) { pitch=float2(3.26,3.96); aperture=float2(.383,.331); }
                else if(style==10) { pitch=float2(3.21,3.75); aperture=float2(.321,.342); }
                else { pitch=float2(3.11,5.59); aperture=float2(.401,.157); }
                // A material family shares its bay rhythm around corners.
                float scheme=floor(salt(float2(floor(paint.r*255+.5),blue)+style)*5);
                pitch.x*=scheme==0?.79:scheme==1?1.21:scheme==2?.91:1;
                aperture.x=min(.436,aperture.x*(scheme==1?1.18:scheme==3?.83:1));
                float2 coord=meters/pitch;
                float2 pixel=max(raw/pitch,.0001);
                float2 st=frac(coord)-.5;
                float room=salt(floor(coord)+floor(n.xz*59.38)+floor(paint.rg*153));
                half fine=1-smoothstep(.38,1.42,min(max(pixel.x,pixel.y),pixel.y*1.4));
                float variant=frac(floor(paint.r*255+.5)*.317);
                half cover=4*aperture.x*aperture.y;
                half wx=rule(st.x,aperture.x,pixel.x);
                half wy=rule(st.y,aperture.y,pixel.y);
                half pane=wx*wy;
                half surround=rule(st.x,aperture.x+.038,pixel.x)*rule(st.y,aperture.y+.039,pixel.y);
                half mullion=rule(st.x,.014,pixel.x);
                half head=rule(st.y-.202,.013,pixel.y);
                half sill=rule(st.y+aperture.y+.028,.036,pixel.y);
                float key=floor(paint.g*153)+floor(n.x*59.38)*3+floor(n.z*59.38)*7;
                half3 glass=lerp(half3(.104,.204,.258),half3(.36,.508,.54),room);
                if(style==8)glass=paint*lerp(.66,1.065,room);
                half3 stone=paint;
                #ifdef URBAN_SURFACES
                // Keep surveyed bay widths and each city's wall palette.
                if(style==1 || style==6)paint*=fabric(meters,second(paint.g)?1:0);
                else if(style!=8 && style!=2){
                    bool brickStyle=(style==3 || style==4 || style==11);
                    half3 finish=urbanFinish(paint,wp,n,brickStyle?5:6);
                    if(brickStyle)finish*=paint*half3(1.42,1.98,2.19);
                    // Dressed stone stays clean and pale. Brick keeps its full texture.
                    paint=lerp(paint,finish,brickStyle?.70h:.34h);
                }
                if(pane>.01 && fine>.1){
                    half light=0;
                    glass=urbanPane(glass,half3(st/(2*aperture)+.5,7+room*.46875),wp,n,light);
                }
                #endif
                if(style==8)
                {
                    // Aluminum mullions, two-tone spandrels and a cooler crown.
                    // Reflect a broad band of sky over a darker street canyon.
                    glass*=lerp(.68,1.12,smoothstep(0,86,wp.y));
                    paint=lerp(paint*.57,half3(.845,.899,.92),rule(abs(st.x)-.48,.061,pixel.x));
                    paint=lerp(paint,half3(.788,.888,.923),
                               .54*rule(abs(st.x)-.483,.017,pixel.x)*fine);
                    paint=lerp(paint,half3(.78,.864,.91),
                               rule(st.y+.435,.022,pixel.y)*fine);
                    glazing=lerp(.67,pane,fine);
                    paint=lerp(paint,glass,glazing);
                }
                else
                {
                    half3 masonry=paint;
                    if(style==3 || style==4)
                    {
                        float2 brick=meters*float2(2.24,5.8);
                        brick.x+=.5*frac(floor(brick.y)*.5)*2;
                        masonry*=1+(salt(floor(brick))-.5)*.156*(1-smoothstep(.055,.37,raw.y));
                    }
                    if(style==2)
                        masonry*=1-.116*rule(frac(meters.y*3.32)-.5,.063,raw.y*3.32)*fine;
                    if(style==10)
                    {
                        float flute=rule(abs(st.x)-.424,.031,pixel.x);
                        masonry*=1+.19*fine*flute;
                    }
                    if(style==9 || style==11)
                    {
                        lining=half3(.61,.68,.707);
                        glass=lerp(glass,lerp(half3(.16,.315,.368),masonry*.69,.31),.64);
                    }
                    stone=masonry;
                    // Persiennes folded back against the wall.
                    half shutters=style==6 ? step(.3,variant) : style==1 ? step(.72,variant) : style==2 ? step(.8,variant) : 0;
                    paint=lerp(masonry,lining,saturate(surround-pane+sill*wx)*fine);
                    if(shutters>0){
                        half3 enamel=variant<.5?half3(.25,.36,.31):variant<.78?half3(.43,.33,.25):half3(.66,.68,.66);
                        half fold=rule(abs(st.x)-aperture.x-.07,.054,pixel.x)*rule(st.y,aperture.y+.012,pixel.y);
                        half louvre=rule(frac(meters.y*9)-.5,.2,raw.y*9)*(1-smoothstep(.02,.07,raw.y));
                        paint=lerp(paint,enamel*(1-.3*louvre),fold*fine);
                    }
                    // Openings sit back from the wall. Sills throw a shadow.
                    glass*=1-.46*fine*saturate(rule(st.y-aperture.y+.035,.035,pixel.y)+rule(st.x+aperture.x-.022,.022,pixel.x));
                    paint*=1-.2*fine*wx*rule(st.y+aperture.y+.098,.03,pixel.y);
                    half divided=(style==8 || style==9) ? 0 : saturate(mullion+.78*head);
                    // Bars and transoms are painted joinery, not the wall behind them.
                    paint=lerp(paint,lining*.88,pane*fine);
                    glazing=lerp(cover,pane*(1-divided),fine);
                    paint=lerp(paint,glass,glazing);
                    half ledge=rule(st.y+.469,.032,pixel.y)*fine;
                    paint=lerp(paint,lining,ledge*.69);
                    if(style==1 || style==5 || style==6 || style==7)
                    {
                        // Continuous balconies follow the second and fifth floors in Paris.
                        float storey=floor(coord.y);
                        half projecting=style==1 ? (storey==2 || storey==5) : storey>0;
                        half rail=rule(st.y+.188,.021,pixel.y);
                        half picket=rule(frac(st.x*10)-.5,.06,pixel.x*10)*rule(st.y+.28,.094,pixel.y);
                        half3 enamel=(style==5 || style==7) ? lining : half3(.16,.23,.26);
                        paint=lerp(paint,enamel,saturate(rail+picket)*projecting*fine);
                        paint*=1-.118*projecting*fine*rule(st.y-.405,.056,pixel.y);
                    }
                }
                // A room stays assigned to the same light circuit at night.
                float circuit=salt(floor(coord*float2(.333,.5))+floor(paint.bg*4));
                half activeBank=smoothstep(.45,.58,circuit);
                glow=glazing*lerp(.06+.82*activeBank,(.16+.91*activeBank)*smoothstep(.26,.44,room),fine);
                if(style>=7 || style==5)
                {
                    float2 bands=coord/float2(4,5);
                    float2 px=pixel/float2(4,5);
                    float2 local=frac(bands+.5)-.5;
                    half rib=rule(local.x,.061,px.x)*(1-smoothstep(.28,.68,px.x));
                    half belt=rule(local.y,.061,px.y)*(1-smoothstep(.24,.71,px.y));
                    half trim=variant<.55 ? rib : belt;
                    half3 stone=variant<.32 ? half3(.97,.88,.74) : half3(.862,.905,.913);
                    paint*=1-.31*rule(local.y+.095,.04,px.y)*fine;
                    paint=lerp(paint,stone,trim*.67);
                    glow*=1-trim;
                    glazing*=1-trim;
                }
                // Fluted piers, paired window surrounds, or projecting lintels.
                // Filter at bay scale and keep the glass and lighting intact.
                half pairBand=rule(frac(coord.x*.5+.5)-.5,.076,pixel.x*.5);
                half edge=rule(abs(st.x)-.466,.029,pixel.x);
                half hood=rule(st.y-aperture.y-.054,.035,pixel.y);
                half reveal=rule(st.y-aperture.y-.013,.033,pixel.y);
                half accent=scheme==0?pairBand:scheme==1?hood*wx:scheme==2?edge:
                            scheme==3?hood:0;
                half solid=fine*(1-glazing);
                paint*=1-solid*(scheme==1 || scheme==3 ? .38*reveal : .21*pairBand);
                paint=lerp(paint,scheme==2?half3(.22,.259,.26):lining,accent*solid*.53);
                // Dressed stone at the corners and below the roof line.
                half wall=1-saturate(glazing*2);
                if(style!=8 && face.y>6.5){
                    float drop=(1-uv.y)*face.y;
                    half close=1-smoothstep(.12,.5,raw.y);
                    paint=lerp(paint,lining,.62*rule(drop-.3,.3,raw.y)*(1-glazing));
                    paint*=1-.27*close*wall*rule(drop-.7,.1,raw.y);
                    half dentil=rule(frac(meters.x*2.4)-.5,.24,raw.x*2.4)*rule(drop-.5,.09,raw.y);
                    paint*=1-.22*close*dentil*(style==1 || style==4 || style==3 || style==10);
                    if((style==1 || style==3 || style==4 || style==10) && variant<.62 && face.x>7){
                        float side=min(uv.x,1-uv.x)*face.x;
                        float course=meters.y/.46;
                        half block=rule(side,frac(floor(course)*.5)>.25?.62:.4,raw.x);
                        half gap=rule(frac(course)-.5,.45,raw.y/.46);
                        paint=lerp(paint,lining*lerp(.8,1,gap),block*wall*close*.72);
                    }
                }
                // Street level continues around corners beyond the near mesh.
                if(meters.y<3.5){
                    half street=rule(meters.y,3.32,raw.y);
                    if(shops){
                        half pane2,light;
                        half3 front=shopfront(wp,n,meters,raw,stone,key+blue,pane2,light);
                        paint=lerp(paint,front,street);
                        glazing=lerp(glazing,pane2,street);
                        glow=lerp(glow,light,street);
                    }else if(style!=8){
                        // Channelled stone base, plinth and string course.
                        half close=1-smoothstep(.05,.24,raw.y);
                        half3 base=lerp(stone,lining,.24)*.93;
                        half joint=rule(frac(meters.y/.44)-.5,.045,raw.y/.44);
                        paint=lerp(paint,base*(1-.3*joint*close),street*wall*.8);
                        paint*=1-.27*wall*rule(meters.y,.48,raw.y);
                        paint=lerp(paint,lining,.7*wall*rule(meters.y-3.24,.08,raw.y));
                    }
                }
                paint*=lerp(.86,1,saturate(wp.y*.14));
                half aerial=saturate(wp.y*.0028);
                paint=lerp(paint,half3(.72,.862,.925),aerial*.063);
            }

            // Standing seams run up the slope between lapped two-metre sheets.
            half3 zinc(half3 paint,float2 m)
            {
                float2 q=m/float2(.65,2),px=max(fwidth(q),.0001);
                half2 seen=1-smoothstep(.12,.5,px);
                float x=frac(q.x)-.5;
                #ifdef URBAN_SURFACES
                half oxide=tex2D(_Aggregate,m*float2(.31,.06)).g-.47h;
                paint*=1+.42h*oxide+seen.x*seen.y*.09h*(salt(floor(q))-.5);
                #endif
                paint*=1+seen.x*(.15h*rule(x+.03,.03,px.x)-.34h*rule(x-.035,.035,px.x));
                return paint*(1-.2h*seen.y*rule(frac(q.y)-.5,.01,px.y));
            }

            half3 roof(float3 wp,half3 paint,float code,float2 metres,half up)
            {
                float2 p=wp.xz;
                float2 footprint=fwidth(p);
                float scale=max(footprint.x,footprint.y);
                half close=1-smoothstep(.17,1.48,scale);
                if(code==12)
                {
                    // Flat terraces above a slate mansard are zinc.
                    bool slate=up<.94 && second(paint.g);
                    if(!slate)paint=zinc(paint,metres);
                    #ifdef URBAN_SURFACES
                    else paint*=fabric(metres,2);
                    #endif
                }
                else if(code==13)
                {
                    #ifdef URBAN_SURFACES
                    paint*=fabric(metres,3);
                    #else
                    half tile=rule(frac(p.y*2.06)-.5,.092,footprint.y*2.06);
                    paint*=1-.16*tile*close;
                    #endif
                }
                else if(code==14 || code==15)
                {
                    float2 grid=frac(p/7)-.5;
                    half seam=max(rule(grid.x,.012,footprint.x/7),rule(grid.y,.012,footprint.y/7));
                    paint*=1+(.083*(salt(floor(p/7))-.5)-.16*seam)*(1-smoothstep(1.2,5.1,scale));
                }
                else if(code==16)
                {
                    float2 q=p*.056;
                    float2 i=floor(q),f=smoothstep(0,1,frac(q));
                    float grass=lerp(lerp(salt(i),salt(i+float2(1,0)),f.x),
                                     lerp(salt(i+float2(0,1)),salt(i+1),f.x),f.y);
                    paint*=.893+.197*grass;
                    #ifdef GARDEN_TURF
                    half3 lawn=tex2D(_LawnMap,p*.246).rgb;
                    paint*=lerp(half3(1,1,1),lawn*half3(1.85,2.05,2.25),.83*close);
                    #endif
                }
                #ifdef URBAN_SURFACES
                if(code==14 || code==15)paint=membraneRoof(paint,p);
                #endif
                half grain=salt(floor(p*2.21));
                return paint*(1+(grain-.5)*.085*close);
            }

            half3 pavement(float2 uv,half3 payload,float code,float3 wp)
            {
                float x=uv.x-.5;
                float w=max(fwidth(x),.0001);
                float repeats=payload.r>.998 ? floor(payload.b*255+.5) : payload.r*21.25;
                float phase=uv.y*repeats+payload.g;
                float dy=fwidth(phase);
                half detail=1-smoothstep(.094,.39,w);
                if(code==21)
                {
                    half tracks=rule(abs(x)-.304,.042,w);
                    half ties=rule(frac(phase*6)-.5,.134,dy*6);
                    return lerp(half3(.509,.484,.437)*(1-.229*ties*detail),half3(.263,.284,.31),tracks);
                }
                half3 tar=code==17 ? half3(.417,.438,.456) : half3(.335,.382,.42);
                if(_RoadSurvey>.5)tar=urbanFinish(tar,wp,half3(0,1,0),1)*(code==17?1.12h:1.0h);
                #ifdef URBAN_SURFACES
                // Wheel wear follows the surveyed road ribbon. Filter out
                // subpixel tyre bands before the district changes detail.
                float lane=abs(x)*(code>=19?2:1);
                float track=abs(abs(frac(lane)-.25)-.074);
                half polish=(1-smoothstep(.012,.056,track))*(1-smoothstep(.015,.09,w));
                tar*=1-.109h*polish+.058h*smoothstep(.36,.46,abs(x));
                #endif
                if(payload.r<.998 && payload.b>.94){
                    float materialId=floor(payload.b*255+.5)-240;
                    float2 stone=wp.xz*(materialId==4?.32:materialId==3?4.5:2.8);
                    float fade=1-smoothstep(.1,.7,max(fwidth(stone.x),fwidth(stone.y)));
                    if(materialId!=4)stone.x+=.5*fmod(floor(stone.y),2);
                    float2 joint=abs(frac(stone)-.5);
                    float gaps=smoothstep(.425,.5,max(joint.x,joint.y));
                    half grain=salt(floor(stone));
                    if(materialId==1)tar*=.91;
                    else if(materialId==5)tar=lerp(tar,half3(.61,.53,.414),.74)*(1+fade*.28*(grain-.5));
                    else {
                        half3 tint=materialId==4?half3(.62,.619,.59):materialId==3?half3(.44,.435,.414):half3(.578,.469,.413);
                        tar=lerp(tar,tint,.73)*(1+fade*(.22*(grain-.5)-.34*gaps));
                    }
                }
                // Zero length reserves the asphalt underneath junctions and zebras.
                if(payload.r<.001)return tar;
                half curb=rule(abs(x)-.478,.02,w);
                half paint=rule(abs(x)-.432,.015,w);
                half stripe=rule(frac(phase)-.5,.228,dy);
                half white=code==17 ? 0 : paint;
                half yellow=0;
                if(code==18) white+=rule(x,.012,w)*stripe;
                if(code==19 || code==20)
                {
                    white+=rule(abs(x)-.228,.009,w)*stripe;
                    yellow=rule(abs(x)-.017,.008,w);
                }
                tar=lerp(tar,half3(.832,.819,.744),curb*detail);
                tar=lerp(tar,half3(.989,.98,.872),saturate(white)*detail);
                return lerp(tar,half3(.968,.751,.35),yellow*detail);
            }

            #include "../../../Resources/ParisCut.cginc"
            half4 frag(v2f i):SV_Target
            {
                ParisBuildings(i.wp);
                half3 n=i.norm;
                float code=floor(i.tag.z+.5);
                half3 paint=i.tint.rgb;
                half glow=i.tint.a;
                half glazing=0;
                if(code==26 || code==27 || code==28){
                    float3 uv=float3(i.tint.rg,round(i.tint.b*255));
                    paint=UNITY_SAMPLE_TEX2DARRAY(_Facades,uv).rgb;
                    if(code==28)paint=lerp(half3(.96,.86,.71),sqrt(max(paint,0))*1.19h,.79h);
                    glazing=code==27?.66h:0;
                    glow=glazing*(.11+.78*step(.56,salt(floor(i.wp.xz*.26)+floor(i.wp.y*.33))));
                }
                else if(code>=1 && code<=11) facade(i.wp,n,i.wallMetres,i.tag.xy,code,paint,glazing,glow);
                else if(code>=12 && code<=16) paint=roof(i.wp,paint,code,i.wallMetres,n.y);
                else if(code==23)
                {
                    // Fit a run of dormers into the sloping zinc roof strip.
                    float2 uv=i.tag.xy;
                    float span=fwidth(i.along)/max(.000001,fwidth(uv.x));
                    float bay=uv.x*clamp(floor(span/3.82+.5),1,128);
                    float x=frac(bay)-.5;
                    float w=max(fwidth(bay),.0001),h=max(fwidth(uv.y),.0001);
                    half fine=1-smoothstep(.23,.82,w);
                    half frame=rule(x,.23,w)*rule(uv.y-.48,.32,h);
                    half cap=rule(x,.268,w)*rule(uv.y-.815,.05,h);
                    half pane=rule(x,.159,w)*rule(uv.y-.472,.25,h);
                    if(!second(paint.g))paint=zinc(paint,i.wallMetres);
                    #ifdef URBAN_SURFACES
                    else paint*=fabric(i.wallMetres,2);
                    #endif
                    paint=lerp(paint,half3(.85,.81,.72),saturate(frame+cap)*fine);
                    glazing=pane*fine;
                    paint=lerp(paint,half3(.116,.212,.258),glazing);
                    glow=glazing*step(.48,salt(float2(floor(bay),i.lot)));
                }
                else if(code==22){
                    #ifdef URBAN_SURFACES
                    half3 paving=urbanFinish(paint,i.wp,n,3);
                    paint=lerp(paving,half3(.68,.647,.58),smoothstep(230,395,distance(i.wp,_WorldSpaceCameraPos.xyz)));
                    #endif
                }
                else if(code==24 || code==25){
                    glow=code==24?.25h:0;
                    #ifdef URBAN_SURFACES
                    paint=urbanPane(paint,half3(i.tag.xy,code-16),i.wp,n,glow);
                    #endif
                }
                else if(code>=29 && code<=32){
                    // World-space coursing and runoff span adjacent piers.
                    // Antialias mortar beyond the first few metres.
                    float2 metres=i.wallMetres;
                    half brick=code==30?1:0;
                    half smoothWall=code==32?1:0;
                    float2 scale=lerp(float2(.94,2.31),float2(3.91,9.8),brick);
                    float2 block=metres*scale;
                    block.x+=.5*frac(floor(block.y)*.5)*2;
                    float2 margin=.5-abs(frac(block)-.5);
                    float2 span=max(.0001,fwidth(metres)*scale);
                    half2 joint=(1-smoothstep(.005,.012+span*.65,margin))*(1-smoothstep(.12,.5,span));
                    half stone=(salt(floor(block))-.5h)*.10h;
                    half age=salt(floor(metres*float2(12.5,.19)));
                    half fleck=salt(floor(metres*27))-.5h;
                    half close=1-smoothstep(.04,.22,max(span.x,span.y));
                    paint*=1+close*(fleck*.062h-(age-.5h)*.039h)
                          +(1-smoothWall)*(stone*(1-smoothstep(.18,.85,span.x))-.22h*max(joint.x,joint.y));
                    #ifdef URBAN_SURFACES
                    half3 rock=fabric(metres,smoothWall);
                    paint*=lerp(half3(1,1,1),clamp(rock,.61h,1.32h),.51h*(1-brick));
                    half runoff=tex2D(_Aggregate,metres*float2(.32,.043)).g;
                    paint*=1-.096h*saturate((runoff-.46h)*4);
                    // Fine bevels on the material joints already present in the colour.
                    half2 lip=sign(frac(block)-.5)*(1-smoothstep(.01,.029+span*.46,margin))
                             *(1-smoothstep(.07,.27,span));
                    n=normalize(n+(half3(-n.z,0,n.x)*lip.x+half3(0,1,0)*lip.y)*(.26h*(1-smoothWall)));
                    paint=facadePatina(paint,i.wp,n,i.lot);
                    #endif
                }
                else if(code==37){
                    // Subpixel blades blend towards the average shaded leaf.
                    float course=i.wallMetres.y*11.49;
                    float footprint=max(fwidth(course),.0001);
                    half groove=rule(frac(course)-.17,.13,footprint);
                    half rim=rule(frac(course)-.38,.078,footprint);
                    half fade=1-smoothstep(.36,1.0,footprint);
                    paint*=lerp(.899h,.95h-.31h*groove+.115h*rim,fade);
                }
                else if(code==36){
                    half3 viewDir=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                    half3 ray=reflect(-viewDir,n);
                    half rim=1-saturate(dot(viewDir,n));
                    // Project an opposing street wall onto the reflected ray.
                    // The low-frequency tint comes from the surveyed panel grid.
                    float2 slope=float2(dot(ray.xz,float2(-n.z,n.x)),ray.y)/max(.21,dot(ray,n));
                    float2 across=i.wallMetres+slope*18.5;
                    // Wavy glass slightly displaces the edges of reflected bays.
                    float2 ripple=sin(i.wallMetres.yx*3.84+i.wallMetres.xy*1.71);
                    across+=ripple*(.048+.031*rim);
                    float block=floor(across.x/14.4);
                    half kind=salt(float2(block,19.1));
                    float roof=10.8+kind*10.7;
                    half skyline=smoothstep(roof-.21,roof+.23,across.y);
                    float2 glass=across/float2(2.88,3.32);
                    float2 foot=max(float2(.118,.095),fwidth(glass));
                    half paneX=rule(frac(glass.x)-.5,.22,foot.x);
                    half bay=paneX*rule(frac(glass.y)-.46,.32,foot.y);
                    half ledge=rule(frac(glass.y)-.086,.021,foot.y);
                    half3 facade=lerp(half3(.45,.416,.34),half3(.69,.65,.54),kind);
                    half shade=salt(floor(glass));
                    half light=lerp(.68h,1.19h,shade);
                    half crossbar=rule(frac(glass.x)-.5,.022,foot.x)+rule(frac(glass.y)-.58,.023,foot.y);
                    facade=lerp(facade,half3(.129,.177,.184)*light,bay*(.68h-.37h*crossbar))+ledge*.073;
                    facade*=.93h+.07h*smoothstep(.14,.64,frac(glass.y));
                    half3 surroundings=streetReflection(ray,i.wp.y,.018h);
                    half3 opposite=lerp(facade,surroundings,skyline);
                    opposite=lerp(half3(.21,.24,.23),opposite,smoothstep(-.45,.52,across.y));
                    half3 film=lerp(half3(.26,.34,.33),half3(.67,.78,.74),smoothstep(.15,8.6,i.wp.y));
                    paint=lerp(paint,film,.29h);
                    paint=lerp(paint,opposite*half3(.87,.99,.95),.275h+.27h*rim+.156h*skyline);
                    glazing=.96h;
                    glow=.09h;
                }
                else if(code==33 || code==34){
                    half3 eye=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                    half3 ray=reflect(-eye,n);
                    half edge=1-saturate(dot(eye,n));
                    half3 street=streetReflection(ray,i.wp.y,.033h);
                    half shop=code==34?1:0;
                    half variant=salt(floor(float2(i.wallMetres.x*.38,i.wp.y*.31)));
                    half3 room=paint;
                    if(code==34){
                        // A shop behind the window. Two interior planes have
                        // independent parallax. Only glass pixels pay this cost.
                        float2 offset=float2(dot(eye.xz,float2(-n.z,n.x)),eye.y)/max(.27,dot(n,eye));
                        float2 back=i.wallMetres-offset*2.32;
                        float2 shelf=i.wallMetres-offset*.68;
                        half column=salt(float2(floor(back.x*.51),112));
                        half light=1-smoothstep(.04,.13,abs(back.y-2.37));
                        half3 wood=lerp(paint*1.49h,half3(.87,.76,.62),column*.53h);
                        half gap=smoothstep(.02,.058,abs(frac(back.x*.51)-.5));
                        room=lerp(half3(.13,.12,.106),wood,gap*.69);
                        float2 bay=shelf*float2(3.7,2.25);
                        half stock=salt(floor(bay));
                        half2 local=frac(bay);
                        half item=step(.11,local.x)*step(local.x,.87)*step(local.y,.21+.54*stock)*step(.15,stock);
                        half3 objectTint=lerp(half3(.23,.28,.27),half3(.78,.57,.36),stock);
                        objectTint*=.76h+.26h*smoothstep(.1,.81,local.x);
                        half rack=step(.48,shelf.y)*step(shelf.y,1.81)*step(.45,column);
                        half detail=1-smoothstep(.08,.26,max(fwidth(shelf.x),fwidth(shelf.y)));
                        room=lerp(room,lerp(objectTint,half3(.13,.11,.09),step(.91,local.y)),
                                  saturate(item+step(.91,local.y))*rack*detail*.67);
                        half spotlight=pow(saturate(cos(back.x*4.32)),12)*saturate(1-abs(back.y-2.35)*3.5);
                        room+=light*gap*half3(.37,.31,.26)+spotlight*half3(1.15,.89,.55);
                        // Warm individual pendant lights and reflected top rails
                        // break up the continuous dark shop glass at eye height.
                        float2 bulb=float2((frac(back.x*.76)-.5)*1.32,back.y-2.48);
                        half pool=saturate(1.0-dot(bulb,bulb)*6.3);
                        room+=half3(.84,.66,.41)*(pool*pool*pool*.56+(.16+.24*column)*light);
                        room=lerp(room,paint,.24h);
                    }
                    paint=lerp(room,street*(.84h+.34h*variant),.28h+.26h*edge*edge);
                    glazing=.72h;
                    glow=(.06+.22*step(.68,variant)+shop*.29);
                }
                else if(code>=17) paint=pavement(i.tag.xy,paint,code,i.wp);

                #ifdef URBAN_SURFACES
                if(code>=1&&code<=11&&glazing<.05)paint=facadePatina(paint,i.wp,n,i.lot);
                if(code>=1 && code<=11 && glazing<.5){
                    float2 wall=float2(dot(i.wp.xz,float2(-n.z,n.x)),i.wp.y);
                    half streak=tex2D(_Aggregate,wall*float2(.21,.026)).g;
                    half rain=saturate((streak-.41h)*3);
                    if(code!=8 && code!=1 && code!=6)mineralWall(paint,n,i.wp,(code==3||code==4||code==11)?1:0,.5h*(1-saturate(glazing*2)));
                    paint*=1-.13h*rain-.18h*(1-smoothstep(.12,1.55,i.wp.y));
                }
                if(code==22 || (code>=17 && code<=20))
                    n=pavementNormal(i.wp,n,code==22?3:1);
                #endif
                half shadow=SHADOW_ATTENUATION(i)*cloudLight(i.wp);
                half sky=saturate(.51+n.y*.48+n.x*.055-n.z*.05);
                half ao=lerp(.86,1,saturate(i.wp.y*.32+.40*n.y));
                half3 indirect=lerp(half3(.324,.314,.361),half3(.568,.637,.733),sky)*ao;
                half sun=saturate(dot(n,_WorldSpaceLightPos0.xyz))*shadow;
                half3 direct=_Daylight*half3(.99,.97,.94)*sun;
                half3 lit=indirect*lerp(1,half3(.81,.67,.72),_Dusk)+direct;
                // Roll off the brightest stone and metal before display clipping.
                lit=min(lit,1.0)+max(lit-1,0)*.42;
                half3 color=paint*lerp(lit,indirect*half3(.21,.33,.54)+sun*half3(.13,.14,.19),_Night);

                #ifdef URBAN_SURFACES
                half finish=code<=11?6:code<=16?-1:code==22?3:1;
                half rough=code>=1 && code<=22?surfaceRoughness(finish,paint):0;
                color+=reflectedSun(i.wp,n,rough,sun)*(1-saturate(glazing));
                #endif
                if(code==36)color=lerp(color,paint,.66h*(1-_Night));
                if(code==34)color=lerp(color,paint,.31h*(1-_Night));
                if(glazing>.01)
                {
                    half3 v=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                    half3 reflected=reflect(-v,n);
                    half rim=1-saturate(dot(v,n));
                    half band=smoothstep(-.53,.69,reflected.y+saturate(i.wp.y*.006)*.48);
                    half3 skyTint=lerp(half3(.14,.28,.39),half3(.812,.923,.987),band);
                    color=lerp(color,skyTint,glazing*((code<=11?.15:.071)+.172*rim*rim+.101*band)*(1-_Night));
                    half sheen=pow(saturate(dot(reflected,_WorldSpaceLightPos0.xyz)),36);
                    color+=half3(1,.89,.66)*sheen*glazing*.39*shadow*(1-_Night);
                }
                #ifdef URBAN_SURFACES
                UNITY_BRANCH if(glazing>.03 && i.lot>.5 && code<=11){
                    float2 uv=frac(float2(i.wallMetres.x/2.55,(i.wp.y-.18)/3.15));
                    {half4 activity=roomLife(color,glow,i.wp,n,i.lot,uv,glazing);color=activity.rgb;glow=activity.a;}
                }
                #endif
                half3 lamp=half3(1,.736,.401);
                if(code>=1 && code<=11)
                    lamp=lerp(half3(1,.55,.205),half3(.857,.915,1),saturate((i.tint.b-i.tint.r)*2+.31));
                color+=glow*i.radiance*(_Night+_Dusk*.16)*lamp;
                if(code>=17 && code<=20)
                    color+=half3(.43,.218,.062)*(_Night+_Dusk*.25)*(.47+.44*cos((i.wp.x+i.wp.z)*.23));
                #ifdef URBAN_SURFACES
                if((code==22 || (code>=17 && code<=20)) && n.y>.7)color=rainedStreet(color,i.wp,n,code==22?3:1);
                #endif
                color=planningLot(coastalGrade(color),i.wp,i.lot);
            if(_TrafficLightCount>0)color+=headlampSpill(i.wp,n)*(.12+min(color,.46));
                return half4(haze(color,i.wp),1);
            }
            ENDCG
        }
        UsePass "Haven/District/SHADOWCASTER"
    }
}
