#if defined(HAVEN_FOLLOW)
float4 _FollowRay, _FollowPoint;
#endif
void FollowCutout(float3 world,float2 pixel){
            #if defined(HAVEN_FOLLOW)
            // A soft window through objects in front of the tracked person.
            // Project the radius towards the lens. Keep the subject, road
            // and everything beyond the subject completely opaque.
            float3 delta=_FollowPoint.xyz-world;
            float along=dot(delta,_FollowRay.xyz);
            UNITY_BRANCH if(along>_FollowPoint.w && world.y>.26){
                float radial=dot(delta,delta)-along*along;
                float radius=max(.03,1-along*_FollowRay.w)*(_FollowPoint.w+.94);
                UNITY_BRANCH if(radial<radius*radius){
                    float fade=smoothstep(.27,1.,radial/(radius*radius));
                    float dither=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
                    clip(fade-dither-.001);
                }
            }
            #endif
}
