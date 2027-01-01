sampler2D _Asphalt, _Aggregate, _Pavers, _Concrete, _Brick;

// Large weather patterns survive minification. Surface grain follows
// the scan mip chain, so neither layer swims with the camera.
half3 membraneRoof(half3 paint,float2 p){
    float2 uv=float2(.8*p.x+.6*p.y,.8*p.y-.6*p.x);
    half dust=tex2D(_Aggregate,uv*.059).g;
    half grit=tex2D(_Concrete,p*.28).r;
    // Fine ballast fades through the texture mips at neighbourhood scale.
    half grain=tex2D(_Aggregate,uv*.39).r-tex2Dbias(_Aggregate,float4(uv*.39,0,3)).r;
    half weather=saturate(.45h+(dust-.44h)*3.2h+(grit-.48h)*1.25h);
    float2 tile=p/float2(3.2,6.4);
    float2 dp=max(fwidth(tile),.0002);
    half2 joint=1-smoothstep(.001,.004+dp*.48,abs(frac(tile)-.5));
    half seam=max(joint.x,joint.y)*(1-smoothstep(.03,.13,max(dp.x,dp.y)));
    half luminance=dot(paint,half3(.29,.59,.12));
    half3 base=lerp(paint,luminance*half3(1.09,1.015,.94),.45);
    // Water pools in low, clean recesses. Windblown snow collects at seams.
    half wet=_CityWeather.z*(1-_Season.z)*smoothstep(.46h,.91h,weather);
    half snow=_Season.w*saturate(.39h+weather*.53h+seam*.18h);
    return lerp(base*(.80h+.41h*weather-.13h*seam+clamp(grain*1.15h,-.23h,.23h))*(1-.21h*wet),
                half3(.83,.87,.90),snow);
}

// Perceptual roughness from the same mip-filtered scans as the diffuse
// pass. Dark binder, polished stone and zinc have narrower highlights.
half surfaceRoughness(half id,half3 paint){
    half value=dot(paint,half3(.27,.62,.11));
    half base=id<0?.56h:id==1?.64h:id==3?.52h:id==5?.86h:.73h;
    return clamp(base+(value-.48h)*.48h,.38h,.96h);
}

// GGX distribution, Schlick Fresnel and joint Smith visibility for dry
// dielectrics. Fade the lobe out before the street material LOD changes.
half3 reflectedSun(float3 p,half3 n,half rough,half sun){
    float3 eye=_WorldSpaceCameraPos.xyz-p;
    half weight=(1-_Night)*(1-saturate(_DataLayer+_TransitPlan+_HousingView))
        *(1-smoothstep(14400.,108900.,dot(eye,eye)));
    half3 result=0;
    UNITY_BRANCH if(weight*sun>0 && rough>0){
        half3 v=normalize(eye);
        half3 h=normalize(v+_HarborSun);
        half nv=max(.04h,saturate(dot(n,v)));
        half nl=saturate(dot(n,_HarborSun));
        half nh=saturate(dot(n,h));
        half a=rough*rough,a2=a*a;
        half d=1+nh*nh*(a2-1);
        half distribution=a2/(3.14159h*d*d);
        half visibility=.5h/(nv*lerp(nl,1,a)+nl*lerp(nv,1,a));
        half rim=1-saturate(dot(v,h));
        half fresnel=.04h+.96h*rim*rim*rim*rim*rim;
        result=_Daylight*(weight*min(.36h,distribution*visibility*fresnel*sun));
    }
    return result;
}

// IDs are assigned by Geo.Finish once per mesh, never by a per-pixel palette search.
half3 urbanFinish(half3 c,float3 p,half3 n,half id){
    half3 result=c;
    // Align each course with the ridge, including rotated lots. Filter
    // the joints away before individual tiles drop below a few pixels.
    UNITY_BRANCH if(id<-.5h){
        float2 along=float2(-n.z,n.x)*rsqrt(max(.0001,dot(n.xz,n.xz)));
        float2 tile=float2(dot(p.xz,along)/.234,p.y/(.347*max(.05,length(n.xz))));
        float2 pixel=fwidth(tile);
        half detail=1-smoothstep(.12,.55,max(pixel.x,pixel.y));
        tile.x+=.5*floor(tile.y);
        half2 q=frac(tile);
        half grain=tex2D(_Aggregate,p.xz*.54).g;
        half variation=frac(dot(floor(tile),float2(.31831,.7241)));
        half lap=smoothstep(.0h,.095h,q.y);
        half roll=cos(q.x*6.2832h);
        half relief=.91h+.16h*variation-.105h*roll-.31h*(1-lap);
        result=lerp(c,dot(c,half3(.3,.59,.11)).xxx,.23h)*(.62h+.46h*grain)*lerp(.96h,relief,detail);
    }
    else if(id>=.5h && id<=6.5h){
        UNITY_BRANCH if(id<1.5h){
            float2 grainUV=float2(.8*p.x+.6*p.z,.8*p.z-.6*p.x);
            half3 grit=tex2D(_Aggregate,grainUV/3.7).rgb;
            half patch=tex2Dbias(_Aggregate,float4(p.zx/27,0,4)).g;
            float2 cracks=p.xz+float2(.36,.23)*sin(p.zx*.59)+float2(.6,.37)*sin(p.zx*.19);
            half3 binder=tex2D(_Asphalt,cracks/5.6).rgb;
            half3 worn=binder*half3(.93,1,1.10)*(.23h+grit*1.51h);
            result=saturate(lerp(grit*half3(.61,.69,.76),worn,smoothstep(.455h,.57h,patch)));
            // Porous repairs retain a dark water film after the rest of
            // the carriageway dries. Use the existing aggregate samples.
            half damp=saturate(_CityWeather.z)*(1-_Season.z);
            result*=1-.135h*damp*smoothstep(.22h,.56h,1-binder.g-grit.r*.43h);
            half bleaching=saturate(.5h+(patch-.47h)*4);
            result=lerp(result,dot(result,half3(.26,.61,.13)).xxx,.42h)
                *lerp(half3(.96,.95,.94),half3(1.19,1.14,1.07),bleaching);
        }
        else if(id<2.5h)result=c*saturate(.34h+tex2D(_Aggregate,p.xz/3.7).g*1.15h);
        else if(id<3.5h){
            half3 slab=tex2D(_Pavers,p.xz/2.4).rgb;
            half mottling=tex2D(_Aggregate,p.zx*.058).g;
            half3 finish=saturate(slab*half3(1.27,1.34,1.42)-.091h);
            // Retain the local stone tint and break up broad plaza repeats.
            result=lerp(finish,c,.28h)*clamp(.82h+.36h*mottling,.86h,1.09h);
        }
        else if(id<4.5h){
            half3 stone=tex2D(_Concrete,p.xz/2).rgb;
            float2 slab=p.xz/1.6;
            float2 footprint=max(.0001,fwidth(slab));
            half2 gap=1-smoothstep(.001,.003+footprint*.6,abs(frac(slab)-.5));
            half joint=max(gap.x,gap.y)*(1-smoothstep(.02,.08,max(footprint.x,footprint.y)));
            half damp=saturate(_CityWeather.z)*(1-_Season.z);
            result=c*stone*half3(1.51,1.58,1.79)*(1-joint*(.12h+.19h*damp));
        }
        else{
            // Rotate projection with the facade, including oblique mapped streets.
            float2 uv=float2(dot(p.xz,float2(-n.z,n.x)),p.y);
            half weather=tex2Dbias(_Aggregate,float4(uv*float2(.31,.065),0,3)).g;
            if(id<5.5h)result=saturate(tex2D(_Brick,uv/1.16).rgb*half3(1.36,1.29,1.21)*lerp(.78h+c*.32h,1,.24h));
            else{
                half3 panel=tex2D(_Concrete,uv/3.2).rgb;
                result=saturate(c*(panel*half3(3.996,4.107,4.736)-.92h)*lerp(.79h,1.0h,saturate(p.y*.74)));
            }
            float3 eyeDelta=_WorldSpaceCameraPos.xyz-p;
            half close=1-smoothstep(12100.,72900.,dot(eyeDelta,eyeDelta));
            // Dressed stone with staggered joints, chipped lower edges and a
            // lit top bevel. Filter by the projected joint size at grazing angles.
            float2 course=uv*float2(.94,2.39);
            float2 pixel=max(fwidth(course),.0001);
            UNITY_BRANCH if(close>.001 && id>5.5 && abs(n.y)<.22 && _CityWeather.w>.5){
                course.x+=.5*frac(floor(course.y)*.5)*2;
                float2 cell=frac(course);
                float2 margin=min(cell,1-cell);
                half2 joint=1-smoothstep(float2(.003,.008),float2(.008,.018)+pixel*.54,margin);
                half stone=frac(dot(floor(course),float2(.617,.437)));
                half bevel=(1-smoothstep(.018,.061+pixel.y,cell.y))*saturate(dot(n,_HarborSun)+.38);
                half weight=close*(1-smoothstep(.085,.28,max(pixel.x,pixel.y)));
                result*=1+weight*(.074*(stone-.5)-max(joint.x,joint.y)*.246+.097*bevel);
            }
            half damp=1-smoothstep(.04h,.86h+weather,p.y);
            // Runoff collects at the foot of the wall. Use the existing
            // stretched grain for the tide line and vertical staining.
            half stain=smoothstep(.49h,.72h,weather)*(.13h+.19h*damp);
            result*=lerp(.85h,1.09h,weather)*(1-damp*.29h)-stain*half3(.84,.91,1);
            result=lerp(result,dot(result,half3(.27,.62,.11)).xxx,.12h);
        }
    }
    return result;
}
// Small-scale trim fades with the projected pane size. Each glass face
// keeps its own original lighting and occupancy at night.
half3 urbanPane(half3 base,half3 st,float3 p,half3 n,inout half glow){
    half2 uv=st.xy;
    half2 pixel=max(fwidth(uv),.001h);
    half fine=1-smoothstep(.036h,.105h,max(pixel.x,pixel.y));
    if(fine<.001h)return base;
    half2 edge=min(uv,1-uv);
    if(st.z>8.5h){
        half groove=abs(frac(uv.x*5)-.5h);
        return base*(.95h-.42h*fine*smoothstep(.34h,.48h,groove))*(.75h+.25h*uv.y);
    }
    bool door=st.z>7.75h;
    half variant=frac(st.z)*2;
    half3 v=normalize(_WorldSpaceCameraPos.xyz-p);
    half2 shift=half2(dot(v,half3(-n.z,0,n.x)),v.y);
    half2 room=uv-shift*.135h;
    half3 reflection=streetReflection(reflect(-v,n),p.y,.021h);
    half rim=1-saturate(dot(v,n));
    // Intersect the view through the pane with a recessed room. Side
    // walls, ceiling and floor occlude the back wall at oblique angles.
    float2 slope=-shift/max(.16,dot(v,n));
    // Parallel rays reach the back wall instead of hitting the opposite side.
    float2 hit=lerp(uv,1-uv,step(0,slope))/max(abs(slope),.0001);
    float depth=min(.88,min(hit.x,hit.y));
    float2 back=uv+slope*depth;
    half3 plaster=lerp(half3(.38,.34,.30),half3(.24,.31,.34),variant);
    half3 inside=plaster*(.35h+.38h*back.y);
    if(depth<.88){
        if(hit.y<hit.x)inside=shift.y>0?half3(.092,.074,.055):half3(.32,.31,.286);
        else inside*=.66h;
    }else{
        half picture=step(abs(back.x-.53h),.205h)*step(abs(back.y-.57h),.15h);
        half furniture=step(back.y,.23h)*step(abs(back.x-.48h),.39h);
        inside*=1-.55h*max(picture,furniture);
    }
    inside*=.52h+.48h*depth;
    // Furnishings sit on separate depth planes. Reuse pane derivatives
    // so fine lines fade before they alias at a distance.
    UNITY_BRANCH if(fine>.18h && depth>.24 && max(pixel.x,pixel.y)<.075h){
        half aaRoom=max(.012h,max(pixel.x,pixel.y));
        half2 q=uv+slope*.24;
        half side=frac(variant*17.7h);
        if(door){
            // Different shop bays carry different stock and backing panels.
            half shopSeed=frac(variant*13.1h+floor(p.x*.0625)*.31+floor(p.z*.0625)*.69);
            half3 panel=lerp(half3(.16,.26,.25),half3(.44,.22,.12),shopSeed);
            inside=lerp(inside,panel,.28h);
            half shelf=1-smoothstep(.035h,.035h+aaRoom*4,abs(frac(q.y*4)-.5h));
            half2 goods=frac(q*half2(8,4));
            half jars=step(.18h,goods.x)*step(goods.x,.82h)*step(.53h,goods.y)*step(goods.y,.87h);
            inside=lerp(inside,lerp(half3(.48,.21,.10),half3(.14,.33,.28),side),jars*(.42h+.48h*frac(shopSeed+floor(q.x*8)*.317h+floor(q.y*4)*.59h)));
            inside*=1-.57h*shelf;
        }else{
            half x=lerp(.18h,.82h,step(.5h,side));
            half2 delta=abs(q-half2(x,.41h));
            half shade=1-smoothstep(.078h,.078h+aaRoom,max(delta.x+(q.y-.41h)*.28h,delta.y*1.4h));
            half stem=step(q.y,.38h)*(1-smoothstep(.009h,.009h+aaRoom,delta.x));
            half2 sofa=abs(q-half2(1-x*.76h,.04h));
            half seat=1-smoothstep(.165h,.165h+aaRoom,max(sofa.x*.46h,sofa.y));
            inside=lerp(inside,lerp(half3(.12,.19,.18),half3(.39,.22,.14),side),seat);
            half lamp=step(.37h,frac(variant*7.13h+.21h));
            inside=lerp(inside,half3(.47,.36,.22),stem*lamp*.88h);
            inside+=half3(.79,.49,.21)*shade*lamp*(.19h+saturate(glow*2.4h));
            glow*=1-.64h*seat-.35h*stem*lamp;
            // Bookcases and plants on a separate plane behind the lamp.
            // Warm and cool bulbs vary per window but follow the occupancy mask.
            UNITY_BRANCH if(fine>.72h && depth>.53 && side>.38h){
                half2 shelfUV=uv+slope*.53;
                half2 book=half2(abs(shelfUV.x-(1-x)),shelfUV.y);
                half board=step(book.x,.19h)*step(.19h,book.y)*step(book.y,.69h);
                half2 cell=book*half2(32,6);
                half spine=frac(dot(floor(cell),half2(.352h,.71h)));
                half fill=step(frac(cell.y),.59h+spine*.25h)*step(.13h,frac(cell.x));
                half3 stock=lerp(half3(.23,.12,.08),half3(.09,.23,.22),spine);
                inside=lerp(inside,stock*(.43h+.83h*fill),board*.79h);
                glow*=1-board*.66h;
            }
            inside+=saturate(glow)*lerp(half3(.24,.13,.044),half3(.084,.15,.21),side)*(.4h+q.y*.6h);
        }
    }
    if(door){
        // Backlit vestibule, dark floor and warm timber columns behind glass.
        half light=smoothstep(.06h,.36h,room.y)*(.56h+.44h*room.y);
        half post=1-smoothstep(.04h,.10h,abs(room.x-.64h));
        inside+=half3(.53,.33,.16)*light*(1-.72h*post);
        inside+=half3(.65,.52,.33)*smoothstep(.91h,.96h,room.y);
    }else{
        // Stagger privacy shades by pane, preserving the same phase on reload.
        half shiftHour=frac(variant*31.7h)*2;
        half privacy=1-smoothstep(6+shiftHour,7+shiftHour,_Foliage.w)+smoothstep(19+shiftHour,20+shiftHour,_Foliage.w);
        half blind=step(.56h,variant)*smoothstep(.03h,.07h,room.y-.27h-variant*.44h+.39h*privacy);
        glow*=1-.38h*blind;
        half curtain=step(variant,.38h)*(1-smoothstep(.13h,.19h,min(room.x,1-room.x)));
        half folds=.86h+.14h*cos(room.x*82)*fine;
        half slats=.87h+.13h*cos(room.y*107)*saturate(1-pixel.y*35);
        inside+=half3(.43,.37,.28)*(curtain*folds+blind*slats);
    }
    // Skylight catches the upper pane even on streets facing away from the sun.
    half3 air=lerp(half3(.36,.57,.69),half3(.95,.62,.42),_Dusk);
    reflection=lerp(reflection,air,_CoastalLight*(.22h+.29h*uv.y)*(1-.79h*_Night));
    // A wet exterior catches more sky. Place a narrow film of runoff
    // behind the frame so it cannot tint mullions or the planning layers.
    half film=0;
    UNITY_BRANCH if(max(_CityWeather.z,_Season.w)>.06h && fine>.54h && _DataLayer<.5){
        half drip=tex2D(_Aggregate,uv*float2(2.1,.19)+variant).g;
        film=smoothstep(.42h,.64h,drip)*_CityWeather.z*(1-_Season.z);
        reflection+=film*.047h;
        // Frost collects against the sill and corners. Use the existing
        // runoff variation and leave the centre transparent for interiors.
        half frost=1-smoothstep(.009h,.051h+.052h*drip,min(edge.x*1.8h,uv.y));
        inside=lerp(inside,half3(.68,.76,.8),frost*_Season.w*.56h);
        // A line of beads travels down the pane only while it is raining.
        // Reuse the runoff sample. Drying glass keeps its stationary streaks.
        UNITY_BRANCH if(_CityWeather.x*(1-_Season.z)>.08h && _CityWeather.w>.5h && max(pixel.x,pixel.y)<.014h){
            float lane=floor(uv.x*13);
            float seed=frac(lane*.618034+variant*9.31);
            float fall=_Time.y*(.21+.38*seed)*(.45+.55*_CityWeather.x);
            float2 bead=frac(uv*float2(13,3.7)+float2(0,fall+seed));
            bead-=float2(.24+.52*seed,.5);
            bead.y*=3.1;
            half drop=(1-smoothstep(.002,.024,dot(bead,bead)))*step(.27,seed)*_CityWeather.x;
            reflection+=drop*(.21h+.17h*rim)*(1-_Season.z);
        }
    }
    // Grazing panes pick up the warm sky before the interior goes dark.
    half sunset=_Dusk*(1-_Night)*(1-saturate(_CityWeather.y));
    reflection*=1+half3(.24h,.044h,-.13h)*sunset*(.43h+.57h*rim);
    half3 glass=lerp(inside,reflection,.31h+.46h*rim*rim+.12h*film);
    glass*=1-.72h*_Night;
    half frame=min(edge.x,edge.y);
    if(!door)frame=min(frame,min(abs(uv.x-.5h)*1.9h,abs(uv.y-.76h)*2.4h));
    half aa=min(.035h,max(pixel.x,pixel.y)*.48h);
    half mask=smoothstep(.032h-aa,.032h+aa,frame);
    half3 metal=lerp(half3(.084,.116,.137),half3(.37,.43,.44),smoothstep(.016h,.028h,frame));
    half recess=.68h+.32h*smoothstep(.032h,.13h,frame);
    glow*=lerp(1,mask,fine);
    return lerp(base,lerp(metal*lerp(1,.25h,_Night),glass*recess,mask),fine);
}

#include "WeatherCover.cginc"
sampler2D _RoadWearMap;
Texture2D<float4> _RoomAtlas;
#include "RoomProjection.cginc"
float4 _RoomArea,_StreetAir,_SweepPose;
int _SweepCount;
half4 localRoom(float owner){
    float id=floor(owner+.5)-1;
    float2 at=float2(fmod(id,_Lots),floor(id/_Lots))-_RoomArea.xy;
    float2 uv=(at+.5)*_RoomArea.w;
    half4 data=_RoomAtlas.Load(int3(clamp(at,0,max(0,_RoomArea.z-1)),0));
    data.r=round(data.r*255);
    return all(uv>0)&&all(uv<1)?data:0;
}
// Separate the activity plane from the existing furnishings. Keep silhouette
// and light coverage together so curtains occlude people behind the glass.
half4 roomLife(half3 color,half glow,float3 p,half3 n,float owner,float2 uv,half glass){
    float3 look=_WorldSpaceCameraPos.xyz-p;
    float d2=dot(look,look);
    half4 usage=localRoom(owner);
    float decor=floor(usage.r*.0625);
    usage.r-=decor*16;
    float use=usage.r==7?(p.y<3.55?3:1):usage.r;
    half nearWeight=saturate(1-d2*.00008/max(.2,_StreetAir.y));
    half mask=glass*nearWeight*step(.5,use)*step(use,7)*step(_DataLayer+_TransitPlan+_HousingView,.01);
    half active=usage.a*saturate(usage.g*2);
    float seed=frac(owner*.347+floor(p.y/3.15)*.619+decor*.247);
    // Keep reflections at the edges. Vacant interiors have no television,
    // silhouettes or lighting, even when their neighbours are occupied.
    half4 scene=half4(color,glow);
    UNITY_BRANCH if(decor>=13&&mask>.001){
        half2 edgeDistance=min(uv,1-uv);
        half pane=mask*smoothstep(.025,.095,min(edgeDistance.x,edgeDistance.y));
        half3 emptyRoom=half3(.167,.194,.211);
        if(decor>13){
            half stripe=step(.76,frac(uv.y*5+.03));
            emptyRoom=decor<15?half3(.47,.351,.24)*(.79+.14*stripe):half3(.59,.592,.562);
        }
        half draw=pane*(decor==13?.67:.84);
        scene=half4(lerp(color,emptyRoom*(1-.77*_Night),draw),glow*(1-pane));
    }else{
        float2 q=uv-float2(dot(look.xz,float2(-n.z,n.x)),look.y)*.164/max(.5,dot(look,n));
        half edge=min(uv.x,1-uv.x);
        half cover=mask*saturate(11*min(edge,min(uv.y,1-uv.y))-.41);
        half home=use==1||use==4?1:0;
        half shadeDraw=1-smoothstep(.06,.13,edge-.12*seed-.13*(1-active));
        UNITY_BRANCH if(home>.5 && d2<1600 && glass>.02){
            half draw=smoothstep(.24,.81,_Night)*(.12+.11*seed)+.085*(1-active);
            half drift=.012*sin(_StreetAir.x*1.81+seed*29.+uv.y*3.)*active*(1-_CityWeather.x);
            // Some occupied rooms draw the weather-facing side early.
            // Taper to the ordinary facade at the close-detail boundary.
            half shelter=active*smoothstep(.31,.93,max(_CityWeather.x,_Season.w));
            draw+=shelter*smoothstep(.33,.94,seed)*(.062+.091*step(.5,uv.x));
            half fabric=1-smoothstep(.024,.061,edge-draw-drift);
            shadeDraw=lerp(fabric,shadeDraw,smoothstep(1024.,1600.,d2));
        }
        half curtain=home*shadeDraw;
        if(decor>0){
            half3 tint=lerp(half3(.91,1.04,1.09),half3(1.14,.981,.83),frac(decor*.371));
            color*=lerp(half3(1,1,1),tint,cover*.63);
        }
        half2 panel=abs(q-half2(.54,.51));
        half screen=1-smoothstep(.10,.14,max(panel.x*.59,panel.y));
        half desk=1-smoothstep(.016,.033,abs(q.y-.349));
        half office=use==2||use==5?1:0;
        half stock=step(.56,frac(q.y*4))*step(.21,frac(q.x*10))*(1-office-home);
        color=lerp(color,half3(.37,.22,.126),stock*cover*.38);
        color*=1-office*cover*.71*max(screen,desk);
        half cut=frac(floor(_StreetAir.x*.31+seed)*.643);
        color+=lerp(half3(.032,.122,.25),half3(.184,.116,.065),cut)*screen*active*cover*(office+home*_Night*step(.38,seed));
        // Desynchronise indoor movement. Allow a look out at a shower
        // instead of sweeping the same arc in every lit room.
        float stride=sin(_StreetAir.x*(.207+.182*seed)+seed*69);
        half watch=home*active*_CityWeather.x*smoothstep(.65,.91,seed);
        float2 body=q-float2(.5+lerp(.67*stride,.18+.023*stride,watch),
                             .613+.012*sin(_StreetAir.x*7.2+seed*43)*(1-watch));
        half head=1-smoothstep(.003,.006,dot(body,body));
        half bust=(1-smoothstep(.1,.136,abs(body.x)))*(1-smoothstep(-.11,-.065,body.y))*smoothstep(-.56,-.33,body.y);
        half figure=saturate(head+bust)*active*cover*step(seed,.13+.62*usage.g)*saturate(1-d2*.00025);
        color=lerp(color*(1-.64*figure),half3(.33,.28,.247)*(1-.81*_Night),curtain*cover*.76);
        glow*=saturate(1-.86*figure-.74*curtain*cover-.52*office*desk*cover);
        glow*=1-mask*home*(1-active);
        scene=roomProjection(color,glow,p,n,owner,glass,curtain,usage.g);
        UNITY_BRANCH if(curtain*cover>.02 && d2<1600){
            half pleat=.86+.105*cos(edge*117+seed*9+.47*uv.y);
            half3 fabric=lerp(half3(.32,.277,.229),half3(.48,.264,.117)*active+.036,_Night);
            scene.rgb=lerp(scene.rgb,pleat*fabric,curtain*cover*.71);
        }
    }
    return scene;
}
float _SweepSeconds;
// Relief in wall space keeps the material scale independent of lot size.
// Sample the same grain on either side of a shallow ridge. Fade before
// the joints fall below a pixel, including glancing views down a street.
void mineralWall(inout half3 paint,inout half3 n,float3 p,half brick,half amount){
    float3 delta=_WorldSpaceCameraPos.xyz-p;
    half fade=amount*(1-smoothstep(16900.,160000.,dot(delta,delta)));
    UNITY_BRANCH if(fade>.001 && abs(n.y)<.15 && _DataLayer<.5 && _TransitPlan<.5){
        float3 tangent=float3(-n.z,0,n.x);
        float2 uv=float2(dot(p,tangent),p.y);
        float2 span=max(fwidth(uv),.0001);
        float2 scale=lerp(float2(.48,.69),float2(1.41,2.86),brick);
        float2 course=uv*scale;
        float2 px=span*scale;
        course.x+=frac(floor(course.y)*.5)*brick;
        float2 edge=frac(course)-.5;
        float2 margin=.5-abs(edge);
        half2 filter=1-smoothstep(.07,.36,px);
        half2 seam=filter*(1-smoothstep(.002,.008+px*.6,margin));
        half cell=frac(dot(floor(course),float2(.347,.761)))-.5;
        half joint=max(seam.x,seam.y);
        half2 bevel=sign(edge)*filter*(1-smoothstep(.009,.026+px*.78,margin));
        // Cooler mineral inclusions, warmer aggregate and rain washing.
        half3 grain=tex2D(_Aggregate,uv*float2(.52,.23)).rgb;
        half band=tex2D(_Concrete,uv*float2(.63,.093)+.27).g;
        half pores=clamp((grain.g-.47)*1.65,-.35,.35);
        half runoff=smoothstep(.47,.71,band)*(.55+.45*saturate(1-p.y*.16));
        half variation=cell*min(filter.x,filter.y);
        half3 tint=1+variation*half3(.19,.145,.117)+pores*half3(.44,.38,.31)
                    -runoff*half3(.21,.19,.15)-joint*.29;
        paint*=lerp(half3(1,1,1),tint,fade);
        half2 slope=bevel*.31+half2(pores,band-.51)*.32;
        n=normalize(n+fade*(tangent*slope.x+float3(0,slope.y,0)));
    }
}

half facadeWear(float owner){
    float id=floor(owner+.5)-1;
    return tex2D(_RoadWearMap,(float2(fmod(id,_Lots),floor(id/_Lots))+.5)/_Lots).g;
}

half3 facadePatina(half3 color,float3 p,half3 n,float owner){
    float3 ray=_WorldSpaceCameraPos.xyz-p;
    half nearFade=1-smoothstep(14400.,108900.,dot(ray,ray));
    UNITY_BRANCH if(owner>.5 && nearFade>0 && abs(n.y)<.25 && _DataLayer<.5){
        half age=facadeWear(owner);
        half renovation=0;
        UNITY_BRANCH if(dot(ray,ray)<11500){
            half4 street=localRoom(owner);
            half decor=floor(street.r*.0625);
            street.r-=16*decor;
            renovation=step(14.5,decor)*(1-smoothstep(2025.,8100.,dot(ray,ray)));
            if(street.r>.5){
                half proximity=1-smoothstep(4356.,11500.,dot(ray,ray));
                age=saturate(age+(0.49-street.b)*.33*proximity);
                if(street.r==5)color*=1-.12*proximity*(1-smoothstep(.12,2.3,p.y));
            }
        }
        float2 uv=float2(dot(p.xz,float2(-n.z,n.x)),p.y);
        // Break the capillary front at the scale of individual stones.
        // Fast vertical drainage and the slow damp band use different scans.
        float2 phase=frac(owner*float2(.28713,.75057));
        uv+=phase*float2(9.1,0);
        half2 grit=tex2D(_Aggregate,uv*float2(.52,.74)+phase).rg;
        half streak=tex2D(_Aggregate,uv*float2(.34,.048)).g;
        half film=tex2D(_Concrete,uv*float2(1.23,.062)+phase).g;
        // Course-aligned replacement patches. Fade them in with exposed
        // masonry or a fresh skim coat, using the wall's existing samples.
        float course=floor(uv.y*3.8);
        float run=floor(uv.x*1.27+.5*frac(course*.5));
        half patch=smoothstep(.77,.88,frac((course+phase.y)*.38197+run*.62331)+.14*(grit.r-.5));
        half loss=saturate((age-.33)*1.42+renovation);
        half wash=nearFade*loss*(.09+.33*patch)*smoothstep(.07,.74,p.y);
        color=lerp(color,half3(.64,.61,.56)*(.84+.22*grit.g),wash);
        age*=1-renovation*.8;
        half wet=saturate(_CityWeather.z);
        half waterline=.15+.41*age+.29*wet+.7*(grit.g-.38)+.41*(streak-.37);
        half rise=p.y-waterline;
        half splash=(1-smoothstep(-.22,.64,rise))*(.19+.24*wet+.14*age);
        half salt=(1-smoothstep(.009,.12,abs(rise-.068)))*smoothstep(.32,.64,grit.r);
        half channel=smoothstep(.46,.69,film+.26*(grit.g-.41))*
                     smoothstep(.29,.55,streak+.09*wet);
        color*=1-nearFade*channel*(.095+.37*age+.12*wet)*half3(.84,.91,1);
        // Mineral bloom breaks up long soot tracks on exposed upper floors.
        half bloom=smoothstep(.54h,.728h,grit.r+.27h*(film-.36h));
        color+=nearFade*age*bloom*(1-wet)*half3(.117,.104,.082);
        color=lerp(color,half3(.77,.725,.631),salt*nearFade*age*.52);
        half exposure=saturate(.46h+.43h*n.x-.19h*n.z);
        half chalk=age*exposure*nearFade*smoothstep(2,14,p.y);
        color=lerp(color,dot(color,half3(.299,.587,.114)).xxx+.046h,chalk*.28h);
        color*=1-nearFade*(splash+age*(.023+.206*smoothstep(.38,.65,streak)));
        UNITY_BRANCH if(age>.10h && p.y<6.5 && dot(ray,ray)<14400.){
            // Weathering wraps the footprint in metres. Overhangs and shaded
            // north-facing masonry stay damp longer. No extra texture per lot.
            half mottling=tex2D(_Aggregate,uv*float2(.41,.29)).r;
            half detail=age*(1-smoothstep(4096.,14400.,dot(ray,ray)));
            half algae=detail*(1-smoothstep(.1,2.2,p.y))*saturate(.9h-exposure+.35h*_CityWeather.z);
            color=lerp(color,color*half3(.56,.74,.51),algae*smoothstep(.29h,.51h,mottling));
            // Hairline cracks follow aged masonry. Gate by projected pixel
            // width so fine cracks fade before they shimmer at grazing angles.
            UNITY_BRANCH if(age>.31 && dot(ray,ray)<1156.){
                float2 q=uv*float2(.82,.47);
                float split=frac(dot(floor(q),float2(.413,.731))+.521);
                float2 v=frac(q);
                float edge=abs(v.x-.24-.42*split-(v.y-.5)*.27-.14*(mottling-.4)-.075*(streak-.4));
                float aa=clamp(fwidth(edge),.004,.067);
                half fissure=(1-smoothstep(.002,.003+aa,edge))*saturate(.011/aa);
                color*=1-fissure*detail*smoothstep(.64,.95,split)*saturate(6*v.y*(1-v.y))*.73;
            }
            half peel=smoothstep(.64h,.72h,mottling+.22h*streak)*detail;
            color=lerp(color,half3(.51,.47,.41),peel*.47h*(1-smoothstep(3.5,6.5,p.y)));
        }
    }
    return color;
}
// Share the facade sampler. Mask the guard band before the UV can wrap.
UNITY_DECLARE_TEX2D_NOSAMPLER(_StreetMirror);
UNITY_DECLARE_TEX2D_NOSAMPLER(_SnowPrints);
float4 _SnowArea;
float4x4 _StreetMirrorVP;
half _StreetMirrorWeight;
// Decode each time before interpolation. Interpolating packed bytes would
// invent passes at midnight and at the boundary of two different rounds.
half ploughPass(float due){
    float age=frac((_SweepSeconds-due)/1800.)*1800.;
    return step(.5,due)*smoothstep(0.,32.,age)*(1-smoothstep(180.,1800.,age));
}
half clearedNear(float2 lot){
    float2 bytes=tex2Dlod(_RoadWearMap,float4((lot+.5)/_Lots,0,0)).ba;
    return ploughPass(dot(round(bytes*255.),float2(1.,256.)));
}
half3 rainedStreet(half3 color,float3 p,half3 n,half id){
    float3 eye=_WorldSpaceCameraPos.xyz-p;
    float d2=dot(eye,eye);
    UNITY_BRANCH if(d2<57600 && _DataLayer<.5 && _TransitPlan<.5 && _HousingView<.5){
        half fade=1-smoothstep(6400.,57600.,d2);
        half clearance=0;
        if(id<1.5){
            float4 pavement=tex2D(_RoadWearMap,(p.xz/16+.5)/_Lots);
            half wear=pavement.r;
            // Timetable shares the wear lookup. A clock jump needs no texture upload.
            float sweptAt=dot(round(pavement.ba*255.),float2(1.,256.));
            UNITY_BRANCH if(_Season.w>.15){
                // Blend the off-camera service record across actual road
                // sections. Only the moving blade leaves a sharp edge.
                float2 grid=p.xz/16.;
                float2 lot=floor(grid+.5);
                float2 side=sign(grid-lot);
                half2 w=smoothstep(.08,.92,abs(grid-lot));
                half past=ploughPass(sweptAt);
                half a=clearedNear(lot+float2(side.x,0));
                half b=clearedNear(lot+float2(0,side.y));
                half c=clearedNear(lot+side);
                clearance=.57*lerp(lerp(past,a,w.x),lerp(b,c,w.x),w.y);
            }
            half dirt=pavement.g*2.55*(sweptAt>0 && _SweepSeconds>=sweptAt ? .125 : 1.);
            // Counter-rotating brushes sweep a 2.2 m swath. Gradually
            // rejoin the daily section value beyond the visible vehicle.
            half trail=0;
            UNITY_BRANCH if(_SweepCount>0 && d2<6724){
                float2 delta=p.xz-_SweepPose.xy;
                float2 f=_SweepPose.zw;
                float behind=-dot(delta,f);
                float edge=abs(dot(delta,float2(-f.y,f.x)));
                trail=(1-smoothstep(.93,1.12,edge))*(1-smoothstep(12.,18.,behind))*smoothstep(-.15,.12,behind);
                dirt=lerp(dirt,pavement.g*.31875,trail);
                color*=1-.085*trail;
            }
            if(dirt>.04 && d2<6400){
                float2 q=p.xz*2.06;
                float seed=frac(dot(floor(q),float2(.3167,.8171)));
                float2 paper=abs(frac(q)-.25-.5*frac(seed*float2(71.,43.)));
                half fleck=step(1.-.26*dirt,seed)*(1-smoothstep(.055,.125,max(paper.x,paper.y*1.8)));
                half close=1-smoothstep(289.,1600.,d2);
                color=lerp(color,half3(.28,.19,.101),dirt*.13*(1-smoothstep(1600.,6400.,d2)));
                color=lerp(color,lerp(half3(.29,.12,.03),half3(.79,.76,.62),step(.5,frac(seed*27))),fleck*close);
            }
            half grit=tex2D(_Aggregate,p.xz*.42).g;
            half seam=smoothstep(.42,.49,abs(frac(dot(p.xz,float2(.14,.27))+grit*.21)-.5));
            color*=lerp(1.05-.14*seam,.74+grit*.68-.37*seam,wear*fade);
            // Repaired rectangles with a fine bitumen rim. Reuse road grain.
            UNITY_BRANCH if(wear>.27 && d2<3600){
                float2 cell=p.xz*float2(.38,.231);
                float key=frac(dot(floor(cell),float2(.631,.279)));
                float2 offset=abs(frac(cell)-.5);
                half patch=max(offset.x,offset.y*1.27)+grit*.087;
                half weight=smoothstep(.27,.89,wear)*step(.83,key)*(1-smoothstep(1444.,3600.,d2));
                color*=1-weight*(.24*(1-smoothstep(.278,.303,patch))+.23*(1-smoothstep(.007,.022,abs(patch-.28))));
            }
        }
        // Flush inspection covers, bolts and damp rims in the walking
        // surface. Derivative filtering keeps the ribs stable when zooming.
        UNITY_BRANCH if(id>=1.5 && id<3.5 && d2<2025){
            float2 streetCell=floor((p.xz+4.)/8.);
            float serial=frac(dot(streetCell,float2(.1531,.3763)));
            float2 delta=p.xz-streetCell*8.-(frac(serial*float2(13.49,27.83))-.5)*5.2;
            float radius=length(delta);
            float edgeAA=clamp(fwidth(radius),.003,.058);
            if(radius<.44 && serial>.37){
                half cover=1-smoothstep(.325-edgeAA,.325+edgeAA,radius);
                half rim=1-smoothstep(.008,.016+edgeAA,abs(radius-.277));
                float2 ribs=abs(frac(float2(delta.x+delta.y,delta.x-delta.y)*17)-.5);
                half hatch=(1-smoothstep(.07,.22,min(ribs.x,ribs.y)))*(1-smoothstep(.01,.035,edgeAA));
                float2 bolt=abs(delta)-.166;
                half pin=1-smoothstep(.009,.017+edgeAA,length(bolt));
                half iron=.61+.115*hatch-.31*rim-.32*pin;
                half shade=1-smoothstep(.309,.436,radius);
                half visibility=1-smoothstep(676.,2025.,d2);
                color*=1-shade*(.22+.22*_CityWeather.z)*visibility;
                color=lerp(color,color*iron+half3(.036,.042,.045)*(1-.85*_Night),cover*visibility);
            }
        }
        // Wind deposits leaves in loose pockets, thinning toward the road.
        UNITY_BRANCH if(_Foliage.x>.14 && d2<1764 && id>=1.5){
            float2 uv=p.xz*2.24;
            float seed=frac(dot(floor(uv),float2(.5777,.31731)));
            float bank=frac(dot(floor(p.xz*.34),float2(.2761,.5711)));
            float2 q=frac(uv)-.22-.55*frac(seed*float2(31.03,49.37));
            float flutter=sin(_Time.y*(1.12+seed)+seed*53.);
            q.x+=q.y*(seed-.5)*2.8+.063*flutter*step(.7,seed)*(1-_CityWeather.z);
            q.y+=.026*flutter*step(.8,seed);
            half blade=1-smoothstep(.007,.019,dot(q*q,float2(1,3.6)));
            half drift=step(1-.38*_Foliage.x*bank,seed)*blade*(1-smoothstep(400.,1764.,d2));
            color=lerp(color,half3(.46,.183,.044)*(.46+bank)*(1-.84*_Night),drift);
        }
        UNITY_BRANCH if(_CityWeather.z>.01 || _Season.w>.01){
            half protectedArea=0;
            UNITY_BRANCH if(_DryRoofCount>0 && d2<625. && p.y<3.)
                protectedArea=underRoof(p,float2(0,0))*(1-smoothstep(289.,625.,d2));
            half wet=_CityWeather.z*fade*(1-.78*_Season.z)*(1-.85*protectedArea);
            half pattern=tex2D(_Aggregate,p.xz*.095).g;
            // Puddles retreat to low spots as the existing ground wetness
            // dries. The visible edge moves without scrolling the pavement.
            half pool=smoothstep(.61-.33*wet,.73-.33*wet,pattern)*smoothstep(.21,.92,wet);
            // Shallow irregular depressions, fixed in world space.
            half2 grain=tex2D(_Concrete,p.xz*.34).rg;
            half2 flow=tex2D(_Aggregate,p.zx*.043+grain*.071).rg;
            half low=dot(flow,half2(.67,.33))+.21*(grain.r-.43);
            // Keep dry aggregate and paving joints visible even in heavy rain.
            pool=saturate(.36*pool+.76*smoothstep(.68-.21*wet,.755-.21*wet,low)*wet);
            if(id>=1.5){
                // The walker avoidance rule and the paving shader use the
                // same low spots. Deep centres are the last part to dry.
                float2 depression=frac(p.xz/6.)*6.-3.;
                half basin=1-smoothstep(.24,1.35,dot(depression,depression));
                pool=max(pool*.69,basin*smoothstep(.08,.68,wet)*.78);
            }
            // A single expanding rain ring per cell. No particle emitters or extra passes.
            UNITY_BRANCH if(_Season.z<.25 && _CityWeather.x>.08 && _CityWeather.w>.5 && d2<900 && pool>.025){
                float2 cell=p.xz*2.6;
                float h=frac(dot(floor(cell),float2(.317,.709)));
                float2 offset=frac(cell)-.34-.32*frac(h*float2(13.1,7.73));
                float phase=frac(_Time.y*(1.18+.93*h)+h*9.13);
                float radius=length(offset);
                float front=radius-.286*phase;
                half ring=1-smoothstep(.009,.052,abs(front));
                half wake=1-smoothstep(.006,.033,abs(front+.067));
                half impact=(1-protectedArea)*pool*(1-phase)*_CityWeather.x*(1-smoothstep(196,900,d2));
                color+=impact*(.117*ring-.045*wake)*(.73+.27*h);
            }
            half3 marks=0;
            UNITY_BRANCH if(_SnowArea.w>.5 && d2<2704 && p.y<2.25){
                float2 delta=(p.xz-_SnowArea.xy)*_SnowArea.z;
                half edge=1-smoothstep(.405,.497,max(abs(delta.x),abs(delta.y)));
                marks=UNITY_SAMPLE_TEX2D_SAMPLER(_SnowPrints,_Facades,delta+.5).rgb*edge;
                half wake=marks.r*saturate(wet*1.6)*(1-protectedArea);
                color*=1-.15*wake;
                pool*=1-.81*wake;
            }
            UNITY_BRANCH if(_Season.w>.01){
                // Slush survives in the low spots. Vary the crust with
                // the same pore and flow fields as rain, with no new taps.
                half drift=saturate(pattern+.27*(low-.5)+.19*(grain.g-.5));
                half cover=smoothstep(.245,.51,drift)*_Season.w*fade;
                half3 powder=lerp(half3(.54,.63,.70),half3(.84,.88,.92),smoothstep(.28,.63,drift));
                half ridge=marks.b*(.71+.29*grain.r);
                cover=max(cover*(1-clearance),ridge*_Season.w);
                cover*=(1-.89*marks.g)*(1-.94*protectedArea);
                powder*=1-.31*marks.r;
                powder+=ridge*.14;
                color=lerp(color,powder*(1-.84*_Night),cover*(1-.53*marks.r)*(id<1.5?.68:.84));
                wet*=1-.87*cover;
            }
            UNITY_BRANCH if(wet>=.002){
                half3 sight=normalize(eye);
                half3 ray=reflect(-sight,normalize(lerp(n,half3(0,1,0),pool*.87)));
                half rim=1-saturate(sight.y);
                half3 reflection=streetReflection(ray,p.y,.027);
                reflection=lerp(reflection,_Horizon,.34+.29*ray.y)*(1-.65*_Night);
                half local=0;
                UNITY_BRANCH if(_StreetMirrorWeight>.001 && d2<16900 && abs(p.y-.068)<.45){
                    float4 projected=mul(_StreetMirrorVP,float4(p.x,.068,p.z,1));
                    float2 uv=projected.xy*(.5/max(.01,projected.w))+.5;
                    float2 edge=min(uv,1-uv);
                    local=_StreetMirrorWeight*smoothstep(.012,.088,min(edge.x,edge.y))*
                          (1-smoothstep(4356.,16900.,d2))*(1-smoothstep(.09,.45,abs(p.y-.068)));
                    half rough=lerp(.013,.0022,pool);
                    uv+=(grain-.46)*float2(.62,1.35)*rough;
                    float2 blur=float2(.0008,rough*.61);
                    half3 image=UNITY_SAMPLE_TEX2D_SAMPLER(_StreetMirror,_Facades,uv).rgb*.50;
                    image+=UNITY_SAMPLE_TEX2D_SAMPLER(_StreetMirror,_Facades,uv+blur).rgb*.25;
                    image+=UNITY_SAMPLE_TEX2D_SAMPLER(_StreetMirror,_Facades,uv-blur).rgb*.25;
                    reflection=lerp(reflection,image,local);
                }
                // Use the distant profile outside the close-range reflection.
                if(_Night>.01 && pool>.04 && d2<1600 && local<.99){
                    float2 projected=p.xz+ray.xz*min(9.,2.8/max(.25,ray.y));
                    half2 bar=abs(frac(projected*float2(.36,.29))-.5);
                    half streak=1-smoothstep(.08,.27,min(bar.x,bar.y)+.14*(pattern-.4));
                    reflection+=half3(.48,.29,.13)*_Night*streak*pool*rim*(1-local);
                }
                half highlight=pow(saturate(dot(ray,_HarborSun)),92)*(1-_Night)*(1-_CityWeather.y);
                half weight=wet*(.029+.169*pool+(.08+.12*pool)*rim*rim+local*pool*(.058+.145*rim*rim));
                color=lerp(color*(1-.28*wet),reflection,weight)+highlight*weight;
            }
        }
    }
    return color;
}
