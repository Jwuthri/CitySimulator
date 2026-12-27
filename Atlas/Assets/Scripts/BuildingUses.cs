using System.IO;

namespace Haven
{
    public sealed partial class RealRegion
    {
        // Uses are indexed by geometry ordinal, never by a random style seed.
        // An older extract has only the simulation type and no evidence record.
        internal void ReadUses(BinaryReader input){
            bool hasUses=input.BaseStream.Position<input.BaseStream.Length;
            if(hasUses && (input.ReadUInt32()!=0x31455355 || input.ReadInt32()!=buildings.Count))
                throw new InvalidDataException("Unexpected building use table");
            foreach(var f in buildings){
                if(!hasUses){
                    if(f==null)continue;
                    var lot=template[f.tile];
                    f.useKind=lot.kind;f.useDesign=(byte)lot.design;f.useLevel=(byte)lot.level;
                    continue;
                }
                var kind=input.ReadByte();var design=input.ReadByte();
                var source=input.ReadByte();var special=input.ReadByte();
                var score=input.ReadByte();var level=input.ReadByte();
                if(kind<2 || kind>9 || design<1 || design>3 || source<1 || source>4 ||
                   special>16 || score==0 || level<1 || level>5)
                    throw new InvalidDataException("Invalid building use");
                if(f==null)continue;
                f.useKind=(Kind)kind;f.useDesign=design;f.useSource=source;
                f.specialUse=special;f.useScore=score;f.useLevel=level;
            }
        }

        internal MapFeature Principal(int id){
            var list=regions[Chunk(id)];
            MapFeature best=null;
            if(list!=null)foreach(var f in list){
                if(f.type!=1 || f.tile!=id || f.site!=null)continue;
                if(best==null || f.useScore>best.useScore)best=f;
            }
            return best;
        }

        // If a building on a shared lot goes away, only the remaining
        // addresses may provide that lot's jobs, services or housing.
        internal Tile RemainingUse(int id,Tile current){
            var f=Principal(id);
            if(f==null)return new Tile{land=current.land};
            if(f.useKind==current.kind && f.useDesign==current.design && f.useLevel==current.level)return current;
            var result=new Tile{land=current.land,mapped=true,kind=f.useKind,design=f.useDesign,level=f.useLevel};
            if(result.kind==Kind.Homes)
                result.people=current.kind==Kind.Homes?System.Math.Min(current.people,Catalog.Capacity(result)):1;
            return result;
        }
    }

    public sealed partial class Mayor
    {
        static string UseTitle(MapFeature f){
            switch(f.specialUse){
                case 1:return "Station";
                case 2:return "Place of worship";
                case 3:return "Museum";
                case 4:return "Library";
                case 5:return "Civic building";
                case 6:return "Sports venue";
                case 7:return "Theater";
                case 8:return "Garage";
                case 9:return "Landmark";
                case 10:return "Food & drink";
                case 11:return "Shopping center";
                case 12:return "Bank";
                case 13:return "Fire station";
                case 14:return "Police station";
                case 15:return "Mixed-use tower";
                case 16:return "Apartments + retail";
            }
            if(f.useKind==Kind.School && f.useDesign==2)return "School";
            if(f.useKind==Kind.School && f.useDesign==3)return "Higher education";
            if(f.useKind==Kind.Homes && f.useDesign==2)return "Apartments";
            return Catalog.Choice(f.useKind,f.useDesign);
        }
        static string UseSource(MapFeature f)=>f.useSource==4?"Landmark":
            f.useSource==3?"On-site place":f.useSource==2?"Land use":
            f.useSource==1?"Estimated":"Legacy lot";
    }
}
