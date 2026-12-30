using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly Dictionary<Vector2Int,Vector3> surveyPins=new();
        static readonly Color32 curbInk=Geo.C(0x71dafa,255),titleInk=Geo.C(0xf1faf5,255);
        static readonly Color32 surveyBase=Geo.C(0x102332,227);
        float pinRadius;
        bool fineSurvey;
        // Fine marks are drawn on the plan only. Buildings and distant rows
        // keep a clean silhouette, with just the lot corners at wide zoom.
        void GridLine(Vector3 a,Vector3 b){
            a.y=b.y=.48f;
            var n=GuideSide((b-a).normalized)*pinRadius;
            GuideBand(a,b,n,n,-.112f,.112f,Geo.C(0xe0f9fb,93));
        }

        void PlotGrid(Vector3 origin,Vector3 across,Vector3 back){
            float width=across.magnitude,depth=back.magnitude;
            for(int u=ZoneStep;u<width-.5f;u+=ZoneStep){
                var p=origin+across*(u/width);
                GridLine(p,p+back);
            }
            for(int v=ZoneStep;v<depth-.5f;v+=ZoneStep){
                var p=origin+back*(v/depth);
                GridLine(p,p+across);
            }
        }

        void PlotGrid(CurveParcel p){
            if(p.RectangleShape){
                PlotGrid(p.Point(0),p.Point(1)-p.Point(0),p.Point(3)-p.Point(0));
                return;
            }
            if(p.free)return;
            // Interpolate the paired edges of each surveyed bend strip. Lines
            // follow the actual curb and never escape the title at the rear.
            float along=0,depth=p.depth*.01f;
            int next=ZoneStep,last=p.ring.Length-1;
            for(int i=0;i<p.Last;i++){
                var a=p.Point(i);var b=p.Point(i+1);
                var c=p.Point(last-i);var d=p.Point(last-i-1);
                float length=Vector3.Distance(a,b);
                for(int v=ZoneStep;v<depth-.5f;v+=ZoneStep)
                    GridLine(Vector3.Lerp(a,c,v/depth),Vector3.Lerp(b,d,v/depth));
                while(next<=along+length){
                    float f=(next-along)/length;
                    GridLine(Vector3.Lerp(a,b,f),Vector3.Lerp(c,d,f));
                    next+=ZoneStep;
                }
                along+=length;
            }
        }
        Vector3 surveyCenter;
        // Reuse the snapping geometry and the quoted polygons. The guides
        // never participate in hit testing or round the purchased dimensions.
        void ShowSurvey(){
            int size=Clamp(RoundToInt(distance/24),2,22);
            if(guideMode==3&&guideSize==size&&guideEnd==hover)return;
            guideMode=3;guideSize=size;guideEnd=hover;
            guideArt.Clear();surveyPins.Clear();
            surveyInk.SetFloat("_Through",view.zoneBuildings?0:.9f);
            fineSurvey=size<=11&&!view.zoneBuildings&&surveyOrder.Count<=24;
            pinRadius=Clamp(size*.091f,.32f,1.12f);
            surveyCenter=frontCursor??Pos(hover%N,hover/N);
            int x=hover%N,z=hover/N;
            if(FreeLot&&fineSurvey){
                // Show the same grid used by free corners before the polygon
                // closes. Keep this local so it never covers the whole city.
                var center=Pos(x,z);
                var extent=ZoneStep*7;
                for(int i=-6;i<=6;i++){
                    var a=center+Vector3.right*(i*ZoneStep);
                    var b=center+Vector3.forward*(i*ZoneStep);
                    GridLine(a-Vector3.forward*extent,a+Vector3.forward*extent);
                    GridLine(b-Vector3.right*extent,b+Vector3.right*extent);
                }
            }
            if(distance<520)Boundaries(x-6,z-6,x+6,z+6,NearbyEdge,true);
            surveyPins.Clear();
            if(surveyOrder.Count<=128){
                bool sparse=!fineSurvey||surveyOrder.Count>12;
                foreach(var (box,parcel) in surveyOrder){
                    if(parcel!=null){
                        if(fineSurvey&&!FreeLot)PlotGrid(parcel);
                        int n=parcel.ring.Length;
                        for(int i=0;i<n;i++){
                            bool corner=parcel.free||i==0||i==parcel.Last||i==parcel.Last+1||i==n-1;
                            SurveyEdge(parcel.Point(i),parcel.Point((i+1)%n),i<parcel.Last,
                                i<=parcel.Last,corner,sparse);
                        }
                    }else{
                        var a=Pos(box.X,box.Z)-new Vector3(8,0,8);
                        var across=Vector3.right*(box.Width*Size);
                        var deep=Vector3.forward*(box.Depth*Size);
                        if(fineSurvey)PlotGrid(a,across,deep);
                        SurveyEdge(a,a+across,false,false,true,sparse);
                        SurveyEdge(a+across,a+across+deep,false,false,true,sparse);
                        SurveyEdge(a+across+deep,a+deep,false,false,true,sparse);
                        SurveyEdge(a+deep,a,false,false,true,sparse);
                    }
                }
            }
            guideArt.Write(guideRibbon);
        }

        bool NewPin(Vector3 point,float spacing){
            var key=Vector2Int.FloorToInt(new Vector2(point.x,point.z)/spacing);
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                if(surveyPins.TryGetValue(key+new Vector2Int(x,z),out var other)&&
                    (point-other).sqrMagnitude<spacing*spacing)return false;
            surveyPins[key]=point;
            return true;
        }

        void NearbyEdge(Vector3 a,Vector3 b,string label){
            var delta=b-a;
            if(((a+b)*.5f-surveyCenter).sqrMagnitude>108*108)return;
            bool property=label=="Property";
            if(property){
                var side=GuideSide(delta.normalized)*pinRadius;
                GuideBand(a,b,side,side,-.11f,.11f,Geo.C(0xe3f5f5,165));
            }
            // Bend samples are much denser than the straight street stations.
            int steps=Max(1,RoundToInt(delta.magnitude/(fineSurvey?ZoneStep:8)));
            for(int i=0;i<steps;i++){
                var point=a+delta*(i/(float)steps);
                if((point-surveyCenter).sqrMagnitude>105*105)continue;
                if(!NewPin(point,fineSurvey?ZoneStep*.82f:6.4f))continue;
                PinRing(point+Vector3.up*.24f,pinRadius*.74f,property?titleInk:curbInk);
            }
        }

        void PinRing(Vector3 point,float radius,Color32 ink){
            GuideDisk(point,radius,surveyBase,false,12);
            GuideDisk(point,.82f*radius,ink,false,12);
            GuideDisk(point,.51f*radius,surveyBase,false,12);
        }

        void SurveyEdge(Vector3 a,Vector3 b,bool frontage,bool curbEnd,bool corner,bool sparse){
            a.y=b.y=.56f;
            var delta=b-a;
            var side=GuideSide(delta.normalized)*pinRadius;
            var color=problem!=null?GuideRed:frontage?curbInk:titleInk;
            GuideBand(a,b,side,side,-.36f,.36f,surveyBase);
            float line=frontage?.23f:.135f;
            GuideBand(a,b,side,side,-line,line,color);
            if(corner)SurveyStake(a,curbEnd&&problem==null?curbInk:color);
            if(sparse)return;
            float length=delta.magnitude;
            for(int j=ZoneStep;j<length-1;j+=ZoneStep){
                var mark=a+delta*(j/length);
                if(NewPin(mark,pinRadius*1.3f))PinRing(mark,pinRadius*.64f,color);
            }
        }

        void SurveyStake(Vector3 point,Color32 color){
            if(!NewPin(point,pinRadius*1.25f))return;
            float r=pinRadius*1.09f;
            PinRing(point,r,color);
            if(view.zoneBuildings)return;
            guideArt.Cylinder(point,r*.38f,r*1.83f,titleInk,6);
            guideArt.Cylinder(point+Vector3.up*(r*1.83f),r*.38f,r*.32f,color,6,.23f*r);
        }
    }
}
