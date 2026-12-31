using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Large cities use independent gzip members for metadata and the four
        // big tables. Version 1 stores named record fields in a fixed order,
        // never runtime struct layouts, pointers, padding or native booleans.
        // Append a new version before changing the field order or block size.
        static class LargeCitySave
        {
            const int Magic=0x31424854; // THB1
            const int Batch=4096;
            const int MaxRows=16*1024*1024;
            static readonly ParallelOptions Workers=new ParallelOptions{MaxDegreeOfParallelism=3};

            // Group like values by column within each block to keep repeated
            // defaults and adjacent addresses close in the deflate window.
            struct Columns
            {
                internal int[] values;
                internal bool reading;
                internal int index;
                public void Field(ref int x){
                    if(reading)x=values[index];else values[index]=x;
                    index+=Batch;
                }
                public void Field(ref long x){
                    int lo=unchecked((int)x),hi=(int)(x>>32);
                    Field(ref lo);Field(ref hi);
                    if(reading)x=((long)hi<<32)|(uint)lo;
                }
                public void Field(ref uint x){int i=unchecked((int)x);Field(ref i);if(reading)x=unchecked((uint)i);}
                public void Field(ref ushort x){int i=x;Field(ref i);if(reading)x=checked((ushort)i);}
                public void Field(ref byte x){int i=x;Field(ref i);if(reading)x=checked((byte)i);}
                public void Field(ref bool x){int i=x?1:0;Field(ref i);if(reading)x=i!=0;}
                public void Field(ref Kind x){int i=(int)x;Field(ref i);if(reading)x=(Kind)i;}
                public void Field(ref MeetingPlace x){int i=(int)x;Field(ref i);if(reading)x=(MeetingPlace)i;}
            }
            delegate void Record<T>(ref Columns block,ref T value);
            static void Transfer(ref Columns b,ref CitizenRecord r){
                b.Field(ref r.Id);b.Field(ref r.Home);b.Field(ref r.BirthDay);
                b.Field(ref r.Work);b.Field(ref r.Health);b.Field(ref r.Leisure);
                b.Field(ref r.ParisName);b.Field(ref r.ParisTier);b.Field(ref r.ParisTrip);
                b.Field(ref r.Trips);b.Field(ref r.Trouble);b.Field(ref r.Career.Field);
                b.Field(ref r.Career.Practice);b.Field(ref r.Career.Strain);b.Field(ref r.Career.Days);
                b.Field(ref r.Career.Missed);b.Field(ref r.Career.Medical);b.Field(ref r.Career.SchoolDays);
                b.Field(ref r.Career.SchoolCredit);b.Field(ref r.Career.PayChange);b.Field(ref r.Career.Schedule);
                b.Field(ref r.Career.Lessons);b.Field(ref r.Career.SearchDay);b.Field(ref r.Career.CompanyRaise);
                b.Field(ref r.Career.PlayerContract);b.Field(ref r.Career.Level);b.Field(ref r.Career.LayoffDay);
                b.Field(ref r.Career.FormerJob);b.Field(ref r.Career.Looked);
            }
            static void Transfer(ref Columns b,ref HouseholdRecord r){
                b.Field(ref r.Id);b.Field(ref r.Home);b.Field(ref r.FirstSlot);
                b.Field(ref r.Lead);b.Field(ref r.Second);b.Field(ref r.Savings);
                b.Field(ref r.Debt);b.Field(ref r.Arrears);b.Field(ref r.Mortgage);
                b.Field(ref r.Tenure);b.Field(ref r.Terms);b.Field(ref r.PriorAssets);
                b.Field(ref r.FixedMembers);b.Field(ref r.ExtraUnits);b.Field(ref r.Unit);
                b.Field(ref r.Loan);b.Field(ref r.Deposit);b.Field(ref r.Escrow);
                b.Field(ref r.Renewed);b.Field(ref r.Credit);b.Field(ref r.Trend.members);
                b.Field(ref r.Trend.months);b.Field(ref r.Trend.first);b.Field(ref r.Trend.second);
                b.Field(ref r.Trend.last);b.Field(ref r.Trend.priorCash);b.Field(ref r.Trend.cash);
                b.Field(ref r.AssetHistory);
            }
            static void Transfer(ref Columns b,ref FamilyMember r){
                b.Field(ref r.Id);b.Field(ref r.Parent);b.Field(ref r.OtherParent);
                b.Field(ref r.Spouse);b.Field(ref r.WeddingDay);b.Field(ref r.FirstChild);
                b.Field(ref r.SecondChild);b.Field(ref r.LastBirth);b.Field(ref r.Benefactor);
                b.Field(ref r.Inherited);
            }
            static void Transfer(ref Columns b,ref SocialBond r){
                b.Field(ref r.A);b.Field(ref r.B);b.Field(ref r.LastDay);
                b.Field(ref r.Days);b.Field(ref r.Score);b.Field(ref r.Partner);
                b.Field(ref r.Spoken);b.Field(ref r.Married);b.Field(ref r.Place);
            }

            static void Table<T>(Stream stream,ref T[] rows,int columns,Record<T> transfer) where T:struct{
                bool read=stream.CanRead;
                if(read){
                    int count=new BinaryReader(stream,Encoding.UTF8,true).ReadInt32();
                    if(count<0||count>MaxRows)throw new InvalidDataException("Invalid record count");
                    rows=new T[count];
                }else{
                    rows??=Array.Empty<T>();
                    if(rows.Length>MaxRows)throw new InvalidDataException("Too many records");
                    new BinaryWriter(stream,Encoding.UTF8,true).Write(rows.Length);
                }
                var b=new Columns{values=new int[Batch*columns],reading=read};
                byte[] bytes=new byte[b.values.Length*4];
                for(int first=0;first<rows.Length;first+=Batch){
                    int size=Math.Min(Batch,rows.Length-first);
                    if(read){
                        for(int offset=0;offset<bytes.Length;){
                            int n=stream.Read(bytes,offset,bytes.Length-offset);
                            if(n==0)throw new EndOfStreamException();
                            offset+=n;
                        }
                        Buffer.BlockCopy(bytes,0,b.values,0,bytes.Length);
                    }else if(size<Batch)Array.Clear(b.values,0,b.values.Length);
                    for(int j=0;j<size;j++){
                        b.index=j;
                        transfer(ref b,ref rows[first+j]);
                    }
                    if(b.index!=b.values.Length+size-1)throw new InvalidDataException("Save record layout");
                    if(!read){
                        Buffer.BlockCopy(b.values,0,bytes,0,bytes.Length);
                        stream.Write(bytes,0,bytes.Length);
                    }
                }
            }
            static void Records(Stream gzip,int part,CityState state){
                switch(part){
                    case 1:Table(gzip,ref state.Citizens,31,Transfer);break;
                    case 2:Table(gzip,ref state.Accounts,28,Transfer);break;
                    case 3:Table(gzip,ref state.Families,10,Transfer);break;
                    case 4:Table(gzip,ref state.Bonds,9,Transfer);break;
                }
            }
            internal static void Write(Stream output,Snapshot snapshot){
                if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException();
                var tables=snapshot.state.Copy();
                var shell=tables.Copy();
                shell.Citizens=null;shell.Accounts=null;shell.Families=null;shell.Bonds=null;
                var parts=new MemoryStream[5];
                snapshot.state=shell;
                try{
                    Parallel.For(0,parts.Length,Workers,i=>{
                        var buffer=parts[i]=new MemoryStream();
                        using var gzip=new GZipStream(buffer,System.IO.Compression.CompressionLevel.Fastest,true);
                        if(i==0){
                            using var text=new StreamWriter(gzip,new UTF8Encoding(false),65536,true);
                            text.Write(JsonUtility.ToJson(snapshot));
                        }else Records(gzip,i,tables);
                    });
                }finally{snapshot.state=tables;}
                using var writer=new BinaryWriter(output,Encoding.UTF8,true);
                writer.Write(Magic);
                foreach(var part in parts){
                    writer.Write(checked((int)part.Length));
                    part.WriteTo(output);
                    part.Dispose();
                }
            }
            internal static Snapshot Read(Stream file){
                if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException();
                using var reader=new BinaryReader(file,Encoding.UTF8,true);
                if(reader.ReadInt32()!=Magic)throw new InvalidDataException("Unrecognized city save");
                var parts=new byte[5][];
                for(int i=0;i<parts.Length;i++){
                    int size=reader.ReadInt32();
                    if(size<18||size>file.Length-file.Position||size>512*1024*1024)throw new InvalidDataException("Invalid save section");
                    parts[i]=reader.ReadBytes(size);
                    if(parts[i].Length!=size)throw new EndOfStreamException();
                }
                if(file.Position!=file.Length)throw new InvalidDataException("Trailing save sections");
                Snapshot snapshot=null;
                var tables=new CityState();
                Parallel.For(0,parts.Length,Workers,i=>{
                    using var buffer=new MemoryStream(parts[i],false);
                    using var gzip=new GZipStream(buffer,CompressionMode.Decompress);
                    if(i==0){
                        using var text=new StreamReader(gzip,Encoding.UTF8,true,65536,true);
                        snapshot=JsonUtility.FromJson<Snapshot>(text.ReadToEnd());
                    }else Records(gzip,i,tables);
                    if(gzip.ReadByte()!=-1)throw new InvalidDataException("Unexpected save data");
                });
                if(snapshot?.state==null||tables.Citizens.Length==0)throw new InvalidDataException("Missing city state");
                snapshot.state.Citizens=tables.Citizens;snapshot.state.Accounts=tables.Accounts;
                snapshot.state.Families=tables.Families;snapshot.state.Bonds=tables.Bonds;
                return snapshot;
            }
        }
    }
}
