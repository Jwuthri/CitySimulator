Shader "Haven/Selection" {
    Properties {
        _MainTex ("Scene", 2D) = "white" {}
        _Mask ("Building", 2D) = "black" {}
    }
    SubShader {
        ZWrite Off ZTest Always
        Pass {
            Cull Back
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _PickVP;
            half _Road;
            float4 _Pixel;
            struct v2f {float4 pos:SV_POSITION;float depth:TEXCOORD0;};
            v2f vert(float4 vertex:POSITION){
                v2f o;
                o.pos=mul(_PickVP,vertex);
                o.depth=o.pos.w;
                return o;
            }
            half4 frag(v2f i):SV_Target{
                // Do not tint a nearer facade, foliage, vehicle or terrain.
                float scene=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,i.pos.xy*_Pixel.xy));
                // Mid-gray marks hidden asphalt. It continues the road boundary
                // across foreground objects without outlining their silhouettes.
                if(_Road>.5 && scene<i.depth-max(.014,i.depth*.00006))return .5;
                clip(scene-i.depth+max(.014,i.depth*.00006));
                return 1;
            }
            ENDCG
        }
        Pass {
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Mask;
            float4 _Pixel;
            half3 _Accent;
            half _Road;
            half4 frag(v2f_img i):SV_Target{
                float2 uv=i.uv;
                half3 color=tex2D(_MainTex,uv).rgb;
                float2 stepUV=_Pixel.xy*clamp(_Pixel.w/600.,1.35,3.);
                half m=tex2D(_Mask,uv).r;
                if(_Road>.5){
                    if(m>.25 && m<.75)return half4(color,1);
                    m=step(.75,m);
                }
                half outer=m,inner=m;
                [unroll] for(int k=0;k<8;k++){
                    float2 delta=float2(cos(k*.78539816),sin(k*.78539816));
                    half a=tex2D(_Mask,uv+delta*stepUV).r;
                    inner=min(inner,_Road>.5 ? step(.25,a) : a);
                    outer=max(outer,_Road>.5 ? step(.75,a) : a);
                }
                half light=dot(color,half3(.24,.6,.16));
                color=lerp(color,_Accent*(.6+.5*light),m*.32);
                color=lerp(color,_Accent*.67,(outer-m)*.94);
                color=lerp(color,lerp(_Accent,half3(1,1,1),.44),(m-inner)*.98);
                return half4(color,1);
            }
            ENDCG
        }
    }
}
