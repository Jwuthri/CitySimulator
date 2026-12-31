using System;
using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        Vector3 LayerCenter(LiveParisSession s)=>s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus;
        void PickPlace(LiveParisSession s,ParisLayers.Place p){
            s.layers.selected=p;s.pan=false;
            if(!s.map&&outskirts.Surveyed(p.position))LiveLook(p.position,670,8,58);
            else{
                s.map=true;atlasCenter=new Vector2(p.position.x,p.position.z);atlasScale=.15f;
            }
        }
        void LayerBoard(LiveParisSession s,float x,float y){
            var l=s.layers;
            int Pager(int n,int count,ref int index){
                int pages=Max(1,CeilToInt(count/(float)n));
                index=Clamp(index,0,pages-1);
                if(Button(R(x,H-116,85,32),"Prev")&&index>0)index--;
                Txt(R(x+90,H-116,162,32),$"{index+1}   /   {pages}",14,LiveMuted,true,1);
                if(Button(R(x+257,H-116,85,32),"Next")&&index<pages-1)index++;
                return n*index;
            }
            bool Row(string title,string caption,bool active,Color colour){
                var r=R(x,y,342,53);
                Fill(r,active?Solid(0x23514c):r.Contains(mouseUI)?Solid(0x313e45):Solid(0x222a33),6);
                Fill(R(x+7,y+12,3,29),colour,1);
                Txt(R(x+18,y+3,316,24),ParisShort(title,48),14,White,true);
                Txt(R(x+18,y+26,316,23),ParisShort(caption,51),13,LiveMuted);
                y+=57;return Action(r);
            }
            var layer=l.active;
            if(layer==null){
                if(Button(R(x,y,272,34),l.typing?l.search+"|":l.search==""?"Search datasets…":l.search,l.typing))l.typing=true;
                if(Button(R(x+277,y,65,34),"Clear")){l.search="";l.Filter();}
                y+=41;
                if(Button(R(x,y,108,31),"Map layers",!l.all&&!l.nearby)){l.all=l.nearby=false;l.Filter();}
                if(Button(R(x+112,y,113,31),"Central Paris",l.nearby)){l.nearby=true;l.all=false;l.Filter();}
                if(Button(R(x+229,y,113,31),"All sources",l.all)){l.all=true;l.nearby=false;l.Filter();}
                y+=35;
                Txt(R(x,y,342,29),$"{l.matches.Count:N0} results   ·   Search French titles or providers",13,Mint,true);
                y+=33;
                int take=Max(1,(int)((H-y-120)/57)),start=Pager(take,l.matches.Count,ref l.page);
                for(int i=start;i<Min(start+take,l.matches.Count);i++){
                    var item=l.matches[i];
                    if(Row(item.Name,(item.Mapped?"Map":"Source")+"    /    "+item.host+"    "+item.date,false,item.Mapped?Mint:LiveMuted)){
                        l.Load(item,LayerCenter(s),0,s.data.now);s.page=0;return;
                    }
                }
                return;
            }
            if(Button(R(x,y,116,32),"All datasets")){l.Clear();return;}
            if(Button(R(x+123,y,97,32),"Source ↗"))Application.OpenURL(layer.Source);
            if(layer.Mapped&&Button(R(x+227,y,115,32),"Search here")){
                l.Load(layer,LayerCenter(s),0,s.data.now);s.page=0;return;
            }
            y+=42;
            Txt(R(x,y,342,27),ParisShort(layer.Name,49),17,White,true);
            Txt(R(x,y+27,342,22),ParisShort(layer.publisher,48),13,Mint);
            Txt(R(x,y+49,342,22),ParisShort(string.IsNullOrEmpty(layer.license)?"See publisher for terms":layer.license,47),12,LiveMuted);
            Txt(R(x,y+71,342,22),"Catalogue date   "+layer.date,13,LiveMuted);
            y+=100;
            if(!layer.Mapped){
                Txt(R(x,y,342,54),"Catalogue entry only. Open Source for details.\nNo records downloaded.",14,LiveMuted);
                return;
            }
            var status=l.feed.Busy?"Looking within 10 km…":l.feed.issue!=null?l.feed.issue+"   ·   Try again later":
                l.total==0?"No results within 10 km. Pan and search again.":
                $"{l.offset+1}–{Min(l.offset+100,l.total)} of {l.total:N0}   ·   10 km   ·   Fetched {l.feed.Status(s.data.now)}";
            Txt(R(x,y,342,26),status,13,l.feed.issue!=null?Gold:Mint,true);
            y+=33;
            if(l.total>100){
                if(l.offset>0&&Button(R(x,y,166,31),"Previous 100")){l.Load(layer,l.origin,l.offset-100,s.data.now);s.page=0;return;}
                if(l.total>l.offset+100&&l.offset<9900&&Button(R(x+173,y,169,31),"Next 100")){
                    l.Load(layer,l.origin,l.offset+100,s.data.now);s.page=0;return;
                }
                y+=39;
            }
            if(l.places.Count==0)return;
            int rows=Max(1,(int)((H-y-120)/57)),first=Pager(rows,l.places.Count,ref s.page);
            for(int i=first;i<Min(first+rows,l.places.Count);i++){
                var p=l.places[i];
                if(Row(p.title,p.summary,p==l.selected,PlaceTint(p)))PickPlace(s,p);
            }
        }
        void LayerDetail(LiveParisSession s){
            var p=s.layers.selected;
            if(p==null)return;
            int take=Min(10,p.facts.Count);
            float y=H-145-23*take;
            var box=R(16,y,560,H-75-y);
            BlockInput(box);Fill(box,LiveSurface,10);
            Txt(R(33,y+8,427,27),ParisShort(p.title,55),17,White,true);
            Txt(R(33,y+36,427,22),ParisGeo.Coordinates(p.position),13,Mint);
            if(p.facts.Count>take&&Button(R(311,y+34,143,24),$"More   {p.factPage+1} / {(p.facts.Count+take-1)/take}"))
                p.factPage=(p.factPage+1)%((p.facts.Count+take-1)/take);
            if(Button(R(474,y+13,87,32),"Close"))s.layers.selected=null;
            y+=60;
            for(int i=take*p.factPage;i<Min(take*(p.factPage+1),p.facts.Count);i++){
                var fact=p.facts[i];
                if(R(33,y,523,22).Contains(mouseUI))tip=fact.label+" · "+fact.value;
                Txt(R(33,y,160,22),ParisShort(fact.label.Replace('_',' '),23),13,LiveMuted);
                Txt(R(202,y,354,22),ParisShort(fact.value,53),13,White,true);
                y+=23;
            }
        }
        static Color32 PlaceTint(ParisLayers.Place place)=>place.ports==0?AirBlue:place.available>0?Mint:Rose;
        void LayerPins(LiveParisSession s){
            if(!s.playing&&!s.showPins)return;
            var l=s.layers;
            float right=!s.playing&&s.collapsed?W-18:W-LiveWidth-35;
            for(int i=-1;i<l.places.Count;i++){
                var item=i<0?l.selected:l.places[i];
                if(item==null||i>=0&&item==l.selected)continue;
                var world=item.position;
                Vector2 pt;
                if(s.map)pt=AtlasPoint(new Vector2(world.x,world.z));
                else{
                    var v=cam.WorldToScreenPoint(liveParis?.pulse?.atlas?.life?.Raised(world+Vector3.up*4)??world+Vector3.up*4);
                    if(v.z<=0||v.z>cam.farClipPlane)continue;
                    pt=new Vector2(v.x/scale,H-v.y/scale);
                }
                if(pt.x<28||pt.x>right-12||pt.y<100||pt.y>H-90||
                    l.selected!=null&&pt.x<590&&pt.y>H-160-23*Min(10,l.selected.facts.Count))continue;
                float radius=i<0?10:7;
                var box=R(pt.x-radius,pt.y-radius,radius*2,radius*2);
                if(s.pins.Exists(r=>r.Overlaps(box)))continue;
                s.pins.Add(box);BlockInput(box);
                Fill(box,Ink,radius);
                Fill(R(box.x+2,box.y+2,box.width-4,box.height-4),i<0?Gold:PlaceTint(item),radius-2);
                if(box.Contains(mouseUI))tip=item.title+" · "+item.summary;
                if(s.playing){
                    if(layer==Layer.Pollution){
                        var tint=StationRating(item) switch{"Low"=>Mint,"Medium"=>Gold,"High"=>Rose,_=>Muted};
                        Fill(R(box.x+2,box.y+2,box.width-4,box.height-4),tint,radius-2);
                    }
                    if(Action(box,item.title+" · "+PinReading(item))){
                        l.selected=item;goal=item.position;goalDistance=450;goalTilt=62;return;
                    }
                }else if(Action(box)){PickPlace(s,item);return;}
            }
        }

        IEnumerator CheckLayers(LiveParisSession s,Action<bool,string> check){
            LiveHome();
            hudTestClick=new Vector2(W-LiveWidth+233,113);
            yield return null;yield return null;
            check(s.Layers&&s.map,"public data panel");
            var l=s.layers;
            int mapped=l.matches.Count;
            check(mapped>500&&l.catalog.Length>=mapped,"catalogue loaded");
            var sample=l.matches[0];
            var target=ParisGeo.World(48.862,2.331);
            check(ParisGeo.LonLat(target)=="2.33100 48.86200"&&sample.Query(target,100).Contains("offset=100"),"map query centre and page");
            check(ParisLayers.Parse(sample,"{\"total_count\":0,\"results\":[]}",out int hits).Count==0&&hits==0,"empty map response");
            l.nearby=true;l.Filter();
            check(l.matches.Count>300&&l.matches.Count<=mapped,"central Paris samples");
            l.nearby=false;l.all=true;l.Filter();
            check(l.matches.Count==l.catalog.Length,"all public sources");
            l.all=false;
            l.search="belib";l.Filter();
            check(l.matches.Count>0&&l.matches[0].Name.Contains("EV"),"accent folding");
            l.search="";l.Filter();
            yield return LiveShot("datasets");
            for(int k=0;k<2;k++){
                l.Load(l.matches[k],ParisGeo.Centre,0,s.data.now);
                while(l.feed.Busy)yield return null;
                Debug.Log($"Live Paris QA · {l.catalog.Length} datasets · {mapped} mapped · {l.active.Name} · {l.places.Count} pins · {l.total} records in range · {l.feed.Status(s.data.now)}");
                if(l.feed.issue!=null)continue;
                check(l.places.Count>0&&l.places.Count<=100&&ParisGeo.Km(l.places[0].position)<10.1f,"spatial result");
                if(k==0)check(l.places[0].ports>0,"charging connectors");
                PickPlace(s,l.places[0]);
                if(k==1)LiveMap(false);
                yield return LiveShot(k==0?"charging":"fountains");
            }
            l.Clear();
        }
    }
}
