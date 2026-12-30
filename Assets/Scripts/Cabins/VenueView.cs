using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        CabinView venueStudio;
        bool venueActive;
        int venueAngle,venueSection;
        float venuePan,venueZoom,venueTime;

        void ToggleVenue(){
            if(venueActive){LeaveVenue();return;}
            var e=sim.EventAt(eventLot);
            if(e==null||e.design<5||e.design>8)return;
            venueActive=true;
            venueAngle=venueSection=0;
            venueTime=venuePan=venueZoom=0;
        }
        void LeaveVenue(){
            venueActive=false;insideOrbit=0;
            venueStudio?.Hide();
        }
        void DisposeVenue(){LeaveVenue();venueStudio?.Dispose();venueStudio=null;}

        bool RenderVenue(float dt){
            var e=panel==Panel.Events?sim.EventAt(eventLot):null;
            if(e==null||e.design<5||e.design>8){LeaveVenue();return false;}
            venueStudio??=new CabinView();
            venueStudio.peopleLibrary=view.streetLibrary;
            if(!frozen&&rate>0)venueTime+=dt;
            venuePan=Clamp(venuePan+insideOrbit,-120,120);
            insideOrbit=0;
            venueSection=Min(venueSection,CabinView.Sections(e)-1);
            venueStudio.ShowVenue(sim,e,traffic.IndoorModels,localTime*60,venueTime,venueAngle,venuePan,venueZoom,venueSection,quick);
            cam.cullingMask=0;
            UpdateSound();
            return true;
        }

        void VenueBar(){
            var e=sim.EventAt(eventLot);
            if(e==null)return;
            float m=localTime*60,x=W*.5f-415,y=(CityBarVisible?BarTop:H)-97;
            bool live=e.Today&&m>=e.start&&m<e.End;
            int count=CabinView.Sections(e);
            Card(R(x,y,830,74),16);
            string state=!e.Connected?"No road access":live?"Live until "+ClockText(e.End):
                e.Today&&m>=e.End?"Finished":(e.Today?"Today":"Day "+(e.day+e.DaysUntil))+" at "+ClockText(e.start);
            Txt(R(x+20,y+7,245,28),Catalog.Choice(Kind.Park,e.design)+"   /   "+e.Inside(m)+" inside",17,White,true);
            Txt(R(x+20,y+36,245,24),state+"   ·   Q / E to look",13,Muted);
            if(Button(R(x+258,y+17,132,40),"Section "+(venueSection+1)+" / "+count))venueSection=(venueSection+1)%count;
            if(Button(R(x+398,y+17,135,40),"Camera "+(venueAngle+1)+" / 3")){
                venueAngle=(venueAngle+1)%3;venuePan=venueZoom=0;
            }
            if(live||!e.Connected)Txt(R(x+539,y+17,167,40),e.Title,15,Mint,true,1);
            else{
                int days=e.Today&&m>=e.End?e.interval:e.DaysUntil;
                var jump=R(x+541,y+17,161,40);
                if(jump.Contains(mouseUI))tip="Advance the entire city to "+ClockText(e.start)+(days>0?" in "+days+" day(s)":" today");
                if(Button(jump,"Advance to start"))SkipEvent(days,e.start+1);
            }
            if(PrimaryButton(R(x+710,y+17,104,40),"Exit"))LeaveVenue();
        }
    }

    internal sealed partial class CabinView
    {
        int venueDesign;
        internal int VisibleGuests {get;private set;}
        internal RenderTexture VenueFrame=>film;
        static int SectionSize(int design)=>design==8?24:design==7?36:60;
        internal static int Sections(VenueEvent e)=>Max(1,CeilToInt(e.supporters.Count/(float)SectionSize(e.design)));

        internal void ShowVenue(CitySim city,VenueEvent e,Mesh[] people,float minute,float time,int angle,float pan,float zoom,int section,bool quick){
            int kind=e.design;
            if(venueDesign!=kind){
                venueDesign=kind;
                finish.shader=Resources.Load<Shader>("VenueRoom");
                finish.SetVector("_Origin",root.transform.position);
                finish.SetFloat("_Kind",kind);
                // Baking shares the geometry buffer with the live performance.
                if(kind!=8)for(int k=0;k<8;k++)if(bodies[k]==null)BakePerson(k);
                BuildHall(kind);
            }
            bool live=e.Today&&minute>=e.start&&minute<e.End;
            finish.SetFloat("_Live",live?1:0);
            finish.SetFloat("_Play",time);
            g.Clear();
            if(live&&kind==5)Performance(time);
            VisibleGuests=0;
            int size=SectionSize(kind);
            for(int n=0;n<actors.Length;n++){
                int index=section*size+n;
                if(e.Today&&n<size&&index<e.supporters.Count){
                    var visit=e.supporters[index];
                    if(minute>=visit.arrive&&minute<visit.leave&&city.Traveler(visit.id,out var person)){
                        Patron(n,StreetActor.Look(person),visit.id,people,time,live);
                        VisibleGuests++;
                        continue;
                    }
                }
                if(actors[n]!=null)actors[n].body.enabled=actors[n].head.enabled=false;
            }
            g.Write(tunnel);
            VenueCamera(kind,angle,pan,zoom,quick);
        }

        void Patron(int n,int style,int id,Mesh[] people,float t,bool live){
            float phase=t+id%109;
            bool walking=venueDesign==8;
            Vector3 pos=places[n];
            float yaw=0;
            Mesh model;
            if(walking){
                // Pause at each exhibit, then follow the next side of the gallery.
                float u=Repeat(t*.34f+n,24);
                int k=FloorToInt(u);
                float f=u-k;
                Vector3 next=places[(k+1)%24];
                pos=Vector3.Lerp(places[k],next,SmoothStep(0,1,f*1.62f));
                float toward=Quaternion.LookRotation(next-places[k]).eulerAngles.y;
                float art=Round(toward/90)*90-90;
                float nextDirection=Quaternion.LookRotation(places[(k+2)%24]-next).eulerAngles.y;
                yaw=f<.8f?LerpAngle(toward,art,SmoothStep(0,1,(f-.51f)*5)):
                    LerpAngle(art,nextDirection,SmoothStep(0,1,(f-.87f)*8));
                bool moving=f<.62f;
                model=people[moving?TransitModels.PersonDetail+style*TransitModels.WalkFrames+
                    (int)(phase*11+2200)%TransitModels.WalkFrames:TransitModels.Standing+style];
                g.Cylinder(pos+Vector3.up*.008f,.32f,.006f,Geo.C(0x8b837b),16);
            }else{
                model=bodies[style];
                if(venueDesign==7){
                    yaw=n%6*60;
                    if(live){
                        float reach=Max(0,Sin(t*2+n));
                        model=PlaceBet(style,reach);
                        PlayHand(n,t,pos,yaw,reach);
                    }
                }
            }
            var a=actors[n]??=new SeatActor{body=Part("Guest",model),head=Part("Face",heads[style])};
            a.body.enabled=true;a.head.enabled=!walking;
            a.body.GetComponent<MeshFilter>().sharedMesh=model;
            a.body.transform.localPosition=pos;
            a.body.transform.localRotation=Quaternion.Euler(0,yaw,0);
            if(venueDesign!=7){
                a.head.enabled=false;
                a.filter??=a.body.GetComponent<MeshFilter>();
                var motion=walking?StreetModels.Stride(Repeat(t*.34f+n,1)<.62f?(int)(phase*33+2200)%48:-1):
                    new Vector4(.108f*Sin(phase*.7f),.019f*Sin(phase),.38f,-2);
                ResidentModel(a.body,a.filter,style,id,motion,n<8);
                return;
            }
            a.body.sharedMaterial=finish;a.body.SetPropertyBlock(null);
            a.head.GetComponent<MeshFilter>().sharedMesh=heads[style];
            a.head.transform.localPosition=pos+Vector3.up*Throat(style);
            float nod=venueDesign==7?19+8*Sin(phase*2):-6+3*Sin(phase);
            a.head.transform.localRotation=Quaternion.Euler(nod,yaw+Sin(phase*.7f)*8,0);
        }

        // Cache the reach once per outfit. Move the right sleeve and hand
        // with the wager while keeping the shoulder attached to the torso.
        readonly Mesh[,] bets=new Mesh[8,9];
        Mesh PlaceBet(int style,float reach){
            int step=RoundToInt(reach*8);
            if(bets[style,step]!=null)return bets[style,step];
            var mesh=Object.Instantiate(bodies[style]);
            var vertices=mesh.vertices;
            int start=armStart[style];
            Vector3 hand=vertices[start];
            Vector3 delta=new Vector3(.25f,.95f,.50f+step*.027f)-hand;
            for(int j=start;j<start+184;j++){
                float weight=Clamp01((vertices[j].z+.01f)/(hand.z+.01f));
                vertices[j]+=delta*weight;
            }
            mesh.vertices=vertices;mesh.RecalculateBounds();
            return bets[style,step]=mesh;
        }

        void VenueCamera(int kind,int angle,float pan,float zoom,bool quick){
            Vector3 eye,at;
            if(kind<=6){
                eye=angle==0?new Vector3(0,4,-8):angle==1?new Vector3(-3,2.6f,4):new Vector3(.3f,1.62f,-.9f);
                at=angle==1?new Vector3(0,1.55f,-3):new Vector3(0,kind==5?2.1f:3,6);
            }else if(kind==7){
                eye=angle==0?new Vector3(-6,4,-7):angle==1?new Vector3(1.6f,2.1f,-6.2f):new Vector3(6.7f,1.65f,4);
                at=angle==0?new Vector3(0,.8f,0):angle==1?new Vector3(0,.82f,-3):new Vector3(2,1,-1);
            }else{
                eye=angle==0?new Vector3(-6,3,-7):angle==1?new Vector3(0,1.6f,-4):new Vector3(5,2,3);
                at=angle==0?new Vector3(0,1.6f,1):angle==1?new Vector3(2,2,7):new Vector3(-3,1.6f,-1);
            }
            int w=Screen.width,h=Screen.height;
            if(film==null||film.width!=w||film.height!=h){
                ReleaseFilm();
                film=new RenderTexture(w,h,24){name="Venue",antiAliasing=quick?1:2};
            }
            if(!film.IsCreated())film.Create();
            lens.aspect=(float)w/h;lens.fieldOfView=(angle==2?53:60)-zoom;
            lens.transform.localPosition=eye;
            lens.transform.localRotation=Quaternion.Euler(0,pan,0)*Quaternion.LookRotation(at-eye);
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.nearClipPlane=.06f;lens.farClipPlane=45;lens.cullingMask=1<<StudioLayer;
            var prior=RenderTexture.active;
            try{
                root.SetActive(true);lens.targetTexture=film;lens.Render();visible=true;
            }finally{
                root.SetActive(false);lens.targetTexture=null;RenderTexture.active=prior;
            }
        }
    }
}
