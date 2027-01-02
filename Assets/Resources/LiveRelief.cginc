#ifndef HAVEN_RELIEF_INCLUDED
#define HAVEN_RELIEF_INCLUDED
sampler2D _LiveRelief;
float _ReliefScale,_TerrainDatum;
int _MouthCount;
float4 _MouthAxes[4],_MouthWidths[4];
float tunnelDrop(float3 p){
    float deepest=0;
    [loop] for(int i=0;i<_MouthCount;i++){
        float4 a=_MouthAxes[i];
        float2 d=p.xz-a.xy;
        float along=dot(d,a.zw),across=abs(dot(d,float2(a.w,-a.z)));
        float profile=smoothstep(-26.,0.,along)*(1-smoothstep(7.5,17.5,along));
        float width=_MouthWidths[i].x;
        deepest=max(deepest,profile*(1-smoothstep(width,width+10.,across))*_MouthWidths[i].y);
    }
    return deepest*(1-smoothstep(8.,24.,p.y));
}
float liveRise(float3 p){
    float drop=tunnelDrop(p);
    if(_ReliefScale<=0)return -drop;
    float2 uv=(p.xz+8)/8192;

    return tex2Dlod(_LiveRelief,float4(uv,0,0)).r*_ReliefScale-_TerrainDatum-drop;
}
float3 surveyNormal(float3 p){
    float3 a=float3(3,0,0),b=a.zyx;
    return normalize(float3(liveRise(p-a)-liveRise(p+a),6,liveRise(p-b)-liveRise(p+b)));
}
float4 liveClip(float3 p){
    p.y+=liveRise(p);
    return UnityWorldToClipPos(p);
}
// Unity also draws the camera depth texture with the shadow caster pass.
// Its bias helper expects object space, even for rotated and scaled instances.
void liveCaster(inout float4 vertex){
    if(_ReliefScale<=0&&_MouthCount==0)return;
    float rise=liveRise(mul(unity_ObjectToWorld,vertex).xyz);
    vertex.xyz+=mul((float3x3)unity_WorldToObject,float3(0,rise,0));
}
#endif
