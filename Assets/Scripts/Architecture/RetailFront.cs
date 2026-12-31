using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // The door remains on the survey line. The two deep window cases
        // project around it, leaving a recessed, flush-access vestibule.
        void RetailFront(float front,float width,float pitch,string trade,bool shut){
            var o=V(0,0,front);
            int style=Pick(8239,3);
            bool classic=style==0,urban=style==1;
            var enamel=urban?C(0x353a3b):classic?Shade(ShopPaint,.69f):C(0x77513a);
            var trim=classic?Shade(ShopPaint,1.23f):urban?C(0x626765):C(0xb38a62);
            // The enamel uses the same condition map as the render. Keep the
            // brass, glass, lettering and lamps out of the masonry pass.
            if(g.urbanSurfaces)enamel.a=22;
            var gold=C(0xcdae72);
            var shade=Shade(enamel,.53f);
            var stone=FinishPaint(Pick(13753,2)==0?0xb1a694:0xd3c5ac,22);
            float cap=Min(3.61f,pitch-.32f),band=Min(.73f,cap-2.23f);
            float head=cap-band,half=width*.5f;
            float door=width<9.6f?.942f:1.064f;
            float span=half-door-.69f;
            float sill=urban?.32f:classic?.61f:.458f;
            // A full-width fascia with an upper drip, lower bead and lamps.
            B(0,cap*.5f,front-.062f,width,cap,.127f,enamel);
            B(0,(cap+head)*.5f,front-.304f,width-.12f,band,.489f,enamel);
            B(0,cap-.013f,front-.34f,width+.046f,.091f,.62f,trim);
            B(0,cap+.04f,front-.347f,width+.082f,.04f,.655f,Lead);
            B(0,head+.028f,front-.319f,width-.07f,.071f,.52f,trim);
            B(0,cap-.074f,front-.554f,width-.12f,.05f,.057f,shade);
            B(0,cap-.112f,front-.564f,width-.159f,.019f,.026f,gold);
            if(pitch-cap>.59f){
                float lintel=pitch-cap-.25f;
                B(0,cap+lintel*.5f,front-.064f,width-.12f,lintel,.139f,stone);
                for(int i=-2;i<=2;i++)
                    B(i*width*.188f,cap+lintel*.56f,front-.155f,width*.161f,lintel*.5f,.105f,Shade(stone,.89f));
            }
            float textY=(cap+head)*.5f;
            float size=Min(.419f,band*.557f);
            float label=Min(width*.56f,size*(trade.Length*12-4)/9);
            ShopTitle(V(0,textY,front-.568f),trade,label,size,classic?C(0xe1c889,82):C(0xffefcd,111),!urban);
            for(int s=-1;s<=1;s+=2){
                float lineStart=label*.5f+.31f;
                float len=half-lineStart-.32f;
                B(s*(lineStart+len*.5f),textY,front-.559f,len,.024f,.014f,gold);
                if(!urban)B(s*lineStart,textY,front-.566f,.096f,.096f,.018f,gold);
                float lamp=s*Min(half-.65f,label*.5f+.54f);
                g.Beam(V(lamp,cap-.056f,front-.61f),V(lamp,cap+.139f,front-.826f),.042f,Ink);
                g.Beam(V(lamp,cap+.139f,front-.826f),V(lamp,cap+.083f,front-.986f),.042f,Ink);
                g.Cylinder(V(lamp,cap-.036f,front-.986f),.149f,.122f,enamel,9,.064f);
                g.Cylinder(V(lamp,cap-.047f,front-.986f),.106f,.017f,Light,9);

                float x=s*(door+.31f+span*.5f);
                for(int j=0;j<2;j++){
                    float at=s*(j==0?door+.148f:half-.196f);
                    float w=j==0?.294f:.376f;
                    B(at,head*.5f,front-.26f,w,head,.493f,enamel);
                    B(at,.228f,front-.29f,w+.054f,.413f,.537f,shade);
                    B(at,head-.094f,front-.305f,w+.068f,.156f,.565f,trim);
                    B(at,head-.216f,front-.276f,w+.027f,.064f,.529f,trim);
                    for(int k=-1;k<=1;k++)
                        B(at+k*w*.288f,head*.535f,front-.527f,classic?.048f:.025f,head-.78f,.046f,k==0&&!classic?gold:trim);
                }
                // A panelled stall riser and stone window board.
                B(x,sill*.5f,front-.246f,span,sill,.435f,enamel);
                B(x,.106f,front-.27f,span,.157f,.513f,shade);
                int panels=Max(2,RoundToInt(span/.97f));
                float step=span/panels;
                for(int k=0;k<panels;k++){
                    float u=x+(k+.5f-panels*.5f)*step;
                    B(u,(sill+.143f)*.5f,front-.47f,step-.081f,sill-.193f,.028f,trim);
                    B(u,(sill+.143f)*.5f,front-.487f,step-.134f,sill-.25f,.015f,enamel);
                }
                B(x,sill,front-.338f,span+.058f,.076f,.484f,stone);
                if(shut){
                    B(x,(head+sill)*.5f,front-.27f,span,head-sill,.11f,Lead);
                    for(float y=sill+.098f;y<head;y+=.147f)B(x,y,front-.34f,span,.021f,.052f,Steel);
                    continue;
                }
                float rail=head-.41f;
                // The pane shader treats openings over five metres as curtain
                // walls. Split the display at its two real glazing bars.
                for(int k=-1;k<=1;k++){
                    float paneX=x+k*span*.399f;
                    float paneW=span*(k==0?.596f:.202f);
                    Window(o,0,paneX,(head+sill)*.5f,.148f,paneW,head-sill,Pane(162+s*5+k));
                }
                for(int k=-1;k<=1;k+=2){
                    B(x+k*(span*.5f-.035f),(head+sill)*.5f,front-.326f,.07f,head-sill,.344f,shade);
                    float lightX=x+span*.215f*k;
                    float bulb=rail-.254f;
                    g.Cylinder(V(lightX,bulb+.076f,front-.292f),.013f,.203f,Ink,5);
                    g.Cylinder(V(lightX,bulb,front-.292f),.122f,.114f,gold,8,.051f);
                    g.Cylinder(V(lightX,bulb-.018f,front-.292f),.099f,.026f,Light,8);
                }
                B(x,rail,front-.365f,span,.073f,.127f,enamel);
                for(int k=1;k<panels;k++)
                    B(x+(k-panels*.5f)*step,(head+rail)*.5f,front-.368f,.04f,head-rail,.092f,trim);
                for(int k=-1;k<=1;k+=2){
                    float u=x+span*.298f*k;
                    B(u,(rail+sill)*.5f,front-.43f,.058f,rail-sill,.083f,enamel);
                    B(u,(rail+sill)*.5f,front-.478f,.019f,rail-sill,.016f,gold);
                }
                DisplayStock(x,front-.281f,sill+.042f,span*.54f,trade,s);
                if(head>=2.52f&&!urban)
                    ShopCanvas(x,front,span+.069f,head,classic);
                else{
                    B(x,head-.044f,front-.531f,span,.086f,.794f,enamel);
                    B(x,head-.099f,front-.878f,span,.051f,.055f,gold);
                }
            }
            // Double doors, brass kick plates, push rails, fanlight and hours.
            float doorTop=Min(head-.055f,2.347f);
            Window(o,0,0,head*.5f,.151f,door*2,head,Pane(904),true);
            B(0,doorTop,front-.211f,door*2,.097f,.094f,trim);
            for(int s=-1;s<=1;s+=2){
                B(s*.039f,doorTop*.5f,front-.212f,.066f,doorTop,.115f,enamel);
                B(s*door*.5f,.182f,front-.201f,door-.096f,.242f,.063f,gold);
                B(s*door*.5f,.99f,front-.205f,door-.04f,.071f,.092f,enamel);
                B(s*.148f,1.123f,front-.329f,.035f,.429f,.039f,gold);
                for(int j=-1;j<=1;j+=2)B(s*.148f,1.123f+j*.186f,front-.269f,.048f,.036f,.121f,gold);
            }
            B(-.514f,1.446f,front-.188f,.381f,.46f,.018f,Ivory);
            for(int j=0;j<5;j++)B(-.514f,1.571f-j*.068f,front-.207f,j==0?.28f:.182f,.024f,.022f,shade);
            if(!shut&&cap>3.05f)BladeSign(half-.196f,front,cap,enamel,gold,trade);
        }

        void ShopCanvas(float center,float front,float width,float head,bool rounded){
            int stripes=2*RoundToInt(width/.616f)+1;
            float step=width/stripes;
            int folds=rounded?5:3;
            for(int i=0;i<stripes;i++){
                var color=i%2==0||!rounded&&i!=1&&i!=stripes-2?Shade(ShopPaint,.91f):C(0xd9caad);
                if(g.urbanSurfaces)color.a=22;
                float x=center+i*step-width*.5f;
                var u=Vector3.right*step;
                var start=V(x,head-.053f,front-.48f);
                float drop=Min(.455f,head-2.34f);
                var p=start;
                for(int k=1;k<=folds;k++){
                    float a=k*PI*.5f/folds;
                    float fall=rounded?1-Cos(a):Sin(a);
                    var q=start+V(0,-drop*fall,-.54f*Sin(a));
                    // The unsupported cloth dips between the stitched ribs.
                    // Split on the centre seam to catch alternating light.
                    var mid=u*.5f;
                    var fold=mid-Vector3.up*.029f;
                    var oldMid=k==1?mid:fold;
                    var newMid=k==folds?mid:fold;
                    var shadow=Shade(color,.88f);
                    g.Quad(q,p,p+oldMid,q+newMid,shadow,shadow,color,color);
                    g.Quad(q+newMid,p+oldMid,p+u,q+u,color,color,shadow,shadow);
                    var under=Shade(color,.62f);
                    g.Quad(p,q,q+newMid,p+oldMid,under);
                    g.Quad(p+oldMid,q+newMid,q+u,p+u,under);
                    if(i==0||i==stripes-1){
                        var side=i==0?Vector3.zero:u;
                        var hub=V(x,head-.053f-drop,front-.48f)+side;
                        if(i==0)g.Tri(hub,q,p,color);else g.Tri(hub,p+side,q+side,color);
                    }
                    p=q;
                }
                var skirt=p-Vector3.up*.129f;
                var hem=Shade(color,.78f);
                g.Quad(skirt,p,p+u,skirt+u,hem,color,color,hem);
                if(rounded){
                    var a=skirt+u*.21f-Vector3.up*.049f;
                    var b=skirt+u*.79f-Vector3.up*.049f;
                    g.Quad(a,skirt,skirt+u,b,hem);
                    g.Beam(a,b,.015f,C(0xb8a27b));
                }else g.Beam(skirt,skirt+u,.017f,C(0xb8a27b));
            }
        }

        void BladeSign(float x,float front,float cap,Color32 enamel,Color32 gold,string trade){
            float z=front-1.145f,y=cap-.59f;
            B(x,cap-.082f,front-.97f,.065f,.054f,1.04f,Ink);
            for(int s=-1;s<=1;s+=2)B(x,cap-.235f,z+s*.204f,.035f,.25f,.041f,gold);
            B(x,y,z,.124f,.619f,.715f,gold);
            B(x,y,z,.145f,.562f,.662f,enamel);
            for(int s=-1;s<=1;s+=2){
                var center=V(x+s*.08f,y,z);
                int face=s==1?1:3;
                Lettering(center,Local(face,1,0,0),Local(face,0,0,1),trade.Substring(0,1),.058f);
            }
        }
    }
}
