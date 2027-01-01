// The six nearest static canopies and up to ten carried umbrellas.
int _DryRoofCount,_DryParasolCount;
float4 _DryCaps[16],_DryAxes[16];
half underRoof(float3 p,float2 slope){
    half shelter=0;
    [loop] for(int j=0;j<_DryRoofCount;j++){
        float4 roof=_DryCaps[j],shape=_DryAxes[j];
        float drop=roof.y-p.y;
        float2 d=p.xz-roof.xz-slope*drop;
        if(drop<=0 || drop>4 || dot(d,d)>roof.w)continue;
        float2 q=abs(float2(dot(shape.xy,d),dot(float2(-shape.y,shape.x),d)))-shape.zw;
        shelter=max(shelter,1-smoothstep(-.13,0.,max(q.x,q.y)));
    }
    return shelter;
}
