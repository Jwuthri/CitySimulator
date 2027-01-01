using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        static void TowerFace(Geo g,Vector3 a,Vector3 b,float h,uint seed,int lod,float sill)
        {
            float w=(b-a).magnitude;
            var dir=(b-a)/w;
            var front=Right(dir);
            var up=Vector3.up;
            var rim=(seed>>5)%4==1 ? C(0xfcd792,143) : (seed>>5)%4==2 ? C(0xb7c7d1) : Trim;
            float depth=Min(2.4f,h*.029f);
            var ledge=front*.42f+up*.49f;
            g.Quad(a+ledge,a,b,b+ledge,rim);
            g.Quad(a+ledge-up*depth,a+ledge,b+ledge,b+ledge-up*depth,rim);
            var lower=ledge-up*depth;
            g.Quad(a+lower-up*.86f,a+lower,b+lower,b+lower-up*.86f,Dark);
            if(w<14 || h<36) return;
            int variant=(int)(seed>>9)%5;
            var edge=variant==3 ? Metal : rim;
            if(variant<2)
            {
                int bars=Clamp(FloorToInt(h/23),1,lod==Far ? 3:8);
                for(int i=1;i<=bars;i++)
                {
                    var step=front*.32f-up*(h*i/(bars+1));
                    g.Quad(a+step-up*1.26f,a+step,b+step,b+step-up*1.26f,edge);
                    if(lod!=Far) g.Quad(a+step,a+step-front*.4f,b+step-front*.4f,b+step,edge);
                }
            }
            else
            {
                int bars=variant==4 ? 2:Clamp(FloorToInt(w/10),2,7);
                float wide=variant==4 ? 2.1f:1.24f;
                // Preserve the front plane and width of a medium-distance
                // rib. Its 44 cm bevel and end caps only need boxes up close.
                // A projecting fin ends above the clear storefront or
                // passage. Measure down from the eave, not the roof peak.
                float rib=Min(h,a.y-sill);
                if(rib<=0)return;
                var side=dir*(wide*.5f);
                var face=front*(lod==Mid?.79f:.35f);
                float yaw=lod==Close ? Atan2(-dir.z,dir.x)*Rad2Deg : 0;
                for(int i=0;i<bars;i++)
                {
                    var q=a+dir*(1.37f+(w-2.74f)*i/(bars-1))+face;
                    if(lod!=Close)
                    {
                        g.Quad(q-side-up*rib,q-side,q+side,q+side-up*rib,edge);
                    }
                    else g.Box(q-up*((rib-.26f)*.5f),new Vector3(wide,rib+.26f,.88f),edge,yaw);
                }
            }
        }

        static void TowerRoof(Geo g,Vector3 p,Vector3 x,Vector3 z,float radius,int lod,uint seed)
        {
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            float w=Min(radius*1.34f,33);
            // Vary the silhouette instead of repeating the same four fans
            // on every high-rise, even on the smallest stepped sections.
            uint profile=(seed>>11)%6;
            if(profile==0 && radius>5){
                var glass=C(0x428b9a);
                var frame=C(0xe9b96c);
                g.Cylinder(p,w*.51f,1.24f,Metal,8);
                g.Cylinder(p+Vector3.up*1.23f,w*.44f,w*.23f,glass,8,w*.33f);
                g.Cylinder(p+Vector3.up*(1.23f+w*.23f),w*.35f,.62f,frame,8);
                return;
            }
            float h=Min(w*.48f,3.2f+(seed>>4)%5);
            var up=Vector3.up;
            if(profile==1 || profile==2){
                var edge=profile==1 ? C(0xb16443):C(0x387e89);
                for(int k=0;k<3;k++){
                    float span=w*(1-k*.24f);
                    g.Box(p+up*(h*(k+.5f)*.45f),new Vector3(span,h*.45f,span*.8f),edge,yaw);
                    g.Box(p+up*(h*(k+1)*.45f),new Vector3(span+.42f,.38f,span*.82f),Trim,yaw);
                }
                return;
            }
            g.Box(p+up*(h*.5f),new Vector3(w,h,w*.78f),Metal,yaw);
            var roof=p+up*h;
            if(lod==Close&&w>6){
                // Paired intake ducts bridge fan cabinets behind the antenna.
                float side=(seed&1)==0?1:-1;
                var duct=roof+z*(side*.225f*w)+up*.67f;
                g.Box(duct,new Vector3(.32f*w,.48f,.68f),Metal,yaw);
                for(int band=-1;band<=1;band++)
                    g.Box(duct+x*(band*.095f*w),new Vector3(.085f,.54f,.74f),Trim,yaw);
            }
            g.Box(roof,new Vector3(w+.69f,.84f,w*.81f),Trim,yaw);
            if((seed>>3)%3==1 && p.y>60)
            {
                float mast=Min(21,p.y*.105f);
                g.Box(roof+up*(mast*.5f),new Vector3(.52f,mast,.52f),Vent,yaw);
                g.Box(roof+up*mast,new Vector3(.75f,.96f,.75f),C(0xf04c38,245),yaw);
            }
            // The mechanical penthouse and mast define the skyline. Fans
            // are tiny at medium distances, where a flat grille suffices.
            if(lod==Far || profile==3) return;
            for(int i=-1;i<=1;i+=2)
            {
                var ac=roof+x*(i*w*.286f);
                g.Box(ac+up*.98f,new Vector3(w*.28f,1.23f,w*.59f),Vent,yaw);
                for(int j=-1;j<=1;j+=2)
                {
                    var fan=ac+z*(w*.14f*j)+up*1.6f;
                    if(lod==Close){
                        g.Cylinder(fan,w*.106f,.26f,Dark,8);
                        g.Cylinder(fan+up*.25f,w*.069f,.13f,Metal,8);
                        // Hub and guard bars inside the actual fan housing.
                        g.Cylinder(fan+up*.38f,w*.022f,.06f,Dark,6);
                        for(int bar=-2;bar<=2;bar++)
                            g.Box(fan+up*.415f+x*(bar*w*.032f),
                                new Vector3(.044f,.042f,w*(.196f-.022f*Abs(bar))),Vent,yaw);
                    }else{
                        var u=x*(w*.094f);var v=z*(w*.094f);
                        fan+=up*.025f;
                        g.Quad(fan-u-v,fan+u-v,fan+u+v,fan-u+v,Dark);
                    }
                }
            }
        }
    }
}
