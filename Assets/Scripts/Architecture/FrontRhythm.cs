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
                mesh.survey?.Attempt(kind,"fitted wall");
                if(!Fine){mesh.survey?.Reject(kind,"detail level");continue;}
                if(kind=="Roof"){mesh.survey?.Reject(kind,"roof filter");continue;}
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
                float projection=Min(1,space/(kind=="Balcony"?.466f:.276f));
                void Piece(float x,float y,float z,float w,float h,float d,Color32 c)=>
                    mesh.Box(point+right*x+Vector3.up*y+outward*(z*projection),V(w,h,d*projection),c,yaw+90);
                bool balcony=kind=="Balcony";
                if(balcony){
                    Piece(0,.04f,.03f,1.73f,.105f,.49f,Stone);
                    Piece(0,.91f,.25f,1.72f,.05f,.06f,Ink);
                    for(int j=-3;j<=3;j++)Piece(j*.28f,.49f,.25f,.036f,.84f,.04f,Ink);
                    for(int j=-1;j<=1;j+=2)Piece(j*.84f,.91f,.02f,.045f,.05f,.49f,Ink);
                }else{
                    Piece(0,0,.07f,1.58f,.125f,.29f,portal?Ivory:Stone);
                    Piece(0,-.085f,.047f,1.39f,.045f,.16f,Lead);
                }
                placed++;mesh.survey?.Placed(kind);
                // Secondary anchor on the new sill or rail, not a kit socket.
                mesh.survey?.Attempt("Planter",balcony?"balcony":"sill");
                if(Pick(7207+seed+i,3)!=0){mesh.survey?.Reject("Planter","density");continue;}
                float h=balcony?.84f:.16f,z=balcony?.32f:.13f;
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
