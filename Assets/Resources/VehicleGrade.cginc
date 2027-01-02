#ifndef HAVEN_VEHICLE_GRADE
#define HAVEN_VEHICLE_GRADE
#include "LiveRelief.cginc"
// layout = rear Z, front Z, half track. Sample both ends of each axle.
// Input transforms already contain bridge pitch, so add only terrain rise.
float3 gradeTurn(float3 v,float3 n){
    float3 k=float3(n.z,0,-n.x);
    float3 t=cross(k,v);
    return v+t+cross(k,t)/(1+n.y);
}
void fitWheels(inout float4 vertex,inout float3 normal,float3 layout,float2 wheel){
    float3 center=unity_ObjectToWorld._m03_m13_m23;
    float3x3 basis=(float3x3)unity_ObjectToWorld;
    float3 side=mul(basis,float3(layout.z,0,0));
    float3 forward=mul(basis,float3(0,0,1));
    float3 rear=center+forward*layout.x,front=center+forward*layout.y;
    float2 backH=float2(liveRise(rear-side),liveRise(rear+side));
    float2 noseH=float2(liveRise(front-side),liveRise(front+side));
    float2 avg=(backH+noseH)*.5;
    float3 gradient=side*((avg.y-avg.x)*.5/max(.001,dot(side,side)))+
        forward*(dot(noseH-backH,float2(.5,.5))/((layout.y-layout.x)*max(.001,dot(forward,forward))));
    float3 n=normalize(float3(-gradient.x,1,-gradient.z));
    float3 delta=gradeTurn(mul(basis,vertex.xyz),n);
    float lift=dot(lerp(backH,noseH,-layout.x/(layout.y-layout.x)),float2(.5,.5));
    // A twisted road cannot meet four points on a rigid plane. Move each
    // complete wheel vertically at its rotated contact point, never its rim vertices individually.
    if(wheel.x!=0){
        float3 contact=gradeTurn(mul(basis,float3(wheel.x,0,wheel.y)),n);
        lift=liveRise(center+contact)+forward.y*wheel.y-contact.y;
    }
    // MappedStreets.Sample keeps motion paths 6 mm above the asphalt.
    delta.y+=lift-liveRise(center+delta)-.006;
    vertex.xyz=mul((float3x3)unity_WorldToObject,delta);
    normal=normalize(mul(gradeTurn(UnityObjectToWorldNormal(normal),n),basis));
}
#endif
