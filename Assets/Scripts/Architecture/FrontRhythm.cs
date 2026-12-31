using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static class PanelPaths
        {
            internal static readonly string[] Names=System.Array.ConvertAll(MidRise,name=>"building/"+name);
        }
        static string[] PanelFamilies=>PanelPaths.Names;
        // Rotate window details within a single architectural family.
        // Every chord and both LODs use the same brick, scale and cornice.
        bool Panel(Tile t,int role,out string name,out string slot,out CityKits.Kit kit){
            int start=(Clamp(t.income==0?1+Pick(5111,3):t.income,1,3)-1)*3+Pick(5112,3);
            // A street cell advances the palette by one step on either axis.
            // Keep the household tier, use address variation for slot rhythms.
            if(t.parcel.Active&&t.parcel.street>=0){
                int road=t.parcel.street;
                start=start/3*3+(road%Grid.N+road/Grid.N)%3;
            }
            int stride=Pick(5114,2)==0?2:5;
            name=slot=null;kit=null;
            for(int k=0;k<MidRise.Length;k++){
                int index=(start+stride*k)%MidRise.Length;
                string family=MidRise[index];
                var candidate=CityKits.Find(PanelFamilies[index]);
                if(candidate==null)continue;
                for(int j=0;j<4;j++){
                    string key=Slots[(2+(Pick(5113+k*29,4)+role+j)%4)*5+3];
                    if(!IsWall(candidate.Get(key))||!IsWall(candidate.Get(key,true)))continue;
                    name=family;slot=key;kit=candidate;
                    return true;
                }
            }
            g.survey?.Reject("Wall","missing part");
            return false;
        }

        void BayDetails(CityKits.Socket[] sockets,Vector3 origin,Vector3 scale,float yaw,float span,Vector3 outward,int seed,bool portal,float clearance){
            var rotation=Quaternion.Euler(0,yaw,0);
            var right=Vector3.Cross(outward,Vector3.up);
            var mesh=g;
            int placed=0;
            for(int i=0;i<sockets.Length;i++){
                var a=sockets[i];
                string kind=a.kind;
                if(mesh.survey!=null)mesh.survey.Attempt(kind,System.FormattableString.Invariant($"fitted wall y{a.at.y:F2} span{a.support.span:F2} roofDelta{a.support.overlap:F2}"));
                if(kind=="Roof"){mesh.survey?.Reject(kind,"vertical panel");continue;}
                var n=rotation*SocketNormal(a.at,a.turn);
                if((kind!="Balcony"&&kind!="Facade")||Vector3.Dot(n,outward)<.95f){mesh.survey?.Reject(kind,"surface");continue;}
                var local=Vector3.Scale(a.at,scale);
                if(Abs(local.z)+.91f>span*.5f||local.y>scale.y*6.12f-1.08f){
                    mesh.survey?.Reject(kind,"clearance");continue;
                }
                if(placed>=2||Pick(6401+seed+i,5)==0){mesh.survey?.Reject(kind,"density");continue;}
                var point=origin+rotation*local;
                // Reserve the actual space between this socket and the street.
                // Compress projections together so rails stay on the slab.
                float space=clearance-Vector3.Dot(point-origin,outward);
                if(space<.085f){mesh.survey?.Reject(kind,"clearance");continue;}
                // The continuous structural wall is behind the panel. Seat
                // the slab in it even across a glazed door or open reveal.
                float embed=Max(.08f,.84f-space);
                bool balcony=kind=="Balcony";
                bool guard=!balcony&&a.support.span*scale.z>=1.72f&&local.y>.72f&&Pick(8212,3)==1;
                if(!Fine&&!balcony){placed++;mesh.survey?.Reject(kind,"detail level");continue;}
                float projection=Min(1,space/(balcony?.67f:guard?.46f:.32f));
                void Piece(float x,float y,float z,float w,float h,float d,Color32 c)=>
                    mesh.Box(point+right*x+Vector3.up*y+outward*(z*projection),V(w,h,d*projection),c,yaw+90);
                float back=embed/projection;
                if(balcony){
                    var rail=Pick(8210,3)==0?Steel:Ink;
                    Piece(0,.04f,(.5f-back)*.5f,1.78f,.14f,.5f+back,Stone);
                    Piece(0,.95f,.46f,1.76f,.055f,.065f,rail);
                    if(Fine){
                        Piece(0,-.055f,.43f,1.74f,.055f,.12f,Lead);
                        Piece(0,.16f,.46f,1.74f,.046f,.048f,rail);
                        bool panel=Pick(8211,3)==0;
                        if(panel)Piece(0,.54f,.451f,1.66f,.72f,.036f,C(0x5c747b));
                        for(int j=-4;j<=4;j++){
                            if(panel&&j%4!=0)continue;
                            Piece(j*.211f,.52f,.46f,.032f,.85f,.036f,rail);
                        }
                        for(int j=-1;j<=1;j+=2){
                            Piece(j*.842f,.95f,(.46f-back)*.5f,.051f,.055f,.46f+back,rail);
                            Piece(j*.842f,.52f,.15f,.042f,.85f,.042f,rail);
                        }
                    }
                }else{
                    float lip=guard?.39f:.215f;
                    Piece(0,0,(lip-back)*.5f,1.58f,.125f,lip+back,portal?Ivory:Stone);
                    Piece(0,-.085f,(lip-back-.09f)*.5f,1.39f,.045f,lip+back-.09f,Lead);
                    if(guard){
                        Piece(0,.47f,.35f,1.56f,.055f,.055f,Ink);
                        for(int j=-4;j<=4;j++)Piece(j*.185f,.26f,.35f,.03f,.42f,.036f,Ink);
                        for(int j=-1;j<=1;j+=2)Piece(j*.74f,.47f,(.35f-back)*.5f,.05f,.055f,.35f+back,Ink);
                    }
                }
                placed++;mesh.survey?.Placed(kind);
                if(!Fine||projection<.53f)continue;
                if(balcony&&projection>.89f&&Bay.World!=1&&Pick(7211+seed+i,5)==0){
                    BalconyKit(mesh,point+Vector3.up*.11f,right,outward,1.58f,seed+i);
                    continue;
                }
                // Secondary anchor on the new sill or rail, not a kit socket.
                mesh.survey?.Attempt("Planter",balcony?"balcony":"sill");
                if(Pick(7207+seed+i,3)!=0){mesh.survey?.Reject("Planter","density");continue;}
                float h=balcony?.84f:guard?.42f:.16f,z=balcony?.49f:guard?.31f:.13f;
                Piece(0,h,z,1.04f,.205f,.24f,ClayPot);
                for(int j=-1;j<=1;j++){
                    var root=point+right*(j*.31f)+Vector3.up*(h+.1f)+outward*(z*projection);
                    MappedArt.Tuft(mesh,root,.31f+.068f*Pick(seed+i+j+8802,3),(uint)Hash(this.seed,seed+i+j),true);
                }
                mesh.survey?.Placed("Planter");
            }
        }
    }
}
