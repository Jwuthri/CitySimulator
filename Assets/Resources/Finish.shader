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
    float4 _Lens,_FrustumScale,_CityVertical,_CityWeather,_Season,_LiveConditions;
    float _PlumeCount,_StreetMirrorWeight,_FarOverview;
    float4 _Plumes[6],_StreetSun;
    float _FogBase, _FogScale;
    float _Cinema, _Dusk, _Night, _AO, _MovingHigh, _DataLayer, _TransitPlan, _HousingView, _StreetExposure;
    float z(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv)); }
    // Reuse the opaque depth and colour buffers. Follow the reflected ray
    // only on wet low surfaces and dark cool glazing in the near streets.
    half3 traceStreet(float2 uv,float2 depthUV,float2 flip,float d,half3 source){
        float2 extent=_FrustumScale.xy;
        #if UNITY_UV_STARTS_AT_TOP
        extent.y=-extent.y;
        #endif
        float3 eye=float3((depthUV-.5)*extent,1)*d;
        float3 n=cross(ddx(eye),ddy(eye));
        n*=rsqrt(max(dot(n,n),1.e-15));
        half slope=abs(dot(n,_CityVertical.xyz));
        float height=dot(eye,_CityVertical.xyz)+_CityVertical.w;
        // StreetMirror already covers the low wet pavement. Avoid double
        // reflections and skip the ray march where its planar pass is live.
        half wet=_CityWeather.z*(1-_Season.z)*smoothstep(.94,1.,slope)*
            (1-smoothstep(.35,3.,abs(height)))*(1-saturate(_StreetMirrorWeight));
        half glass=(1-smoothstep(.03,.14,slope))*smoothstep(.017,.095,source.b-source.r)
                    *(1-smoothstep(.24,.48,source.g));
        half water=_FrustumScale.w*step(.99,slope)*(1-smoothstep(.08,.45,abs(height-_FrustumScale.z)))*smoothstep(.04,.16,source.b-source.r);
        half amount=max(max(.128*wet,.15*glass),.19*water)*(1-smoothstep(43.,79.,d));
        half3 reflected=0;
        UNITY_BRANCH if(amount>.012){
            float3 dir=reflect(normalize(eye),n);
            float last=0,lastGap=-.45;
            [unroll]for(int k=0;k<6;k++){
                // Under pressure keep the first four short contacts and
                // fade long reflections before dropping the final two taps.
                if(k>=4&&_Lens.w<.86)break;
                float travel=.45+k*(.63+k*.42);
                float3 at=eye+dir*travel;
                float2 q=at.xy/(max(at.z,.01)*extent)+.5;
                if(at.z<.2||any(q<=0)||any(q>=1))break;
                float gap=at.z-z(q);
                if(gap>=0){
                    // Refine the crossing and reject depth discontinuities.
                    float3 hit=eye+dir*lerp(last,travel,saturate(-lastGap/max(.001,gap-lastGap)));
                    float2 v=hit.xy/(max(.01,hit.z)*extent)+.5;
                    half valid=1-smoothstep(.22,1.35,abs(hit.z-z(v)));
                    float2 border=min(v,1-v);
                    valid*=saturate(min(border.x,border.y)*13);
                    half3 c=tex2Dlod(_MainTex,float4(uv+(v-depthUV)*flip,0,0)).rgb;
                    if(k>=4)valid*=smoothstep(.86,.96,_Lens.w);
                    reflected=(c-source)*amount*valid*(.54+.46*saturate(1-abs(dot(n,dir))));
                    break;
                }
                last=travel;lastGap=gap;
            }
        }
        return reflected;
    }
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
        half3 source=tex2D(_MainTex,uv).rgb;
        half3 col=source;
        float2 duv=uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y<0) duv.y=1-duv.y;
        #endif
        // Beyond the last filter the distance terms have all saturated.
        float d=3000;
        UNITY_BRANCH if(_FarOverview<.5)d=z(duv);
        float2 px=abs(_MainTex_TexelSize.xy);
        // At street distance keep contact shading local to the silhouette.
        float scale=min(clamp(1150/max(1,d),2.5,14.0),lerp(5,14,smoothstep(4,40,d)));
        // At map scale a pedestrian or lamp can be only a few pixels wide.
        // Keep the first depth pair adjacent so the sparse ring cannot stamp
        // detached copies of those silhouettes onto the pavement.
        if(_LiveConditions.w>.5)scale=min(scale,lerp(5.,2.,smoothstep(5.,32.,d)));
        float rad=max(.1,d*scale*px.y*.66);
        float ao=0;
        half scene=1-saturate(_DataLayer+_TransitPlan+_HousingView);
        half natural=scene*(1-_Night);
        float radius=0;
        if(_Lens.y>.5&&scene>.9)
            radius=saturate((abs(1-_Lens.x/max(.1,d))-.085)*1.31)*(_Lens.y>1.5?5.7:2.6)*_Lens.w;
        // Reuse the depths on the outer AO ring for distant bounce. Close
        // streets keep the independent spiral and fine contact kernel.
        bool economy=_Lens.w<.815;
        bool distant=d>(economy?24.:lerp(46.,90.,smoothstep(.56,.89,_Lens.w)));
        half streetNight=_Night*(1-saturate(_DataLayer+_TransitPlan+_HousingView))*
            (1-smoothstep(9.,economy?20.:42.,d));
        bool diffuse=_Cinema>.5 && natural+streetNight>.01 && d<lerp(290.,650.,_Lens.w);
        bool compact=distant||_Lens.w<.78;
        // At native high resolution, two perpendicular depth pairs are
        // enough beyond the close street. Keep a stable orientation so
        // moving the camera does not rotate the sample pattern.
        bool farField=economy&&d>42;
        bool reuse=diffuse&&_AO>.001;
        half3 bounce=0, halo=0;
        half3 localPair=0;
        half4 distantSoft=half4(0,0,0,0);
        float2 flip=float2(1,1);
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y<0) flip.y=-1;
        #endif
        UNITY_BRANCH if(d<2600 && _AO>.001){
        // While moving above street level, use three directions
        // across the same radius. Keep the filter's total weight unchanged.
        UNITY_BRANCH if(_MovingHigh>.5 || compact){
            [unroll] for(int k=0;k<3;k++){
                if(k==2&&farField)break;
                float a=farField?(.39269908+k*1.57079633):k*1.04719755;
                float2 off=float2(cos(a),sin(a))*px*scale*(.505+.34*k);
                float a1=z(duv+off),a2=z(duv-off);
                ao+=occ(d,a1,a2,rad);
                UNITY_BRANCH if(reuse){
                    half3 ca=tex2D(_MainTex,uv+off*flip).rgb;
                    half3 cb=tex2D(_MainTex,uv-off*flip).rgb;
                    float2 delta=(d-float2(a1,a2))/rad;
                    half2 w=saturate(delta)*saturate(1-abs(delta)*.2);
                    if(k==0)localPair=(ca+cb)*.5;
                    if(farField){
                        half2 accept=smoothstep(.8,.97,float2(a1,a2)/max(.1,d));
                        distantSoft+=half4(ca*accept.x+cb*accept.y,accept.x+accept.y);
                    }
                    bounce+=ca*w.x+cb*w.y;
                    half3 lum=half3(.25,.64,.11);
                    halo+=ca*smoothstep(.72,1.,dot(ca,lum))+cb*smoothstep(.72,1.,dot(cb,lum));
                }
            }
            ao*=farField?3.:2.;
            if(farField){bounce*=1.5;halo*=1.5;}
        }else{
            [unroll] for(int k=0;k<4;k++){
                float a=k*.78539816;
                float2 off=float2(cos(a),sin(a))*px*scale*(.48+.238*k);
                float a1=z(duv+off),a2=z(duv-off);
                ao+=occ(d,a1,a2,rad);
                // Share the three outer sample pairs with contact lighting.
                // Four depth pairs and six colour taps replace two spirals.
                UNITY_BRANCH if(reuse && k>0){
                    half3 ca=tex2D(_MainTex,uv+off*flip).rgb;
                    half3 cb=tex2D(_MainTex,uv-off*flip).rgb;
                    float2 delta=(d-float2(a1,a2))/rad;
                    half2 w=saturate(delta)*saturate(1-abs(delta)*.2);
                    if(k==1)localPair=(ca+cb)*.5;
                    bounce+=ca*w.x+cb*w.y;
                    half3 lum=half3(.25,.64,.11);
                    halo+=ca*smoothstep(.72,1.,dot(ca,lum))+cb*smoothstep(.72,1.,dot(cb,lum));
                }
            }
            ao*=1.5;
        }
        }
        // A second, tighter radius grounds feet, kerbs and roof fittings
        // without spreading the broad occlusion across distant silhouettes.
        float2 axis=px*max(1.35,scale*.28);
        float tight=max(.065,rad*.42);
        float micro=0;
        // In high-resolution street shots the small lens disk, contact
        // shading and contrast have almost the same footprint. Sample once
        // at the four diagonals, rejecting foreground colour before blur.
        bool fineContact=d<(economy?37.:128*_Lens.w)&&natural>.01&&_AO>.001;
        bool nearDisk=economy&&fineContact&&radius>.45&&radius<2.8&&d<24.;
        half3 localBlur=0;
        UNITY_BRANCH if(nearDisk){
            float2 ring=px*clamp(radius*.55,.83,1.52);
            float2 other=float2(ring.x,-ring.y);
            float4 depth=float4(z(duv+ring),z(duv-ring),z(duv+other),z(duv-other));
            micro=occ(d,depth.x,depth.y,tight)+occ(d,depth.z,depth.w,tight);
            half4 keep=smoothstep(.8,.97,depth/max(.1,d));
            half3 a=tex2D(_MainTex,uv+ring*flip).rgb, b=tex2D(_MainTex,uv-ring*flip).rgb;
            half3 c=tex2D(_MainTex,uv+other*flip).rgb, e=tex2D(_MainTex,uv-other*flip).rgb;
            localBlur=(a+b+c+e)*.25;
            distantSoft=half4(a*keep.x+b*keep.y+c*keep.z+e*keep.w,dot(keep,half4(1,1,1,1)));
        }else if(fineContact){
            micro=occ(d,z(duv+float2(axis.x,0)),z(duv-float2(axis.x,0)),tight)
                   +occ(d,z(duv+float2(0,axis.y)),z(duv-float2(0,axis.y)),tight);
        }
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
        UNITY_BRANCH if(diffuse && !reuse){
            // Six spiral taps keep the same ring extent and total energy.
            [unroll] for(int j=0;j<6;j++){
                float2 v=float2(cos(j*2.4),sin(j*2.4))*px*scale*(.53+j*.32);
                float delta=d-z(duv+v*flip);
                half3 c=tex2D(_MainTex,uv+v).rgb;
                bounce+=c*saturate(delta/rad)*saturate(1-abs(delta)/(rad*5));
                halo+=c*smoothstep(.72,1.,dot(c,half3(.25,.64,.11)));
            }
        }
        half dusk=saturate(_Dusk)*(1-saturate(_CityWeather.y));
        half3 indirect=bounce*lerp(half3(.026,.026,.026),half3(.035,.026,.019),dusk);
        // Nearby lit signs and windows lend their own hue to the dark
        // side of subjects. Reuse the AO colour samples and depth rejection.
        half3 nightLight=bounce*half3(.032,.029,.025)+halo*.015;
        col+=(1-saturate(col))*(natural*(indirect+halo*.012)+streetNight*nightLight);
        // Skip the whole kernel outside a small cone around the low sun.
        // Only sky gaps contribute, with little scatter on nearby subjects.
        UNITY_BRANCH if(_StreetSun.z>.001&&natural>.02&&d>6&&d<1800){
            float2 toSun=_StreetSun.xy-duv;
            half cone=saturate(1-length(toSun*float2(_StreetSun.w,1))*1.58);
            half density=cone*cone*_StreetSun.z*natural*(1-saturate(_CityWeather.y));
            UNITY_BRANCH if(density>.012){
                half shafts=0;
                [unroll]for(int s=1;s<=4;s++){
                    float2 tap=duv+toSun*(s*.048);
                    shafts+=smoothstep(280,1100,z(saturate(tap)))*step(max(abs(tap.x-.5),abs(tap.y-.5)),.499);
                }
                col+=half3(1,.798,.526)*(density*shafts*.038*smoothstep(6,52,d))*transmission;
            }
        }
        float2 p=uv-.5;
        UNITY_BRANCH if(_Night>0){
            half3 bloom=0;
            UNITY_BRANCH if(farField){
                [unroll] for(int j=0;j<6;j++)
                    bloom+=glowSample(uv,px,j*2.4,1.62+j*1.76);
                bloom*=2.666667;
            }else if(_MovingHigh>.5 || distant || _Lens.w<.8){
                [unroll] for(int j=0;j<8;j++)
                    bloom+=glowSample(uv,px,j*2.4,1.515+j*1.26);
                bloom*=2;
            }else{
                [unroll] for(int j=0;j<12;j++)
                    bloom+=glowSample(uv,px,j*2.4,1.2+j*.85);
                bloom*=1.333333;
            }
            col+=bloom*(_Night*.061)*(1.-.43*ignition);
        }
        // Work in display space, as the built-in player uses Gamma.
        // Preserve planning palette values and keep night lights emissive.
        // Keep the colour transform out of the analytical overlays.
        // Recover fine relief with a bounded, luminance-only local contrast pass.
        // Skip the four fine contrast taps where the lens will defocus
        // them. Retain broad contrast from already sampled bounce colours.
        UNITY_BRANCH if(natural>.01 && d<(economy?400.:lerp(220.,1050.,_Lens.w))){
            // Reuse the inner colour pair for the broad, distant image.
            // Near portraits retain all four diagonal detail taps.
            half3 blur=nearDisk?localBlur:localPair;
            bool broad=!nearDisk&&reuse&&(compact||radius>1.75);
            UNITY_BRANCH if(!nearDisk&&!broad)blur=(tex2D(_MainTex,uv+px).rgb+tex2D(_MainTex,uv-px).rgb+
                        tex2D(_MainTex,uv+float2(px.x,-px.y)).rgb+
                        tex2D(_MainTex,uv+float2(-px.x,px.y)).rgb)*.25;
            half edge=dot(source-blur,half3(.25,.64,.11));
            col+=natural*(clamp(edge,-.065h,.065h)*(broad?.185h:.32h)*transmission+
                          smoothstep(.69h,1.h,blur)*.018h);
        }
        UNITY_BRANCH if(_Cinema>.5 && _Lens.w>.72 && scene>.9 && _CityVertical.w<39 && d<79)
            col+=traceStreet(uv,duv,flip,d,source);
        // Blur relative to the orbit plane. Reject foreground taps to
        // keep rooflines and faces out of the background circle of confusion.
        // At 4K the distant four-tap disk matches the diameter of the
        // existing contact pairs. Reuse both depths and both colours.
        UNITY_BRANCH if(nearDisk||(farField&&reuse&&radius>1.54&&radius<2.8)){
            col+=((source+distantSoft.rgb)/(1+distantSoft.a)-source)*smoothstep(.42,1.54,radius);
        }else if(radius>.45){
            half3 soft=source;
            half weight=1;
            [unroll] for(int j=0;j<8;j++){
                if(j>=4 && (economy||radius<1.75))break;
                float2 v=float2(cos(j*2.4),sin(j*2.4))*px*radius*sqrt(.14+((j*5)%8)*.12);
                half accept=smoothstep(.8,.97,z(duv+v*flip)/max(.1,d));
                soft+=tex2D(_MainTex,uv+v).rgb*accept;
                weight+=accept;
            }
            col+=(soft/weight-source)*smoothstep(.42,1.54,radius);
        }
        col*=exp2(_Lens.z*scene);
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
        col=lerp(col,lerp(half3(.72,.77,.82),half3(.97,.692,.48),dusk),natural*(.075+.052*dusk)*smoothstep(140.,790.,d));
        col*=1-.172*dot(p,p);
        return half4(col,1);
    }
    ENDCG
 }
}
}
