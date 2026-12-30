#include "LiveRelief.cginc"
float _TransitPlan, _Night, _Dusk, _FogBase, _FogScale;
float3 _Horizon, _HarborSun;
half3 _Daylight;
float _DataLayer, _HousingView;
half _CoastalLight;
float4 _LiveConditions;
sampler2D _LiveRadiance;
half liveLights(float3 p){
    half radiance=1.0h;
    UNITY_BRANCH if(_LiveConditions.w>.5 && _Night+_Dusk>.01){
        float2 uv=(p.xz+8.)/8192.;
        if(all(uv>=0)&&all(uv<=1))radiance=.59h+.86h*tex2Dlod(_LiveRadiance,float4(uv,0,0)).r;
    }
    return radiance;
}
float4 _CityWeather, _Foliage, _Season;
float4 _ShopLights[6],_ShopNormals[6];
int _ShopCount;
half3 shopBounce(float3 p,half3 n){
    half3 flux=0;
    UNITY_BRANCH if(_ShopCount>0 && _Night+_Dusk>.01 && _DataLayer+_TransitPlan+_HousingView<.5){
        [loop]for(int k=0;k<_ShopCount;k++){
            float3 d=_ShopLights[k].xyz-p;
            float d2=dot(d,d);
            float outwards=dot(-d.xz,_ShopNormals[k].xy);
            half spill=saturate(1-d2*.042)*saturate(outwards*2);
            half facing=saturate(dot(n,d)*rsqrt(d2+.25));
            half3 tint=lerp(half3(.47,.49,.45),half3(.86,.49,.22),_ShopNormals[k].z);
            flux+=tint*spill*spill*(.09+.63*facing)*_ShopLights[k].w;
        }
    }
    return flux*(_Night+.48*_Dusk);
}
half cloudLight(float3 p){
    float shade=.34h*_CityWeather.y;
    UNITY_BRANCH if(_CityWeather.w>=.5 && _Night<=.96){
        float2 drift=p.xz*.006+_Time.y*float2(.015,.008);
        float pattern=sin(drift.x+drift.y*.38)+sin(drift.y*1.51-drift.x*.43);
        shade+=.16h*smoothstep(-.35,1.25,pattern);
    }
    return 1-shade*(1-_Night);
}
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
    float3 ray=p-_WorldSpaceCameraPos.xyz;
    float range=length(ray);
    float d=max(0,(range-_FogBase)*_FogScale);
    // Sunward haze peaks in the middle distance and rejoins the sky at the horizon.
    half back=saturate(dot(ray,_HarborSun)/max(range,.01));
    back*=back;back*=back;
    // Rain softens the street canyon below the roofline, with clear overlays.
    half weather=saturate(_CityWeather.x+.24*_CityWeather.y+.83*_Foliage.z)*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
    half low=1-smoothstep(8.,87.,p.y);
    // Integrate a shallow layer along the sightline instead of tinting
    // the distant skyline as strongly as the street at dawn.
    half dawn=(1-smoothstep(0.,2.7,abs(_Foliage.w-6.65)))*_Foliage.z;
    half groundMist=0;
    UNITY_BRANCH if(dawn>.003 && _DataLayer+_TransitPlan+_HousingView<.5){
        float h=max(0.,min(p.y,_WorldSpaceCameraPos.y));
        float height=abs(ray.y)*.112;
        float column=exp(-h*.112)*(1-exp(-max(.001,height)))/max(.001,height);
        groundMist=dawn*column*min(1.5,max(0.,range-22.)*.0022);
    }
    half fog=1-exp(-d*(.29+d*.47)-weather*low*min(.55,max(0.,range-32.)*.0011)-groundMist);
    half scatter=back*back*(1-_Night)*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
    half3 air=_Horizon+half3(.31,.15,.035)*scatter*(1-fog);
    half aerosol=(1-exp(-max(0.,range-65.)*.00052*(_LiveConditions.x+.45*_LiveConditions.y)))*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
    col=lerp(col,lerp(air,half3(.82,.62,.42)*(1-.78*_Night),_LiveConditions.y),aerosol);
    return lerp(col,air,fog*(_DataLayer>.5?.38:1));
}
sampler2D _Overlay, _NeighborhoodField;
float _FieldActive, _ColumnActive;
float _ShowGrid, _Lots, _OverlayActive;
float4 _SiteBounds, _SiteLine;
float3 planningLot(float3 col, float3 p, float owner)
{
    UNITY_BRANCH if(_OverlayActive>.5){
        float2 lots=p.xz/16+.5;
        if(all(lots>=0) && all(lots<_Lots)){
            float2 sampleLot=lots;
            if((_DataLayer>.5 || _HousingView>.5) && owner>.5){
                float id=floor(owner+.5)-1;
                sampleLot=float2(fmod(id,_Lots),floor(id/_Lots))+.5;
            }
            float4 heat=tex2D(_Overlay,sampleLot/_Lots);
            float light=dot(col,float3(.25,.55,.2));
            if(_DataLayer>.5){
                // Keep streets and shadows legible without mixing natural
                // facade colours into the data palette.
                col=float3(.13,.19,.24)+light*float3(.42,.45,.46);
                // MapColor reserves these two alpha codes for mesh data.
                // Only placement feedback may paint unowned ground.
                bool data=abs(heat.a-236./255.)<.001 || abs(heat.a-218./255.)<.001;
                bool paint=owner>.5 || (owner==0 && !data);
                if(owner < -1.5){
                    bool road=owner > -2.5;
                    paint=road ? _DataLayer==2 : _DataLayer==1;
                    if(road && _DataLayer==1){
                        heat=float4(.58,.68,.75,.91);
                        paint=true;
                    }
                }
                UNITY_BRANCH if(_FieldActive>.5){
                    heat=tex2D(_NeighborhoodField,lots/_Lots);
                    paint=true;
                }
                if(paint)col=lerp(col,heat.rgb*(.79+.39*light),heat.a*(1-.61*_ColumnActive));
            }else if(_HousingView<.5 || owner>.5)col=lerp(col,heat.rgb*(.76+.38*light),heat.a);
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
