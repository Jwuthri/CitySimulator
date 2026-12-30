using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Lives through two years in Port Azure and opens every business screen.
    // Run it with ./Tools/mac.sh businesses.
    public sealed partial class Mayor
    {
        IEnumerator BusinessFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("Businesses failed "+what);}
            Close();SetSpeed(0);noticeEnd=0;
            for(int day=0;day<720;day++){sim.Step();if(day%5==4)yield return null;}
            view.Changed();RefreshMap();noticeEnd=0;
            var firms=sim.Firms();
            var closed=wallet.ClosedFirms??Array.Empty<ClosedFirm>();
            Debug.Log($"Businesses day {wallet.Day}: {firms.Count} firms, {firms.Count(f=>f.Sites>1)} chains, {closed.Length} closures on record, {firms.Count(f=>f.Losing)} in trouble");
            for(int list=0;list<FirmLists.Length;list++){
                OpenBusinesses(list);yield return photo("Businesses"+list);
                Check(panel==Panel.Businesses&&firmList==list,"list "+list);
            }
            OpenBusinesses();yield return null;yield return null;
            Check(firmLines.Count>0,"no businesses listed");
            yield return Press(W-373+100,100+63+84+27+20);
            Check(firmLot>=0&&selected==firmLot,"open a business from the list");
            for(int n=0;n<40;n++)yield return null;
            yield return photo("BusinessLargest");
            int Find(Func<Operations,bool> fits){
                for(int i=0;i<sim.BuildingCount;i++){
                    var r=sim.Report(sim.BuildingId(i));
                    if(Catalog.Business(r.Kind)&&fits(r))return r.Lot;
                }
                return -1;
            }
            IEnumerator Page(int lot,string name){
                if(lot<0){Debug.Log("Businesses has no "+name);yield break;}
                ShowBusiness(lot);GoToLot(lot,70);
                for(int n=0;n<60;n++)yield return null;
                yield return photo(name);
            }
            int shop=Find(r=>!r.Bankrupt&&r.Kind==Kind.Shops&&r.ShareBefore>0),branch=Find(r=>!r.Bankrupt&&r.Branch);
            yield return Page(shop,"BusinessShop");
            yield return Page(branch,"BusinessBranch");
            yield return Page(Find(r=>r.Bankrupt),"BusinessToLet");
            yield return Page(Find(r=>!r.Bankrupt&&r.Former!=0&&r.Kind==Kind.Shops),"BusinessReplaced");
            yield return Page(Find(r=>!r.Bankrupt&&r.Kind==Kind.Offices),"BusinessOffice");
            yield return Page(Find(r=>!r.Bankrupt&&r.Kind==Kind.Industry),"BusinessIndustry");
            if(shop>=0){
                InspectLot(shop);OpenReports();yield return photo("BusinessBooks");
                yield return Press(W-373+100,100+31);
                Check(panel==Panel.Businesses&&firmLot==shop,"open the business from its books");
                // The workplace card belongs to a sold block, so sell one for the picture.
                var rows=wallet.rows;
                wallet.rows=new[]{new BlockSale{number=1,kind=tiles[shop].kind,lots=new[]{shop},fees=new[]{0}}};
                OpenProjects();blockPage=blockTitle=0;streetFocus=true;detailAddress=-1;
                yield return photo("BusinessWorkplace");
                streetFocus=false;Close();wallet.rows=rows;
            }
            reportTab=1;DirectoryReport(1);yield return photo("BusinessGazette");
            Close();
            Debug.Log("Businesses finished");
        }
    }
}
