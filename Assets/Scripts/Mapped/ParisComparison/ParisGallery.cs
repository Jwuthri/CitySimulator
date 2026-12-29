using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Keep keys 1–4 from the original trial. In the gallery, each family runs
        // from its flagship to its least expensive model per token.
        static readonly string[] ModelNames={"Original","Local photo","GPT-6.3 Astra","GPT-6 Luna","GPT-6.2 Sol","Haiku 5.5","Sonnet 5.5","Opus 5.5"};
        static readonly string[] ModelKeys={"Default","Local","Astra","Luna","Sol","Haiku","Sonnet","Opus"};
        static readonly int[][] ReviewFamilies={new[]{3,4,1},new[]{2,4,3},new[]{7,6,5},new[]{2,4,3,7,6,5}};
        static readonly string[] ReviewTabs={"Photo to 3D","OpenAI","Claude","All six","Guide"};
        static readonly string[] reviewUses={
            "","","Ornate landmarks","Low-cost drafts","Detailed street views",
            "Rough massing only","Distant blocks","Mid-distance facades"
        };
        static readonly string[] reviewNotes={
            "","",
            "Fine ironwork and carved entrance.\nHighest generation cost in this trial.",
            "Recognizable arch at very low cost.\nSimplify the dense mesh before reuse.",
            "Strong arch, balconies and doorway.\nHeaviest mesh of the six.",
            "Missing entrance and an open roof.\nCheck the overall height before use.",
            "Simple windows and roofline.\nCheck the gaps in the upper arcade.",
            "Distinctive dormers with a lighter mesh.\nThe entrance looks flat up close."
        };
        Texture2D[] reviewFront;
        int[] reviewCounts;
        decimal[] reviewCosts;
        int reviewGroup=-1;

        void InitReview(string path){
            reviewFront=new Texture2D[ModelNames.Length];
            reviewCounts=new int[ModelNames.Length];
            reviewCosts=new decimal[ModelNames.Length];
            foreach(string line in File.ReadAllLines(path)){
                if(string.IsNullOrWhiteSpace(line)||line.StartsWith("model,"))continue;
                var row=line.Split(',');
                int mode=Array.IndexOf(ModelKeys,row[0]);
                if(mode<2)throw new InvalidDataException("Unknown comparison model "+row[0]);
                decimal N(int k)=>decimal.Parse(row[k],CultureInfo.InvariantCulture);
                reviewCosts[mode]=(N(1)*N(4)+N(2)*N(5)+N(3)*N(6))/1000000m;
            }
        }
        void DisposeReview(){
            if(reviewPhoto)Destroy(reviewPhoto);
            if(reviewFront!=null)foreach(var image in reviewFront)if(image)Destroy(image);
        }
        string ReviewPrice(int mode){
            if(mode==(int)ComparisonModel.Photo)return "Free";
            var amount=reviewCosts[mode];
            return "$"+amount.ToString(amount<.1m?"0.0000":"0.00",CultureInfo.InvariantCulture);
        }
        string ReviewTris(int mode)=>reviewCounts[mode].ToString("N0",CultureInfo.InvariantCulture)+" triangles";
        void InspectModel(int mode){
            reviewMode=mode;reviewGroup=-1;reviewClean=false;reviewSource=false;
            reviewIndex=2;reviewReset=true;
        }
        void DrawReviewGallery(){
            Fill(R(0,0,W,H),Solid(0x10171e));
            if(reviewGroup==4){DrawModelGuide();return;}
            bool all=reviewGroup==3,choices=reviewGroup==0;
            var models=ReviewFamilies[reviewGroup];
            float gap=all?10:16;
            float width=Min((W-52-gap*(models.Length-1))/models.Length,(H-(all?318:218))*950/1400f);
            float height=width*1400/950f;
            float total=width*models.Length+gap*(models.Length-1);
            float left=(W-total)/2;
            float top=(H-(height+(all?308:202)))/2;
            Txt(R(left,top,478,36),"29 avenue Rapp",25,White,true);
            Txt(R(left,top+34,495,22),"Immeuble Lavirotte    /    Paris 7e",15,Muted);
            for(int i=0;i<ReviewTabs.Length;i++){
                var tab=R(left+total-679+i*113,top+9,106,38);
                if(Button(tab,ReviewTabs[i],i==reviewGroup))reviewGroup=i;
            }
            if(Button(R(left+total-105,top+9,105,38),"3D view")){InspectModel(reviewMode);return;}
            float y=top+72;
            for(int i=0;i<models.Length;i++){
                int mode=models[i];
                float x=left+i*(width+gap);
                var rect=R(x,y,width,height+100);
                bool hover=rect.Contains(mouseUI);
                Fill(rect,hover?Solid(0x2b4146):Solid(0x1d2933),7);
                if(Event.current.type==EventType.Repaint&&reviewFront[mode])
                    GUI.DrawTexture(R(x,y,width,height),reviewFront[mode],ScaleMode.ScaleToFit,false);
                float baseY=y+height;
                Txt(R(x+13,baseY+7,width-26,34),ModelNames[mode],all?19:24,White,true);
                if(all){
                    Txt(R(x+13,baseY+40,width-26,26),ReviewPrice(mode),21,Mint,true);
                    Txt(R(x+13,baseY+68,width-26,22),ReviewTris(mode),15,Pearl);
                }else{
                    Txt(R(x+13,baseY+48,135,32),ReviewPrice(mode),24,Mint,true);
                    Txt(R(x+138,baseY+48,width-151,32),ReviewTris(mode),19,Pearl,false,2);
                }
                if(hover)Outline(rect,Mint,6);
                if(Action(rect)){InspectModel(mode);return;}
            }
            float foot=y+height+105;
            if(all){
                int cheap=models[0],light=models[0];
                foreach(int mode in models){
                    if(reviewCosts[mode]<reviewCosts[cheap])cheap=mode;
                    if(reviewCounts[mode]<reviewCounts[light])light=mode;
                }
                Txt(R(left,foot+12,total/2,24),"Lowest generation cost",15,Muted,true);
                Txt(R(left,foot+37,total/2,34),ModelNames[cheap]+"    "+ReviewPrice(cheap),21,White,true);
                Txt(R(left+total/2,foot+12,total/2,24),"Smallest close-up mesh",15,Muted,true);
                Txt(R(left+total/2,foot+37,total/2,34),ModelNames[light]+"    "+ReviewTris(light),21,White,true);
                foot+=91;
            }
            string note=choices?"Paris study   ·   Estimated USD for custom AI designs   ·   Local photo works offline":
                "Estimated USD including retries   ·   Close-up meshes   ·   OpenAI coding sessions and direct Claude API calls";
            Txt(R(left,foot,total-320,28),note,14,Muted);
            Txt(R(left+total-311,foot,311,28),"Select a building to inspect it in 3D",14,Mint,true,2);
        }

        // Case-specific choices from the renders. The amount on each row comes
        // from the recorded sessions, and the triangle count from the current mesh.
        void DrawModelGuide(){
            float width=Min(W-64,1380),x=(W-width)/2,y=(H-780)*.5f;
            Txt(R(x,y,width-330,45),"Which model should I use?",30,White,true);
            Txt(R(x,y+49,width-20,28),"29 avenue Rapp   /   One photograph, six independent designs. Select a row to inspect the model.",17,Pearl);
            if(PrimaryButton(R(x+width-218,y+5,218,40),"Back to all six"))reviewGroup=3;
            y+=94;
            Txt(R(x+87,y,208,24),"MODEL",13,Mint,true);
            Txt(R(x+287,y,260,24),"WHEN TO USE IT",13,Mint,true);
            Txt(R(x+578,y,420,24),"WHAT TO CHECK",13,Mint,true);
            Txt(R(x+width-321,y,140,24),"TOTAL USD",13,Mint,true,2);
            Txt(R(x+width-162,y,144,24),"TRIANGLES",13,Mint,true,2);
            y+=34;
            for(int i=0;i<ReviewFamilies[3].Length;i++){
                int mode=ReviewFamilies[3][i];
                var row=R(x,y,width,80);
                Fill(row,row.Contains(mouseUI)?Solid(0x32414c):Solid(0x1d2933),6);
                if(Event.current.type==EventType.Repaint)
                    GUI.DrawTexture(R(x+12,y+4,57,72),reviewFront[mode],ScaleMode.ScaleToFit,false);
                Txt(R(x+87,y,198,80),ModelNames[mode],19,White,true);
                Txt(R(x+287,y,285,80),reviewUses[mode],17,White,true);
                Txt(R(x+578,y,width-916,80),reviewNotes[mode],16,Pearl);
                Txt(R(x+width-321,y,140,80),ReviewPrice(mode),19,Mint,true,2);
                Txt(R(x+width-162,y,144,80),reviewCounts[mode].ToString("N0",CultureInfo.InvariantCulture),19,White,true,2);
                if(Action(row)){InspectModel(mode);return;}
                y+=87;
            }
            y+=13;
            Txt(R(x,y,width,27),"Costs include the first capped Claude attempts. The OpenAI runs used coding agents. The Claude runs used direct API calls.",16,Pearl);
            Txt(R(x,y+31,width,27),"These are estimates for this building. Triangle counts cover the close-up mesh. Frame time was not measured.",16,Muted);
        }
    }
}
