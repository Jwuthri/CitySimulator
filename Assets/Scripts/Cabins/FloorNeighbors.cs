using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    internal sealed partial class CabinView
    {
        const int PeopleLimit=32;
        struct IndoorModelSlot
        {
            public MeshFilter person,detail;
            public MeshRenderer actor;
            public bool talking;
            public Vector2 screen;
            public bool drawn;
        }
        IndoorModelSlot[] people;
        IndoorNeighbor[] roster;
        // Borrowed from Transit, which also owns their lifetime. No duplicate
        // rig, walking frame or outfit cache per floor or visitor.
        Mesh[] streetModels,accessories;
        Mesh hoverMesh,contactMesh;
        Vector4[] contactPoints;
        MeshRenderer contacts;
        Material contactMaterial;
        static readonly int FeetUniform=Shader.PropertyToID("_Feet");
        Transform hoverMarker;
        int rosterSize,revision=-1,highlightId;
        float indoorClock;
        bool neighborsChanged;
        internal int VisibleNeighbors{get;private set;}

        internal static int ShownLevel(FloorPlan model,IndoorPose pose)=>
            Clamp(pose.Phase==IndoorPhase.Stairs?pose.BaseFloor:pose.Floor,0,model.Floors-1);

        internal bool NeighborScreen(int index,out Vector2 pixel)
        {
            pixel=default;
            if(!visible||passage!=null||people==null||(uint)index>=(uint)rosterSize||!people[index].drawn)
                return false;
            pixel=people[index].screen;
            return pixel.x>=0&&pixel.x<=1&&pixel.y>=0&&pixel.y<=1;
        }

        internal void ClearNeighbors()
        {
            if(people!=null){
                for(int i=0;i<rosterSize;i++)HidePerson(i);
                hoverMarker.gameObject.SetActive(false);
                if(contacts!=null)contacts.enabled=false;
                if(balloons!=null)balloons.enabled=false;
            }
            VisibleNeighbors=rosterSize=0;
            roster=null;
            revision=-1;
        }

        void HidePerson(int i)
        {
            ref var slot=ref people[i];
            if(slot.person!=null)slot.person.gameObject.SetActive(false);
            slot.drawn=false;
        }

        internal void SetNeighbors(Mesh[] models,IndoorNeighbor[] occupants,int count,int highlight,int version,bool motion)
        {
            count=Clamp(count,0,Min(PeopleLimit,occupants?.Length??0));
            int previousTick=(int)(indoorClock*25);
            if(motion)indoorClock+=Min(.08f,Time.unscaledDeltaTime);
            neighborsChanged=revision!=version||rosterSize!=count||highlightId!=highlight||
                streetModels!=models||roster!=occupants||count>0&&previousTick!=(int)(indoorClock*25);
            if(people!=null&&count<rosterSize){
                for(int i=count;i<rosterSize;i++)HidePerson(i);
                if(count==0)hoverMarker.gameObject.SetActive(false);
            }
            if(count==0){
                VisibleNeighbors=0;
                if(contacts!=null)contacts.enabled=false;
                if(balloons!=null)balloons.enabled=false;
            }
            streetModels=models;roster=occupants;rosterSize=count;
            revision=version;highlightId=highlight;
        }

        Mesh IndoorModel(int style,float cycle,bool walking)
        {
            int index=walking?TransitModels.PersonDetail+style*TransitModels.WalkFrames+
                ((int)(Repeat(cycle,1)*TransitModels.WalkFrames)%TransitModels.WalkFrames):TransitModels.Standing+style;
            return streetModels[index];
        }

        void PrepareNeighbors()
        {
            people=new IndoorModelSlot[PeopleLimit];
            accessories=new Mesh[8];
            g.Clear();
            var amber=C(0xffca50,235);
            for(int j=0;j<32;j++){
                float a=j*PI/16,b=(j+1)*PI/16;
                var u=new Vector3(Cos(a),0,Sin(a));var v=new Vector3(Cos(b),0,Sin(b));
                g.Quad(u*.318f,v*.318f,v*.389f,u*.389f,amber);
                g.Quad(u*.389f,v*.389f,v*.422f,u*.422f,Ink);
            }
            // A small amber pointer stays visible above a low partition.
            g.Cylinder(Vector3.up*1.893f,.009f,.209f,amber,5,.148f);
            g.Cylinder(Vector3.up*2.102f,.148f,.048f,White,5,.061f);
            hoverMesh=g.Bake();hoverMesh.UploadMeshData(true);
            hoverMarker=Part("Hovered resident",hoverMesh).transform;
            var shader=Resources.Load<Shader>("FloorContact");
            if(shader==null||!shader.isSupported)return;
            contactPoints=new Vector4[PeopleLimit];
            contactMaterial=new Material(shader);
            g.Clear();
            for(int i=0;i<PeopleLimit;i++)
                g.Quad(new Vector3(-1,i,-1),new Vector3(-1,i,1),new Vector3(1,i,1),new Vector3(1,i,-1),Ink);
            contactMesh=g.Bake();
            contactMesh.bounds=new Bounds(Vector3.zero,new Vector3(116,12,116));
            contactMesh.UploadMeshData(true);
            contacts=Part("Soft contact shadows",contactMesh);
            contacts.sharedMaterial=contactMaterial;
        }

        void DrawNeighbors(Vector3 eye,Quaternion rotation,float half)
        {
            VisibleNeighbors=0;
            if(rosterSize==0||passage!=null)return;
            if(people==null)PrepareNeighbors();
            bool hover=false;
            bubbleCount=0;
            float speechWidth=Clamp(half*.073f,.425f,2.16f);
            if(contactPoints!=null)System.Array.Clear(contactPoints,0,contactPoints.Length);
            // Project against exactly the ortho frame rendered into the film,
            // even after the temporary camera is disabled and detached.
            var inverse=Quaternion.Inverse(rotation);
            float vertical=(inverse*Vector3.up).y;
            float invY=.5f/half,invX=invY/lens.aspect;
            for(int i=0;i<rosterSize;i++){
                ref var n=ref roster[i];
                ref var slot=ref people[i];
                int id=n.Person.Id;
                if(id<=0||(hasWalker&&id==selectedId)){HidePerson(i);continue;}
                int style=StreetActor.Look(n.Person);
                float height=Height[style];
                Vector3 feet=n.Position;
                feet.y+=.048f;
                if(platform&&level==0&&Abs(feet.x)<.8f&&Abs(feet.z-plan.Platform.z)<.771f)feet.y+=.053f;
                Vector3 view=inverse*(feet+Vector3.up*(1.083f*height)-eye);
                var screen=new Vector2(.5f+view.x*invX,.5f+view.y*invY);
                if(view.z<=0||screen.x<-.48f*invX||screen.x>1+.48f*invX||
                    screen.y<-.89f*invY||screen.y>1+1.24f*invY){
                    HidePerson(i);
                    continue;
                }
                if(slot.person==null){
                    slot.actor=Part("Indoor resident",null);
                    slot.person=slot.actor.GetComponent<MeshFilter>();
                    slot.detail=Part("Personal items",null).GetComponent<MeshFilter>();
                    slot.detail.transform.SetParent(slot.person.transform,false);
                }
                uint seed=Hash((uint)id);
                float swayPhase=(seed%883)*.139f;
                float cycle=n.Stride/(1.29f*StreetPeople.StrideScale(style))+swayPhase;
                bool talkingNow=n.Partner>0&&!n.Moving;
                var mesh=talkingNow?ConversationModel(style):IndoorModel(style,cycle,n.Moving);
                float nod=AnimateTalk(ref slot,n,style,seed,swayPhase);
                if(talkingNow&&n.Speaking)
                    AddBubble(view,(id==highlightId?1.18f:.91f)*height*vertical+.058f,half,speechWidth,indoorClock*6.5f+swayPhase);
                if(slot.person.sharedMesh!=mesh)slot.person.sharedMesh=mesh;
                int variant=(int)((seed>>8)%8);
                if(style==6)variant=(seed&128)==0?1:6;
                if(accessories[variant]==null)accessories[variant]=PersonalItems(variant);
                if(slot.detail.sharedMesh!=accessories[variant])slot.detail.sharedMesh=accessories[variant];
                var body=slot.person.transform;
                var direction=n.Forward;direction.y=0;
                if(direction.sqrMagnitude<.001f)direction=Vector3.back;
                float idle=n.Moving?0:Sin(indoorClock*1.32f+swayPhase);
                Quaternion look=Quaternion.LookRotation(direction);
                if(!n.Moving)look*=Quaternion.Euler(0,idle*(talkingNow?2.15f:6.25f),0);
                body.SetLocalPositionAndRotation(feet,look);
                body.localScale=new Vector3(1,1+.004f*idle,1);
                slot.detail.transform.localScale=new Vector3(style==6?.785f:1,height,style==6?.785f:1);
                float step=n.Moving?Sin(cycle*2*PI):0;
                var detail=new Vector3(.018f*step,n.Moving?-.015f:0,n.Moving?.018f:0);
                var tilt=Quaternion.identity;
                if(variant==1||variant==5){
                    if(style==7)detail.z+=.079f;
                    if(nod!=0){
                        tilt=Quaternion.Euler(nod*Rad2Deg,0,0);
                        var neck=new Vector3(0,1.38f*height,.017f*height);
                        detail=neck+tilt*(detail-neck);
                    }
                }
                slot.detail.transform.SetLocalPositionAndRotation(detail,tilt);
                if(!body.gameObject.activeSelf)body.gameObject.SetActive(true);
                slot.drawn=true;slot.screen=screen;VisibleNeighbors++;
                if(contactPoints!=null)
                    contactPoints[i]=new Vector4(feet.x,feet.y+.004f,feet.z,height);
                if(id==highlightId){
                    hover=true;hoverMarker.localPosition=feet+Vector3.up*.021f;
                    hoverMarker.localScale=new Vector3(1,height,1);
                }
            }
            PaintBalloons(eye,rotation,speechWidth);
            if(contacts!=null){
                contacts.enabled=VisibleNeighbors!=0;
                if(contacts.enabled)contactMaterial.SetVectorArray(FeetUniform,contactPoints);
            }
            if(hoverMarker.gameObject.activeSelf!=hover)hoverMarker.gameObject.SetActive(hover);
        }

        // Small, identity-stable pieces follow the upper body. Keep the base
        // face, hairstyle and outfit identical to the outdoor citizen model.
        Mesh PersonalItems(int variant)
        {
            g.Clear();
            var dye=Prints[variant];
            if(variant==1||variant==5){
                // Oversized headphones and a padded headband.
                for(int s=-1;s<=1;s+=2){
                    g.Box(.144f*s,1.524f,.026f,.068f,.114f,.113f,Ink);
                    g.Box(.177f*s,1.525f,.028f,.024f,.088f,.089f,dye);
                    g.Beam(new Vector3(.165f*s,1.544f,.013f),
                        new Vector3(.137f*s,1.668f,-.041f),.029f,Ink);
                    g.Beam(new Vector3(.137f*s,1.668f,-.041f),
                        new Vector3(.071f*s,1.698f,-.023f),.034f,dye);
                }
                g.Box(0,1.703f,-.024f,.158f,.031f,.035f,dye);
            }else if(variant==2||variant==7){
                // Crossbody messenger bag.
                g.Beam(new Vector3(-.156f,1.296f,.139f),new Vector3(.141f,.885f,.182f),.033f,Walnut);
                g.CappedBox(.747f,.183f,.299f,.211f,.097f,.025f,.028f,dye);
                g.Box(0,.889f,.237f,.284f,.088f,.021f,Walnut);
                g.Box(.019f,.837f,.251f,.044f,.045f,.014f,Gold);
            }else if(variant==0||variant==4){
                for(int s=-1;s<=1;s+=2)
                    g.Beam(new Vector3(.094f*s,1.337f,.128f),new Vector3(0,1.113f,.182f),.018f,Sea);
                g.Box(0,1.063f,.181f,.103f,.121f,.018f,Paper);
                g.Box(0,1.094f,.195f,.096f,.026f,.011f,dye);
                g.Box(-.023f,1.042f,.195f,.035f,.041f,.011f,Denim);
            }else{
                g.Cylinder(new Vector3(0,1.315f,.021f),.159f,.071f,dye,10,.136f);
                g.Beam(new Vector3(-.052f,1.34f,.17f),new Vector3(.063f,1.127f,.181f),.061f,dye);
                g.Box(.056f,1.103f,.181f,.079f,.024f,.077f,Gold);
            }
            var mesh=g.Bake();mesh.UploadMeshData(true);return mesh;
        }

        void DisposeNeighbors()
        {
            DisposeTalk();
            if(accessories==null)return;
            foreach(var m in accessories)if(m!=null)Object.Destroy(m);
            Object.Destroy(hoverMesh);
            if(contactMaterial!=null)Object.Destroy(contactMaterial);
            if(contactMesh!=null)Object.Destroy(contactMesh);
        }
    }
}
