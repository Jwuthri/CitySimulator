// The base asphalt already contains scanned aggregate, cracks and patching.
// Reuse its variation to break up the shoulders of the wheel paths. Filtering
// in road metres keeps the centre seal from sparkling at grazing angles.
half3 laneWear(half3 asphalt,float3 world,half2 lane){
    float3 delta=world-_WorldSpaceCameraPos.xyz;
    float d2=dot(delta,delta);
    half width=max(.003h,fwidth(lane.x));
    half3 result=asphalt;
    UNITY_BRANCH if(d2<14400){
        half fade=(1-smoothstep(1600.0,14400.0,d2))*smoothstep(0.0h,1.0h,lane.y);
        fade*=1-smoothstep(.09h,.38h,width);
        half side=abs(lane.x);
        half grain=saturate((asphalt.g-.14h)*3.2h);
        // Traffic follows lanes offset 1.74 metres from the centre of the strip.
        half tire=abs(abs(side-1.74h)-.735h);
        half polish=1-smoothstep(.072h,.30h+width,tire+grain*.048h);
        half seam=(1-smoothstep(.012h,.032h+width,side))*(1-smoothstep(.02h,.09h,width));
        half shoulder=smoothstep(3.06h,3.51h,side);
        half gutter=smoothstep(3.43h,3.60h,side);
        half3 worn=asphalt*(1-.19h*polish-.42h*seam-.27h*gutter);
        worn+=half3(.046h,.032h,.016h)*shoulder*(.48h+grain);
        result=lerp(asphalt,worn,fade);
    }
    return result;
}
