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
    float _Night, _AO, _MovingHigh, _DataLayer, _TransitPlan, _HousingView, _StreetExposure;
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
        col*=1-ao*.078*_AO;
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
            col+=bloom*(_Night*.061);
        }
        // Work in display space, as the built-in player uses Gamma.
        // Preserve planning palette values and keep night lights emissive.
        half natural=(1-saturate(_DataLayer+_TransitPlan))*(1-_Night);
        half y=dot(col,half3(.25,.64,.11));
        col=lerp(y.xxx,col,1.04h-.125h*natural);
        col=(col-.43h)*1.04h+.43h;
        half3 curve=col*(1-col)*(col-.49h);
        col+=natural*(curve*.57h+lerp(half3(.002,.009,.022),half3(.022,.009,-.009),y));
        // Lift shaded midtones on approach without clipping lamps or pale stone.
        half exposure=_StreetExposure*(1-saturate(_DataLayer+_TransitPlan+_HousingView));
        col+=exposure*saturate(col)*(1-saturate(col));
        col*=1-.206*dot(p,p);
        return half4(col,1);
    }
    ENDCG
 }
}
}
