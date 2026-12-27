// A distant street profile in reflection space. Keep the silhouette stable
// in world directions as the camera or the vehicle turns.
half3 streetReflection(float3 ray,float height,half blur){
    float u=atan2(ray.x,ray.z)*3.81972;
    float bay=floor(u);
    half block=frac(sin(bay*13.17+8.2)*423.7);
    half roof=.07h+.36h*block-height*.015h;
    half sky=smoothstep(roof-blur,roof+blur,ray.y);
    half3 wall=lerp(half3(.056,.075,.094),half3(.28,.29,.28),block);
    float2 grid=float2(u*6,ray.y*24);
    half2 pane=smoothstep(.14,.24,abs(frac(grid)-.5));
    wall*=.66h+.34h*max(pane.x,pane.y);
    half3 air=lerp(half3(.91,.934,.95),half3(.32,.55,.76),saturate(ray.y));
    half3 scene=lerp(wall,air,sky);
    return lerp(half3(.084,.098,.11),scene,smoothstep(-.36,-.04,ray.y));
}
