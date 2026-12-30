using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    public sealed partial class Mayor
    {
        CabinView roomStudio;
        static bool CanViewRoom(Citizen c,float hour)
        {
            if(c.CurrentOuting(hour).Valid||c.Trip(hour,out _,out _,out _))return false;
            int place=c.Destination(hour);
            if(place!=c.Home&&place!=c.Work&&place!=c.School)return false;
            string action=c.Activity(hour);
            return action!="Walking upstairs"&&action!="Walking downstairs";
        }

        bool UpdateRoom(bool requested,float orbitDelta=0)
        {
            if(!requested||panel!=Panel.Person||!sim.TryCitizen(personId,out var c)||!CanViewRoom(c,localTime)){
                roomStudio?.Hide();
                return false;
            }
            roomStudio??=new CabinView();
            roomStudio.peopleLibrary=view.streetLibrary;
            roomStudio.ShowRoom(c,localTime,orbitDelta,quick);
            return true;
        }
        void DrawRoom(){if(Event.current.type==EventType.Repaint)roomStudio?.Draw();}
        void DisposeRoom(){roomStudio?.Dispose();roomStudio=null;}
    }

    internal sealed partial class CabinView
    {
        enum Scene { Reading, Sleep, Breakfast, Dinner, Homework, School, JobSearch, Office, Cafe, Workshop }
        Scene scene;
        readonly int[] armStart=new int[8];
        MeshRenderer resident,gaze,hand,spoon;
        MeshFilter roomFigure;
        Mesh roomBody,forearm,cutlery;
        int lightBand=-1;
        float nextRender,deskHeight;
        Vector3 elbow;
        Color32 accent;
        bool Meals=>scene==Scene.Breakfast||scene==Scene.Dinner;
        bool School=>scene==Scene.School||scene==Scene.Homework;

        static Scene Current(Citizen c,float hour)
        {
            switch(c.Activity(hour)){
                case "Sleeping":return Scene.Sleep;
                case "In class":return Scene.School;
                case "Having breakfast":return Scene.Breakfast;
                case "Having dinner":return Scene.Dinner;
                case "Doing homework":return Scene.Homework;
                case "Job hunting":return Scene.JobSearch;
                case "Working downstairs":
                case "At work":
                    if(c.Employer==Kind.Industry)return Scene.Workshop;
                    var job=c.Occupation;
                    return job=="Baker"||job=="Shopkeeper"||job=="Barista"?Scene.Cafe:Scene.Office;
                default:return Scene.Reading;
            }
        }

        void PoseRoom(int k)
        {
            if(resident==null){
                roomBody=new Mesh{name="Indoor resident"};
                forearm=new Mesh{name="Working arm"};
                cutlery=new Mesh{name="Dessert spoon"};
                resident=Part("Resident",roomBody);
                roomFigure=resident.GetComponent<MeshFilter>();
                hand=Part("Hand",forearm);spoon=Part("Spoon",cutlery);
                gaze=Part("Head",null);
            }
            float h=Height[k];
            gaze.enabled=hand.enabled=scene!=Scene.Sleep;
            spoon.enabled=Meals;
            var body=resident.transform;
            body.localPosition=Vector3.zero;
            body.localRotation=Quaternion.identity;body.localScale=Vector3.one;
            // The sleep and meal takes have dedicated eyelid and utensil
            // contacts. Other seated scenes use the resident's regular rig.
            if(scene!=Scene.Sleep&&!Meals){
                gaze.enabled=hand.enabled=false;
                return;
            }
            resident.sharedMaterial=finish;
            resident.SetPropertyBlock(null);
            roomFigure.sharedMesh=roomBody;
            if(scene==Scene.Sleep){
                g.Clear();
                StreetPeople.Build(g,k,StreetPeople.Standing);
                g.Write(roomBody);
                // Lower the eyelids while keeping the resident's own hairstyle,
                // face, glasses and clothes under the bedspread.
                var points=roomBody.vertices;
                for(int j=0;j<points.Length;j++){
                    var p=points[j];float y=p.y/h-1.54f;
                    if(Abs(y)<.018f&&p.z>.106f&&Abs(p.x)>.019f){
                        p.y=(1.54f+y*.11f)*h;
                        points[j]=p;
                    }
                }
                roomBody.vertices=points;
                Illuminate(roomBody,true);
                body.localRotation=Quaternion.Euler(-65,0,-90);
                body.localPosition=new Vector3(.647f-1.54f*h,.648f,0);
                return;
            }
            if(bodies[k]==null)BakePerson(k);
            gaze.GetComponent<MeshFilter>().sharedMesh=heads[k];
            // Split at the shared elbow ring to allow a bite, a pen stroke
            // or a small page adjustment without rebuilding any mesh per frame.
            Mesh source=bodies[k];
            var vertices=source.vertices;var triangles=source.triangles;
            int a=armStart[k],b=a+104;
            var moving=new List<int>(162);var fixedPart=new List<int>(triangles.Length);
            for(int j=0;j<triangles.Length;j++){
                int index=triangles[j];
                if(index>=a&&index<b)moving.Add(index);else fixedPart.Add(index);
            }
            roomBody.Clear();roomBody.vertices=vertices;roomBody.colors32=source.colors32;
            roomBody.normals=source.normals;roomBody.SetTriangles(fixedPart,0);
            elbow=Vector3.zero;
            for(int j=0;j<6;j++)elbow+=vertices[a+8+3*24+j*4+2]/6;
            for(int j=a;j<b;j++)vertices[j]-=elbow;
            forearm.Clear();forearm.vertices=vertices;forearm.colors32=source.colors32;
            forearm.normals=source.normals;forearm.SetTriangles(moving,0);
            if(Meals){
                Vector3 grip=vertices[a]+new Vector3(-.015f,.028f,0);
                var end=grip+new Vector3(-.1f,0,.077f);
                g.Clear();g.Beam(grip+new Vector3(.048f,0,-.041f),end,.013f,Steel);
                g.Box(end,new Vector3(.041f,.012f,.061f),Cloud,-37);
                g.Write(cutlery);
            }
        }

        void Act(int k)
        {
            float t=clock,breath=Sin(t*1.64f);
            if(scene==Scene.Sleep){
                resident.transform.localScale=new Vector3(1,1,1+.023f*breath);
                return;
            }
            resident.transform.localScale=new Vector3(1,1+.004f*breath,1);
            if(!Meals){
                float work=School?.077f*Sin(t*8):.036f*Sin(t*2);
                float turn=.135f*Sin(t*.72f);
                ResidentModel(resident,roomFigure,k,selectedId,new Vector4(turn,.096f+.026f*breath,.735f+work,-2),true);
                return;
            }
            float bite=Meals?SmoothStep(0,1,Clamp01(.1f-1.55f*Cos(t*1.45f))):0;
            float glance=Sin(.72f*t);
            gaze.transform.localPosition=Vector3.up*Throat(k)*(1+.004f*breath);
            gaze.transform.localRotation=Quaternion.Euler(14+4*glance-9*bite,7*Sin(.92f*t)-4*bite,2*glance);
            float write=School?Sin(8*t):Sin(2*t);
            Quaternion lift=Quaternion.Euler(-1-59*bite-.92f*write,write*(School?5:2)-12*bite,0);
            hand.transform.SetLocalPositionAndRotation(elbow,lift);
            if(Meals)spoon.transform.SetLocalPositionAndRotation(elbow,lift);
        }

        public void ShowRoom(Citizen c,float hour,float delta,bool quick)
        {
            int k=StreetActor.Look(c);
            Scene mode=Current(c,hour);
            int daylight=hour<5.5f||hour>=20?0:hour<8||hour>=17.5f?1:2;
            bool change=scene!=mode||selectedId!=c.Id||lightBand!=daylight||selectedId==0;
            int w=Min(Screen.width,quick?1024:1600),h=Max(8,RoundToInt((float)w*Screen.height/Max(1,Screen.width)));
            bool resize=film==null||film.width!=w||film.height!=h;
            if(visible&&!change&&!resize&&delta==0&&film.IsCreated()&&(lastMinute==hour||Time.unscaledTime<nextRender))return;
            if(change){
                selectedId=c.Id;scene=mode;lightBand=daylight;
                deskHeight=k==6?.57f:.627f;
                accent=C((c.Home%4) switch{0=>0x258f8d,1=>0xd9704b,2=>0x5672ad,_=>0x629465});
                lining.enabled=false;
                PoseRoom(k);
                BuildRoom(c);
            }
            if(!visible||change)turn=scene==Scene.Sleep?8:17;
            turn=Clamp(turn+delta,-42,42);
            if(hour!=lastMinute)clock+=Clamp(Time.unscaledTime-nextRender+.033f,0,.085f);
            lastMinute=hour;
            nextRender=Time.unscaledTime+(quick?.05f:.033f);
            Act(k);
            if(resize){
                ReleaseFilm();
                film=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){name="Daily life",antiAliasing=quick?1:2};
            }
            if(!film.IsCreated())film.Create();
            lens.aspect=(float)w/h;lens.fieldOfView=44;
            bool bed=scene==Scene.Sleep;
            Vector3 at=bed?new Vector3(.184f,.69f,0):new Vector3(0,k==6?.768f:.858f,.036f);
            float radius=bed?2.68f:2.28f;
            Vector3 eye=at+new Vector3(radius*Sin(turn*Deg2Rad),bed?1.61f:.802f,radius*Cos(turn*Deg2Rad));
            float pan=Atan(.16f*lens.aspect*Tan(22*Deg2Rad))*Rad2Deg;
            var prior=RenderTexture.active;
            try{
                root.SetActive(true);
                lens.targetTexture=film;lens.cullingMask=1<<StudioLayer;
                lens.transform.SetLocalPositionAndRotation(eye,Quaternion.LookRotation(at-eye)*Quaternion.Euler(0,pan,0));
                lens.nearClipPlane=.068f;lens.farClipPlane=46;
                lens.clearFlags=CameraClearFlags.SolidColor;
                lens.backgroundColor=lightBand==0?C(0x344063):lightBand==1?C(0xfcc897):C(0xa9e2f1);
                lens.Render();visible=true;
            }
            finally{
                root.SetActive(false);lens.targetTexture=null;RenderTexture.active=prior;
            }
        }
        void DisposeFurniture()
        {
            if(roomBody!=null)Object.Destroy(roomBody);
            if(forearm!=null)Object.Destroy(forearm);
            if(cutlery!=null)Object.Destroy(cutlery);
        }
    }
}
