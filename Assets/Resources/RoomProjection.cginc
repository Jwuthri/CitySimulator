#ifndef HAVEN_ROOM_PROJECTION
#define HAVEN_ROOM_PROJECTION
Texture2D<float4> _InsideFilm,_InsideFilmB,_InsideFilmC;
float4 _InsideBuilding,_InsidePixels,_InsideBuildingB,_InsidePixelsB,_InsideBuildingC,_InsidePixelsC;
float4x4 _InsideVP,_InsideVPB,_InsideVPC;
bool interiorOwner(float owner){
    return owner>.5 && min(abs(owner-_InsideBuilding.x),min(abs(owner-_InsideBuildingB.x),abs(owner-_InsideBuildingC.x)))<.45;
}
half4 roomProjection(half3 color,half glow,float3 p,half3 n,float owner,half glass,half curtain,half occupancy){
    // Project the real, furnished floor through its own facade. The matched
    // lens supplies perspective and depth. Empty film pixels retain the proxy.
    UNITY_BRANCH if(interiorOwner(owner) && glass>.02 && _DataLayer+_TransitPlan+_HousingView<.5){
        bool b=abs(owner-_InsideBuildingB.x)<.45,c=abs(owner-_InsideBuildingC.x)<.45;
        float4 building=b?_InsideBuildingB:c?_InsideBuildingC:_InsideBuilding;
        float4 pixels=b?_InsidePixelsB:c?_InsidePixelsC:_InsidePixels;
        float y=p.y-building.y;
        float4 clipPos=b?mul(_InsideVPB,float4(p,1)):c?mul(_InsideVPC,float4(p,1)):mul(_InsideVP,float4(p,1));
        float2 coords=clipPos.xy/max(.001,clipPos.w)*.5+.5;
        #if UNITY_UV_STARTS_AT_TOP
        coords.y=1-coords.y;
        #endif
        UNITY_BRANCH if(y>0 && y<building.z && clipPos.w>0 && all(coords>=0) && all(coords<=1)){
            int3 texel=int3(min(coords*pixels.xy,pixels.xy-1),0);
            half4 room=0;
            UNITY_BRANCH if(b)room=_InsideFilmB.Load(texel);
            else if(c)room=_InsideFilmC.Load(texel);
            else room=_InsideFilm.Load(texel);
            half transmitted=room.a*glass*(1-.65h*curtain)*saturate(dot(normalize(_WorldSpaceCameraPos.xyz-p),n)*1.9);
            half lights=building.w*step(.01,max(pixels.z,occupancy));
            half3 tint=lerp(half3(.53,.55,.6),half3(.052,.075,.102)+lights*half3(.62,.46,.31),_Night);
            color=lerp(color,room.rgb*tint,transmitted*.9);
            glow=lerp(glow,.04h*lights,transmitted);
        }
    }
    return half4(color,glow);
}
#endif
