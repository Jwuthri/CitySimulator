float _TransitPlan, _Night, _Dusk, _FogBase, _FogScale;
float3 _Horizon;
float3 haze(float3 col, float3 p)
{
    float d=max(0,(length(_WorldSpaceCameraPos.xyz-p)-_FogBase)*_FogScale);
    return lerp(col,_Horizon,1-exp(-d*(.29+d*.47)));
}
sampler2D _Overlay;
float _ShowGrid, _Lots, _OverlayActive;
float4 _SiteBounds, _SiteLine;
float3 planning(float3 col, float3 p)
{
    UNITY_BRANCH if(_OverlayActive>.5){
        float2 lots=p.xz/16+.5;
        if(all(lots>=0) && all(lots<_Lots)){
            float4 heat=tex2D(_Overlay,lots/_Lots);
            col=lerp(col,heat.rgb*(.76+.38*dot(col,float3(.25,.55,.2))),heat.a);
            if(_SiteBounds.z>0 && p.y<.42){
                float2 border=min(lots-_SiteBounds.xy,_SiteBounds.zw-lots)/max(fwidth(lots),.0001);
                float edge=min(border.x,border.y);
                col=lerp(col,_SiteLine.rgb,saturate(2.3-abs(edge)));
            }
            if(_ShowGrid>0){
                float2 q=abs(frac(lots+.5)-.5)/max(fwidth(lots),.0001);
                float gridLine=saturate(1.12-min(q.x,q.y));
                col=lerp(col,float3(.87,1,.93),gridLine*_ShowGrid*.42*saturate(1-p.y*.28));
            }
        }
    }
    if(_TransitPlan>.5){
        float luminance=dot(col,float3(.24,.56,.2));
        col=col*.21+luminance*float3(.22,.34,.44)+float3(.025,.048,.075);
    }
    return col;
}
