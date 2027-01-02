using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // The main bar and its shorter returns share the finished courtyard layout.
    internal readonly struct CourtPlan
    {
        internal readonly Rect main;
        internal readonly float side,extension,pitch;
        internal readonly int wings;
        internal CourtPlan(Tile t,float width,float depth){
            float span=width-3,run=depth-4,back=depth*.5f-1.45f;
            float bar=run*(t.layout==0?.88f:t.layout==1?.51f:.44f);
            main=new Rect(-span/2,back-bar,span,bar);
            side=span*(t.layout==1?.38f:.27f);extension=run-bar;
            wings=Min(2,(int)t.layout);
            pitch=t.kind==Kind.Industry?5.2f+Max(0,t.level-1)*.64f:3.22f;
        }
        internal Rect Return(int i)=>new Rect(i==0?main.xMin:main.xMax-side,main.yMin-extension,side,extension);
    }

    internal readonly partial struct Lot
    {
        static readonly Color32 Formwork=C(0xe49b32), Rebar=C(0x593f35), SiteBlue=C(0x26777c);
        // Count actual framework days. Even a short build reaches its full
        // structural height before the roof and inspection stage.
        static float FrameProgress(Tile t,int floors){
            int days=0,elapsed=0;
            var sample=t;
            for(sample.build=Catalog.Duration(t);sample.build>0;sample.build--){
                if(Catalog.Stage(sample)!=2)continue;
                days++;
                if(sample.build>=t.build)elapsed++;
            }
            return floors*elapsed/(float)Max(1,days);
        }

        internal void BuildingSite(Tile t,float w,float d,CurveParcel parcel,Tile[] streets){
            int stage=Catalog.Stage(t),progress=Catalog.Progress(t);
            var finished=t;finished.build=0;finished.level=Max(1,t.level);
            // Keep the original permit duration, even for an automatic office
            // which selects a different commercial model at handover.
            if(!t.parcel.Active&&t.kind==Kind.Offices){
                finished.kind=Kind.Shops;
                if(finished.design==0)finished.design=2;
            }
            var block=parcel?.Envelope(finished);
            int floors=Architecture.Storeys(finished);
            float pitch=WingPlan.Pitch(t.kind);
            Rect main;
            var court=new CourtPlan(finished,w,d);
            bool station=!t.parcel.Active&&Catalog.Response(t.kind);
            bool multi=!station&&!t.wings.Custom&&Architecture.CustomModel(t);
            if(t.wings.HandDrawn){
                main=default;
                var areas=new SitePatches(t.wings.site,w,d);
                while(areas.Next(SiteUse.Building,out var slab))
                    if(slab.width*slab.height>main.width*main.height)main=slab;
            }else if(t.wings.Custom){
                int tallest=0;
                for(int j=1;j<t.wings.Count;j++)
                    if(t.wings[j].floors>t.wings[tallest].floors)tallest=j;
                main=t.wings[tallest].Rect(w,d);
            }else if(station){
                main=new Rect(-w*.41f,-d*.185f,w*.82f,d*.57f);
                pitch=3.3f+1.7f/floors;
            }else if(multi){main=court.main;pitch=court.pitch;}
            else (main,floors,pitch)=FloorPlan.CompactPlate(finished,seed);
            floors=Max(1,floors);
            float frame=stage>=3?floors:stage==2?FrameProgress(t,floors):0;
            int raised=CeilToInt(frame);
            int clad=Max(0,raised-(floors>=7?2:1));
            bool roofWork=stage==2&&raised==floors&&progress>=67;
            if(stage==3||stage==2){
                var mesh=stage==3?g:g.BeginShell();
                var origin=mesh.origin;float yaw=mesh.yaw;var scale=mesh.scale;
                if(t.parcel.Active)
                    new Lot(mesh,seed,level,design,income).ParcelBuilding(finished,w,d,parcel,streets);
                else Architecture.DrawSite(mesh,finished,seed,streets);
                mesh.origin=origin;mesh.yaw=yaw;mesh.scale=scale;
                if(stage==2){
                    bool roof=roofWork;
                    float baseY=roof?floors*pitch:Max(0,raised-1)*pitch;
                    float topY=roof?baseY+14:baseY+pitch;
                    float fraction=roof?InverseLerp(65,77,progress):Clamp01(frame-Max(0,raised-1));
                    // Leave the next bay open until its frame is in place.
                    // Alternating ends keep corners connected to completed floors.
                    var axis=(g.WorldPoint(Vector3.right)-g.WorldPoint(Vector3.zero)).normalized;
                    if((raised&1)==0)axis=-axis;
                    float left=t.parcel.Active?-w*.5f:main.xMin;
                    float right=t.parcel.Active?w*.5f:main.xMax;
                    if(multi||t.wings.Custom){left=-w*.5f;right=w*.5f;}
                    float aa=Vector3.Dot(g.WorldPoint(V(left,0,0)),axis);
                    float bb=Vector3.Dot(g.WorldPoint(V(right,0,0)),axis);
                    float margin=.75f*Max(scale.x,scale.z);
                    float limit=Lerp(Min(aa,bb)-margin,Max(aa,bb)+margin,fraction);
                    g.EncloseSections(origin.y+baseY*scale.y,origin.y+topY*scale.y,axis,limit);
                    if(roof&&floors<=2&&t.kind==Kind.Homes&&!multi&&!t.wings.Custom)
                        g.FrameRoof(origin.y+floors*pitch*scale.y,axis,limit);
                }
            }
            bool timber=t.kind==Kind.Homes&&floors<=2;
            if(stage==0&&g.excavation is ParcelExcavation pit){
                pit.Draw(g,block,main,progress);
                var origin=g.origin;float bearing=g.yaw;
                g.origin=pit.Center;g.yaw=pit.Yaw;
                bool truck=pit.Width>=12&&pit.Depth>=13;
                Earthworks(pit.Width,pit.Depth,progress,truck);
                g.PlaceShift(new SiteShift(g,t,streets,seed,main,pit.Width,pit.Depth,0,timber,truck,false,false,true));
                g.origin=origin;g.yaw=bearing;
                return;
            }
            if(stage==0&&g.openPit)g.BeginFootings();
            if(stage<3&&block==null&&!(stage==0&&g.openPit))
                B(0,-.12f,0,w-.1f,.4f,d-.1f,C(0xb6926c));
            if(parcel==null)Hoarding(w,d);
            Vector2 socket=main.center+new Vector2(-.25f*main.width,.17f*main.height);
            if(block!=null){
                SurveyFrame(block,stage,pitch,raised,clad,progress,timber,ref socket);
            }else if(t.wings.Custom){
                for(int j=0;j<t.wings.Count;j++){
                    var wing=t.wings[j];
                    FramePlate(wing.Rect(w,d),wing.floors,stage,pitch,raised,clad,progress,timber);
                }
                var patches=new SitePatches(t.wings.site,w,d);
                while(patches.Next(SiteUse.Building,out var r))
                    FramePlate(r,t.wings.site.floors,stage,pitch,raised,clad,progress,timber);
            }else{
                FramePlate(main,floors,stage,pitch,raised,clad,progress,timber);
                if(multi)for(int j=0;j<court.wings;j++)
                    FramePlate(court.Return(j),Max(1,floors-1),stage,pitch,raised,clad,progress,timber);
            }
            if(stage==3)return;
            bool regular=parcel==null&&!t.parcel.Active&&t.walkEdges==0;
            if(stage==0){
                if(g.openPit)Excavation(w,d,progress);
                bool hauler=w>=14&&d>=14&&regular;
                Earthworks(w,d,progress,hauler);
                if(regular)g.PlaceShift(new SiteShift(g,t,streets,seed,main,w,d,0,timber,hauler,false,false,true));
                return;
            }
            // A staging bay and a clear spot from which to signal the operator.
            // On irregular floors, test both against the real perimeter.
            bool flatbed=false;
            // Survey the driveway to the first wall, not the centre of
            // the bounding box. A truck needs clearance on both sides.
            var access=parcel!=null&&t.walkEdges==0?ParcelExcavation.Create(parcel):null;
            float frontage=0,clearApron=0;
            if(access!=null){
                frontage=Vector3.Dot(access.Gate-g.origin,access.Inward);
                for(float z=.25f;z<=Min(8.5f,access.Depth);z+=.25f){
                    bool clear=true;
                    for(int k=-3;k<=3;k++){
                        var point=new Vector2(k*.5f,frontage+z);
                        if(block!=null?block.Inside(point):main.Contains(point)){clear=false;break;}
                    }
                    if(!clear)break;
                    clearApron=z;
                }
            }
            float bayDepth=access==null?5.52f:Min(5.52f,clearApron-2.62f);
            bool tower=floors>=3||w*d>360||t.kind==Kind.Industry||station;
            Vector3? signal=null,pickup=null,landing=null;
            float reach=Clamp(.69f*Max(w,d),8,28);
            if(roofWork&&!tower)return;
            if(Fine||tower){
                var stock=main.center+new Vector2(main.width*.25f,main.height*.22f);
                var spot=main.center+new Vector2(-main.width*.22f,-main.height*.28f);
                float y=raised*pitch+.23f;
                bool room=Min(main.width,main.height)>6;
                if(block!=null){
                    room=false;
                    foreach(var e in block.walls){
                        var span=e.b-e.a;
                        if(span.magnitude<3.4f)continue;
                        var candidate=(e.a+e.b)*.5f+new Vector2(-span.y,span.x).normalized*1.92f;
                        float radius=(candidate-socket).magnitude;
                        if(radius<3.5f||radius>27||!block.Inside(candidate)||block.Clearance(candidate)<1.53f)continue;
                        if(!room){stock=candidate;room=true;continue;}
                        if((candidate-stock).sqrMagnitude<12)continue;
                        if(!landing.HasValue){landing=AtHeight(candidate,y);continue;}
                        if((AtHeight(candidate,y)-landing.Value).sqrMagnitude<12)continue;
                        signal=AtHeight(candidate,y);break;
                    }
                }else if(room){
                    signal=AtHeight(spot,y);
                    var target=main.center+new Vector2(main.width*.18f,-main.height*.24f);
                    if((target-socket).magnitude<=27)landing=AtHeight(target,y);
                }
                if(room&&Fine)Materials(AtHeight(stock,y));
                if(tower&&landing.HasValue){
                    var bay=new Vector2(0,(access==null?-d*.5f:frontage)+bayDepth);
                    bool lane=access==null?TruckLane(t,w,d,main,court):
                        access.Width>=8&&bayDepth>=1.35f&&block!=null;
                    if(stage==2&&(bay-socket).magnitude<=27&&lane){
                        var bed=AtHeight(bay,.09f);
                        flatbed=true;
                        pickup=bed+Vector3.up*(BedHeight+.03f);
                    }else if((stock-socket).magnitude<=27){
                        pickup=AtHeight(stock,y+(Fine?.83f:0));
                    }
                    if(pickup.HasValue){
                        float Radius(Vector3 p)=>(new Vector2(p.x,p.z)-socket).magnitude;
                        reach=Max(reach,1+Max(Radius(pickup.Value),Radius(landing.Value)));
                    }
                }
            }
            if(regular){
                bool fork=flatbed&&TruckLane(t,w,d,main,court,3.54f);
                bool approach=stage!=1||(!multi&&!t.wings.Custom)||TruckLane(t,w,d,main,court);
                g.PlaceShift(new SiteShift(g,t,streets,seed,main,w,d,raised*pitch,
                    timber,false,flatbed,fork,approach,roofWork));
            }
            if(access!=null&&(flatbed||stage==1&&access.Width>=12&&access.Depth>=13)){
                var origin=g.origin;float bearing=g.yaw;
                g.origin=access.Center;g.yaw=access.Yaw;
                var slab=new Rect(-access.Width*.5f,clearApron-access.Depth*.5f,access.Width,access.Depth-clearApron);
                g.PlaceShift(new SiteShift(g,t,streets,seed,slab,access.Width,access.Depth,raised*pitch,
                    timber,false,flatbed,false,true,roofWork,bayDepth));
                g.origin=origin;g.yaw=bearing;
            }
            if(tower){
                float deck=raised*pitch;
                float angle=Atan2(socket.y,-socket.x)*Rad2Deg;
                TowerCrane(socket,deck,clad*pitch,reach,angle,signal,pickup,landing);
            }else if(stage==2&&block==null&&!t.wings.Custom&&!multi){
                // Reserve the full track diagonal and rotating tail, not just
                // the bearing. Prefer a side drive clear of the front porch.
                float right=w*.5f-main.xMax,left=w*.5f+main.xMin;
                float apron=main.yMin+d*.5f;
                float z=Clamp(main.yMin+1.24f,2.2f-d*.5f,d*.5f-2.2f);
                Vector3 pad;
                float turn;
                if(right>=4.05f){
                    pad=V(main.xMax+2.03f,.093f,z);turn=-50;
                }else if(left>=4.05f){
                    pad=V(main.xMin-2.03f,.093f,z);turn=102;
                }else if(apron>=4.25f&&w>=9){
                    pad=V(Min(w*.5f-2.1f,3.51f),.093f,-d*.5f+2.04f);turn=0;
                }else return;
                g.PlaceMachine(new SiteMachine(g,pad,turn,-raised*pitch,seed,signal));
            }
        }

        void Materials(Vector3 p){
            // Timber bearers, strapped formwork and a bundle of steel sections.
            for(int side=-1;side<=1;side+=2){
                g.Box(p+V(.68f*side,.07f,0),V(.17f,.14f,2.1f),Deck);
                g.Box(p+V(.68f*side,.46f,-.49f),V(.081f,.71f,1.13f),Ink);
            }
            for(int j=0;j<4;j++)
                g.Box(p+V(0,.23f+j*.16f,-.49f),V(2.34f,.143f,1.07f),j%2==0?C(0xc38c51):C(0xf1c787));
            for(int j=0;j<4;j++){
                float z=.22f+j*.22f;
                g.Box(p+V(0,.23f,z),V(2.55f,.18f,.17f),Lead);
                g.Box(p+V(0,.33f,z),V(2.58f,.045f,.206f),Steel);
            }
        }

        void Hoarding(float w,float d){
            float edge=.5f*d-.16f;
            for(int s=-1;s<=1;s+=2){
                float span=w*.5f-2.25f;
                B(s*(2.05f+span*.5f),.76f,-edge,span,1.42f,.14f,SiteBlue);
                B(s*(w*.5f-.15f),.67f,0,.13f,1.26f,d-.25f,C(0x60777a));
                if(!Fine)continue;
                for(float x=2.09f;x<w*.5f-.09f;x+=2.2f){
                    B(x*s,.8f,-edge-.075f,.085f,1.55f,.09f,Steel);
                    B((x+.38f)*s,1.24f,-edge-.08f,.57f,.19f,.06f,Gold);
                }
                g.Cylinder(V(s*1.69f,.08f,-edge+.24f),.24f,.69f,Red,7,.044f);
                g.Cylinder(V(s*1.69f,.36f,-edge+.24f),.17f,.15f,White,7,.129f);
            }
        }

        void FramePlate(Rect r,int levels,int stage,float pitch,int raised,int clad,int progress,bool timber){
            if(Min(r.width,r.height)<.35f||levels<1)return;
            int top=Min(levels,raised);
            if(stage==3){
                float h=pitch*levels;
                Scaffold(new Vector2(r.xMin,r.yMin),new Vector2(r.xMax,r.yMin),h,progress);
                return;
            }
            if(stage==2&&levels<clad)return;
            float x=r.center.x,z=r.center.y;
            if(stage==0&&g.openPit){
                g.FootingTrench(r);
                return;
            }
            if(stage==0){
                Top(x,.106f,z,r.width,r.height,C(0x896046));
                if(Min(r.width,r.height)>2){
                    Top(x,.117f,z,r.width-.8f,r.height-.8f,C(0x684936));
                    Top(x,.128f,z,r.width-1.48f,r.height-1.48f,C(0x50392c));
                }
            }else if(stage==1){
                FoundationPour(r,progress);
            }else{
                for(int j=clad;j<=top;j++)
                    B(x,j*pitch+.108f,z,r.width,.22f,r.height,j==top?C(0xc3b9a7):Concrete);
            }
            var a=r.min;var b=new Vector2(r.xMax,r.yMin);var c=r.max;var e=new Vector2(r.xMin,r.yMax);
            FrameEdge(a,b,stage,pitch,top,clad,timber);
            FrameEdge(b,c,stage,pitch,top,clad,timber);
            FrameEdge(c,e,stage,pitch,top,clad,timber);
            FrameEdge(e,a,stage,pitch,top,clad,timber);
            if(stage!=2||top<=clad||Min(r.width,r.height)<5)return;
            // Service core and internal column lines on larger spans.
            float span=(top-clad)*pitch;
            if(!timber)B(x,clad*pitch+span*.5f,z+r.height*.24f,Min(3,r.width*.27f),span,1.63f,C(0x9b958c));
            int nx=CeilToInt(r.width/6),nz=CeilToInt(r.height/6);
            for(int i=1;i<nx;i++)for(int j=1;j<nz;j++)
                B(r.xMin+i*r.width/nx,clad*pitch+span*.5f,r.yMin+j*r.height/nz,.32f,span,.32f,Concrete);
        }

        void SurveyFrame(BlockEnvelope block,int stage,float pitch,int top,int clad,int progress,bool timber,ref Vector2 socket){
            var roof=block.roof;
            float best=-1;
            if(stage==1)SurveyFoundation(block,progress);
            if(stage==0||stage==2)for(int j=clad;j<=top;j++){
                float y=stage==0?.13f:j*pitch+.22f;
                for(int i=0;i<roof.Count;i+=3)
                    g.Tri(AtHeight(roof[i],y),AtHeight(roof[i+1],y),AtHeight(roof[i+2],y),stage==0?C(0x684936):Concrete);
            }
            foreach(var e in block.walls){
                var v=e.b-e.a;
                if(stage==3){
                    if(e.front)Scaffold(e.a,e.b,top*pitch,progress);
                    continue;
                }
                FrameEdge(e.a,e.b,stage,pitch,top,clad,timber);
                // Pick an interior bay, even when the address centre lies in a courtyard.
                var bay=(e.a+e.b)*.5f+new Vector2(-v.y,v.x).normalized*1.8f;
                if(!block.Inside(bay))continue;
                float score=block.Clearance(bay)+.03f*v.magnitude;
                if(score>best){socket=bay;best=score;}
            }
        }

        void FrameEdge(Vector2 a,Vector2 b,int stage,float pitch,int top,int clad,bool timber){
            float length=(b-a).magnitude;
            if(length<.22f)return;
            var along=(b-a)/length;var inside=new Vector2(-along.y,along.x);
            var mid=(a+b)*.5f+inside*.085f;
            float yaw=Atan2(-along.y,along.x)*Rad2Deg;
            int bays=Max(1,CeilToInt(length/(timber?2.35f:4.2f)));
            var beam=timber?C(0xb27a43):C(0x65757d);
            float floor=clad*pitch,deck=top*pitch;
            if(stage<2){
                g.Box(AtHeight(mid,.26f),V(length,.28f,.15f),Deck,yaw);
                if(Fine)g.Beam(AtHeight(a+inside*.22f,.42f),AtHeight(b+inside*.22f,.42f),.032f,Ivory);
            }else{
                for(int j=clad;j<=top;j++)
                    g.Box(AtHeight(mid,j*pitch+.115f),V(length,.23f,.21f),j==top?Formwork:Concrete,yaw);
                g.Beam(AtHeight(a,deck+1.12f),AtHeight(b,deck+1.12f),.073f,Gold);
                if(Fine)g.Beam(AtHeight(a,deck+.68f),AtHeight(b,deck+.68f),.052f,Gold);
                if(!timber&&top>clad&&length>3){
                    var screen=AtHeight(mid-inside*.14f,deck-.45f);
                    g.Box(screen,V(length,.91f,.056f),SiteBlue,yaw);
                    g.Box(screen-Vector3.up*.43f,V(length,.071f,.092f),Gold,yaw);
                }
            }
            for(int j=0;j<=bays;j++){
                var p=a+inside*.18f+along*Lerp(.14f,length-.14f,j/(float)bays);
                if(stage<2){
                    g.Box(AtHeight(p,.48f),V(.13f,.86f,.13f),stage==0?Deck:Rebar,yaw);
                    if(stage==1)g.Box(AtHeight(p,.42f),V(.51f,.43f,.51f),Concrete,yaw);
                }else{
                    if(top>clad)g.Box(AtHeight(p,(floor+deck)*.5f),V(.23f,deck-floor,.23f),beam,yaw);
                    if(Fine&&!timber&&j<bays&&length>1.4f){
                        var anchor=AtHeight(p+inside*.13f,deck+.22f);
                        for(int k=-1;k<=1;k++){
                            var bar=anchor+AtHeight(along*(k*.11f),0);
                            g.Beam(bar,bar+Vector3.up*(k==0?.94f:.78f),.039f,Rebar);
                        }
                    }
                    var post=p-inside*.18f;
                    g.Box(AtHeight(post,deck+.66f),V(.072f,.98f,.072f),Gold,yaw);
                    if(Fine&&(j==0||j==bays-1)&&j<bays&&top>clad){
                        var q=p+along*((length-.28f)/bays);
                        g.Beam(AtHeight(p,deck-pitch+.2f),AtHeight(q,deck),.115f,timber?Deck:Rebar);
                    }
                }
            }
        }

        void Scaffold(Vector2 a,Vector2 b,float height,int progress){
            float length=(b-a).magnitude;
            if(length<1.9f||!Fine)return;
            var dir=(b-a)/length;var outwards=new Vector2(dir.y,-dir.x);
            float yaw=Atan2(-dir.y,dir.x)*Rad2Deg;
            int lifts=Max(1,CeilToInt(height/3*Lerp(1,.24f,InverseLerp(77,96,progress))));
            int bays=CeilToInt(length/3.4f);
            for(int j=0;j<=bays;j++){
                var p=Vector2.Lerp(a,b,j/(float)bays)+outwards*.78f;
                float h=lifts*2.8f+1;
                g.Box(AtHeight(p,h/2),V(.085f,h,.085f),Lead,yaw);
                for(int k=0;k<lifts&&j<bays;k++)if((j&1)==0)
                    g.Beam(AtHeight(p,k*2.8f+.19f),AtHeight(p+dir*(length/bays),(k+1)*2.8f),.074f,Steel);
            }
            var mid=(a+b)*.5f;
            for(int j=1;j<=lifts;j++){
                g.Box(AtHeight(mid+outwards*.42f,2.8f*j),V(length,.15f,.75f),Deck,yaw);
                g.Box(AtHeight(mid+outwards*.78f,2.8f*j+.15f),V(length,.21f,.08f),Gold,yaw);
                g.Box(AtHeight(mid+outwards*.78f,2.8f*j+.92f),V(length,.067f,.075f),Steel,yaw);
            }
        }
    }
}
