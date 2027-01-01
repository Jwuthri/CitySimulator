Shader "Haven/Showers" {
SubShader {
 Tags {"Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Pass {
 Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "Precipitation.cginc"
 #include "WeatherCover.cginc"
 float4 _Season,_ShowerTravel,_ShowerFlow;
 float _Night,_Dusk,_DataLayer,_TransitPlan,_HousingView;
 int _TrafficLightCount;
 float4 _TrafficLightPositions[4],_TrafficLightAxes[4];
 struct rainV { float4 pos:SV_POSITION; half4 profile:TEXCOORD0; half3 tint:TEXCOORD1; };
 rainV vert(uint vertexID:SV_VertexID){
    rainV o;
    ShowerPoint p=showerPoint(vertexID/3u,_WorldSpaceCameraPos.xyz,_ShowerTravel,_ShowerFlow.z,_Season.z,_ShowerFlow.w);
    float3 view=mul((float3x3)UNITY_MATRIX_V,p.delta);
    float depth=-view.z;
    float fade=p.fade*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
    float3 world=_WorldSpaceCameraPos.xyz+p.delta;
    UNITY_BRANCH if(depth>0 && fade>0 && world.y<4.2){
        float2 slope=_ShowerFlow.xy*lerp(1.,.31,p.snow)/max(.8,p.fall);
        fade*=1-underRoof(world,slope);
        [loop] for(int j=0;j<_DryParasolCount;j++){
            float4 cap=_DryCaps[j+6];
            float drop=cap.y-world.y;
            float2 d=world.xz-cap.xz-slope*drop;
            if(drop>0 && drop<2.35)fade*=smoothstep(cap.w*.76,cap.w,dot(d,d));
        }
    }
    // Collapse all three vertices together before any screen expansion.
    if(depth<=_ProjectionParams.y||fade<=0){
        o.pos=float4(2,2,2,1);o.profile=0;o.tint=0;return o;
    }
    float3 velocity=mul((float3x3)UNITY_MATRIX_V,float3(_ShowerFlow.x,-p.fall,_ShowerFlow.y));
    float2 projected=velocity.xy+view.xy*(velocity.z/depth);
    float speed=length(projected);
    float2 axis=speed>.001?projected/max(.001,speed):float2(0,-1);
    // Flakes face the camera and remain round at steep viewing angles.
    axis=lerp(axis,float2(0,-1),p.snow);
    float pixel=2*depth/max(1.,abs(UNITY_MATRIX_P[1][1])*_ScreenParams.y);
    float2 uv=showerCorner(vertexID%3u);
    float2 extent=showerExtent(p,pixel,speed);
    view.xy+=float2(axis.y,-axis.x)*uv.x*extent.x+axis*uv.y*extent.y;
    o.pos=mul(UNITY_MATRIX_P,float4(view,1));
    float opacity=lerp(.40+.30*p.size,.46+.31*p.size,p.snow);
    // Light up falling particles inside the game's existing low beams.
    // Evaluate the cone at the particle centre, never at a triangle corner.
    float beam=0;
    if(_TrafficLightCount>0 && world.y<3.6 && _Night+_Dusk>.05){
        [loop] for(int k=0;k<_TrafficLightCount;k++){
            float3 ray=world-_TrafficLightPositions[k].xyz;
            float2 dir=_TrafficLightAxes[k].xy;
            float z=dot(ray.xz,dir);
            float lateral=abs(dot(ray.xz,float2(dir.y,-dir.x)));
            float width=.54+.236*max(0.,z);
            float cone=saturate(1-abs(lateral-_TrafficLightAxes[k].z)/width);
            float reach=smoothstep(0.,.83,z)*(1-smoothstep(2.,12.,z));
            beam+=cone*reach*_TrafficLightPositions[k].w*(1-smoothstep(.18,.98+.076*max(0.,z),ray.y));
        }
        beam=saturate(beam)*saturate(_Night+.68*_Dusk);
    }
    o.profile=half4(uv,p.snow,fade*opacity*(1-.36*_Night+.48*beam));
    o.tint=lerp(half3(.69,.81,.92),half3(.91,.95,1),p.snow);
    o.tint+=_Dusk*half3(.065,.009,-.074)-_Night*half3(.18,.15,.105);
    o.tint=lerp(o.tint,half3(1,.97,.87),beam);
    return o;
 }
 half4 frag(rainV i):SV_Target{
    return half4(i.tint,showerAlpha(i.profile.xy,i.profile.z)*i.profile.w);
 }
 ENDCG
 }
}
}
