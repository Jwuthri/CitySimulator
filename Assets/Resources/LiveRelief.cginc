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
#endif
