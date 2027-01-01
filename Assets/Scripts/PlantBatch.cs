using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Reuse one staging buffer across blocks. Only the selected detail level is uploaded.
    internal sealed class PlantBatch
    {
        readonly List<Vector3> pos=new(), normal=new(), uv=new();
        readonly List<Color32> color=new();
        readonly List<int> indices=new();

        // Retain inputs to the separate vegetation mesh for nearby blocks.
        // A change in leaf detail must not re-run the building generators.
        internal struct Placement
        {
            internal Vector3 origin,scale,p,size;
            internal float yaw;
            internal Color32 tint;
            internal uint seed;
            internal PlantingSite site;
            internal byte kind;
        }
        internal List<Placement> capture;
        void Record(byte kind,Geo g,Vector3 p,Vector3 size,uint seed,Color32 tint=default){
            capture.Add(new Placement{kind=kind,origin=g.origin,scale=g.scale,yaw=g.yaw,
                p=p,size=size,seed=seed,tint=tint});
        }

        internal void Replay(Geo g,List<Placement> items,int lod){
            Reset();Lod=lod;capture=null;
            foreach(var item in items){
                if(item.kind==0){Tree(item.p,item.size.y,item.seed,item.site);continue;}
                g.origin=item.origin;g.scale=item.scale;g.yaw=item.yaw;
                switch(item.kind){
                    case 1:Lawn(g,item.p,item.size.x,item.size.z,item.tint);break;
                    case 2:Shrub(g,item.p,item.size,item.seed);break;
                    case 3:Row(g,item.p,item.size.x,item.size.y,item.size.z,item.seed);break;
                    case 4:Grass(g,item.p,item.size.y,item.seed);break;
                }
            }
        }

        public int Triangles=>indices.Count/3;
        public void Reset(){
            pos.Clear();normal.Clear();uv.Clear();color.Clear();indices.Clear();
        }
        // The job owns this scratch until the last staged slice is copied.
        // Keep smaller tree and garden meshes on the same direct upload
        // path as woodland, preserving their compact index format.
        ushort[] compact;
        internal DistrictUpload PrepareDistrict(){
            if(pos.Count==0)return default;
            if(pos.Count>65534)return new DistrictUpload(pos,normal,color,indices,uv);
            if(compact==null||compact.Length<indices.Count){
                int capacity=4096;
                while(capacity<indices.Count)capacity*=2;
                compact=new ushort[capacity];
            }
            for(int i=0;i<indices.Count;i++)compact[i]=checked((ushort)indices[i]);
            return new DistrictUpload(pos,normal,color,indices,uv,narrow:compact);
        }
        public void Upload(Mesh mesh){
            if(!CityRendering.Reference&&pos.Count>0){
                // One buffer upload per stream, no Unity channel repacking.
                mesh.Clear(false);
                PrepareDistrict().Write(mesh);
                return;
            }
            mesh.Clear();
            if(pos.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pos);mesh.SetNormals(normal);mesh.SetUVs(0,uv);
            mesh.SetColors(color);mesh.SetTriangles(indices,0,true);
        }
        static Vector3 Dir(float a)=>new Vector3(Cos(a),0,Sin(a));
        // The same branch rings and leaf angles recur across thousands of
        // trees. Their local directions are immutable across district jobs.
        static Vector3[] Ring(int sides){
            var ring=new Vector3[sides];
            for(int i=1;i<=sides;i++)ring[i-1]=Dir(i*2*PI/sides);
            return ring;
        }
        static readonly Vector3[][] rings={Ring(3),Ring(4),Ring(5),Ring(6),Ring(7)};
        static readonly Vector3[] twists={Dir(1.07f),Dir(-.93f),Dir(.18f)};
        static readonly Vector3[] fans=Fans();
        static Vector3[] Fans(){
            var values=new Vector3[31*7];
            for(int seed=0;seed<31;seed++)for(int i=0;i<7;i++)
                values[seed*7+i]=Dir(i*2.39996f+seed*.17f);
            return values;
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,Color32 foot,Color32 top,
            float x0=0,float x1=1,float y=1,float leaf=1)
        {
            int k=pos.Count;
            pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
            for(int i=0;i<4;i++)normal.Add(n);
            uv.Add(new Vector3(x0,0,leaf));uv.Add(new Vector3(x1,0,leaf));
            uv.Add(new Vector3(x1,y,leaf));uv.Add(new Vector3(x0,y,leaf));
            color.Add(foot);color.Add(foot);color.Add(top);color.Add(top);
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            indices.Add(k);indices.Add(k+2);indices.Add(k+3);
        }
        internal void Wood(Vector3 a,Vector3 b,float r,float end,int sides){
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Vector3.forward);
            if(x.sqrMagnitude<.01f)x=Vector3.Cross(axis,Vector3.right);
            x.Normalize();var z=Vector3.Cross(axis,x);
            var ring=sides>=3&&sides<=7?rings[sides-3]:Ring(sides);
            var height=Clamp((b-a).magnitude/(12*r),.4f,3);
            var last=x;
            var lower=a+r*last;var upper=b+end*last;
            for(int i=1;i<=sides;i++){
                var d=ring[i-1];
                var next=x*d.x+z*d.z;
                var nextLower=a+r*next;var nextUpper=b+end*next;
                Quad(lower,nextLower,nextUpper,upper,(last+next).normalized,
                     C(0xa89077),C(0xf2debc),(i-1f)/sides,i/(float)sides,height,0);
                last=next;lower=nextLower;upper=nextUpper;
            }
        }
        // Two bent strips per frond, with the same cutout in the shadow pass.
        internal void Frond(Vector3 root,Vector3 bend,Vector3 tip,Vector3 side,Color32 tint){
            int k=pos.Count;
            var dir=(tip-root).normalized;
            for(int i=0;i<3;i++){
                var point=i==0?root:i==1?bend:tip;
                var edge=side*(i==0?.42f:i==1?1f:.33f);
                var n=(Vector3.up+dir*(i-1)*.54f).normalized;
                pos.Add(point-edge);pos.Add(point+edge);
                normal.Add(n);normal.Add(n);
                uv.Add(new Vector3(-1,i*.5f,5));uv.Add(new Vector3(1,i*.5f,5));
                var tone=i==0?C(0x294e36):i==1?tint:Color32.Lerp(tint,C(0xc5c66a),.48f);
                color.Add(tone);color.Add(tone);
                if(i==0)continue;
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                indices.Add(k+2);indices.Add(k+1);indices.Add(k+3);
                k+=2;
            }
        }
        void Spray(Vector3 root,Vector3 tip,Vector3 side,Vector3 normal,Color32 tint,bool evergreen=false){
            Quad(root-side,root+side,tip+side,tip-side,normal,Color32.Lerp(tint,C(0x293b31),.59f),tint,leaf:evergreen?1.25f:1);
        }
        public void Tree(Vector3 p,float h,uint seed,PlantingSite site){
            capture?.Add(new Placement{p=p,size=Vector3.up*h,seed=seed,site=site});
            int roll=(int)((seed>>8)%100);
            bool pruned=site==PlantingSite.Pollard;
            bool street=pruned||site==PlantingSite.Avenue;
            bool fir=!street&&roll<(site==PlantingSite.Ridge?75:site==PlantingSite.Woodland?19:9);
            bool weeping=!fir&&!street&&roll>=14&&roll<23;
            bool spreading=!fir&&roll>=53&&roll<66;
            bool narrow=roll>=79 && roll<(street?96:90);
            // Stable growth and asymmetry across every foliage LOD. Preserve
            // street trunk clearance and the placement used by the simulation.
            float maturity=.91f+((seed>>12)%19)*.012f;
            h*=maturity;
            float w=h*(fir?.283f:narrow?.219f:weeping?.361f:spreading?.424f:street?.362f:.398f);
            // City street trees have a raised crown over shopfronts. Keep
            // the measured trunk position and avoid stretching juvenile stems.
            float clear=pruned?Min(h*.54f,4.65f):2.06f;
            if(pruned)w*=.8f;
            float baseY=pruned?Clamp((clear+.83f)/h,.43f,.66f):street?Max(.39f,2.21f/h):fir?.107f:.266f;
            var up=Vector3.up;
            float phase=(seed%359)*Deg2Rad;
            var bend=Dir(phase)*w*(.09f+.013f*((seed>>11)%12));
            var fork=p+up*h*baseY+bend*.37f;
            var leader=p+up*h*.82f+bend;
            var tint=Color32.Lerp(C(0x82ad92),C(0xd3cd80),((seed>>19)%17)/16f);
            if(narrow)tint=Color32.Lerp(tint,C(0x97b49e),.52f);
            if(fir)tint=C(0x629b91);
            if(weeping)tint=Color32.Lerp(tint,C(0xaec173),.69f);
            if(spreading)tint=Color32.Lerp(tint,C(0x6da485),.53f);
            if(roll>=96)tint=C(0xc47d52);
            if(!fir&&roll>=66&&roll<79)tint=Color32.Lerp(tint,C(0xb2c7bd),.66f);
            if(street&&roll<13)tint=C(0x739287);
            if(Lod==2){
                Wood(p,leader,h*.032f,h*.009f,3);
                for(int i=0;i<3;i++){
                    var side=Dir(phase+i*PI/3)*w*1.21f;
                    Spray(fork-up*h*.069f,p+up*h*1.055f+bend,side,up,tint,fir);
                }
            }else{
                bool near=Lod==0;
                var knee=Vector3.Lerp(p,fork,.41f)-bend*.11f;
                if(near&&(street||site==PlantingSite.Garden)){
                    // A buttressed root collar with the tips disappearing into the soil.
                    var collar=Vector3.Lerp(p,knee,.26f);
                    Wood(p,collar,h*.049f,h*.03f,7);
                    Wood(collar,knee,h*.03f,h*.025f,7);
                    for(int j=0;j<5;j++){
                        var root=Dir(phase+j*1.257f)*Min(.65f,h*(.067f+.01f*((seed>>(j*3))&3)));
                        Wood(collar,p+root-up*.022f,h*.017f,h*.004f,4);
                    }
                }else Wood(p,knee,h*.037f,h*.025f,near?7:4);
                Wood(knee,fork,h*.025f,h*.019f,near?7:4);
                Wood(fork,leader,h*.02f,h*.005f,near?5:3);
                // Preserve the tree footprint while filling gaps between the boughs.
                int limbs=near?12:6;
                for(int j=0;j<limbs;j++){
                    uint s=Hash(seed+73u*(uint)(j+1));
                    float t=(j+.22f)/limbs;
                    float a=phase+j*2.39996f+(s%23)*.014f;
                    var radial=Dir(a);var tangent=Dir(a+PI*.5f);
                    var basePoint=Vector3.Lerp(fork,leader,t*.94f);
                    float span=w*(fir?1-.74f*t:1-.56f*t*t)*(.72f+((s>>5)%23)*.023f);
                    var joint=basePoint+radial*span*.32f+up*h*(fir?.007f:.073f);
                    var end=basePoint+radial*span*.805f+up*h*(fir?-.033f:spreading?.081f:.134f);
                    if(near){
                        Wood(basePoint,joint,h*.012f,h*.007f,4);
                        Wood(joint,end,h*.007f,h*.002f,3);
                        Wood(joint,end+tangent*span*.33f+up*h*.052f,h*.005f,h*.001f,3);
                    }else Wood(basePoint,end,h*.011f,h*.002f,3);
                    // Bake inner-canopy occlusion and sun-exposed tips into the
                    // existing color stream. Each branch keeps its tint at both LODs.
                    var tone=Color32.Lerp(C(0x354936),tint,.51f+.35f*t+((s>>13)%15)*.012f);
                    // Small, drooping clusters break the large regular fans at
                    // eye height. Keep the lower edge above a walker's head.
                    if(near&&!fir&&j<9&&(street||site==PlantingSite.Garden)){
                        float drop=Min(end.y-p.y-(street?clear+.02f:.54f),span*(weeping?.83f:.32f));
                        var tip=end+radial*(span*.23f)-up*Max(0,drop);
                        Wood(end,tip,h*.003f,h*.0009f,3);
                        Spray(end,tip,tangent*span*.24f,(radial+up*.3f).normalized,tone);
                        Spray(end,tip+tangent*span*.38f,radial*span*.21f,(tangent+up*.6f).normalized,tint);
                    }
                    float size=near?.65f:.88f;
                    int first=(int)(s%31)*7;
                    for(int i=0;i<(near?7:4);i++){
                        var fan=fans[first+i];
                        var outward=radial*.62f+tangent*fan.x*.85f+up*(fan.z*.69f+(fir?-.05f:.223f));
                        var axis=outward.normalized;
                        var side=Vector3.Cross(axis,up).normalized;
                        var face=Vector3.Cross(side,axis);
                        var twist=twists[i%3];
                        side=side*twist.x+face*twist.z;
                        var root=Vector3.Lerp(joint,end,i%2==0?.19f:.54f);
                        var target=root+axis*span*(size*1.45f)+up*(fir?0:h*.041f);
                        if(weeping){
                            root=Vector3.Lerp(root,end,.49f);
                            target=Vector3.Lerp(target,end,.52f)-up*h*(.085f+.023f*i);
                            target.y=Max(target.y,p.y+h*.088f);
                        }
                        // Vary spray width and growth tips within the original crown.
                        // The same seed supplies both levels of detail.
                        float vigor=((s>>(i*3))&7)/7f;
                        var shoot=Color32.Lerp(tone,C(0xd7df95),vigor*(.08f+.18f*t));
                        var wing=side*span*size*(.72f+.29f*vigor);
                        var normal=(outward+up*(.38f+.44f*vigor)).normalized;
                        if(street){
                            // Clip the lowest fringe above the sidewalk, including
                            // the vertical component of the twisted leaf card.
                            float floor=p.y+clear+Abs(wing.y);
                            root.y=Max(root.y,floor);target.y=Max(target.y,floor);
                        }
                        if(near&&(street||site==PlantingSite.Garden)&&span>1.24f&&i%2==0){
                            // A shorter inner shoot and two finer forked tips
                            // keep individual leaf sizes down on large trees.
                            var delta=target-root;
                            var branch=root+delta*.33f;
                            Spray(root,root+delta*.68f,wing*.66f,normal,tone,fir);
                            Spray(branch,target-wing*.39f,wing*.57f,normal,shoot,fir);
                            Spray(branch,root+delta*(.77f+.17f*vigor)+wing*.46f,wing*.52f,
                                (normal+side*.34f).normalized,tone,fir);
                        }else Spray(root,target,wing,normal,shoot,fir);
                    }
                }
                for(int j=0;j<(near?7:4);j++){
                    var d=Dir(phase+j*2.39996f);
                    Spray(leader-up*h*.09f,p+bend+up*h*1.026f+d*w*.43f,
                        Vector3.Cross(d,up)*w*.454f,(d+up*1.4f).normalized,tint,fir);
                }
            }
        }

        public int Lod;
        public void Lawn(Geo g,Vector3 center,float width,float depth,Color32 tint){
            if(capture!=null)Record(1,g,center,new Vector3(width,0,depth),0,tint);
            Vector3 x=Vector3.right*(width*.5f),z=Vector3.forward*(depth*.5f);
            Vector3 a=g.WorldPoint(center-x-z),b=g.WorldPoint(center+x-z);
            Vector3 c=g.WorldPoint(center+x+z),d=g.WorldPoint(center-x+z);
            Quad(a,b,c,d,Vector3.up,tint,tint,0,1,1,3);
        }

        public void Shrub(Geo g,Vector3 p,Vector3 size,uint seed){
            if(capture!=null)Record(2,g,p,size,seed);
            var root=g.WorldPoint(p-Vector3.up*size.y*.91f);
            var up=Vector3.up*(size.y*2.18f*g.scale.y);
            var tint=Color32.Lerp(C(0x7aa885),C(0xe5d97a),(seed%13)/12f);
            int count=Lod==0?5:Lod==1?3:2;
            for(int j=0;j<count;j++){
                var dir=Dir((seed%300)*.021f+j*2.39996f);
                var side=Vector3.Cross(dir,Vector3.up);
                var spread=Vector3.Scale(dir,size);
                var mid=root+spread*.08f;
                var end=root+up*(j==0?1.1f:.81f+j%3*.075f)+spread*(j==0?.04f:.84f);
                Spray(mid,end,Vector3.Scale(side,size)*.98f,(dir+Vector3.up).normalized,tint);
            }
        }

        public void Row(Geo g,Vector3 p,float w,float h,float d,uint seed){
            if(capture!=null)Record(3,g,p,new Vector3(w,h,d),seed);
            var mid=g.WorldPoint(p);
            var along=g.WorldPoint(p+(w>d?Vector3.right*w:Vector3.forward*d))-mid;
            Row(mid,along,h,Min(w,d),seed);
        }
        internal void Row(Vector3 mid,Vector3 along,float h,float width,uint seed){
            var side=Vector3.Cross(along.normalized,Vector3.up)*width*.5f;
            var up=Vector3.up*h;
            int n=Lod==0?CeilToInt(along.magnitude/1.62f):1;
            var light=Color32.Lerp(C(0xb2d798),C(0xeef7ac),seed%9*.125f);
            var dark=C(0x526c55);
            Vector3 a=default,b=default,c=default,e=default;
            for(int j=0;j<=n;j++){
                uint r=Hash(seed+(uint)j);
                var pt=mid+along*(j/(float)n-.5f);
                var high=pt+up*(.94f+r%13*.008f);
                var l=pt-side*.9f;
                var t=high-side*.85f;
                var u=high+side*.85f;
                var v=pt+side*.9f;
                if(j==0||j==n)
                    Quad(l,v,u,t,along.normalized*(j==0?-1:1),dark,light,0,side.magnitude*2,h,2);
                if(j>0){
                    float dx=along.magnitude/n;
                    Quad(a,l,t,b,-side.normalized,dark,light,(j-1)*dx,j*dx,h,2);
                    Quad(e,v,u,c,side.normalized,dark,light,(j-1)*dx,j*dx,h,2);
                    Quad(b,t,u,c,Vector3.up,light,light,(j-1)*dx,j*dx,side.magnitude*1.7f,2);
                    if(Lod==0){
                        // Short sprays soften the clipped upper edges without adding solid layers.
                        int tips=CeilToInt(dx/.49f);
                        for(int k=0;k<tips;k++){
                            float f=(k+.5f)/tips,sign=(k+j)%2==0?1:-1;
                            var top=Vector3.Lerp((b+c)*.5f,high,f);
                            Spray(top+side*sign*.54f-up*.32f,top+side*sign*1.02f+up*(.12f+(Hash(r+(uint)k)%9)*.013f),
                                along.normalized*.24f,(side.normalized*sign+Vector3.up).normalized,light);
                        }
                    }
                }
                a=l;b=t;c=u;e=v;
            }
        }
        public void Grass(Geo g,Vector3 p,float h,uint seed){
            if(capture!=null)Record(4,g,p,Vector3.up*h,seed);
            if(Lod==2)return;
            var root=g.WorldPoint(p);
            int n=Lod==0?10:4;
            for(int i=0;i<n;i++){
                var d=Dir(i*2.39996f+seed%29);
                var x=Vector3.Cross(d,Vector3.up)*(.055f*h);
                var a=root+d*h*.16f;
                var tip=root+(Vector3.up*(.63f+.046f*i)+d*(.31f+.13f*(i%4)))*h;
                if(i<3&&Lod==0&&(seed%7)==1){
                    // Small radial wildflower heads share the grass batch.
                    Color32 petal=(seed&8)==0?C(0xffe6a1):C(0xd5b8ed);
                    int j=pos.Count;
                    for(int l=0;l<5;l++){
                        var direction=Dir(1.256637f*l);
                        var side=Vector3.Cross(direction,Vector3.up)*.027f;
                        var edge=tip+direction*.063f+Vector3.up*.017f;
                        pos.Add(tip);pos.Add(edge+side);pos.Add(edge-side);
                        color.Add(C(0xd49837));color.Add(petal);color.Add(petal);
                    }
                    for(int l=0;l<15;l++){normal.Add(Vector3.up);uv.Add(new Vector3(0,1,4));indices.Add(j+l);}
                }
                var k=pos.Count;
                pos.Add(a-x);pos.Add(a+x);pos.Add(tip);
                color.Add(C(0x344e27));color.Add(C(0x506132));color.Add(i%2==0?C(0xb9c97a):C(0x8da650));
                for(int j=0;j<3;j++){
                    uv.Add(new Vector3(0,j==2?1:0,4));normal.Add((d+Vector3.up).normalized);indices.Add(k+j);
                }
            }
        }
    }
}
