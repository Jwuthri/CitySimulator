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
            string market=ZoneDemand.Market(t) switch{1=>"Basic",2=>"Advanced",_=>"Both bands"};
            string label=Catalog.Office(t)?"Offices":t.kind==Kind.Industry?"Industry":"Shops";
            void LineAt(int i,string a,string b){
                Txt(R(x,y+37+i*26,155,24),a,13,Pearl);
                Txt(R(x+135,y+37+i*26,170,24),b,14,White,true,2);
            }
            LineAt(0,label,r.Bankrupt?"Closed":t.build>0?"Building":Catalog.ForSale(t)?"For sale":jobs==0?"Unstaffed":r.ManualHiring?"Manual hiring":"Automatic hiring");
            LineAt(1,"Hired / posts",jobs+" / "+Catalog.JobCapacity(t));
            LineAt(2,"Absent today",r.Today.Absent.ToString());
            LineAt(3,"Delivered / ordered",r.Delivered+" / "+r.Requested);
            LineAt(4,market+" base",Money(basis));
            LineAt(5,"Est. tax / month",Money(tax));
            Txt(R(x,y+194,304,22),"City receipts round across all tax groups.",12,Muted);
            if(Button(R(x,y+220,146,33),"Employment")){
                workplaceAddress=id;returnBlock=block;CardLayer(Layer.Employment);
            }
            if(Button(R(x+153,y+220,151,33),"Staff & hiring")){
                InspectLot(id);Open(Panel.Operations);hiring=true;
            }
        }
    }
}
