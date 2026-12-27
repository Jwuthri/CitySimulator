sampler2D _Asphalt, _Aggregate, _Pavers, _Concrete, _Brick;

// IDs are assigned by Geo.Finish once per mesh, never by a per-pixel palette search.
half3 urbanFinish(half3 c,float3 p,half3 n,half id){
    half3 result=c;
    UNITY_BRANCH if(id>=.5h && id<=6.5h){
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
        else if(id<3.5h)result=saturate(tex2D(_Pavers,p.xz/2.4).rgb*half3(1.703,1.795,1.874)-.2048h);
        else if(id<4.5h)result=c*tex2D(_Concrete,p.xz/2).rgb*half3(1.97,2.02,2.32);
        else{
            float2 uv=float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y);
            if(id<5.5h)result=saturate(tex2D(_Brick,uv/1.16).rgb*half3(1.46,1.35,1.28));
            else{
                half3 panel=tex2D(_Concrete,uv/3.2).rgb;
                result=saturate(c*(panel*half3(3.996,4.107,4.736)-.92h)*lerp(.79h,1.0h,saturate(p.y*.74)));
            }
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
    half sky=smoothstep(.04h,.85h,uv.y*.74h-v.y*.56h);
    half3 reflection=lerp(half3(.14,.22,.27),half3(.58,.76,.86),sky);
    half rim=1-saturate(dot(v,n));
    half3 inside=base*.56h;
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
    half3 glass=lerp(inside,reflection,.28h+.38h*rim*rim);
    glass*=1-.35h*_Night;
    half frame=min(edge.x,edge.y);
    if(!door)frame=min(frame,min(abs(uv.x-.5h)*1.9h,abs(uv.y-.76h)*2.4h));
    half aa=min(.035h,max(pixel.x,pixel.y)*.48h);
    half mask=smoothstep(.032h-aa,.032h+aa,frame);
    half3 metal=lerp(half3(.084,.116,.137),half3(.37,.43,.44),smoothstep(.016h,.028h,frame));
    half recess=.68h+.32h*smoothstep(.032h,.13h,frame);
    glow*=lerp(1,mask,fine);
    return lerp(base,lerp(metal*lerp(1,.25h,_Night),glass*recess,mask),fine);
}
