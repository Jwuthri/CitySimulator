using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator SelectionFlight()
        {
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            void CameraAt(float x,float y,float z,float yaw,float pitch,float range){
                focus=new Vector3(x,y,z);angle=yaw;tilt=pitch;distance=range;PlaceCamera();
            }
            IEnumerator Frame(string name){
                for(int i=0;i<9;i++)yield return null;
                yield return new WaitForEndOfFrame();
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                img.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);img.Apply();
                File.WriteAllBytes(dir+name+".png",img.EncodeToPNG());Destroy(img);
            }
            void Hit(float x,float y,float z,int seed){
                var pointer=cam.WorldToScreenPoint(new Vector3(x,y,z));
                hover=Under(pointer,true);
                Debug.Log($"Pick screen {pointer} lot {hover} feature {pointerBuilding.feature?.seed} expected {seed}");
                if(hover<0||pointerBuilding.feature?.seed!=seed)Debug.LogError("Pick failed at "+pointer);
            }

            rate=0;
            yield return null;
            int ordinary=System.Array.FindIndex(tiles,t=>t.kind==Kind.Homes && t.level>0);
            selected=ordinary;panel=Panel.Inspect;Preview();
            yield return Press(W-108,561);
            yield return Press(W-133,280);
            if(tiles[ordinary].kind!=Kind.Empty)Debug.LogError("Pick failed ordinary demolition");
            UndoEdit();
            if(tiles[ordinary].kind!=Kind.Homes)Debug.LogError("Pick failed ordinary undo");
            Begin(true,null,false,5);
            rate=0;
            CameraAt(1935,19,4146,125,44,102);
            for(int i=0;i<25;i++)yield return null;
            const int seed=753305225;
            Hit(1930,33,4136,seed);
            Hit(1945,33,4155,seed);
            // The 26 m building at the front hides the bottom of its taller neighbor.
            Hit(1921.4f,20,4143.4f,324382970);
            Hit(1921.4f,30,4143.4f,seed);
            CameraAt(1935,19,4146,56,41,123);
            for(int i=0;i<8;i++)yield return null;
            Hit(1924,23,4134,seed);
            Hit(1945,33,4155,seed);
            if(hover>=0){InspectAtPointer();Preview();}
            yield return Frame("ParisBuilding");
            if(inspectedBuilding.feature?.useKind!=Kind.Homes || inspectedBuilding.feature.useDesign!=2 ||
               tiles[selected].kind!=Kind.Homes)Debug.LogError("Pick failed apartment use");
            if(selected<0||preview[selected].a!=0)Debug.LogError("Pick failed to remove lot overlay");
            CameraAt(1935,20,4146,178,62,128);
            yield return Frame("ParisRoof");
            Hit(1930,33,4136,seed);
            quick=true;
            yield return Frame("ParisFast");
            quick=false;
            Close();
            PickTool(10);
            Hit(1930,33,4136,seed);
            Preview();
            if(brush.Count!=1 || brush[0]!=132729)Debug.LogError("Pick failed to preview the mapped building");
            yield return Frame("ParisClear");
            PickTool(0);
            CameraAt(1719,19,3775,139,57,164);
            yield return null;
            Hit(1708,31,3774,914291632);
            if(hover>=0){InspectAtPointer();Preview();}
            if(inspectedBuilding.feature?.parts==null)Debug.LogError("Pick failed to resolve multiple building parts");
            yield return Frame("ParisWings");
            var wings=inspectedBuilding.feature.parts;
            yield return Press(W-108,561);
            if(panel!=Panel.ConfirmClear)Debug.LogError("Pick failed opening demolition prompt");
            yield return Frame("ConfirmBuilding");
            yield return Press(W-133,280);
            var site=RealRegion.Current.Site(selected);
            if(site==null || panel!=Panel.Site || tiles[selected].kind!=Kind.Empty ||
               System.Array.Exists(wings,part=>part.site!=site)){
                Debug.LogError("Pick failed removing all wings");
                Application.Quit();yield break;
            }
            int slot=selected;
            Debug.Log($"Pick cleared {wings.Length} wings, site {site.Origin} size {site.fit.half*2}");
            yield return Frame("ClearedSite");
            PickTool(0);
            CameraAt(site.Origin.x,1,site.Origin.z,139,81,112);
            yield return null;
            hover=Under(cam.WorldToScreenPoint(site.Origin),true);
            InspectAtPointer();Preview();
            if(panel!=Panel.Site || selected!=slot)Debug.LogError("Pick failed reopening vacant site");
            yield return Press(W-130,230);
            if(replacement!=3)Debug.LogError("Pick failed selecting shops");
            yield return Press(W-280,230);
            yield return Press(263,189);
            yield return Press(353,319);
            int cost=Catalog.Price(ChoiceFor(2)),money=wallet.Money;
            yield return Press(W-200,497);
            var home=tiles[slot];
            if(!home.infill || home.kind!=Kind.Homes || home.design!=2 || home.income!=3 ||
               home.build<=0 || wallet.Money!=money-cost)Debug.LogError("Pick failed building replacement");
            CameraAt(site.Origin.x,7,site.Origin.z,139,55,107);
            noticeEnd=0;
            for(int i=0;i<home.build;i++){
                SingleDay();
                if(i==home.build/2)yield return Frame("Rebuilding");
            }
            if(tiles[slot].build>0 || tiles[slot].level==0)Debug.LogError("Pick failed finishing replacement");
            noticeEnd=0;
            CameraAt(1719,12,3775,139,57,152);
            yield return Frame("Replacement");
            BuildingHit FromAbove()=>view.PickBuilding(new Ray(site.Origin+Vector3.up*180,Vector3.down));
            if(FromAbove().lot!=slot)Debug.LogError("Pick failed on replacement");
            Save(true);FinishSave();LoadCity(true);rate=0;noticeEnd=0;
            site=RealRegion.Current.Site(slot);
            if(site==null || site.parts.Length!=wings.Length || !tiles[slot].infill || tiles[slot].design!=2)
                Debug.LogError("Pick failed saving replacement");
            yield return Frame("RestoredSite");
            // Exercise the previous save layout in the diagnostic sandbox.
            var previous=SnapshotNow();previous.version=4;
            previous.state.InheritedPower=previous.state.InheritedWater=1;
            int rosterSize=previous.state.Citizens.Length;
            int displacedId=previous.state.Citizens[0].Id;
            previous.state.Citizens[0].Home=125605;
            WriteSave(FileName(),previous);
            var migrated=ReadSave(FileName());
            if(migrated.state.InheritedWater<=1 || migrated.state.InheritedPower<=1 ||
               migrated.source.Site(slot)==null || !migrated.tiles[slot].infill ||
               migrated.tiles[125605].kind!=Kind.Shops || migrated.state.Citizens.Length!=rosterSize ||
               !System.Array.Exists(migrated.state.Citizens,c=>c.Id==displacedId && migrated.tiles[c.Home].kind==Kind.Homes))
                Debug.LogError("Pick failed v4 map migration");
            else Debug.Log("Pick v4 migration checked");
            migrated=null;previous=null;
            PickTool(10);pointerBuilding=FromAbove();hover=pointerBuilding.lot;
            Preview();Commit();
            if(panel!=Panel.Site || tiles[slot].kind!=Kind.Empty)Debug.LogError("Pick failed clearing replacement");
            UndoEdit();
            if(!tiles[slot].infill)Debug.LogError("Pick failed undo replacement removal");
            // Two separate buildings can have the exact same simulation owner.
            MapFeature first=null,second=null;
            var region=RealRegion.Current;
            foreach(var group in region.regions){
                if(group==null)continue;
                foreach(var f in group){
                    if(f.type!=1 || f.parts!=null || !region.CanClear(f,tiles) || f.minHeight>0)continue;
                    var other=group.Find(b=>b.type==1 && b!=f && b.tile==f.tile && b.site==null && b.parts==null);
                    if(other!=null){first=f;second=other;break;}
                }
                if(first!=null)break;
            }
            int shared=first.tile;
            var old=tiles[shared];
            PickTool(10);pointerBuilding=new BuildingHit{lot=shared,feature=first};hover=shared;Preview();Commit();
            if(first.site==null || selected==shared || second.site!=null || !tiles[shared].mapped ||
               tiles[shared].kind!=old.kind || tiles[shared].people!=old.people || region.heights[shared]<=0)
                Debug.LogError("Pick failed preserving shared neighbor");
            int spare=selected;
            replacement=5;BuildHere(first.site);
            if(!tiles[spare].infill || tiles[spare].kind!=Kind.Park || !tiles[shared].mapped ||
               tiles[shared].kind!=old.kind || second.site!=null)Debug.LogError("Pick failed rebuilding beside shared neighbor");
            UndoEdit();
            if(tiles[spare].kind!=Kind.Empty || first.site==null)Debug.LogError("Pick failed undo shared site construction");
            UndoEdit();
            if(first.site!=null || second.site!=null || !tiles[shared].mapped)
                Debug.LogError("Pick failed undo mapped removal");
            Debug.Log($"Pick checked demolition, construction, save, reload, undo and neighbors {first.seed}/{second.seed}");
            bool tested=false;
            foreach(var group in region.regions){
                if(group==null)continue;
                foreach(var f in group){
                    if(f.type!=1 || f.parts!=null || f!=region.Principal(f.tile) || !region.CanClear(f,tiles))continue;
                    var other=group.Find(b=>b.type==1 && b!=f && b.tile==f.tile && b.parts==null && b.useKind!=f.useKind);
                    if(other==null || group.FindAll(b=>b.type==1 && b.tile==f.tile).Count!=2)continue;
                    int id=f.tile;
                    ClearBuilding(new BuildingHit{lot=id,feature=f});
                    if(region.Principal(id)!=other || tiles[id].kind!=other.useKind || other.site!=null)
                        Debug.LogError("Pick failed switching shared use");
                    UndoEdit();
                    if(tiles[id].kind!=f.useKind || region.Principal(id)!=f)
                        Debug.LogError("Pick failed restoring shared use");
                    tested=true;break;
                }
                if(tested)break;
            }
            if(!tested)Debug.LogError("Pick failed to find distinct uses");
            Begin(true,null,false,5);rate=0;yield return null;
            Close();
            IEnumerator InspectUse(int id,int seed,Kind kind,int design,int special,string shot){
                var f=RealRegion.Current.Principal(id);
                if(f==null || f.seed!=seed || f.useKind!=kind || f.useDesign!=design || f.specialUse!=special ||
                   tiles[id].kind!=kind || tiles[id].design!=design){
                    Debug.LogError("Pick failed use for "+shot);yield break;
                }
                var pos=f.pickBounds.center;
                CameraAt(pos.x,f.height*.5f,pos.z,147,51,Mathf.Max(112,2.8f*f.pickBounds.size.magnitude));
                hover=id;pointerBuilding=new BuildingHit{lot=id,feature=f};
                InspectAtPointer();Preview();
                if(UseTitle(inspectedBuilding.feature)!=UseTitle(f))Debug.LogError("Pick failed grouped title for "+shot);
                Debug.Log($"Pick {shot} {UseTitle(f)} ({UseSource(f)}) lot {id}, {tiles[id].people} people");
                yield return Frame(shot);Close();
            }
            yield return InspectUse(125605,771614137,Kind.Shops,3,0,"HotelUse");
            yield return InspectUse(134728,226769351,Kind.Shops,2,0,"OfficeUse");
            yield return InspectUse(123570,78170115,Kind.School,2,0,"SchoolUse");
            yield return InspectUse(117922,642052472,Kind.Clinic,2,0,"HospitalUse");
            yield return InspectUse(130113,598739057,Kind.Homes,2,16,"MixedUse");
            CameraAt(1780,152,4015,21,32,691);
            for(int i=0;i<25;i++)yield return null;
            hover=Under(cam.WorldToScreenPoint(new Vector3(1780,163,4015)),true);
            if(hover>=0){InspectAtPointer();Preview();}
            if(!inspectedBuilding.monument)Debug.LogError("Pick failed on tower");
            yield return Frame("ParisTower");
            Close();
            hideUI=true;rate=1;
            CameraAt(1448,3,4336,137,51,234);
            for(int i=0;i<55;i++)yield return null;
            yield return Frame("ParisPool");
            CameraAt(1456,2,4328,136,34,109);
            yield return Frame("ParisBasin");
            CameraAt(1490,6,4290,-40,32,340);
            yield return Frame("ParisQuay");
            CameraAt(1986,6,3812,-42,34,179);
            yield return Frame("ParisGardens");
            CameraAt(2160,7,4072,31,60,186);
            yield return Frame("ParisTraffic");
            CameraAt(2202,7,4065,-11,48,123);
            yield return Frame("ParisAvenue");
            CameraAt(1714,6,4202,92,25,286);
            yield return Frame("ParisRiver");
            CameraAt(1690,3,4161,113,23,81);
            for(int i=0;i<35;i++)yield return null;
            yield return Frame("ParisMarket");
            CameraAt(1780,119,4015,26,31,890);
            for(int i=0;i<42;i++)yield return null;
            yield return Frame("ParisDay");
            clock=17.45f;
            yield return Frame("ParisSunset");
            clock=22;
            yield return Frame("ParisNight");
            hideUI=false;
            Debug.Log("Pick flight finished");
            Application.Quit();
        }
    }
}
