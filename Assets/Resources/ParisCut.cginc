// Cross-section shared by terrain, water and the two architecture passes.
// _ParisCut.w is zero outside a ride. XY is the current headway tangent.
float4 _ParisCut, _ParisAxis;
float ParisSection(float2 offset){
    float along=clamp(dot(offset,_ParisAxis.xy),-_ParisAxis.z,_ParisAxis.z);
    return length(offset-along*_ParisAxis.xy);
}
void ParisGround(float3 p){
    if(_ParisCut.w>0 && _ParisCut.z<.05)
        clip(ParisSection(p.xz-_ParisCut.xy)-_ParisCut.w);
}
void ParisBuildings(float3 p){
    if(_ParisCut.w<=0)return;
    ParisGround(p);
    if(p.y<.25)return;
    // Clear the sightline in front of each car, including tall facades
    // between the camera and track. Preserve the blocks behind the train.
    float3 eye=_WorldSpaceCameraPos;
    float3 ray=p-eye;
    float h=max(_ParisCut.z+1.5,1.);
    if(p.y>h && ray.y<-.01){
        float2 hit=eye.xz+ray.xz*((h-eye.y)/ray.y);
        clip(ParisSection(hit-_ParisCut.xy)-_ParisCut.w);
    }
}
