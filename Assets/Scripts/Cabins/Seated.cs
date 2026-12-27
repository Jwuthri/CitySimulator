using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class CabinView
    {
        static readonly float[] Height={1,.983f,.965f,1.033f,1.008f,.98f,.735f,.946f};
        static float Hip(int k)=>.444f+.077f*Height[k];
        static float Throat(int k)=>Hip(k)+.511f*Height[k];

        // Retain the exact outdoor face, clothing, accessories and footwear.
        // Bend the ring joints of the rest pose once per outfit. The neck
        // pivot stays independent so every passenger can look around.
        void BakePerson(int k)
        {
            g.Clear();
            StreetPeople.Build(g,k,StreetPeople.Standing);
            Mesh body=bodies[k]=g.Bake();
            var points=body.vertices;
            var tris=body.triangles;
            float h=Height[k],hip=Hip(k),waist=.866f*h;
            // Each arm has seven hexagonal spans and two two-quad caps.
            // Locate the hands by their unique rest height after the shoes.
            int arm=0;
            for(int i=0;i<points.Length;i++)
                if(Abs(points[i].y-.624f*h)<.0001f&&Abs(points[i].x)>.13f){arm=i;break;}
            armStart[k]=arm;
            int face=arm+2*(7*24+16);
            int legEnd=2*(160+(k<3||k==4||k==6?4:0));
            for(int i=0;i<points.Length;i++){
                Vector3 p=points[i];
                if(i>=face){
                    p.y-=waist+.511f*h;
                }else if(i<legEnd){
                    // Rigid shoe, angled shin, level thigh and folded hip.
                    float u=p.y/h;
                    if(u<.30f){
                        p.z+=h*.318f;
                        p.y+=.46f*(1-h);
                    }else{
                        float t=InverseLerp(.4855f,.866f,u);
                        float depth=p.z-(1-t)*.04f;
                        p.y=hip-.006f-depth*.8f;
                        p.z=(1-t)*.38f*h+depth*(u<.5f?.47f:.12f);
                    }
                }else if(i>=arm){
                    float t=Max(0,1.001f-p.y/h);
                    float bend=Clamp01(t*12);
                    p.y+=hip-waist;
                    p.y+=bend*(t*h*.9f+p.z*.76f);
                    p.z+=.063f+t*h*.82f;
                    p.x*=.91f-.34f*Clamp01(t/.32f);
                }else{
                    p.y+=hip-waist;
                    if(p.z<-.16f)p.z=-.16f+(p.z+.16f)*.23f;
                }
                points[i]=p;
            }
            int cut=System.Array.FindIndex(tris,index=>index>=face);
            var head=heads[k]=new Mesh{name="Passenger head"};
            body.name="Seated outfit";
            body.vertices=points;
            body.SetTriangles(tris,0,cut,0);
            head.vertices=points;
            head.colors32=body.colors32;
            head.SetTriangles(tris,cut,tris.Length-cut,0);
            Illuminate(body,true);Illuminate(head,true);
        }

        // The studio shader's key comes from -Z. Reflect its direction for
        // faces looking forward and soften the hard overhead shadows.
        static void Illuminate(Mesh mesh,bool person)
        {
            mesh.RecalculateNormals();
            var normals=mesh.normals;
            for(int j=0;j<normals.Length;j++){
                var n=normals[j];
                if(person)n.z=-n.z;
                n.y=n.y*.73f+(person?.38f:.30f);
                normals[j]=n;
            }
            mesh.normals=normals;
            mesh.RecalculateBounds();
        }
    }
}
