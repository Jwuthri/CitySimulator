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
        Vector3 surveyCenter;
        // Reuse the snapping geometry and the quoted polygons. The guides
        // never participate in hit testing or round the purchased dimensions.
        void ShowSurvey(){
            int size=Clamp(RoundToInt(distance/24),2,22);
            if(guideMode==3&&guideSize==size&&guideEnd==hover)return;
            guideMode=3;guideSize=size;guideEnd=hover;
            guideArt.Clear();surveyPins.Clear();
            surveyInk.SetFloat("_Through",view.zoneBuildings?0:.9f);
            pinRadius=Clamp(size*.175f,.52f,1.8f);
            surveyCenter=frontCursor??Pos(hover%N,hover/N);
            int x=hover%N,z=hover/N;
            if(distance<520)Boundaries(x-6,z-6,x+6,z+6,NearbyEdge,true);
            surveyPins.Clear();
            if(surveyOrder.Count<=128){
                bool sparse=surveyOrder.Count>12||view.zoneBuildings;
                foreach(var (box,parcel) in surveyOrder){
                    if(parcel!=null){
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
            int steps=Max(1,RoundToInt(delta.magnitude/8));
            for(int i=0;i<steps;i++){
                var point=a+delta*(i/(float)steps);
                if((point-surveyCenter).sqrMagnitude>105*105)continue;
                if(!NewPin(point,6.4f))continue;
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
            if(corner)SurveyStake(a,curbEnd&&problem==null?curbInk:color,true);
            if(sparse)return;
            int steps=Max(1,RoundToInt(delta.magnitude/8));
            for(int j=1;j<steps;j++)SurveyStake(a+delta*(j/(float)steps),color,false);
        }

        void SurveyStake(Vector3 point,Color32 color,bool corner){
            if(!NewPin(point,pinRadius*1.25f))return;
            float r=pinRadius*(corner?1.09f:.78f);
            PinRing(point,r,color);
            if(view.zoneBuildings)return;
            guideArt.Cylinder(point,r*.38f,r*1.83f,titleInk,6);
            guideArt.Cylinder(point+Vector3.up*(r*1.83f),r*.38f,r*.32f,color,6,.23f*r);
        }
    }
}
