#ifndef HAVEN_COMPLEXION
#define HAVEN_COMPLEXION
sampler2D _Complexion;
float4 _Features,_Cheek;

// A short fixation and a quick transition. Both eye layers must agree.
float2 residentGaze(float seed){
    float beat=(_StreetSeconds+seed*7.63)*(.47+.29*frac(seed*.793));
    float2 a=floor(beat)*float2(2.43,1.79)+float2(seed,seed*.48);
    return lerp(sin(a),sin(a+float2(2.43,1.79)),smoothstep(.94,.99,frac(beat)))*float2(1,.59);
}

// All coordinates are in millimetres in the unposed head. Scale the two axes
// independently so both pupils and the moving lip seam line up on every rig.
half3 faceDetail(half3 skin,float3 q,float seed,half weight,half speech,half years,out half oil){
    oil=0;
    #ifdef HAVEN_BODY
    return skin;
    #else
    float mid=(_Eyes.x+_Eyes.y)*.5;
    float x=mid-q.x,y=_Eyes.z-q.y;
    float2 faceScale=float2((_Features.y-_Features.x)/(_Eyes.x-_Eyes.y),(_Features.w-_Features.z)/_SkinFit.x);
    float2 px=float2((_Features.x+_Features.y)*.5,_Features.z)+float2(x,y)*faceScale;
    float radius=abs(x)-(_Eyes.x-_Eyes.y)*.5;
    // Vary the nose, lip width and philtrum within each scan. Keeping both
    // eye centres and the speaking seam fixed avoids drifting highlights.
    float span=abs(x);
    float bridge=(1-smoothstep(9,22,span))*smoothstep(9,26,y)*(1-smoothstep(37,49,y));
    float lipZone=(1-smoothstep(20,33,span))*(1-smoothstep(3,12,abs(y-_SkinFit.x)));
    px.x+=x*faceScale.x*(bridge*.16*(frac(seed*.382+.19)-.5)+lipZone*.14*(frac(seed*.731)-.5));
    px.y+=lipZone*(y-_SkinFit.x)*faceScale.y*(years*.24+.13*(frac(seed*.48)-.5));
    // Warp only the iris. The canthi, lashes and brows stay attached to
    // the head even during a fast saccade or a blink.
    float focus=(1-smoothstep(5,11,abs(radius)))*(1-smoothstep(2,5,abs(y)));
    px-=focus*residentGaze(seed)*float2(1.3,1)*faceScale;
    float seam=y-_SkinFit.x;
    float width=saturate(1-x*x/(21*21));
    float opening=3.2*speech*width*step(.5,_SkinFit.w);
    // Sample each lip from its own side of the seam as the jaw moves.
    px.y-=faceScale.y*opening*clamp(seam,-1.,1.)*(1-smoothstep(4,13,abs(seam)));
    float2 uv=px/float2(1536,1024);
    uv.y=1-uv.y;
    half3 sampleSkin=tex2D(_Complexion,uv).rgb;
    half cheek=1-smoothstep(34,64,abs(x)+max(0.,y-45)*.28);
    half contour=cheek*smoothstep(-29,-18,y)*(1-smoothstep(_SkinFit.x+5,_SkinFit.x+24,y));
    half orbit=(1-smoothstep(13,22,abs(radius)))*(1-smoothstep(6,14,abs(y)));
    // Leave spectacles, original smiles, beard edges and hat brims intact.
    if(_Eyes.w<1)contour*=smoothstep(14,27,y);
    if(_SkinFit.w<.5)contour*=1-smoothstep(.56,.84,y/_SkinFit.x);
    half3 local=tex2Dlod(_Portrait,float4((float2(-mid,_Eyes.z-23)+float2(24,0))/256+.5,0,3)).rgb;
    half3 gain=clamp(local/_Cheek.rgb,.45,1.66);
    half3 pores=sampleSkin*gain;
    // Retain the scan's low-frequency skin colour and facial contours.
    // Stronger landmark weights avoid doubling brows, pupils and lips.
    half3 soft=tex2Dlod(_Complexion,float4(uv,0,4.1)).rgb;
    half mouth=(1-smoothstep(20,34,abs(x)))*(1-smoothstep(6,14,abs(y-_SkinFit.x)));
    half brow=(1-smoothstep(14,24,abs(radius)))*(1-smoothstep(11,23,abs(y+7)));
    half nose=(1-smoothstep(8,21,abs(x)))*(1-smoothstep(4,12,abs(y-39)));
    half landmark=max(max(brow,mouth),nose);
    half3 grain=(sampleSkin-soft)*gain;
    pores=lerp(saturate(skin+grain*.88),pores,.17+.73*landmark);
    half level=dot(sampleSkin,half3(.25,.6,.15));
    half lids=residentBlink(seed);
    float aperture=saturate(1-pow(abs(radius)/max(_Eyes.w,1.),2));
    float rim=lerp(-5.,4.5,lids)*aperture;
    half close=lids*(1-smoothstep(rim-.6,rim+1.1,y))*orbit;
    pores=lerp(pores,skin*half3(.98,.91,.91),close);
    pores*=1-.48*orbit*lids*(1-smoothstep(.26,1.24,abs(y-rim)));
    // Only let the eyes fully replace the analytic eye at the closest level.
    // The fitted eye adds a small moving corneal reflection over the scan.
    half influence=lerp(_SkinFit.z,.85h,orbit);
    if(_SkinFit.z<.3)influence=.23*(1-orbit);
    half skinTone=smoothstep(.04,.20,skin.r)*smoothstep(.018,.105,skin.r-skin.b);
    half contact=contour*weight*max(orbit,max(skinTone,mouth*.86));
    oil=contact*(1-orbit)*saturate(.33+level*.53);
    half3 result=lerp(skin,pores,contact*influence);
    // Warmth across the bridge and cheeks. Only resolve freckles when
    // several pixels cover a spot. Keep eyes and the mouth untouched.
    half cheeks=(1-smoothstep(10,27,abs(y-24)))*(1-smoothstep(35,51,abs(x)));
    half complexion=oil*cheeks;
    result*=1+complexion*half3(.085,-.027,-.034)*(.32+.68*frac(seed*.617));
    float footprint=max(abs(ddx(x)),abs(ddy(y)));
    UNITY_BRANCH if(complexion>.015&&footprint<2.1&&(frac(seed*.763)>.57||years>.48)){
        float2 cell=float2(x,y)*.218+seed;
        float3 h=frac(floor(cell).xyx*float3(.1031,.103,.0973));
        h+=dot(h,h.yzx+33.33);
        float3 random=frac((h.xxy+h.yzz)*h.zyx);
        float2 offset=frac(cell)-(.22+.56*random.xy);
        half speck=(1-smoothstep(.001,.016+.019*footprint+.025*years,dot(offset,offset)))*step(.80-.13*years,random.z);
        result*=1-speck*complexion*(1-smoothstep(.7,2.1,footprint))*half3(.24,.36,.41);
    }
    UNITY_BRANCH if(opening>.05&&abs(seam)<5){
        float aa=clamp(fwidth(seam)*.6,.36,2.);
        half gap=(1-smoothstep(opening-aa,opening+aa,abs(seam)))*saturate(opening);
        half enamel=smoothstep(1.45,2.8,opening)*(1-smoothstep(-1.,.15,seam));
        result=lerp(result,lerp(half3(.119,.044,.038),half3(.62,.522,.438),enamel),gap*contact);
    }
    return result;
    #endif
}

// Use the face mask for the upper lids and forehead. The oil channel
// intentionally excludes most of those regions to keep specular off brows.
half3 expressionLines(half3 base,float3 p,half oil,half years,half speech,float range,float seed,half mask){
    float x=abs(p.x-(_Eyes.x+_Eyes.y)*.5);
    float y=_Eyes.z-p.y;
    float eye=x-abs(_Eyes.x-_Eyes.y)*.5;
    float aa=clamp(fwidth(y),.5,3);
    half weight=oil*(1-smoothstep(4.,7.,range))*(1-smoothstep(1.,3.,aa));
    float corner=eye-_Eyes.w;
    float asymmetry=frac(seed*.443+.29)-.5;
    float signedX=p.x-(_Eyes.x+_Eyes.y)*.5;
    float foldY=y+.015*asymmetry*signedX;
    half skin=mask*smoothstep(.025,.13,base.r-base.b)*smoothstep(.04,.19,base.r);
    half fine=skin*(1-smoothstep(.9,2.55,aa))*years;
    float ray=abs(y-1.-corner*.38);
    float lid=abs(y-8.+eye*eye*.014);
    half creases=(1-smoothstep(.1,aa+.4,ray))*smoothstep(0.,5.,corner)*(1-smoothstep(5.,14.,corner));
    creases+=(1-smoothstep(.15,aa+.32,lid))*(1-smoothstep(6.,13.,abs(eye)));
    float groove=x-16.-(y-36.)*(.47+.04*asymmetry)+.007*(y-43.)*(y-43.);
    half smile=(1-smoothstep(.6,aa+1.25,abs(groove)))*smoothstep(34.,44.,y)*(1-smoothstep(54.,66.,y));
    // A broad lower lid and hollow cheek survive a medium shot. Restrict
    // fine lines to portrait range and keep the sclera clear.
    half lowerLid=(1-smoothstep(1.,6.,abs(y-11.+eye*eye*.011)))*(1-smoothstep(11.,19.,abs(eye)));
    half cheek=(1-smoothstep(6.,24.,abs(y-43.)))*smoothstep(27.,44.,x);
    float fold=foldY+27.-.0021*x*x+.57*sin(.147*signedX+seed);
    float outer=abs(foldY-3.-corner*.62);
    half fan=(1-smoothstep(.1,aa+.44,outer))*smoothstep(1.,5.,corner)*(1-smoothstep(5.,14.,corner));
    float bag=foldY-10.5+.015*eye*eye;
    half under=(1-smoothstep(7.,16.,abs(eye)))*smoothstep(5.,8.,y);
    half lip=(1-smoothstep(7.,12.,abs(y-_SkinFit.x)))*(1-smoothstep(15.,23.,x));
    half forehead=(1-smoothstep(.12,aa+.59,min(abs(fold),abs(fold+5.))))*(1-smoothstep(17.,38.,x));
    half age=years*oil*(1-smoothstep(4.,7.,range));
    half shade=age*(.12*lowerLid+.15*cheek)+weight*((.32*years+.046*speech)*creases+
        (.34*years+.074*speech)*smile+.16*forehead*years);
    shade+=fine*(.19*forehead+.21*fan+.185*under*(1-smoothstep(.13,aa+.59,abs(bag))));
    // Light catches the lower edge of the fold and the malar pad.
    half relief=fine*.094*under*(1-smoothstep(.2,aa+.7,abs(bag+1.6)));
    half3 muted=lerp(base,dot(base,half3(.3,.58,.12)).xxx,age*(.20+.43*lip));
    return muted*(1-shade+relief);
}

half3 groom(half3 color,half3 base,float3 p,half3 n,half3 view,half3 sun,half light,half night,float range,float dye,half years){
    #ifndef HAVEN_BODY
    float y=p.y-_Eyes.z;
    UNITY_BRANCH if(_SkinFit.y>.5 && range<12 && y>-215 && y<165 && abs(p.x)<168 && p.z>-270){
        float side=abs(p.x);
        float lengthLimit=_SkinFit.y>1.5?-197:-39;
        half zone=smoothstep(lengthLimit-16,lengthLimit,y)*
            max(smoothstep(41,75,y),max(smoothstep(50,76,side),smoothstep(78,137,-p.z)));
        half locks=zone*(1-smoothstep(7,12,range))*(1-smoothstep(.40,.64,base.g))*
            (1-smoothstep(.11,.23,base.b-base.r));
        // Comb along the part at the front, down the temples at the
        // sides. Blend the light response instead of interpolating phases,
        // which would create concentric rings in profile.
        half shade=frac(dye*.731);
        half rain=_Studio>.5?0:saturate(_CityWeather.z)*(1-_Season.z);
        half roots=1-smoothstep(58,117,y);
        half temple=smoothstep(52,77,side)*(1-smoothstep(34,64,abs(y-7)));
        // Hair greys first at the temples. Use low frequency clumps so
        // combed strands stay coherent in motion and across different LODs.
        half clump=.5+.5*sin(p.x*.39+.76*sin(y*.093)+p.z*.12+dye);
        half salt=smoothstep(.09,.82,years)*temple;
        half silver=max(.32*smoothstep(.77,.96,frac(dye*.326))*temple,
            max(salt*.79,smoothstep(.27,1.,years)*(.70+.18*temple+.21*clump)));
        half luminance=dot(color,half3(.3,.58,.12));
        half3 ash=half3(.91,.943,.975)*(.28+.72*luminance)*(.55+.45*light)*(1-.72*night);
        color=lerp(color,ash,locks*silver);
        color*=1+locks*(lerp(half3(-.17,-.14,-.08),half3(.24,.125,.048),shade)-.087*roots-.13*rain);
        color+=locks*silver*half3(.108,.107,.105)*(1-.81*night);
        float waves=4.6*sin(.043*y+.86*sin(.035*p.z))+.9*sin(.135*y+.041*p.z);
        float2 locksUV=_SkinFit.y>1.5?float2(p.x+waves,p.z+waves*.72):
            float2(.33*p.x+y+.11*p.z,p.z+.47*y);
        locksUV+=1.17*sin(locksUV.yx*.15+p.x*.024)+.46*sin(locksUV*.4+y*.062);
        float2 width=fwidth(locksUV);
        float2 bands=.09*sin(locksUV*3.55)*(1-smoothstep(.28,1.14,width))+
                     .066*sin(locksUV*1.78+p.z*.11)*(1-smoothstep(.58,1.7,width))+
                     .036*sin(locksUV*.71+y*.063)*(1-smoothstep(.9,3.3,width));
        half fibres=lerp(bands.x,bands.y,smoothstep(40,84,side));
        half3 halfDir=normalize(view+sun+half3(.0003,.0001,.0001));
        half axial=dot(halfDir,n);
        // Broader, offset secondary reflection carries some of the hair
        // colour. Normalise the projected tangent to avoid a white cap.
        half tilt=rsqrt(max(.08h,1-n.y*n.y));
        half strand=(halfDir.y-n.y*axial)*tilt;
        half sheen=pow(saturate(1-abs(strand-.09)),6)*saturate((1-abs(n.y))*6);
        half secondary=pow(saturate(1-abs(strand+.19)),4)*saturate((1-abs(n.y))*5);
        color+=locks*secondary*base*(.07+.19*light)*(1-.84*night);
        half rim=pow(1-saturate(dot(n,view)),3);
        color+=locks*(color*fibres+(sheen*(.022+.071*light+.046*rain)+.053*rim)*(1+fibres*2)*(1-.8*night));
    }
    #endif
    return color;
}
#endif
