using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
using static Haven.FrontageStudy;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator SurveyDotFlight(Func<string,IEnumerator> photo,Action<bool,string> check){
            void Pose(float x,float z,float range){
                focus=goal=new Vector3(x,3,z);tilt=goalTilt=52;angle=goalAngle=-18;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            IEnumerator Pointer(EventType type,Vector3 point){
                testDirectoryKey=new Event{type=type,button=0,mousePosition=Project(point)*scale};
                for(int frame=0;frame<5&&testDirectoryKey!=null;frame++)yield return null;
                yield return null;
            }
            Vector3 Point(float x,float z)=>new Vector3(x,.52f,z);
            void Aim(Vector3 at,bool start){
                var ui=Project(at)+new Vector2(2,1);
                var mouse=new Vector3(ui.x*scale,Screen.height-ui.y*scale,0);
                hover=Under(mouse,false);
                frontCursor=SurveyPointer(ui,Ground(mouse),start);
                if(start){frontPress=frontCursor;anchor=hover;}
                Preview();
            }
            IEnumerator Pull(Vector3 origin,Vector3 shift,string capture=null){
                yield return Pointer(EventType.MouseDown,origin);
                yield return Pointer(EventType.MouseDrag,origin+shift);
                Debug.Log($"Survey drag {origin} + {shift} · {parcelDrag?.edge} · {parcelDrag?.issue} · {rowError}");
                if(capture!=null)yield return photo(capture);
                yield return Pointer(EventType.MouseUp,origin+shift);
            }
            PickTool(2);ZoneMode(0);design[2]=1;lotSettings[2]=LotRules.Preset(1);
            preferredSize[2]=default;
            Pose(659,767,190);
            var samples=new System.Collections.Generic.List<Curves.Front>();
            Curves.Frontage(tiles,Index(44,47),Index(37,48),samples);
            yield return null;yield return null;
            Vector3 Near(Vector3 at){
                float best=float.MaxValue;Vector3 found=at;
                foreach(var node in surveyMarks)if(node.curb){
                    float gap=(node.point-at).sqrMagnitude;
                    if(gap<best){best=gap;found=node.point;}
                }
                return found;
            }
            if(samples.Count>3){
                var first=Near(samples[0].edge);var end=Near(samples[^1].edge);
                Aim(first,true);yield return null;
                for(int i=1;i<samples.Count-1;i+=2){Aim(Near(samples[i].edge),false);yield return null;}
                Aim(end,false);yield return photo("DotsBend");
                Debug.Log($"Bend dots {first} to {end} · {frontParcels.Count} · {problem}");
                check(DotStroke&&frontParcels.Count>1&&!frontParcels[0].free,"curb dots follow a bend");
            }else check(false,"curved sample");
            Begin(false);Close();SetSpeed(0);cycle=false;clock=localTime=10.5f;
            PickTool(1);design[1]=0;anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(2);ZoneMode(0);design[2]=1;lotSettings[2]=LotRules.Preset(1);
            FixMetres(new Vector2Int(24,24));Pose(794,940,173);
            int funds=wallet.Money;
            yield return null;yield return null;
            Aim(Point(832,936),true);yield return null;
            for(int x=826;x>=736;x-=6){Aim(Point(x,936),false);yield return null;}
            check(DotStroke&&frontParcels.Count==4&&Cm(frontCursor.Value)==new Vector2Int(73600,93600),"reverse drag snaps under preview");
            ZoneMode(0);yield return null;yield return null;
            Aim(Point(736,936),true);
            check(DotStroke&&Cm(frontPress.Value)==new Vector2Int(73600,93600),"snap press to visible curb");
            yield return null;
            for(int x=742;x<832;x+=6){Aim(Point(x,936),false);yield return null;}
            Aim(Point(832,936),false);
            yield return null;Aim(Point(832,936),false);
            check(snappedNode.HasValue&&frontParcels.Count==4,"dot drag creates four lots");
            yield return photo("DotsMulti");
            Commit(true);
            if(!reviewingRow||reviewSites.Count!=4)yield break;
            var a=reviewSites[1];var b=reviewSites[2];rowIndex=1;ReviewQuote();
            Pose(778,949,93);yield return null;yield return null;
            var side=a.Point(1)+Vector3.forward*4+Vector3.up*.52f;
            yield return Pull(side,Vector3.right*2,"DotsShared");
            check(reviewSites[1].ring.Length==5&&reviewSites[2].ring.Length==5&&
                !reviewSites[1].Overlaps(reviewSites[2]),"one dot creates matching shared corners");
            if(reviewSites[1]!=a)UndoBatch();
            check(reviewSites[1]==a&&reviewSites[2]==b,"undo both halves of a shared edge");
            Pose(858,946,121);ZoneMode(3);yield return null;yield return null;
            var path=new[]{Point(840,936),Point(868,936),Point(868,960),Point(856,968),Point(840,960),Point(840,936)};
            foreach(var pt in path){
                Aim(pt,true);
                Debug.Log($"Draw {pt} -> {frontCursor} · {corners.Count} · {problem}");
                if(corners.Count==3)yield return photo("DotsDraw");
                ClickCorner();anchor=-1;yield return null;
            }
            check(reviewingRow&&reviewSites.Count==5&&reviewSites[4].ring.Length==5,"draw five corners and append");
            if(!reviewingRow||reviewSites.Count!=5)yield break;
            var old=reviewSites[4];
            yield return Pull(path[3],new Vector3(-4,0,4),"DotsCorner");
            var edited=reviewSites[4];
            check(edited!=old&&edited.ring[3]==new Vector2Int(85200,97200),"move free corner on both axes");
            yield return Pull(edited.Point(3)+Vector3.up*.52f,Vector3.back*46);
            check(reviewSites[4]==edited&&wallet.Money==funds,"reject crossing and preserve batch");
            Pose(817,934,197);yield return photo("DotsBatch");
            int bill=rowBill;BuyBatch();
            check(!HasBatch&&wallet.Money==funds-bill&&ParcelBook.For(tiles).sites.Count==5,"one purchase of row and custom parcel");
            check(Curves.Restore(edited,tiles)?.SameQuote(edited)==true,"edited polygon survives restoration");
            UndoEdit();
            check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0,"undo entire dot purchase");
        }
    }
}
