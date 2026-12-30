Shader "Haven/Hose spray" {
SubShader {
 Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "DisableBatching"="True" }
 Pass {
  Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
  CGPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  float4 _Arc, _Flow; // displacement, lift; travel clock, leading/trailing edge, pressure
  float _Night;
  struct vary {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 mist:TEXCOORD1;};
  vary vert(float4 v:POSITION){
    vary o;
    float3 rand=frac(sin(v.z*float3(17.42,31.29,73.67))*4375.58);
    float time=_Flow.x;
    bool core=v.z<72.;
    bool splash=v.z>520.;
    float age=frac(rand.x+time*(.84+.42*rand.y));
    float t=core?(floor(v.z)+.5+.5*v.y)/72.:age;
    float travel=t*(1.-t);
    float3 p=t*_Arc.xyz;
    p.y+=_Arc.w*travel;
    float3 tangent=_Arc.xyz+float3(0,_Arc.w*(1.-2.*t),0);
    float2 radial=float2(cos(rand.z*6.283),sin(rand.z*6.283));
    float scale=1.55-.55*_Flow.w;
    float alpha=step(_Flow.z,t)*step(t,_Flow.y);
    float2 size;
    if(splash){
        // Rebound from the point of impact, then fall under gravity.
        p=_Arc.xyz;
        p.xz+=radial*(.34+1.08*rand.y)*age;
        p.y+=age*(1.9+rand.y*2.7-4.6*age);
        tangent=float3(radial.x,1.9+rand.y*2.7-9.2*age,radial.y);
        size=float2(.023,.074)*(.7+rand.x);
        alpha=step(.999,_Flow.y)*(1.-age);
    }else if(core){
        float pulse=sin(57.*(t-time))*.13+sin(28.*(t-time))*.08;
        size=float2((.067+t*t*.155)*(1.+pulse)*_Flow.w,0);
        alpha*=.95-.56*t;
    }else{
        float radius=(.043+t*t*(.13+.52*rand.y*rand.y))*scale;
        p.xz+=radial*radius;
        p.y+=radius*(rand.x*2.-1.-.62*t);
        size=float2(.012+.033*rand.x,.074+.139*rand.y);
        alpha*=.44+.37*rand.z;
    }
    float3 view=mul(UNITY_MATRIX_V,float4(unity_ObjectToWorld._m03_m13_m23+p,1)).xyz;
    float3 velocity=mul((float3x3)UNITY_MATRIX_V,tangent);
    float2 axis=normalize(velocity.xy-view.xy*velocity.z/view.z+1e-5);
    view.xy+=(axis*v.y*size.y+float2(-axis.y,axis.x)*v.x*size.x)*clamp(-view.z*.038,.92,2.8);
    o.pos=mul(UNITY_MATRIX_P,float4(view,1));
    o.uv=float2(v.x,core?0:v.y);
    o.mist=float2(alpha*_Flow.w,core?.84:rand.z);
    return o;
  }
  half4 frag(vary i):SV_Target{
    float edge=saturate(1.-dot(i.uv,i.uv));
    float3 water=lerp(float3(.43,.73,.91),float3(1.12,1.19,1.21),edge*i.mist.y);
    return half4(water*(1.-.27*_Night),edge*i.mist.x);
  }
  ENDCG
 }
}
}
