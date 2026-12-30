using System;
using System.IO;
using System.IO.Compression;

namespace Haven
{
    public sealed partial class CityState
    {
        // An immutable snapshot for background saves. Old saves initialize
        // from the current addresses and schedules on their first load.
        public string ParisLedger;
        public MarketReport[] ParisMarket;
    }
    internal sealed partial class ParisRegion
    {
        const int OriginalLedger=0x50534c31,SharedLedger=0x50534c32,MoveLedger=0x50534c33,TrendLedger=0x50534c34,LedgerVersion=0x50534c35;
        internal void CaptureResidents(CityState state){
            if(!residentsReady)return;
            SaveMoves(state);
            state.ParisMarket=(MarketReport[])prices.Clone();
            // A million ordinary JSON objects would repeat every field name.
            // Store only capital, pricing anchors and undirected edges.
            using var output=new MemoryStream();
            using(var zip=new DeflateStream(output,CompressionLevel.Fastest,true))
            using(var w=new BinaryWriter(new BufferedStream(zip,65536))){
                w.Write(LedgerVersion);w.Write(nextIdentity);w.Write(population);
                for(int i=0;i<population;i++){w.Write(people[i].key);w.Write(people[i].identity);}
                w.Write(birthRecords.Count);
                foreach(var p in birthRecords){w.Write(p.Key);w.Write(p.Value.generation);w.Write(p.Value.birth);}
                w.Write(formerNames.Count);
                foreach(var item in formerNames){w.Write(item.Key);w.Write(item.Value);}
                w.Write(quotes.Count);w.Write(accountCount);
                foreach(var pair in quotes){
                    var q=pair.Value;
                    w.Write(pair.Key);w.Write(q.Anchor);w.Write(q.Baseline);w.Write(q.Prior);
                    w.Write(q.Form);w.Write(q.Price);w.Write(q.Rent);w.Write(q.OpeningRent);
                    w.Write(q.Households);
                    for(int i=0;i<q.Households;i++){
                        var h=new HouseholdRecord(accounts[q.Start+i]);
                        w.Write(h.Id);w.Write(h.FirstSlot);w.Write(h.Lead);w.Write(h.Second);
                        w.Write(h.Savings);w.Write(h.Debt);w.Write(h.Arrears);w.Write(h.Mortgage);
                        w.Write(h.Tenure);w.Write(h.Terms);w.Write(h.PriorAssets);w.Write(h.AssetHistory);w.Write(h.FixedMembers);w.Write(h.ExtraUnits);
                        w.Write(h.Unit);w.Write(h.Loan);w.Write(h.Deposit);w.Write(h.Escrow);w.Write(h.Renewed);w.Write(h.Credit);
                        var trend=h.Trend;
                        w.Write((byte)trend.months);
                        if(trend.months>0){
                            w.Write(trend.members);w.Write(trend.first);w.Write(trend.second);w.Write(trend.last);
                            w.Write(trend.priorCash);w.Write(trend.cash);
                        }
                    }
                }
                w.Write(bonds.Length);
                foreach(var b in bonds.AsArray()){
                    w.Write(b.A);w.Write(b.B);w.Write(b.LastDay);w.Write(b.Days);w.Write(b.Score);
                    w.Write((byte)((int)b.Place|(b.Spoken?8:0)|(b.Partner?16:0)|(b.Married?32:0)));
                    // FamilyMember records already store the wedding and children.
                }
            }
            state.ParisLedger=Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
        }
        void ReadResidents(string data){
            using var input=new MemoryStream(Convert.FromBase64String(data));
            using var zip=new DeflateStream(input,CompressionMode.Decompress);
            using var r=new BinaryReader(new BufferedStream(zip,65536));
            int Count(int max){
                int n=r.ReadInt32();
                if(n<0||n>max)throw new InvalidDataException("Invalid Paris ledger count");
                return n;
            }
            int version=r.ReadInt32();
            bool legacy=version==OriginalLedger;
            if(!legacy&&version!=SharedLedger&&version!=MoveLedger&&version!=TrendLedger&&version!=LedgerVersion)throw new InvalidDataException("Unknown Paris ledger");
            nextIdentity=Count(SuburbId-1);
            int population=Count(people.Length+cityCount+50000);
            var oldCommuters=new System.Collections.Generic.Dictionary<int,int>();
            int Global(int id)=>!legacy||id==0?id:oldCommuters.TryGetValue(id,out int citizen)?citizen:SuburbId+id;
            for(int i=0;i<population;i++){
                long key=r.ReadInt64();
                int id=Count(legacy?nextIdentity:SuburbId+nextIdentity);
                if(key<0){oldCommuters.Add(id,(int)-key);continue;}
                identities.Add(key,Global(id));
                if(legacy&&key>=Generation){
                    long basis=key%Generation;
                    uint seed=Geo.Hash((uint)basis^(uint)(basis>>32));
                    int gen=(int)(key/Generation);
                    birthRecords[basis]=(gen,gen*84*360-(int)(seed%28800));
                }
            }
            if(!legacy){
                int records=Count(nextIdentity);
                for(int i=0;i<records;i++)birthRecords.Add(r.ReadInt64(),(r.ReadInt32(),r.ReadInt32()));
                int names=Count(nextIdentity);
                for(int i=0;i<names;i++)formerNames.Add(r.ReadInt32(),r.ReadInt32());
            }
            int addresses=Count(places.Length),size=Count(population);
            accounts=new Household[size];accountCount=0;
            for(int i=0;i<addresses;i++){
                long key=r.ReadInt64();
                var q=new PropertyQuote{Anchor=r.ReadInt32(),Baseline=r.ReadInt32(),Prior=r.ReadInt32(),
                    Form=r.ReadInt32(),Price=r.ReadInt32(),Rent=r.ReadInt32(),OpeningRent=r.ReadInt32(),
                    Start=accountCount,Households=Count(size-accountCount)};
                quotes.Add(key,q);
                for(int j=0;j<q.Households;j++){
                    var record=new HouseholdRecord{Id=r.ReadInt32(),FirstSlot=r.ReadInt32(),Lead=Global(r.ReadInt32()),Second=Global(r.ReadInt32()),
                        Savings=r.ReadInt32(),Debt=r.ReadInt32(),Arrears=r.ReadInt32(),Mortgage=r.ReadInt32(),
                        Tenure=r.ReadByte(),Terms=r.ReadInt32(),PriorAssets=r.ReadInt32(),AssetHistory=r.ReadByte()};
                    if(version>=MoveLedger)record.FixedMembers=Count(1024);
                    if(version>=TrendLedger){
                        record.ExtraUnits=Count(1024);
                        if(version>=LedgerVersion){
                            record.Unit=Count(Flat.Room);record.Loan=r.ReadInt32();record.Deposit=r.ReadInt32();
                            record.Escrow=r.ReadInt32();record.Renewed=r.ReadInt32();record.Credit=r.ReadByte();
                        }
                        int months=r.ReadByte();
                        if(months>0)record.Trend=new EarningsHistory{months=months,members=r.ReadUInt32(),
                            first=r.ReadInt32(),second=r.ReadInt32(),last=r.ReadInt32(),priorCash=r.ReadInt32(),cash=r.ReadInt32()};
                    }
                    accounts[accountCount++]=record.Restore();
                }
            }
            if(size!=accountCount)throw new InvalidDataException("Incomplete household ledger");
            int edges=Count((population+cityCount)*2);
            for(int i=0;i<edges;i++){
                var b=new SocialBond{A=Global(r.ReadInt32()),B=Global(r.ReadInt32()),LastDay=r.ReadInt32(),Days=r.ReadUInt16(),Score=r.ReadByte()};
                int flags=r.ReadByte();
                b.Place=(MeetingPlace)(flags&7);b.Spoken=(flags&8)!=0;b.Partner=(flags&16)!=0;b.Married=(flags&32)!=0;
                if(legacy&&b.Married){
                    int wedding=r.ReadInt32();
                    if(relatives.Member(b.A).Spouse==0&&relatives.Member(b.B).Spouse==0)
                        relatives.Marry(b.A,b.B,wedding);
                    else b.Partner=b.Married=false;
                }
                bonds.Add(b);
            }
            var history=sim.State.ParisMarket;
            if(history!=null)Array.Copy(history,prices,Math.Min(history.Length,prices.Length));
        }
    }
}
