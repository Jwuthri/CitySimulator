using UnityEngine;
namespace Haven {
    public sealed partial class Mayor {
        int workplaceAddress=-1,detailAddress=-1;
        void WorkplaceCard(float x,float y,int id,Tile t,int block){
            Card(R(x-15,y,338,detailAddress==id?314:278));y+=10;
            if(Button(R(x,y,147,30),"Workplace",detailAddress!=id))detailAddress=-1;
            if(Button(R(x+154,y,151,30),"Trips & freight",detailAddress==id))detailAddress=id;
            var r=sim.Report(id);
            if(detailAddress==id){TraceCard(x,y-17,id,t,r,true);return;}
            int jobs=Catalog.FilledJobs(t);
            int basis=jobs*(Catalog.Mixed(t)?Catalog.ShopTaxYield(t):Catalog.TaxYield(t));
            var bands=new TaxBands();bands.AddBusiness(t,basis);
            int tax=bands.Collect(wallet.Rates).Total;
            string label=Catalog.Office(t)?"Offices":t.kind==Kind.Industry?"Industry":"Shops";
            void LineAt(int i,string a,string b){
                Txt(R(x,y+37+i*26,155,24),a,13,Pearl);
                Txt(R(x+135,y+37+i*26,170,24),b,14,White,true,2);
            }
            string posts=jobs+" / "+Catalog.JobCapacity(t)+(r.Today.Absent>0?"   ·   "+r.Today.Absent+" absent":"");
            if(!Catalog.Business(r.Kind)){
                LineAt(0,label,t.build>0?"Building":Catalog.ForSale(t)?"For sale":"Unstaffed");
                LineAt(1,"Hired / posts",posts);
            }else{
                ReadBusiness(id);
                var top=R(x-4,y+37,313,24);
                ListRow(top);
                Txt(R(x,y+37,195,24),firmCard.Name,Fit(firmCard.Name,195,15),White,true);
                Txt(R(x+185,y+37,120,24),StateName(firmCard.State)+"  ›",13,StateTint(firmCard.State),true,2);
                if(Action(top,"About this business")){ShowBusiness(id);return;}
                LineAt(1,firmCard.Trade,firmCard.Age<0?"":firmCard.Age==1?"Here 1 day":"Here "+firmCard.Age+" days");
                LineAt(2,"Hired / posts",r.Bankrupt?r.LastLayoffs+" jobs lost":posts);
                LineAt(3,"Share of orders",r.Bankrupt?"—":ShareText(r));
                string rival=firmRivals.Count==0?"None nearby":FirmNames.Name(firmRivals[0],tiles[firmRivals[0]],sim.Report(firmRivals[0]).Brand);
                Txt(R(x,y+141,90,24),"Main rival",13,Pearl);
                Txt(R(x+90,y+141,215,24),rival,Fit(rival,215,14),White,true,2);
                LineAt(5,"Addresses",firmSites.Count>1?firmSites.Count+" in the city":"Only this one");
            }
            LineAt(6,"Est. tax / month",Money(tax));
            if(Button(R(x,y+220,146,33),"Employment")){
                workplaceAddress=id;returnBlock=block;CardLayer(Layer.Employment);
            }
            if(Button(R(x+153,y+220,151,33),"Staff & hiring")){
                InspectLot(id);ListOccupants(true);hiring=true;
            }
        }
    }
}
