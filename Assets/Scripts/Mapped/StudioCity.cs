using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        PhotoFacade streetSource;
        static readonly string[] tenants={"No storefront","Boutique","Café","Restaurant"};
        static readonly string[] builders={"Rive Architecture","Beacon Works","Hana Atelier"};
        [System.Serializable]
        struct BidDecision { public int lot,period; public bool approved; }
        readonly System.Collections.Generic.List<BidDecision> studioBids=new();
        int bidPreview=-1;
        void ReviewBid(int id,bool approved){
            studioBids.RemoveAll(b=>b.lot==id||b.period!=wallet.Day/14);
            studioBids.Add(new BidDecision{lot=id,period=wallet.Day/14,approved=approved});
            bidPreview=-1;
        }
        void SetTrade(MapFeature f,PhotoFacade model){
            int trade=0;
            if(model!=null)foreach(var item in model.Layers())if(item.shop>=1&&item.shop<=3){trade=item.shop;break;}
            tiles[f.tile].studioTrade=(byte)trade;
        }
        void UseReference(PhotoFacade s){
            stagedWalls.RemoveAll(m=>m.face==s.face&&m.graphic==0);
            stagedWalls.Add(s.Single());
            streetSource=s.Single();streetSource.plan=s.plan.Clone();
            areaStyle=3;StudioSwitch(StudioTool.Area);
        }
        void AgeStudios(){
            if(savedPhotos.Count==0||wallet.Day%30!=0)return;
            foreach(var entry in savedPhotos){
                var f=entry.Key;
                if(!view.StillPresent(f)||tiles[f.tile].district.historic)continue;
                bool changed=false;
                foreach(var s in entry.Value.Layers()){
                    if(s.plan==null||s.wear>=3||s.completed<=0||wallet.Day-s.completed+1<90)continue;
                    s.wear++;s.completed=wallet.Day+1;changed=true;
                }
                if(changed&&photoPart!=f)view.DisplayPhoto(f,entry.Value);
            }
        }
        void ToggleHeritage(int id){
            var change=new Edit();
            change.ids.Add(id);change.before.Add(tiles[id]);
            bool active=!tiles[id].district.historic;
            tiles[id].district.historic=active;
            Record(change);ApplyEdit(change);ResetProfile();
            Notify(active?"Historic protection granted":"Historic protection lifted");
        }
        void EndBidPreview(){
            if(bidPreview<0)return;
            bidPreview=-1;
            if(photoDraft!=null)PreviewPhoto();
            else{
                savedPhotos.TryGetValue(photoPart,out var current);
                view.DisplayPhoto(photoPart,WithStaged(current));
            }
        }
        void CityStudio(float x,float y){
            int id=photoPart.tile;
            var t=tiles[id];var report=sim.Report(id);
            bool protectedSite=t.district.historic;
            bool shop=t.kind==Kind.Shops||Catalog.Mixed(t);
            int staffing=Max(0,report.Crew.Hired-report.Crew.Absent);
            int share=Clamp(staffing*100/Max(1,report.Crew.Positions),0,100);
            int style=(id%3+wallet.Day/14+(shop?1:0))%3;
            int cost=Clamp(RoundToInt(PhotoFacade.Width(photoPart,studioFace)*photoPart.height*3.5f),150,8500);
            int grant=cost*(shop?Max(10,55-share/2):t.people>0?25:45)/100;
            var s=SelectedPhoto;
            Txt(R(x,y+85,306,26),"Visit this address",16,White,true);
            if(Button(R(x,y+117,148,34),"Walk outside")){
                PhotoFacade.Facing(photoPart,studioFace,out var mid,out _);
                ResetProfile();focus=goal=mid;StartWalk();return;
            }
            if(Button(R(x+156,y+117,150,34),"Walk inside")){
                if(!ValidBuilding(id)){Notify("Interior unavailable");return;}
                ResetProfile();OpenPlan();StartEyeTour();return;
            }
            Txt(R(x,y+155,306,21),"Visits use the applied building.",12,Muted);
            if(Button(R(x,y+184,306,34),protectedSite?"Listed   ·   Lift historic protection":"Grant historic protection",protectedSite)){
                ToggleHeritage(id);return;
            }
            if(protectedSite){
                Txt(R(x,y+237,306,25),"Historic exterior protected",16,Gold,true);
                Txt(R(x,y+267,306,25),"Renovation and district styling are locked.",13,Pearl);
                return;
            }
            Txt(R(x,y+228,306,27),"Street trade",16,White,true);
            if(shop){
                Txt(R(x,y+255,306,23),$"{staffing} on duty   ·   {report.Today.Customers} sales / {report.Demand} orders",13,Mint,true);
                if(Button(R(x,y+283,306,32),tenants[Clamp(s?.shop??t.studioTrade,0,3)]+"   ›")){
                    if(s?.plan==null||studioTool==StudioTool.Area){
                        StudioSwitch(StudioTool.Text);studioBrief="Shop with stone windows";
                        photoDraft=StudioPlans.Make(photoPart,studioFace,studioBrief,true);s=photoDraft;cityMode=true;
                    }
                    s.shop=(s.shop+1)%4;RefreshCraft();
                }
                if(s?.plan!=null&&Button(R(x,y+318,306,27),"Apply shop and façade")){CommitPhoto(photoPart,s);return;}
            }else{
                Txt(R(x,y+258,306,22),"Choose a shop or mixed-use address",14,Pearl);
                Txt(R(x,y+282,306,22),"to open a boutique, café or restaurant.",13,Muted);
            }
            foreach(var bid in studioBids)if(bid.lot==id&&bid.period==wallet.Day/14){
                Txt(R(x,y+365,306,27),bid.approved?"Renovation approved":"Proposal declined",16,Muted,true);
                Txt(R(x,y+399,306,22),$"Next review in {14-wallet.Day%14} days",14,Pearl);
                return;
            }
            Txt(R(x,y+355,306,28),"Renovation bid   /   "+builders[style],15,White,true);
            Txt(R(x,y+385,306,23),StudioPlans.Styles[style]+"   ·   "+(shop?"Retail":"Façade")+" renewal",14,Mint,true);
            Txt(R(x,y+410,306,24),$"Private {Money(cost-grant)}   ·   City {Money(grant)}",14,Pearl);
            Txt(R(x,y+436,306,21),$"Offer expires in {14-wallet.Day%14} days",13,Muted);
            PhotoFacade Proposal(){
                var m=StudioPlans.Make(photoPart,studioFace,StudioPlans.Styles[style]+(shop?" shop":""),true);
                m.wrap=false;if(shop)m.shop=style+1;return m;
            }
            if(Button(R(x,y+464,306,30),bidPreview==id?"Return to my draft":"Preview bid on this wall")){
                if(bidPreview==id)EndBidPreview();
                else{
                    savedPhotos.TryGetValue(photoPart,out var baseModel);
                    if(view.DisplayPhoto(photoPart,PhotoFacade.Merge(baseModel,Proposal())))bidPreview=id;
                    FramePhoto();
                }
                return;
            }
            if(Button(R(x,y+507,104,37),"Decline")){
                EndBidPreview();ReviewBid(id,false);return;
            }
            if(PrimaryButton(R(x+111,y+507,195,37),"Approve  "+Money(grant))){
                if(wallet.Money<grant){Notify("Insufficient city funds");return;}
                savedPhotos.TryGetValue(photoPart,out var basis);
                CommitPhoto(photoPart,PhotoFacade.Merge(basis,Proposal()),replace:true,grant:grant);
            }
        }
    }
}
