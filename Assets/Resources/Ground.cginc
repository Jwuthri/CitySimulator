// OpenGL tangent normals. The diffuse scans use world XZ, with a rotated
// aggregate layer on roads. Only near, horizontal ground needs the extra fetch.
sampler2D _AggregateSlope, _PaverSlope, _MeadowSlope;
float _AO;
half groundWeight(float3 p){
    float3 d=p-_WorldSpaceCameraPos;
    return _AO*(1-smoothstep(225.,3600.,dot(d,d)))*(1-_Night);
}
half3 pavementNormal(float3 p,half3 n,half id){
    half3 result=n;
    UNITY_BRANCH if(n.y>.85h && (id==1 || id==3)){
        half w=groundWeight(p);
        UNITY_BRANCH if(w>0){
            half2 slope=half2(0,0);
            if(id==1){
                float2 uv=float2(.8*p.x+.6*p.z,.8*p.z-.6*p.x)/3.7;
                half2 a=tex2D(_AggregateSlope,uv).rg*2-1;
                slope=half2(.8h*a.x-.6h*a.y,.6h*a.x+.8h*a.y)*.62h;
            }else slope=(tex2D(_PaverSlope,p.xz/2.4).rg*2-1)*.46h;
            n.xz+=slope*w;
            result=normalize(n);
        }
    }
    return result;
}
half3 grassNormal(float3 p,half3 n){
    half3 result=n;
    half w=groundWeight(p);
    UNITY_BRANCH if(w>0){
        n.xz+=(tex2D(_MeadowSlope,p.xz*.246).rg*2-1)*(.75h*w);
        result=normalize(n);
    }
    return result;
}
half3 meadow(sampler2D lawn,float3 p,half3 tint){
    half3 grass=tex2D(lawn,p.xz*.246).rgb;
    // Read a broad, rotated patch from the mip chain. Blend olive and
    // straw at landscape scale so moisture doesn't repeat at lot edges.
    float2 uv=float2(.8*p.z-.6*p.x,.6*p.z+.8*p.x);
    half dry=saturate((tex2Dbias(lawn,float4(uv*.034,0,3)).r-.33h)*6);
    half patch=tex2D(lawn,uv*.079+p.xz*.021).g;
    dry=saturate(dry*.79h+(patch-.34h)*2.75h);
    half3 pigment=lerp(half3(.59,.74,.84),half3(1.16,.96,.77),dry);
    half3 local=lerp(half3(.53,.655,.4),tint,.38h);
    half3 turf=saturate((grass*1.57h-.197h)*half3(1.68,1.91,2.72)*pigment*local);
    turf*=lerp(half3(1,1,1),half3(1.17,.94,.81),_Season.y*(1-_CityWeather.z));
    return lerp(turf,half3(.72,.79,.86),_Season.w*(.62+.35*patch));
}
