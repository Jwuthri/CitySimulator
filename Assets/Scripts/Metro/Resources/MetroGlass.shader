Shader "Haven/MetroGlass"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float _Night, _Dusk;
            struct app {float4 vertex:POSITION; half3 n:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct v2f {float4 pos:SV_POSITION; half4 color:COLOR;};
            v2f vert(app v){
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
                half3 n=UnityObjectToWorldNormal(v.n);
                half3 view=normalize(_WorldSpaceCameraPos.xyz-world);
                half rim=1-abs(dot(n,view));
                half band=smoothstep(-.25,.7,reflect(-view,n).y);
                half dark=lerp(.09,1,smoothstep(-3.5,.1,world.y));
                half3 sky=lerp(v.color.rgb,half3(.79,.91,.97),band*.56);
                o.color=half4(dark*lerp(sky,sky*half3(.19,.31,.51),_Night),
                    (.82*v.color.a+.33*rim*rim)*(1-.26*_Night));
                // The lit ceiling reflects along the top of the saloon
                // glazing. Keep the lower half clear for rider silhouettes.
                half train=step(v.color.r,.28);
                half glow=train*saturate(_Night+.36*_Dusk+1-dark);
                half roof=saturate((v.vertex.y-1.6)*.83);
                o.color.rgb=lerp(o.color.rgb,half3(1,.755,.418)*(.61+.49*roof),glow);
                o.color.a=lerp(o.color.a,.19+.31*roof,glow);
                o.pos=mul(UNITY_MATRIX_VP,float4(world,1));
                return o;
            }
            half4 frag(v2f i):SV_Target{return i.color;}
            ENDCG
        }
    }
}
