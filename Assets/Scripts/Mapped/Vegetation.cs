using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal enum PlantingSite { Garden, Avenue, Woodland, Ridge, Waterfront, Pollard }

    public static partial class MappedArt
    {
        static readonly int[] Greens={
            0x589447,0x75a641,0x408d54,0x31845f,0x669d41,0x92b849,
            0x428044,0x539650,0x849e3f,0x47875c,0x588e39,0x74ae59
        };
        static readonly int[] Petals={0xffc33d,0xff8269,0xfff2cf,0xc296ed,0xfc6782};
        static readonly Color32 Soil=C(0x674735),DeepLeaf=C(0x204d3a);

        // A parcel has the same species, crown dimensions and lean at either distance.
        internal static void Plant(Geo g,Vector3 p,float h,uint seed,PlantingSite site)
        {
            if(g.plants!=null){
                g.plants.Tree(g.WorldPoint(p),h*g.scale.y,seed,site);
                return;
            }
            bool street=site is PlantingSite.Avenue or PlantingSite.Pollard, ridge=site==PlantingSite.Ridge;
            bool wild=ridge||site==PlantingSite.Woodland||site==PlantingSite.Waterfront;
            int roll=(int)((seed>>8)%100);
            bool fir=roll<(ridge?75:street?0:wild?19:9);
            bool column=!fir && roll>=79 && roll<(street?96:90);
            bool bloom=!wild && roll>=(street?66:61) && roll<79;
            bool copper=!wild && roll>=96;
            int angle=(int)(seed%60);
            var dir=Compass[angle];
            var up=Vector3.up;
            var leaf=C(Greens[(seed>>16)%Greens.Length]);
            if(bloom)leaf=Color32.Lerp(C(0xe47783),C(0xffc4b7),((seed>>21)%17)/16f);
            if(copper)leaf=C(0xb9523f);
            if(column)leaf=Color32.Lerp(leaf,C(0x366746),.35f);
            if(fir)leaf=Color32.Lerp(C(0x1c5749),C(0x458664),((seed>>18)%12)/11f);
            float radius=h*((fir?.237f:column?.135f:street?.274f:wild?.351f:.301f)+((seed>>24)%32)*.001f);
            float baseY=street?Min(.55f,Max(.365f,2.17f/h)):column?.16f:fir?.115f:.255f;
            var lean=dir*(radius*.128f);
            var tip=p+lean+up*h;
            var trunk=C((seed&1)==1?0x73513a:0x624437);
            var fork=p+lean*.41f+up*(h*(street?baseY-.035f:.29f));
            if(g.low){
                // Approximate the bole with three tapered faces at skyline distance.
                var end=p+up*h*.61f;
                var a=p+Compass[0]*h*.035f;
                for(int j=1;j<=3;j++){
                    var b=p+Compass[j*20%60]*h*.035f;
                    g.Tri(a,b,end,trunk);
                    a=b;
                }
                var center=p+lean*.6f+up*h*(fir?.22f:column?.49f:.653f);
                var foot=p+up*h*baseY;
                var shadow=Color32.Lerp(leaf,DeepLeaf,.56f);
                var light=Color32.Lerp(leaf,bloom?C(0xffe5c9):LeafLight,.23f);
                var last=center+dir*radius;
                var shoulder=Vector3.Lerp(last,tip,.48f)+dir*radius*.246f;
                for(int i=1;i<=5;i++){
                    var next=center+Compass[(angle+i*12)%60]*radius;
                    if(fir)g.Tri(tip,last,next,light,leaf,leaf);
                    else{
                        var upper=Vector3.Lerp(next,tip,.48f)+(next-center)*.246f;
                        g.Quad(last,next,upper,shoulder,leaf,leaf,light,light);
                        g.Tri(tip,shoulder,upper,light);
                        shoulder=upper;
                    }
                    g.Tri(foot,next,last,shadow,leaf,leaf);
                    last=next;
                }
                return;
            }
            if(fir){
                Stem(g,p,p+up*h*.55f,h*.033f,h*.014f,5,trunk);
                // Staggered skirts expose the shaded underside between whorls.
                for(int tier=0;tier<4;tier++){
                    float y=.136f+.178f*tier;
                    var center=p+lean*y+up*h*y;
                    var peak=tier==3?tip:center+up*h*.426f;
                    var tone=Color32.Lerp(leaf,C(0x8ac471),tier*.104f);
                    var dark=Color32.Lerp(tone,C(0x103f37),.53f);
                    Vector3 last=default;
                    for(int k=0;k<=10;k++){
                        int i=k%10;
                        uint twig=Hash(seed+(uint)(i+10*tier));
                        float r=radius*(1-.165f*tier)*(.89f+twig%17*.011f);
                        var edge=center+Compass[(angle+6*i+7*tier)%60]*r*(i%2==0?1:.743f)
                            +up*h*((i%2==0?-.041f:.018f)+(twig>>8)%16*.0025f);
                        if(k>0){
                            g.Tri(peak,last,edge,tone,leaf,tone);
                            g.Tri(center-up*h*.032f,edge,last,dark);
                        }
                        last=edge;
                    }
                }
                return;
            }

            // Root flare, tapered leader and offset scaffold limbs.
            var knee=p+lean*.14f+up*h*.095f;
            Stem(g,p,knee,h*.046f,h*.029f,5,trunk);
            Stem(g,knee,fork,h*.029f,h*.021f,5,trunk);
            Stem(g,fork,p+lean+up*h*.75f,h*.022f,h*.009f,4,trunk);
            float spread=h*(1-baseY);
            Bough(g,tip-up*spread*.346f,radius*(column?.84f:.759f),spread*.346f,leaf,seed,6);
            int count=wild || h<3.5f?3:4;
            for(int j=0;j<count;j++){
                uint r=Hash(seed+31u*(uint)(j+1));
                var bearing=Compass[(angle+j*(60/count)+(int)(r%6))%60];
                float y=baseY+(1-baseY)*(.292f+.044f*j+((r>>7)%6)*.012f);
                var center=p+up*h*y+bearing*radius*(column?.39f:.575f);
                var shade=Color32.Lerp(leaf,j%2==0?DeepLeaf:bloom?C(0xffe4cf):LeafLight,.12f);
                float w=radius*(.509f+(r>>13)%11*.012f);
                float depth=spread*(column?.356f:.268f);
                var root=Vector3.Lerp(fork,p+lean+up*h*.68f,.085f*j);
                Stem(g,root,center,h*.016f,h*.006f,3,trunk);
                Bough(g,center,w,depth,shade,r,5);
                if(wild || h<3.5f || column && j%2==0)continue;
                // Smaller outward sprays break the straight edges of the crown.
                var cluster=center+bearing*w*.61f+up*depth*.21f;
                Bough(g,cluster,w*.56f,depth*.601f,shade,r>>3,4);
                Sprays(g,cluster,w*.57f,depth*.57f,shade,r,bloom);
            }
            if(!wild && h>=3.5f)Sprays(g,tip-up*spread*.346f,radius*.74f,spread*.34f,leaf,seed,bloom);
        }

        static void Sprays(Geo g,Vector3 center,float w,float h,Color32 color,uint seed,bool bloom)
        {
            var fresh=Color32.Lerp(color,bloom?C(0xfff0dc):LeafLight,bloom?.67f:.34f);
            // Offset two small clusters around the parent bough. Sink their
            // centers into the crown so the outline stays connected in profile.
            for(int j=0;j<2;j++){
                var dir=Compass[(seed+(uint)j*26)%60];
                var p=center+dir*w*.694f+Vector3.up*h*(j==0?.484f:-.126f);
                Bough(g,p,w*(j==0?.503f:.462f),h*.45f,j==0?fresh:color,seed+73u*(uint)j,4);
            }
        }

        internal static void TreeBed(Geo g,Vector3 p,float height,float length,uint seed)
        {
            Plant(g,p,height,Hash(seed),PlantingSite.Avenue);
            if(g.low)return;
            var up=Vector3.up;
            // Keep a low stone border and plant within the original tree pit.
            var rim=C(0xbab5a3);
            for(int sign=-1;sign<=1;sign+=2){
                g.Box(p+new Vector3(sign*.769f,.052f,0),new Vector3(.091f,.135f,length),rim);
                g.Box(p+new Vector3(0,.052f,sign*(length-.091f)*.5f),new Vector3(1.45f,.135f,.091f),rim);
            }
            g.Box(p+up*.021f,new Vector3(1.49f,.068f,length-.16f),Soil);
            PitDetail(g,p+up*.064f,Vector3.forward,seed);
            // One perennial cultivar per pit, in uneven drifts around the trunk.
            uint mix=Hash(seed+41843);
            if(g.plants!=null&&(mix&3)!=0){
                for(int n=0;n<9;n++){
                    uint v=Hash(mix+(uint)n);
                    float side=(n%2==0?-1:1)*(.43f+(v%13)*.011f);
                    var crown=p+new Vector3(side,.056f,length*((n-4)*.098f+.002f*((v>>4)%12)));
                    float h=.216f+((v>>8)%12)*.019f;
                    if(n%4==1)Tuft(g,crown,h+.115f,(mix&~127u)|(v&127),true);
                    else g.plants.Grass(g,crown,h,v);
                }
            }
            // Lower mounds share the soil strip with upright foliage.
            for(int i=-1;i<=1;i+=2){
                var at=p+new Vector3(-i*.195f,.162f,i*length*.171f);
                Bough(g,at,.482f,.291f,C(0x729b47),seed+(uint)(i+1),5);
                Bough(g,p+new Vector3(i*.29f,.17f,i*length*.366f),.397f,.241f,C(0x528455),seed+(uint)(i+3),5);
            }
            for(int j=0;j<6;j++){
                uint r=Hash(seed+(uint)j);
                var pos=p+new Vector3((j%2==0?-.356f:.356f),.052f,(j/2-1)*(length*.296f));
                if(j==2||j==3 || (r&3)==0)
                    Tuft(g,pos,.454f+(r%9)*.018f,r,j!=3);
                else Bough(g,pos+up*.208f,.372f,.28f,C(Greens[r%Greens.Length]),r,4);
            }
        }

        // Sweep a clipped hedge along the property line. The shoulders vary
        // independently, with a dark base and paler new growth on top.
        internal static void HedgeRow(Geo g,Vector3 p,float w,float h,float d,uint seed)
        {
            if(g.plants!=null){
                g.plants.Row(g,p,w,h,d,seed);
                return;
            }
            bool across=w>d;
            float length=Max(w,d),radius=Min(w,d)*.5f;
            var axis=across?Vector3.right:Vector3.forward;
            var side=across?Vector3.forward:Vector3.left;
            int n=CeilToInt(length/1.06f);
            var mid=Color32.Lerp(C(0x3d8247),C(0x72a841),(seed%9)*.105f);
            var dark=Color32.Lerp(mid,DeepLeaf,.55f);
            Vector3 a=default,b=default,c=default,e=default,f=default;
            Color32 prev=default;
            for(int i=0;i<=n;i++){
                uint r=Hash(seed+(uint)i);
                float t=i/(float)n-.5f;
                var center=p+axis*(length*t);
                var top=center+Vector3.up*h*(.93f+(r%15)*.009f);
                var shoulder=Vector3.up*h*(.25f+((r>>8)%8)*.016f);
                var half=side*radius;
                var x=center-half*.82f;
                var y=top-half-shoulder;
                var z=top+half*((int)(r%9)-4)*.065f;
                var u=top+half-shoulder*.91f;
                var v=center+half*.82f;
                var fresh=Color32.Lerp(mid,LeafLight,.14f+((r>>12)%9)*.024f);
                if(i==0){
                    g.Quad(v,u,y,x,dark,mid,mid,dark);
                    g.Tri(u,z,y,mid,fresh,mid);
                }else{
                    g.Quad(a,b,y,x,dark,mid,mid,dark);
                    g.Quad(b,c,z,y,mid,prev,fresh,mid);
                    g.Quad(c,e,u,z,prev,mid,mid,fresh);
                    g.Quad(e,f,v,u,mid,dark,dark,mid);
                    if(i==n){
                        g.Quad(x,y,u,v,dark,mid,mid,dark);
                        g.Tri(y,z,u,mid,fresh,mid);
                    }else if((r&1)==0)
                        Bough(g,top-Vector3.up*h*.14f,radius*.86f,h*.241f,mid,r,4);
                }
                a=x;b=y;c=z;e=u;f=v;prev=fresh;
            }
        }

        // Narrow, folded leaves with a darker reverse. Group them around a
        // single crown so that the base stays attached even on a raised bed.
        internal static void Tuft(Geo g,Vector3 p,float h,uint seed,bool flowers)
        {
            var body=C((seed&1)==0?0x458348:0x59894b);
            var lime=C((seed&2)==0?0xb5c95a:0x91bf63);
            var up=Vector3.up*h;
            if(g.plants!=null)g.plants.Grass(g,p,h,seed);
            else for(int i=0;i<7;i++){
                var k=(int)((seed+(uint)i*23)%60);
                var d=Compass[k];
                var side=Compass[(k+15)%60]*h*.114f;
                var tip=p+d*h*(.38f+.187f*(i%3))+up*(1-.09f*i);
                var spine=p+d*h*.21f+up*.45f;
                g.Tri(p-side,p+side,tip,DeepLeaf,body,lime);
                g.Tri(p-side,tip,spine,body,lime,body);
                g.Tri(spine,tip,p+side,body,lime,body);
            }
            if(!flowers)return;
            var petal=C(Petals[(seed>>7)%Petals.Length]);
            for(int i=0;i<3;i++){
                var head=p+up*(.866f+.137f*i)+Compass[(seed+20u*(uint)i)%60]*h*.312f;
                var stem=p+up*.19f;
                var dx=Vector3.right*h*.022f;
                g.Quad(stem-dx,stem+dx,head+dx,head-dx,body);
                g.Quad(stem+dx,stem-dx,head-dx,head+dx,body);
                for(int j=0;j<5;j++){
                    var a=head+Compass[j*12]*h*.169f+up*.069f;
                    var b=head+Compass[j*12+6]*h*.226f+up*.141f;
                    var c=head+Compass[(j*12+12)%60]*h*.169f+up*.069f;
                    g.Quad(head,a,b,c,C(0xffc13e),petal,petal,petal);
                    g.Quad(head,c,b,a,petal);
                }
            }
        }
    }
}
