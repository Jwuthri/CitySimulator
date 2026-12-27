using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class RailNetwork
    {
        // A single camera-facing mesh holds the complete city-scale diagram.
        // The same geographic points drive it and the close-up track model.
        // Keeping the line weight in display units prevents stations from
        // shrinking below pixel size when fitting a long line.
        public float MapDistance;
        public int SelectedStation;
        Mesh diagram;
        Material diagramInk;
        readonly List<Vector3> displayPath=new List<Vector3>(512);
        readonly Geo diagramArt=new Geo();

        void Overview(Camera camera,int selected,int hover)
        {
            if(diagram==null)
            {
                diagram=new Mesh{name="Rail network diagram"};
                diagram.MarkDynamic();
                diagramInk=new Material(overlay){renderQueue=3048};
                diagramInk.SetFloat("_Through",1);
            }
            const float half=500;
            float sx=half*camera.aspect;
            Matrix4x4 clip=camera.projectionMatrix*camera.worldToCameraMatrix;
            bool Project(Vector3 p,out Vector3 screen)
            {
                Vector4 q=clip*new Vector4(p.x,p.y,p.z,1);
                if(q.w<1){screen=default;return false;}
                screen=new Vector3(sx*q.x/q.w,0,half*q.y/q.w);
                return true;
            }
            Geo g=diagramArt;
            g.Clear();
            for(int pass=0;pass<=Modes;pass++)
            {
                int i=pass==Modes?selected:selected/Modes*Modes+pass;
                if(i==selected && pass!=Modes)continue;
                var l=Lines[i];
                if(l.stops.Length==0)continue;
                bool primary=i==selected;
                Vector3 lift=Vector3.up*(i<Modes?.5f:DeckHeight);
                if(!l.Broken && l.stops.Length>=2)
                {
                    var points=paths[i].nodes;
                    displayPath.Clear();
                    for(int k=0;k<points.Count;k++)
                    {
                        if(!Project(points[k]+lift,out var u))
                        {
                            DiagramStroke(g,i,primary);displayPath.Clear();continue;
                        }
                        if(displayPath.Count>0)
                        {
                            float distance=(displayPath[displayPath.Count-1]-u).sqrMagnitude;
                            if(distance<.001f || k+1<points.Count && distance<13)continue;
                        }
                        displayPath.Add(u);
                    }
                    DiagramStroke(g,i,primary);
                }
                float radius=primary?10.8f:7.2f;
                for(int k=0;k<l.stops.Length;k++)
                {
                    if(!Project(Station(i,k)+lift,out var p))continue;
                    if(Abs(p.x)>sx+23 || Abs(p.z)>half+23)continue;
                    if(primary && k==SelectedStation)
                    {
                        Disk(g,p,18.5f,C(0xffffff,230));
                        Disk(g,p,15.3f,Color(i));
                    }
                    Disk(g,p,radius,Opaque(0x0c2333));
                    Disk(g,p,radius*.76f,Opaque(0xffffff));
                    Disk(g,p,radius*.46f,l.Broken?Opaque(0xe05252):Color(i));
                }
            }
            if((uint)hover<Grid.Count && Suitable(hover))
            {
                Vector3 lift=Vector3.up*(selected<Modes?.5f:DeckHeight);
                string error=Check(selected,hover,out _);
                bool remove=IsStation(selected,hover);
                int n=Lines[selected].stops.Length;
                if(error==null && !remove && n>0)
                {
                    displayPath.Clear();
                    for(int k=trial.nodeAtStop[n-1];k<trial.nodes.Count;k++)
                    {
                        if(!Project(trial.nodes[k]+lift,out var u))continue;
                        if(displayPath.Count>0 && (displayPath[displayPath.Count-1]-u).sqrMagnitude<9)continue;
                        displayPath.Add(u);
                    }
                    DiagramStroke(g,selected,false);
                }
                if(Project(Point(hover)+lift,out var p))
                {
                    Disk(g,p,11,Opaque(0x0d253a));
                    Disk(g,p,8,Opaque(error!=null || remove?0xfe6d61:0x64ebaa));
                    Disk(g,p,4,Opaque(0xffffff));
                }
            }
            if(g.Count==0)return;
            g.Write(diagram);
            const float depth=6;
            float scale=depth*Tan(camera.fieldOfView*Deg2Rad*.5f)/half;
            Transform t=camera.transform;
            var pose=Matrix4x4.TRS(t.position+t.forward*depth,t.rotation*Quaternion.Euler(-90,0,0),Vector3.one*scale);
            Graphics.DrawMesh(diagram,pose,diagramInk,0,camera,0,null,ShadowCastingMode.Off,false);
        }

        void DiagramStroke(Geo g,int i,bool primary)
        {
            if(displayPath.Count<2)return;
            byte opacity=primary?(byte)255:(byte)187;
            for(int layer=0;layer<2;layer++)
            {
                float width=(primary?6.4f:4.1f)*(layer==0?1:.67f);
                Color32 ink=layer==0?C(0x0a2336,opacity):Color(i,opacity);
                Vector3 previous=Side((displayPath[1]-displayPath[0]).normalized);
                for(int j=1;j<displayPath.Count;j++)
                {
                    Vector3 a=displayPath[j-1],b=displayPath[j];
                    Vector3 right=Side((b-a).normalized);
                    Vector3 next=j+1==displayPath.Count?right:
                        (right+Side((displayPath[j+1]-b).normalized)).normalized;
                    next/=Max(.66f,Vector3.Dot(next,right));
                    Strip(g,a,b,previous,next,-width,width,ink);
                    previous=next;
                }
            }
        }
    }
}
