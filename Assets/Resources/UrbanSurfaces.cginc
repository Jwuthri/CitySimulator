sampler2D _Asphalt, _Aggregate, _Pavers, _Concrete, _Brick;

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
        *(1-smoothstep(3600.,32400.,dot(eye,eye)));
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
        }
        else if(id<2.5h)result=c*saturate(.34h+tex2D(_Aggregate,p.xz/3.7).g*1.15h);
        else if(id<3.5h)result=saturate(tex2D(_Pavers,p.xz/2.4).rgb*half3(1.27,1.34,1.42)-.091h);
        else if(id<4.5h)result=c*tex2D(_Concrete,p.xz/2).rgb*half3(1.51,1.58,1.79);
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
            half close=1-smoothstep(3600.,25600.,dot(eyeDelta,eyeDelta));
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
            half shelf=1-smoothstep(.035h,.035h+aaRoom*4,abs(frac(q.y*4)-.5h));
            half2 goods=frac(q*half2(8,4));
            half jars=step(.18h,goods.x)*step(goods.x,.82h)*step(.53h,goods.y)*step(goods.y,.87h);
            inside=lerp(inside,lerp(half3(.48,.21,.10),half3(.14,.33,.28),side),jars*.78h);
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
        }
    }
    if(door){
        // Backlit vestibule, dark floor and warm timber columns behind glass.
        half light=smoothstep(.06h,.36h,room.y)*(.56h+.44h*room.y);
        half post=1-smoothstep(.04h,.10h,abs(room.x-.64h));
        inside+=half3(.53,.33,.16)*light*(1-.72h*post);
        inside+=half3(.65,.52,.33)*smoothstep(.91h,.96h,room.y);
    }else{
        half blind=step(.56h,variant)*smoothstep(.03h,.07h,room.y-.27h-variant*.44h);
        half curtain=step(variant,.38h)*(1-smoothstep(.13h,.19h,min(room.x,1-room.x)));
        half folds=.86h+.14h*cos(room.x*82)*fine;
        half slats=.87h+.13h*cos(room.y*107)*saturate(1-pixel.y*35);
        inside+=half3(.43,.37,.28)*(curtain*folds+blind*slats);
    }
    // Skylight catches the upper pane even on streets facing away from the sun.
    half3 air=lerp(half3(.36,.57,.69),half3(.95,.62,.42),_Dusk);
    reflection=lerp(reflection,air,_CoastalLight*(.22h+.29h*uv.y)*(1-.79h*_Night));
    half3 glass=lerp(inside,reflection,.31h+.46h*rim*rim);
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

sampler2D _RoadWearMap;
half3 facadePatina(half3 color,float3 p,half3 n,float owner){
    float3 ray=_WorldSpaceCameraPos.xyz-p;
    half nearFade=1-smoothstep(3600.,32400.,dot(ray,ray));
    UNITY_BRANCH if(owner>.5 && nearFade>0 && abs(n.y)<.25 && _DataLayer<.5){
        float id=floor(owner+.5)-1;
        half age=tex2D(_RoadWearMap,(float2(fmod(id,_Lots),floor(id/_Lots))+.5)/_Lots).g;
        float2 uv=float2(dot(p.xz,float2(-n.z,n.x)),p.y);
        half streak=tex2D(_Aggregate,uv*float2(.34,.048)).g;
        half splash=(1-smoothstep(.03,1.9,p.y))*(.22+_CityWeather.z*.26);
        color*=1-nearFade*(splash+age*(.07+.34*smoothstep(.32,.58,streak)));
    }
    return color;
}
half3 rainedStreet(half3 color,float3 p,half3 n,half id){
    float3 eye=_WorldSpaceCameraPos.xyz-p;
    float d2=dot(eye,eye);
    UNITY_BRANCH if(d2<57600 && _DataLayer<.5 && _TransitPlan<.5 && _HousingView<.5){
        half fade=1-smoothstep(6400.,57600.,d2);
        if(id<1.5){
            half wear=tex2D(_RoadWearMap,(p.xz/16+.5)/_Lots).r;
            half grit=tex2D(_Aggregate,p.xz*.42).g;
            half seam=smoothstep(.42,.49,abs(frac(dot(p.xz,float2(.14,.27))+grit*.21)-.5));
            color*=lerp(1.05-.14*seam,.74+grit*.68-.37*seam,wear*fade);
        }
        UNITY_BRANCH if(_CityWeather.z>.01){
            half wet=_CityWeather.z*fade;
            half pattern=tex2D(_Aggregate,p.xz*.095).g;
            half pool=smoothstep(.23,.37,pattern)*smoothstep(.44,1.,wet);
            half3 sight=normalize(eye);
            half3 ray=reflect(-sight,normalize(lerp(n,half3(0,1,0),pool*.87)));
            half rim=1-saturate(sight.y);
            half3 reflection=streetReflection(ray,p.y,.027);
            reflection=lerp(reflection,_Horizon,.34+.29*ray.y)*(1-.65*_Night);
            half highlight=pow(saturate(dot(ray,_HarborSun)),92)*(1-_Night)*(1-_CityWeather.y);
            half weight=wet*(.037+.23*pool+.24*rim*rim);
            color=lerp(color*(1-.28*wet),reflection,weight)+highlight*weight;
        }
    }
    return color;
}
