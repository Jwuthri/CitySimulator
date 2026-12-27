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
    float _Night, _AO, _MovingHigh;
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
        // While moving above street level, sample half as many directions
        // across the same radius. Keep the filter's total weight unchanged.
        UNITY_BRANCH if(_MovingHigh>.5){
            [unroll] for(int k=0;k<3;k++){
                float a=k*1.04719755;
                float2 off=float2(cos(a),sin(a))*px*scale*(.505+.34*k);
                ao+=occ(d,z(duv+off),z(duv-off),rad);
            }
            ao*=2;
        }else{
            [unroll] for(int k=0;k<6;k++){
                float a=k*2.4;
                float2 off=float2(cos(a),sin(a))*px*scale*(.42+.17*k);
                ao+=occ(d,z(duv+off),z(duv-off),rad);
            }
        }
        col*=1-ao*.058*_AO;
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
        col=lerp(dot(col,half3(.29,.58,.13)),col,1.056);
        col=(col-.43)*1.04+.43;
        col*=1-.27*dot(p,p);
        return half4(col,1);
    }
    ENDCG
 }
}
}
