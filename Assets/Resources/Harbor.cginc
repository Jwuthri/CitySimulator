float _TransitPlan, _Night, _Dusk, _FogBase, _FogScale;
float3 _Horizon;
float _DataLayer;
half _CoastalLight;
// The light response rolls off pale highlights without dimming guides, glass
// emission or data overlays. Keep all material families in the same air.
half3 coastalGrade(half3 rgb){
    half luma=dot(rgb,half3(.26,.64,.10));
    half3 color=lerp(rgb,luma.xxx,.114h);
    half3 shoulder=max(0,color-.77h);
    color=color-shoulder+shoulder/(1+shoulder*2.55h);
    return lerp(rgb,color,_CoastalLight*(1-_Night)*(_DataLayer<.5));
}
float3 haze(float3 col, float3 p)
{
    float d=max(0,(length(_WorldSpaceCameraPos.xyz-p)-_FogBase)*_FogScale);
    return lerp(col,_Horizon,(1-exp(-d*(.29+d*.47)))*(_DataLayer>.5?.38:1));
}
sampler2D _Overlay;
float _ShowGrid, _Lots, _OverlayActive;
float4 _SiteBounds, _SiteLine;
float3 planningLot(float3 col, float3 p, float owner)
{
    UNITY_BRANCH if(_OverlayActive>.5){
        float2 lots=p.xz/16+.5;
        if(all(lots>=0) && all(lots<_Lots)){
            float2 sampleLot=lots;
            if(_DataLayer>.5 && owner>.5){
                float id=floor(owner+.5)-1;
                sampleLot=float2(fmod(id,_Lots),floor(id/_Lots))+.5;
            }
            float4 heat=tex2D(_Overlay,sampleLot/_Lots);
            float light=dot(col,float3(.25,.55,.2));
            if(_DataLayer>.5){
                // Keep streets and shadows legible without mixing natural
                // facade colours into the data palette.
                col=float3(.13,.19,.24)+light*float3(.42,.45,.46);
                // Positive IDs belong to buildings. Suppress mapped colors
                // on grid terrain and landmarks beneath their real footprints.
                bool mapped=abs(heat.a-236./255.)<.001;
                bool paint=owner>.5 || (owner==0 && !mapped);
                if(owner < -1.5){
                    bool road=owner > -2.5;
                    paint=road ? _DataLayer==2 : _DataLayer==1;
                    if(road && _DataLayer==1){
                        heat=float4(.58,.68,.75,.91);
                        paint=true;
                    }
                }
                if(paint)col=lerp(col,heat.rgb*(.79+.39*light),heat.a);
            }else col=lerp(col,heat.rgb*(.76+.38*light),heat.a);
            // Illegal sites read as diagonal stripes even without colour.
            if(_ShowGrid>.5 && heat.r>.91 && heat.g<.43 && (abs(heat.a-150./255.)<.001 || abs(heat.a-110./255.)<.001 || abs(heat.a-230./255.)<.001)){
                float stripe=(p.x+p.z)*.29;
                col=lerp(col,float3(1,.28,.16),.58*step(.54,frac(stripe))*saturate(1-fwidth(stripe)));
            }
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
float3 planning(float3 col,float3 p){return planningLot(col,p,0);}
