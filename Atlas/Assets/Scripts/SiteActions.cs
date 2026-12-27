using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        RebuildSite targetSite;
        MapFeature pressedBuilding;
        int replacement=2;

        static Vector3 Address(int lot)=>RealRegion.Active && RealRegion.Current.Site(lot) is RebuildSite s
            ?s.Origin:Pos(lot%N,lot/N);

        void ShowSite(RebuildSite site){
            PickTool(0);
            selected=site.slot;panel=Panel.Site;
            layer=Layer.Natural;
            RefreshMap();
        }
        void ClearBuilding(BuildingHit hit){
            var region=RealRegion.Current;
            var site=region.PlanSite(hit.feature,tiles);
            if(site==null){Notify("This site cannot be cleared safely");return;}
            var edit=new Edit{removal=site};
            region.SetSite(site,true);
            foreach(var part in site.parts){
                int id=part.tile;
                if(!tiles[id].mapped || edit.ids.Contains(id))continue;
                var live=region.RemainingUse(id,tiles[id]);
                if(live.kind==tiles[id].kind && live.design==tiles[id].design && live.level==tiles[id].level)continue;
                edit.ids.Add(id);edit.before.Add(tiles[id]);
                tiles[id]=live;
            }
            view.InvalidateSite(site);
            Record(edit);ApplyEdit(edit);PlayBuild();
            ShowSite(site);
        }
        void ClearReplacement(int id){
            var site=RealRegion.Current.Site(id);
            if(site==null || !tiles[id].infill)return;
            var edit=new Edit();
            edit.ids.Add(id);edit.before.Add(tiles[id]);
            tiles[id]=new Tile{land=tiles[id].land};
            Record(edit);ApplyEdit(edit);PlayBuild();
            ShowSite(site);
        }
        void BuildHere(RebuildSite site){
            int id=site.slot;
            int kind=panel==Panel.Site?replacement:tool;
            if(kind<2 || kind>9 || tiles[id].kind!=Kind.Empty || RealRegion.Current.Site(id)!=site)return;
            var next=ChoiceFor(kind);
            var edit=new Edit{price=Catalog.Price(next)};
            if(wallet.Money<edit.price){Notify("Insufficient funds");return;}
            edit.ids.Add(id);edit.before.Add(tiles[id]);
            // An existing address already has a permit and service connections.
            // Construction still takes the full duration, with normal operating costs.
            next.land=tiles[id].land;next.infill=true;
            next.build=Catalog.Duration(next);
            tiles[id]=next;
            wallet.Money-=edit.price;
            Record(edit);ApplyEdit(edit);PlayBuild();
            PickTool(0);selected=id;panel=Panel.Inspect;Preview();
            Notify("Construction started   ·   "+next.build+" days");
        }

        bool MayDemolish=>selected>=0 && !Bay.Protected(selected) &&
            (tiles[selected].mapped ? RealRegion.Active && RealRegion.Current.CanClear(inspectedBuilding.feature,tiles)
                                    : view.LocalBuilding(selected));
        void ClearOrdinary(int id){
            var edit=new Edit();
            edit.ids.Add(id);edit.before.Add(tiles[id]);
            tiles[id]=new Tile{land=tiles[id].land};
            PickTool(0);selected=id;panel=Panel.Inspect;
            Record(edit);ApplyEdit(edit);PlayBuild();
        }

        bool Danger(Rect r,string title){
            Fill(r,r.Contains(mouseUI)?Solid(0xa23e3c):Solid(0x633637),9);
            Txt(r,title,14,Solid(0xffcdc3),true,1);
            return Action(r);
        }
        void ConfirmPanel(float x,float y){
            Card(R(x,y,351,223));
            Icon(10,x+34,y+35,25,Rose);
            Txt(R(x+56,y+14,268,42),"Demolish this building?",19,White,true);
            Fill(R(x+21,y+66,309,1),Line);
            Txt(R(x+22,y+75,314,28),"Only the red building will be removed.",14,White,true);
            Txt(R(x+22,y+101,314,25),tiles[selected].mapped || tiles[selected].infill?"Choose a replacement on the cleared site.":"Choose a tool to build on this lot.",14,Muted);
            Txt(R(x+22,y+124,314,22),"Undo with ⌘Z.",13,Muted);
            if(Button(R(x+22,y+160,121,41),"Cancel"))panel=Panel.Inspect;
            if(Danger(R(x+151,y+160,178,41),"Demolish") && MayDemolish){
                if(tiles[selected].infill)ClearReplacement(selected);
                else if(tiles[selected].mapped)ClearBuilding(inspectedBuilding);
                else ClearOrdinary(selected);
            }
        }

        void SitePanel(float x,float y){
            var site=RealRegion.Current.Site(selected);
            if(site==null || tiles[selected].kind!=Kind.Empty){Close();return;}
            Card(R(x,y,351,454));
            Icon(35,x+34,y+33,24,Mint);
            Txt(R(x+56,y+13,234,39),"Cleared site",20,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Leave site vacant")){Close();return;}
            Fill(R(x+21,y+62,309,1),Line);
            Txt(R(x+22,y+70,308,31),"Choose a replacement",15,White,true);
            for(int i=2;i<=9;i++){
                float left=x+22+(i-2)%2*157,top=y+109+(i-2)/2*47;
                var r=R(left,top,150,40);
                bool chosen=i==replacement;
                Fill(r,chosen?Mint:r.Contains(mouseUI)?Solid(0x365668):Soft,9);
                Icon(i,left+22,top+20,20,chosen?Ink:Palette(i));
                Txt(R(left+41,top,108,40),Names[i],14,chosen?Ink:White,true);
                if(Action(r))replacement=i;
            }
            var choice=ChoiceFor(replacement);
            Fill(R(x+21,y+307,309,1),Line);
            Txt(R(x+22,y+315,309,26),ProjectName(choice),15,White,true);
            int cost=Catalog.Price(choice);
            Txt(R(x+22,y+342,310,24),Catalog.Duration(choice)+" days   ·   Existing street access",14,Muted);
            if(Button(R(x+22,y+377,307,44),"Build here    $"+cost.ToString("N0"),wallet.Money>=cost)){
                BuildHere(site);return;
            }
            Picker(replacement);
        }
    }
}
