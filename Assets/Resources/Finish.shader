Shader "Haven/Finish" {
Properties { _MainTex ("Scene",2D) = "white" {} }
SubShader {
 Cull Off ZWrite Off ZTest Always
 Pass {
    CGPROGRAM
    #pragma target 3.5
    #pragma vertex vert_img
    #pragma fragment frag
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float4 _MainTex_TexelSize;
    float _PlumeCount;
    float4 _Plumes[6];
    float _FogBase, _FogScale;
    float _Cinema, _Night, _AO, _MovingHigh, _DataLayer, _TransitPlan, _HousingView, _StreetExposure;
    float z(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv)); }
    float occ(float d,float a,float b,float rad)
    {
        float2 delta=d-float2(a,b);
        float2 q=saturate(delta/rad-.14)*saturate(1-abs(delta)/max(.32,rad*4));
        return max(q.x,q.y)*saturate((delta.x+delta.y)/rad);
    }
    half3 glowSample(float2 uv,float2 px,float angle,float radius)
    {
        float2 s=uv+float2(cos(angle),sin(angle))*px*radius;
        half3 neighbor=tex2D(_MainTex,s).rgb;
        return neighbor*smoothstep(.37,.9,neighbor.r);
    }
    half4 frag(v2f_img i):SV_Target{
        float2 uv=i.uv;
        half3 col=tex2D(_MainTex,uv).rgb;
        float2 duv=uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y<0) duv.y=1-duv.y;
        #endif
        float d=z(duv);
        float2 px=abs(_MainTex_TexelSize.xy);
        // At street distance keep contact shading local to the silhouette.
        float scale=min(clamp(1150/max(1,d),2.5,14.0),lerp(5,14,smoothstep(4,40,d)));
        float rad=max(.1,d*scale*px.y*.66);
        float ao=0;
        // While moving above street level, use three directions
        // across the same radius. Keep the filter's total weight unchanged.
        UNITY_BRANCH if(_MovingHigh>.5){
            [unroll] for(int k=0;k<3;k++){
                float a=k*1.04719755;
                float2 off=float2(cos(a),sin(a))*px*scale*(.505+.34*k);
                ao+=occ(d,z(duv+off),z(duv-off),rad);
            }
            ao*=2;
        }else{
            [unroll] for(int k=0;k<4;k++){
                float a=k*.78539816;
                float2 off=float2(cos(a),sin(a))*px*scale*(.48+.238*k);
                ao+=occ(d,z(duv+off),z(duv-off),rad);
            }
            ao*=1.5;
        }
        // A second, tighter radius grounds feet, kerbs and roof fittings
        // without spreading the broad occlusion across distant silhouettes.
        half natural=(1-saturate(_DataLayer+_TransitPlan+_HousingView))*(1-_Night);
        float2 axis=px*max(1.35,scale*.28);
        float tight=max(.065,rad*.42);
        float micro=occ(d,z(duv+float2(axis.x,0)),z(duv-float2(axis.x,0)),tight)
                   +occ(d,z(duv+float2(0,axis.y)),z(duv-float2(0,axis.y)),tight);
        // The opaque depth behind the fire still contains leaf silhouettes.
        // Avoid projecting their contact shadows onto the luminous gas.
        half ignition=0;
        UNITY_BRANCH if(_PlumeCount>0 && col.r>col.b+.08){
            [loop] for(int k=0;k<_PlumeCount;k++){
                float2 q=(uv-_Plumes[k].xy)*_Plumes[k].zw;
                ignition=max(ignition,saturate(1.45-dot(q,q)));
            }
            ignition*=smoothstep(.08,.48,col.r-col.b);
        }
        // Occlusion belongs to the surface beneath the aerial haze.
        // Without transmission, distant trees leave dark outlines in the fog.
        float air=max(0.,(d-_FogBase)*_FogScale);
        half transmission=exp(-air*(.29+air*.47));
        col*=1-transmission*(1-ignition)*min(.47,(ao*(.078+.036*natural)+micro*.104*natural)*_AO);
        // Depth-limited colour bleed and soft highlight diffusion at rest.
        UNITY_BRANCH if(_Cinema>.5 && natural>.01 && d<650){
            half3 bounce=0, halo=0;
            float2 flip=float2(1,1);
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y<0) flip.y=-1;
            #endif
            // Six spiral taps keep the same ring extent and total energy.
            [unroll] for(int j=0;j<6;j++){
                float2 v=float2(cos(j*2.4),sin(j*2.4))*px*scale*(.53+j*.32);
                float delta=d-z(duv+v*flip);
                half3 c=tex2D(_MainTex,uv+v).rgb;
                bounce+=c*saturate(delta/rad)*saturate(1-abs(delta)/(rad*5));
                halo+=c*smoothstep(.72,1.,dot(c,half3(.25,.64,.11)));
            }
            col+=natural*(1-saturate(col))*(bounce*.026+halo*.012);
        }
        float2 p=uv-.5;
        UNITY_BRANCH if(_Night>0){
            half3 bloom=0;
            UNITY_BRANCH if(_MovingHigh>.5){
                [unroll] for(int j=0;j<8;j++)
                    bloom+=glowSample(uv,px,j*2.4,1.515+j*1.26);
                bloom*=2;
            }else{
                [unroll] for(int j=0;j<16;j++)
                    bloom+=glowSample(uv,px,j*2.4,1.2+j*.63);
            }
            col+=bloom*(_Night*.061)*(1.-.43*ignition);
        }
        // Work in display space, as the built-in player uses Gamma.
        // Preserve planning palette values and keep night lights emissive.
        // Keep the colour transform out of the analytical overlays.
        // Recover fine relief with a bounded, luminance-only local contrast pass.
        UNITY_BRANCH if(natural>.01){
            half3 blur=(tex2D(_MainTex,uv+px).rgb+tex2D(_MainTex,uv-px).rgb+
                        tex2D(_MainTex,uv+float2(px.x,-px.y)).rgb+
                        tex2D(_MainTex,uv+float2(-px.x,px.y)).rgb)*.25;
            half3 source=tex2D(_MainTex,uv).rgb;
            half edge=dot(source-blur,half3(.25,.64,.11));
            col+=natural*(clamp(edge,-.065h,.065h)*.32h*transmission+
                          smoothstep(.69h,1.h,blur)*.018h);
        }
        half y=dot(col,half3(.25,.64,.11));
        col=lerp(y.xxx,col,1.04h-.216h*natural);
        col=(col-.43h)*1.04h+.43h;
        half3 curve=col*(1-col)*(col-.49h);
        col+=natural*(curve*.46h+lerp(half3(.015,.017,.026),half3(.034,.015,-.006),y)
                     -.046h*smoothstep(.77h,1.h,col));
        // Lift shaded midtones on approach without clipping lamps or pale stone.
        half exposure=_StreetExposure*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
        col+=exposure*saturate(col)*(1-saturate(col));
        // Thin atmospheric veil over distant blocks before the sky fog.
        col=lerp(col,half3(.72,.77,.82),natural*.075*smoothstep(140.,790.,d));
        col*=1-.172*dot(p,p);
        return half4(col,1);
    }
    ENDCG
 }
}
}
