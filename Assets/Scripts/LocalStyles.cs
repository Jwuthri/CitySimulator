using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // The on-disk data selects existing materials and floor treatments.
    // No scripts, resource paths, object deserialization or asset bundles.
    [Serializable]
    internal sealed partial class LocalStyle
    {
        public int version,wall,trim,roof,ground,middle,top;
        public string id,title;
        internal BuildingStyle Finish=>new BuildingStyle{fromPack=1,wall=Wall,trim=(byte)trim,roof=(RoofStyle)roof,
            ground=(Facade)ground,middle=(Facade)middle,top=(Facade)top};
        internal bool Valid(){
            if((version!=1&&version!=2)||string.IsNullOrEmpty(id)||id.Length>32||string.IsNullOrWhiteSpace(title)||title.Length>25||
                wall<1||wall>Lot.Masonry.Length||trim<1||trim>Lot.Joinery.Length||(uint)roof>4||
                (uint)ground>3||(uint)middle>3||(uint)top>3)return false;
            foreach(char c in id)if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='-'))return false;
            foreach(char c in title)if(char.IsControl(c)||c=='<'||c=='>')return false;
            return true;
        }
        internal static bool Eligible(in Tile t,Tile[] map=null)=>t.lotParent==0&&t.level>0&&
            (t.kind==Kind.Homes||t.kind==Kind.Shops||t.kind==Kind.Offices)&&!t.mapped&&!t.retainShell&&
            !t.district.historic&&t.district.style==0&&t.style.Key==0&&
            (!t.wings.Custom?Architecture.CanFinish(t):map!=null&&Architecture.StreetKit&&t.build==0&&
            t.parcel.Active&&ParcelBook.For(map).sites.TryGetValue(t.parcel.address,out var site)&&site.Envelope(t)!=null);
        internal static void ReadFolder(string folder,List<LocalStyle> catalog,ref int skipped){
            try{
                if(!Directory.Exists(folder))return;
                var files=new List<string>();
                foreach(string path in Directory.EnumerateFiles(folder,"*.json")){
                    if(files.Count>=96){skipped++;break;}
                    files.Add(path);
                }
                files.Sort(StringComparer.Ordinal);
                foreach(string file in files){
                    try{
                        var info=new FileInfo(file);
                        if(info.Length>8192||(info.Attributes&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                        var data=JsonUtility.FromJson<LocalStyle>(File.ReadAllText(file));
                        if(data==null||!data.Valid()||catalog.Exists(p=>p.id==data.id)){skipped++;continue;}
                        catalog.Add(data);
                    }catch(Exception e)when(e is ArgumentException||e is IOException||e is UnauthorizedAccessException){skipped++;}
                }
            }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
        }
    }

    public sealed partial class HarborView
    {
        internal LocalStyle localStyle;
        internal Tile Dressed(Tile tile){
            if(localStyle!=null&&localStyle.Fits(tile))tile.style=localStyle.Finish;
            return tile;
        }
        internal void ShowLocalStyle(LocalStyle pack,int block=-1){
            if(localStyle==pack&&exampleBlock==block)return;
            bool streets=localStyle?.Streets==true||pack?.Streets==true;
            int previous=exampleBlock;
            localStyle=pack;exampleBlock=block;
            for(int id=0;id<map.Length;id++){
                if(previous>=0&&block>=0&&BlockId(id)!=previous&&BlockId(id)!=block)continue;
                if(LocalStyle.Eligible(map[id],map)||streets&&(LocalStyle.Street(map[id])||map[id].spanRoot>0))InvalidateBlock(BlockId(id),false);
            }
        }
    }

    public sealed partial class Mayor
    {
        bool AzureCity=>Bay.World==0&&!Bay.Delta&&Bay.Generated==null&&!RealRegion.Active&&city=="Port Azure";
        readonly List<LocalStyle> catalog=new();
        string activePack;
        int previewPack,packPage,skippedPacks,styleLots,styleBlock;
        bool oneStyleBlock;
        bool unavailablePack;
        const int StylesPerPage=5;
        void LoadStyles(string requested){
            catalog.Clear();activePack=null;skippedPacks=0;unavailablePack=false;
            catalog.Add(new LocalStyle{title="City originals"});
            LocalStyle.ReadFolder(Path.Combine(Application.streamingAssetsPath,"LocalStyles"),catalog,ref skippedPacks);
            LocalStyle.ReadFolder(Path.Combine(SaveFolder,"Styles"),catalog,ref skippedPacks);
            foreach(var pack in catalog)pack.issue=pack.Support();
            if(string.IsNullOrEmpty(requested))return;
            var match=catalog.Find(item=>item.id==requested&&item.issue==null);
            unavailablePack=match==null;
            activePack=match?.id;
        }
        int PackIndex=>Max(0,catalog.FindIndex(p=>p.id==activePack));
        void OpenStyles(){
            PickTool(0);Open(Panel.Styles);
            LoadStyles(activePack);
            previewPack=PackIndex;packPage=previewPack/StylesPerPage;
            oneStyleBlock=false;
            PreviewStyle(previewPack);
        }
        void PreviewStyle(int index){
            previewPack=index;
            var pack=catalog[index];
            styleLots=0;styleBlock=-1;float nearest=float.MaxValue;
            if(pack.issue==null)for(int id=0;id<tiles.Length;id++){
                if(!(index==0?LocalStyle.Eligible(tiles[id],tiles):pack.Fits(tiles[id],tiles)))continue;
                styleLots++;
                float range=(Pos(id%N,id/N)-focus).sqrMagnitude;
                if(range<nearest){nearest=range;styleBlock=view.Example(id);}
            }
            if(pack.issue==null&&pack.BridgeFinish){
                foreach(int id in view.spans){
                    if(!LocalStyle.Street(tiles[id]))continue;
                    float range=(Pos(id%N,id/N)-focus).sqrMagnitude;
                    if(range<nearest||styleBlock<0){nearest=range;styleBlock=view.Example(id);}
                }
            }
            if(index==0||styleBlock<0)oneStyleBlock=false;
            view.ShowLocalStyle(index==0||pack.issue!=null?null:pack,oneStyleBlock?styleBlock:-1);
        }
        void FinishStyle(bool keep){
            if(keep&&catalog[previewPack].issue!=null)return;
            oneStyleBlock=false;
            if(keep){
                view.ShowLocalStyle(previewPack==0?null:catalog[previewPack]);
                if(activePack!=catalog[previewPack].id)cityEdits++;
                activePack=catalog[previewPack].id;
            }else PreviewStyle(PackIndex);
            Close();
            if(keep)Notify(activePack==null?"City originals restored":"Applied "+catalog[previewPack].title);
        }
        void StyleKeys(){
            if(Input.GetKeyDown(KeyCode.Escape)){FinishStyle(false);return;}
            if(Input.GetKeyDown(KeyCode.Return)){FinishStyle(true);return;}
            int step=Input.GetKeyDown(KeyCode.RightArrow)?1:Input.GetKeyDown(KeyCode.LeftArrow)?-1:0;
            if(step!=0){PreviewStyle((previewPack+step+catalog.Count)%catalog.Count);packPage=previewPack/StylesPerPage;}
        }
        void StyleSheet(){
            float x=W-397,y=(H-618)/2;
            Card(R(x,y,376,618),22);x+=21;
            Txt(R(x,y+14,292,45),"Local styles",22,White,true);
            if(Sym(R(x+294,y+19,36,36),24,"Cancel preview")){FinishStyle(false);return;}
            Txt(R(x,y+61,339,25),$"{city}    /    {styleLots:N0} eligible buildings",13,Mint,true);
            var selectedPack=catalog[previewPack];
            if(previewPack>0&&styleBlock>=0){
                if(HudTab(R(x,y+92,151,34),"City preview",!oneStyleBlock)){oneStyleBlock=false;PreviewStyle(previewPack);}
                if(HudTab(R(x+160,y+92,168,34),"Nearest block",oneStyleBlock)){oneStyleBlock=true;PreviewStyle(previewPack);}
            }else Txt(R(x,y+92,338,35),"Custom façades and paid finishes stay as built.",13,Pearl);
            if(previewPack!=0&&Button(R(x+149,y+18,134,36),"Reset preview")){packPage=0;PreviewStyle(0);}
            int pages=(catalog.Count+StylesPerPage-1)/StylesPerPage;
            for(int j=0;j<StylesPerPage;j++){
                int i=packPage*StylesPerPage+j;
                if(i>=catalog.Count)break;
                var pack=catalog[i];float top=y+158+j*63;
                var r=R(x,top,334,57);
                Fill(r,i==previewPack?Selected:r.Contains(mouseUI)?Soft:Recess,9);
                if(i==previewPack)Outline(r,Mint,9);
                // World material alpha encodes emission. HUD swatches are opaque.
                var masonry=i==0?Muted:Lot.Masonry[pack.Wall-1];masonry.a=255;
                var trim=i==0?Line:Lot.Joinery[pack.trim-1];trim.a=255;
                Fill(R(x+11,top+9,38,39),Ink,5);
                Fill(R(x+15,top+16,30,29),masonry,2);
                Fill(R(x+13,top+12,34,5),trim,2);
                for(int floor=0;floor<3;floor++)for(int window=0;window<3;window++)
                    Fill(R(x+18+window*9,top+20+floor*8,5,5),trim,1);
                Fill(R(x+24,top+36,9,9),trim,1);
                Txt(R(x+59,top+4,266,25),pack.title,15,White,true);
                string caption=pack.issue??(i==0?"No style pack":pack.version==2?pack.buildings.Split('@')[0]+"   ·   "+pack.roads.Split('@')[0]+"   ·   "+pack.vehicles.Split('@')[0]:pack.Finish.roof+" roof   ·   "+pack.Finish.middle);
                Txt(R(x+59,top+28,267,21),caption+(i==PackIndex?"    /    Active":""),12,pack.issue!=null?Gold:i==PackIndex?Mint:Muted);
                if(Action(r))PreviewStyle(i);
            }
            if(pages>1){
                if(Button(R(x,y+476,47,29),"‹"))packPage=(packPage+pages-1)%pages;
                Txt(R(x+48,y+476,238,29),$"Page {packPage+1} of {pages}",14,Pearl,true,1);
                if(Button(R(x+287,y+476,47,29),"›"))packPage=(packPage+1)%pages;
            }
            string support=selectedPack.BridgeFinish?"Bridge "+selectedPack.bridges+"   ·   "+view.spans.Count+" installed spans":selectedPack.version==2?"Cities   ·   "+string.Join(", ",selectedPack.cities??Array.Empty<string>()):"Coastal, delta and generated cities";
            Txt(R(x,y+509,337,23),selectedPack.issue??(skippedPacks>0?$"Skipped {skippedPacks} invalid or duplicate files.":support),13,selectedPack.issue!=null||skippedPacks>0?Gold:Muted);
            if(Button(R(x,y+550,143,43),"Cancel"))FinishStyle(false);
            if(selectedPack.issue==null&&PrimaryButton(R(x+153,y+550,181,43),previewPack==0?"Use originals":"Apply style"))FinishStyle(true);
        }
    }
}
