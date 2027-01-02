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
                if(b.values.Length==Batch*33){
                    b.Field(ref r.Career.RatedDays);b.Field(ref r.Career.LostLessonUnits);
                }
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
                Range(stream,rows,columns,transfer,0,rows.Length);
            }
            static void Range<T>(Stream stream,T[] rows,int columns,Record<T> transfer,int start,int length) where T:struct{
                bool read=!stream.CanWrite;
                var b=new Columns{values=new int[Batch*columns],reading=read};
                byte[] bytes=new byte[b.values.Length*4];
                for(int first=start;first<start+length;first+=Batch){
                    int size=Math.Min(Batch,start+length-first);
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
            // THB2 splits long tables into independently compressed ranges.
            // Keep the THB1 record layout. Offsets follow from the header so a
            // corrupt file cannot direct two workers to the same destination.
            const int ChunkMagic=0x32424854,SchoolMagic=0x33424854; // THB2, THB3
            const int RecordsPerPart=Batch*16;
            const int JsonPerPart=2048;
            static readonly ParallelOptions Parts=new ParallelOptions{MaxDegreeOfParallelism=Math.Min(12,Math.Max(1,Environment.ProcessorCount-2))};
            static void JsonRange<T>(Stream stream,T[] rows,int first,int count){
                if(!stream.CanWrite){
                    using var input=new StreamReader(stream,Encoding.UTF8,true,65536,true);
                    var slice=JsonUtility.FromJson<SaveRows<T>>(input.ReadToEnd())?.items;
                    if(slice==null||slice.Length!=count)throw new InvalidDataException("Invalid city table range");
                    Array.Copy(slice,0,rows,first,count);
                }else{
                    var slice=new SaveRows<T>{items=new T[count]};
                    Array.Copy(rows,first,slice.items,0,count);
                    using var output=new StreamWriter(stream,new UTF8Encoding(false),65536,true);
                    output.Write(JsonUtility.ToJson(slice));
                }
            }
            // Each operation owns a disjoint range of a preallocated table.
            static Action<Stream>[] Ranges(CityState city,Tile[] tiles,bool learning,Action<Stream> metadata=null){
                var parts=new System.Collections.Generic.List<Action<Stream>>();
                if(metadata!=null)parts.Add(metadata);
                void Split(int length,int step,Action<Stream,int,int> process){
                    for(int start=0;start<length;start+=step){
                        int first=start,count=Math.Min(step,length-first);
                        parts.Add(s=>process(s,first,count));
                    }
                }
                Split(city.Citizens.Length,RecordsPerPart,(s,a,n)=>Range(s,city.Citizens,learning?33:31,Transfer,a,n));
                Split(city.Accounts.Length,RecordsPerPart,(s,a,n)=>Range(s,city.Accounts,28,Transfer,a,n));
                Split(city.Families.Length,RecordsPerPart,(s,a,n)=>Range(s,city.Families,10,Transfer,a,n));
                Split(city.Bonds.Length,RecordsPerPart,(s,a,n)=>Range(s,city.Bonds,9,Transfer,a,n));
                Split(tiles.Length,JsonPerPart,(s,a,n)=>JsonRange(s,tiles,a,n));
                Split(city.Businesses.Length,JsonPerPart,(s,a,n)=>JsonRange(s,city.Businesses,a,n));
                Split(city.Properties.Length,JsonPerPart,(s,a,n)=>JsonRange(s,city.Properties,a,n));
                return parts.ToArray();
            }
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            // Apple's buffer encoder emits raw DEFLATE. Wrap each independent
            // section in a standard gzip member so existing THB2 readers work.
            [System.Runtime.InteropServices.DllImport("/usr/lib/libcompression.dylib")]
            static extern UIntPtr compression_encode_buffer(byte[] dst,UIntPtr capacity,byte[] src,UIntPtr length,IntPtr scratch,int algorithm);
            [System.Runtime.InteropServices.DllImport("/usr/lib/libz.1.dylib")]
            static extern ulong crc32(ulong crc,byte[] bytes,uint length);
            sealed class Encoder {
                const int Zlib=0x205;
                static readonly byte[] Header={31,139,8,0,0,0,0,0,0,255};
                readonly MemoryStream data=new MemoryStream();
                byte[] packed;
                internal void Write(Stream output,Action<Stream> records){
                    data.SetLength(0);
                    records(data);
                    int size=checked((int)data.Length);
                    var bytes=data.GetBuffer();
                    if(packed==null||packed.Length<size)packed=new byte[size];
                    int n=(int)compression_encode_buffer(packed,(UIntPtr)(uint)packed.Length,bytes,(UIntPtr)(uint)size,IntPtr.Zero,Zlib);
                    if(n==0){
                        // A tiny or incompressible section may grow.
                        using var gzip=new GZipStream(output,System.IO.Compression.CompressionLevel.Fastest,true);
                        gzip.Write(bytes,0,size);
                        return;
                    }
                    using var writer=new BinaryWriter(output,Encoding.UTF8,true);
                    writer.Write(Header);writer.Write(packed,0,n);
                    writer.Write((uint)crc32(0,bytes,(uint)size));writer.Write(size);
                }
            }
#endif
            static void WriteParts(BinaryWriter output,Action<Stream>[] work){
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
                // Reuse large buffers across windows within this save only.
                var encoders=new System.Collections.Concurrent.ConcurrentBag<Encoder>();
#endif
                // Bound in-flight buffers even for cities larger than Eastbank.
                const int window=24;
                for(int first=0;first<work.Length;first+=window){
                    var buffers=new MemoryStream[Math.Min(window,work.Length-first)];
                    Parallel.For(0,buffers.Length,Parts,i=>{
                        var part=buffers[i]=new MemoryStream();
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
                        if(!encoders.TryTake(out var encoder))encoder=new Encoder();
                        encoder.Write(part,work[first+i]);
                        encoders.Add(encoder);
#else
                        using var zip=new GZipStream(part,System.IO.Compression.CompressionLevel.Fastest,true);
                        work[first+i](zip);
#endif
                    });
                    foreach(var stream in buffers){
                        output.Write(checked((int)stream.Length));
                        stream.WriteTo(output.BaseStream);stream.Dispose();
                    }
                }
            }
            static byte[] Member(BinaryReader reader){
                int length=reader.ReadInt32();
                if(length<18||length>512*1024*1024||length>reader.BaseStream.Length-reader.BaseStream.Position)
                    throw new InvalidDataException("Invalid save section");
                var bytes=reader.ReadBytes(length);
                if(bytes.Length!=length)throw new EndOfStreamException();
                return bytes;
            }
            internal static void Write(Stream output,Snapshot snapshot)=>WritePartsVersion(output,snapshot,true);
            internal static void WritePartsVersion(Stream output,Snapshot snapshot,bool learning){
                if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException();
                var city=snapshot.state.Copy();
                city.Citizens??=Array.Empty<CitizenRecord>();city.Accounts??=Array.Empty<HouseholdRecord>();
                city.Families??=Array.Empty<FamilyMember>();city.Bonds??=Array.Empty<SocialBond>();
                city.Businesses??=Array.Empty<Operations>();city.Properties??=Array.Empty<PropertyRecord>();
                var tiles=snapshot.tiles??Array.Empty<Tile>();
                using var writer=new BinaryWriter(output,Encoding.UTF8,true);
                writer.Write(learning?SchoolMagic:ChunkMagic);
                foreach(int n in new[]{city.Citizens.Length,city.Accounts.Length,city.Families.Length,city.Bonds.Length,
                    tiles.Length,city.Businesses.Length,city.Properties.Length}){
                    if(n>MaxRows)throw new InvalidDataException("Too many records");
                    writer.Write(n);
                }
                var shell=snapshot.CopyForSave();
                shell.tiles=null;shell.state=city.Copy();
                shell.state.Citizens=null;shell.state.Accounts=null;shell.state.Families=null;shell.state.Bonds=null;
                shell.state.Businesses=null;shell.state.Properties=null;
                // The shell is independent of the tables. Compress it with
                // the first window, preserving the same order on disk.
                WriteParts(writer,Ranges(city,tiles,learning,s=>{
                    using var text=new StreamWriter(s,new UTF8Encoding(false),65536,true);
                    text.Write(JsonUtility.ToJson(shell));
                }));
            }
            static Snapshot ReadParts(BinaryReader input,bool learning){
                var n=new int[7];
                long expected=1;
                for(int i=0;i<n.Length;i++){
                    n[i]=input.ReadInt32();
                    int step=i<4?RecordsPerPart:JsonPerPart;
                    if(n[i]<0||n[i]>(i<4?MaxRows:Grid.Count))throw new InvalidDataException("Invalid city table count");
                    expected+=(n[i]+step-1)/step;
                }
                if(n[0]==0||input.BaseStream.Length-input.BaseStream.Position<expected*22)
                    throw new InvalidDataException("Missing city tables");
                Snapshot result;
                using(var raw=new MemoryStream(Member(input),false))
                using(var zip=new GZipStream(raw,CompressionMode.Decompress))
                using(var text=new StreamReader(zip,Encoding.UTF8,true,65536))
                    result=JsonUtility.FromJson<Snapshot>(text.ReadToEnd());
                var city=result?.state??throw new InvalidDataException("Missing snapshot");
                city.Citizens=new CitizenRecord[n[0]];city.Accounts=new HouseholdRecord[n[1]];
                city.Families=new FamilyMember[n[2]];city.Bonds=new SocialBond[n[3]];
                result.tiles=new Tile[n[4]];city.Businesses=new Operations[n[5]];city.Properties=new PropertyRecord[n[6]];
                var work=Ranges(city,result.tiles,learning);
                const int window=24;
                for(int first=0;first<work.Length;first+=window){
                    var buffers=new byte[Math.Min(window,work.Length-first)][];
                    for(int i=0;i<buffers.Length;i++)buffers[i]=Member(input);
                    Parallel.For(0,buffers.Length,Parts,i=>{
                        using var raw=new MemoryStream(buffers[i],false);
                        using var zip=new GZipStream(raw,CompressionMode.Decompress);
                        work[first+i](zip);
                        if(zip.ReadByte()!=-1)throw new InvalidDataException("Trailing city table data");
                    });
                }
                if(input.BaseStream.Position!=input.BaseStream.Length)throw new InvalidDataException("Trailing city tables");
                return result;
            }
            // The editor uses the old encoder for compatibility tests.
            internal static void WriteLegacy(Stream output,Snapshot snapshot){
                if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException();
                var tables=snapshot.state;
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
                int version=reader.ReadInt32();
                if(version==ChunkMagic||version==SchoolMagic)return ReadParts(reader,version==SchoolMagic);
                if(version!=Magic)throw new InvalidDataException("Unrecognized city save");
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
