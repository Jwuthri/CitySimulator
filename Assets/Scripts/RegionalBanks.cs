using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Geo;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class HarborView
    {
        void MappedTerrain(RealRegion data)
        {
            var bank=banks=new RegionalBanks(data,coast,wetCells,urbanSurfaces!=null){earth=earth};
            water.EnableKeyword("MAPPED_WATER");
            water.SetTexture("_Coast",coast);
            const int step=128;
            for(int z=0;z<RegionalBanks.Width-1;z+=step)
            for(int x=0;x<RegionalBanks.Width-1;x+=step)
            {
                Mesh ground=bank.Patch(x,z,step);
                if(!ground)continue;
                statics.Add(ground);
                landPatches[new Vector2Int(x/step,z/step)]=ground;
                Materialize(ground,urbanSurfaces?urbanSurfaces:material,"River district").GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        // The imported field has one sample every four metres. Smooth the signed
        // distances in two short passes. Both the water material and the geometry
        // use the result. The original data and buildable land stay untouched.
        sealed class RegionalBanks
        {
            internal const int Width=N*4;
            const int BlockSize=8, PaletteSize=Width/BlockSize+1;
            const float Top=-.035f;
            readonly RealRegion region;
            readonly short[] field=new short[Width*Width];
            readonly Color32[] stone=new Color32[PaletteSize*PaletteSize];
            readonly Geo g=new Geo();
            readonly Vector3[] corners=new Vector3[4], polygon=new Vector3[5];
            readonly int[] distance=new int[4];

            public RegionalBanks(RealRegion data,Texture2D coast,int[] wet,bool paved)
            {
                region=data;
                const int w=Width;
                byte[] source=data.CoastField;
                var horizontal=new short[field.Length];
                var depth=new byte[field.Length];
                Parallel.For(0,w,z=>{
                    int lo=z*w,hi=lo+w-1;
                    for(int i=lo;i<=hi;i++)
                    {
                        int a=source[Max(lo,i-2)]+source[Min(hi,i+2)];
                        int b=source[Max(lo,i-1)]+source[Min(hi,i+1)];
                        horizontal[i]=(short)(a+4*b+6*source[i]-128*16);
                    }
                });
                Parallel.For(0,w,z=>{
                    int a=Max(0,z-2)*w,b=Max(0,z-1)*w,c=Min(w-1,z+1)*w,d=Min(w-1,z+2)*w;
                    for(int x=0;x<w;x++)
                    {
                        int i=x+z*w;
                        // 1024 units per sample. The small subpixel bias keeps
                        // the line off exact grid corners and avoids degenerate faces.
                        int v=horizontal[x+a]+4*horizontal[x+b]+6*horizontal[i]+4*horizontal[x+c]+horizontal[x+d]+63;
                        field[i]=(short)v;
                        depth[i]=(byte)Clamp(32-((v*18+512)>>10),0,255);
                    }
                });
                // Each sample lies at (4*x-6, 4*z-6) metres. Map that
                // position to the same padded tile grid as ScenarioTerrain.
                // Accumulate after the parallel filter to avoid shared writes.
                for(int z=0;z<w;z++){
                    int row=((z+126)/4+1)*WaterStride;
                    for(int x=0;x<w;x++)if(field[z*w+x]<=0)
                        wet[row+(x+126)/4+1]=1;
                }
                coast.SetPixelData(depth,0);
                coast.Apply(false,true);
                Color32 light=C(data.world==11?0xdfb981:0xd7c2ae);
                for(int z=0;z<PaletteSize;z++)for(int x=0;x<PaletteSize;x++)
                {
                    float noise=PerlinNoise(x*.26f,z*.26f)*.81f+PerlinNoise(x*2.8f,z*2.8f)*.19f;
                    var baseStone=Color32.Lerp(C(0xa69e96),light,noise);
                    // Tag the paved field only, leaving quay walls untouched.
                    if(paved)baseStone.a=4;
                    stone[x+z*PaletteSize]=baseStone;
                }
            }

            // Inland ponds have their own water elevation. Use the same
            // signed shoreline as the quay, with a little overlap under land.
            internal void Inland(Geo sea){
                if(region.grade==null)return;
                Vector3 At(int x,int z){
                    var p=Point(x,z);
                    p.y=SeaLevel+CityGrade.Sample(region.grade,p);
                    return p;
                }
                sea.origin=default;
                for(int z=0;z<Width-1;z+=2)for(int x=0;x<Width-1;x+=2){
                    int u=Min(x+2,Width-1),v=Min(z+2,Width-1);
                    if(field[x+z*Width]>0&&field[u+z*Width]>0&&field[x+v*Width]>0&&field[u+v*Width]>0&&field[x+1+(z+1)*Width]>0)continue;
                    var a=At(x,z);var b=At(x,v);var c=At(u,v);var d=At(u,z);
                    if(Max(Max(a.y,b.y),Max(c.y,d.y))<=SeaLevel+.015f)continue;
                    sea.Quad(a,b,c,d,C(0xffffff));
                }
            }

            internal EarthField earth;
            // Share vertices across the 32 m batching cells. A single broad
            // pavement quad can otherwise bridge over an entire valley street.
            readonly int[] grid=new int[129*129];
            int startX,startZ;
            int Corner(int x,int z){
                int slot=(z-startZ)*129+x-startX;
                if(grid[slot]==0){
                    var p=Point(x,z);
                    grid[slot]=1+g.PavingPoint(p,Tint(p));
                }
                return grid[slot]-1;
            }
            public Mesh Patch(int x0,int z0,int size,Mesh previous=null)
            {
                g.Clear();startX=x0;startZ=z0;System.Array.Clear(grid,0,grid.Length);
                int endX=Min(Width-1,x0+size),endZ=Min(Width-1,z0+size);
                for(int z=z0;z<endZ;z+=BlockSize)
                for(int x=x0;x<endX;x+=BlockSize)
                {
                    int right=Min(x+BlockSize,endX),top=Min(z+BlockSize,endZ);
                    bool dry=field[x+z*Width]>0,mixed=false;
                    for(int j=z;j<=top&&!mixed;j++)for(int i=x;i<=right;i++)
                    {
                        if((field[i+j*Width]>0)==dry)continue;
                        mixed=true;
                        break;
                    }
                    if(!mixed)
                    {
                        if(dry)Pavement(x,z,right,top);
                        continue;
                    }
                    for(int j=z;j<top;j++)
                    {
                        int run=-1;
                        for(int i=x;i<right;i++)
                        {
                            int p=i+j*Width;
                            int a=field[p],b=field[p+Width],c=field[p+Width+1],d=field[p+1];
                            if(a>0&&b>0&&c>0&&d>0){if(run<0)run=i;continue;}
                            if(run>=0){Pavement(run,j,i,j+1);run=-1;}
                            if(a>0||b>0||c>0||d>0)Contour(i,j,a,b,c,d);
                        }
                        if(run>=0)Pavement(run,j,right,j+1);
                    }
                }
                if(g.Count==0)return null;
                var mesh=previous?previous:g.Bake();
                if(previous)g.Write(mesh);
                if(region.grade!=null){
                    var b=mesh.bounds;b.Expand(new Vector3(0,1050,0));mesh.bounds=b;
                }
                if(previous)return mesh;
                mesh.name="Mapped banks";
                mesh.UploadMeshData(false);
                return mesh;
            }

            static Vector3 Point(int x,int z)=>new Vector3(x*4-6,Top,z*4-6);

            Color32 Tint(Vector3 p)
            {
                float u=(p.x+6)/32,v=(p.z+6)/32;
                int i=(int)u+(int)v*PaletteSize;
                u-=(int)u;
                v-=(int)v;
                if(u==0&&v==0)return stone[i];
                return Color32.Lerp(Color32.Lerp(stone[i],stone[i+1],u),
                    Color32.Lerp(stone[i+PaletteSize],stone[i+PaletteSize+1],u),v);
            }
            void Pavement(int x,int z,int right,int top)
            {
                var a=Point(x,z);var b=Point(x,top);var c=Point(right,top);var d=Point(right,z);
                bool cut=region.AtCut((a+c)*.5f);
                if(cut||earth.grades.Count>0){
                    bool edit=cut;
                    for(int j=z/4;j<=top/4&&!edit;j++)
                    for(int i=x/4;i<=right/4;i++)if(earth.grades.ContainsKey(Index(i,j))){edit=true;break;}
                    if(edit){
                        Vector3 At(int u,int v){
                            float px=u*2-6,pz=v*2-6;
                            return new Vector3(px,Top+earth.Offset(px/16,pz/16),pz);
                        }
                        for(int j=z*2;j<top*2;j++)for(int i=x*2;i<right*2;i++){
                            var p=At(i,j);var q=At(i,j+1);var r=At(i+1,j+1);var s=At(i+1,j);
                            g.Tri(p,q,r,Tint(p),Tint(q),Tint(r));
                            g.Tri(p,r,s,Tint(p),Tint(r),Tint(s));
                        }
                        return;
                    }
                }
                if(region.grade!=null){
                    for(int j=z;j<top;j+=2)for(int i=x;i<right;i+=2){
                        int u=Min(i+2,right),v=Min(j+2,top);
                        g.PavingFace(Corner(i,j),Corner(i,v),Corner(u,v),Corner(u,j));
                    }
                    return;
                }
                Color32 ca=Tint(a),cb=Tint(b),cc=Tint(c),cd=Tint(d);
                g.Tri(a,b,c,ca,cb,cc);
                g.Tri(a,c,d,ca,cc,cd);
            }

            Vector3 Crossing(int a,int b)
            {
                // Interpolate from land every time, so abutting cells share the
                // identical floating-point position even along patch borders.
                return Vector3.LerpUnclamped(corners[a],corners[b],distance[a]/(float)(distance[a]-distance[b]));
            }

            // Clip the horizontal pavement against the contour. A diagonal pair
            // of land corners produces two separate dry triangles. No sloping
            // ground triangles are left underneath the flat river surface.
            void Contour(int x,int z,int a,int b,int c,int d)
            {
                corners[0]=Point(x,z);corners[1]=Point(x,z+1);
                corners[2]=Point(x+1,z+1);corners[3]=Point(x+1,z);
                distance[0]=a;distance[1]=b;distance[2]=c;distance[3]=d;
                for(int i=0;i<4;i++)
                {
                    int previous=(i+3)%4;
                    if(distance[i]<=0||distance[previous]>0)continue;
                    polygon[0]=Crossing(i,previous);
                    int count=1,j=i;
                    while(distance[j]>0)
                    {
                        polygon[count++]=corners[j];
                        j=(j+1)%4;
                    }
                    polygon[count]=Crossing((j+3)%4,j);
                    Color32 first=Tint(polygon[0]);
                    for(int k=2;k<=count;k++)
                        g.Tri(polygon[0],polygon[k-1],polygon[k],first,Tint(polygon[k-1]),Tint(polygon[k]));
                    Quay(polygon[count],polygon[0]);
                }
            }

            void Quay(Vector3 a,Vector3 b)
            {
                var u=a-Vector3.up*.2f;var v=b-Vector3.up*.2f;
                var bottomA=new Vector3(a.x,SeaLevel-.24f,a.z);
                var bottomB=new Vector3(b.x,SeaLevel-.24f,b.z);
                Color32 baseStone=C(0x666f66),wall=C(0xb4ae9f);
                g.Quad(a,u,v,b,C(0xd6d0c0));
                g.Tri(u,bottomA,bottomB,wall,baseStone,baseStone);
                g.Tri(u,bottomB,v,wall,baseStone,wall);
            }
        }
    }
}
