#ifndef HAVEN_COMPLEXION
#define HAVEN_COMPLEXION
sampler2D _Complexion;
float4 _Features,_Cheek,_SkinFit;

// All coordinates are in millimetres in the unposed head. Scale the two axes
// independently so both pupils and the moving lip seam line up on every rig.
half3 faceDetail(half3 skin,float3 q,float seed,half weight,out half oil){
    oil=0;
    #ifdef HAVEN_BODY
    return skin;
    #else
    float mid=(_Eyes.x+_Eyes.y)*.5;
    float x=mid-q.x,y=_Eyes.z-q.y;
    float2 faceScale=float2((_Features.y-_Features.x)/(_Eyes.x-_Eyes.y),(_Features.w-_Features.z)/_SkinFit.x);
    float2 px=float2((_Features.x+_Features.y)*.5,_Features.z)+float2(x,y)*faceScale;
    float radius=abs(x)-(_Eyes.x-_Eyes.y)*.5;
    float2 eye=float2(radius,y);
    float focus=1-smoothstep(5,13,length(eye));
    float clock=_StreetSeconds+seed*7.63;
    // A short fixation and a quick transition to the next point of attention.
    float beat=clock*.61;
    float gaze=lerp(sin(floor(beat)*2.43),sin((floor(beat)+1)*2.43),smoothstep(.935,1,frac(beat)));
    px.x-=focus*gaze*3.1;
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
    half lids=1-smoothstep(.004,.022,abs(frac(_StreetSeconds*.241+seed*.179)-.5));
    float aperture=saturate(1-pow(abs(radius)/max(_Eyes.w,1.),2));
    float rim=lerp(-5.,4.5,lids)*aperture;
    half close=lids*(1-smoothstep(rim-.6,rim+1.1,y))*orbit;
    pores=lerp(pores,skin*half3(.98,.91,.91),close);
    pores*=1-.48*orbit*lids*(1-smoothstep(.26,1.24,abs(y-rim)));
    // Only let the eyes fully replace the analytic eye at the closest level.
    half influence=lerp(_SkinFit.z,.975h,orbit);
    if(_SkinFit.z<.3)influence=.23*(1-orbit);
    half skinTone=smoothstep(.04,.20,skin.r)*smoothstep(.018,.105,skin.r-skin.b);
    half contact=contour*weight*max(orbit,max(skinTone,mouth*.86));
    oil=contact*(1-orbit)*saturate(.33+level*.53);
    return lerp(skin,pores,contact*influence);
    #endif
}

// Curved, band-limited locks in bind space. Fibres follow the crown, then
// turn down the sides. No screen-space grain or per-strand draw calls.
half3 groom(half3 color,half3 base,float3 p,half3 n,half3 view,half3 sun,half light,half night,float range){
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
        half sheen=pow(saturate(1-abs(dot(halfDir,half3(0,1,0))-n.y*axial)),5);
        half rim=pow(1-saturate(dot(n,view)),3);
        color+=locks*(color*fibres+(sheen*(.022+.071*light)+.053*rim)*(1+fibres*2)*(1-.8*night));
    }
    #endif
    return color;
}
#endif
