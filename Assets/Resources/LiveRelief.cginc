#ifndef HAVEN_RELIEF_INCLUDED
#define HAVEN_RELIEF_INCLUDED
sampler2D _LiveRelief;
float _ReliefScale;
float liveRise(float3 p){
    if(_ReliefScale<=0)return 0;
    float2 uv=(p.xz+8)/8192;
    if(any(uv<0)||any(uv>1))return 0;
    return tex2Dlod(_LiveRelief,float4(uv,0,0)).r*_ReliefScale;
}
float4 liveClip(float3 p){
    p.y+=liveRise(p);
    return UnityWorldToClipPos(p);
}
// Unity also draws the camera depth texture with the shadow caster pass.
// Its bias helper expects object space, even for rotated and scaled instances.
void liveCaster(inout float4 vertex){
    if(_ReliefScale<=0)return;
    float rise=liveRise(mul(unity_ObjectToWorld,vertex).xyz);
    vertex.xyz+=mul((float3x3)unity_WorldToObject,float3(0,rise,0));
}
#endif
