// Architectural materials in metres. The subpixel profiles fade to the
// average albedo so courses remain stable when the camera moves.
void builtFinish(inout half3 paint, inout half3 n,float3 wp,half kind){
    float2 axis=float2(-n.z,n.x);
    float slope=max(.02,length(axis));
    float u=dot(wp.xz,axis/slope);
    float2 p=float2(u,wp.y);
    half aggregate=tex2D(_Aggregate,p*.315).g-.5h;
    half stain=tex2D(_Aggregate,p*.048).g-.5h;
    paint*=.973h+.23h*aggregate+.39h*stain;
    if(kind==11||kind==14){
        bool roof=kind==14;
        float2 q=roof?float2(u/.298,wp.y/(.193*slope)):p*float2(4.45,12.7);
        float2 px=max(fwidth(q),.0001);
        float course=floor(q.y);
        q.x+=frac(course*.5);
        float2 cell=frac(q);
        float2 edge=min(cell,1-cell);
        float2 detail=1-smoothstep(.18,.80,px);
        float2 joints=(1-smoothstep(float2(.008,.018),float2(.028,.092)+px*.5,edge))*detail;
        float variation=frac(52.982*frac(dot(floor(q),float2(.06711,.0058388))))-.5;
        paint*=1+variation*(roof?.32:.31)*min(detail.x,detail.y);
        if(roof){
            paint*=1-.33*joints.y-.22*joints.x;
            paint*=.88+.115*smoothstep(.03,.68,cell.y)*detail.y;
        }else{
            half mortar=max(joints.x,joints.y);
            paint=lerp(paint,half3(.62,.552,.47),.76*mortar);
            n=normalize(n+float3(0,.115*(.5-cell.y)*joints.y,0));
        }
    }else if(kind==12||kind==15){
        float course=kind==12?wp.y/.172:u/.125;
        float px=fwidth(course);
        float q=frac(course);
        half detail=1-smoothstep(.13,.66,px);
        half lip=1-smoothstep(.011,.068+px*.4,min(q,1-q));
        paint*=1+(.06-.124*q-.35*lip)*detail;
        if(kind==12)n=normalize(n+float3(0,-.09*detail,0));
    }else{
        half grit=tex2D(_Aggregate,p*1.3).g-.5;
        paint*=1+grit*.14;
    }
    if(abs(n.y)<.23)paint*=lerp(.665,1,smoothstep(.33,1.53,wp.y));
}
