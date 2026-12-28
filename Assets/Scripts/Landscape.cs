using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Version zero is the default for all pre-generator cities.
    [System.Serializable]
    internal struct Landscape
    {
        internal static readonly string[] Names={"Coast","Island","Isles","Plains","River","Lake","Strait","Lagoon","Fork","Fjord"};
        public int version,seed,layout,water,forest,ridges;
        internal bool Valid=>version==1&&(uint)seed<=99999999&&(uint)layout<Names.Length&&
            (uint)water<=100&&(uint)forest<=100&&(uint)ridges<=100;

        float Noise(float x,float z,float scale,int channel){
            uint key=Geo.Hash((uint)seed+(uint)channel*7919);
            return PerlinNoise(x*scale+32+(key&65535)*.013f,z*scale+32+(key>>16)*.013f)-.5f;
        }
        internal float Woods(float x,float z)=>forest*.01f-.5f+Noise(x,z,.036f,5)*1.8f+Noise(x,z,.118f,6)*.85f;
        internal void Sample(float x,float z,out float shore,out float hill){
            float u=x-N*.5f,v=z-N*.5f;
            float wave=Noise(x,z,.009f,1)*57+Noise(x,z,.039f,2)*12+Noise(x,z,.114f,3)*3;
            float r=Sqrt(u*u+v*v),level=water*.01f;
            float stream=u+Sin((v+seed%310)*.021f)*45+Noise(0,z,.008f,7)*97;
            switch(layout){
                case 0:shore=95-u-190*level+wave*2.6f;break;
                case 1:shore=237-r-103*level+wave*1.6f;break;
                case 2:shore=Noise(x,z,.011f,8)*160+wave+24-54*level;break;
                case 3:shore=Noise(x,z,.007f,8)*116+wave+88-70*level;break;
                case 4:shore=Abs(stream)-6-level*36+wave*.24f;break;
                case 5:shore=Sqrt(u*u*.7f+v*v*1.4f)-56-level*104+wave*1.5f;break;
                case 6:shore=Abs(.74f*u-.67f*v+wave*1.6f)-23-level*75;break;
                case 7:shore=238-r-level*41+wave;
                    shore=Min(shore,Min(r-63-level*72+wave,v>0?Abs(u+wave)-14:300));break;
                case 8:shore=Min(Abs(stream-Max(v,0)*.56f),Abs(stream+Max(v,0)*.61f))-7-level*29+wave*.27f;break;
                default:shore=Max(Abs(stream*.65f)-33-v*.108f-level*50,-v-180)+wave*.8f;break;
            }
            shore=Min(shore,Min(254-Abs(u),254-Abs(v))+Min(0,wave)*.16f);
            hill=ridges==0?0:Clamp01((Noise(x,z,.009f,4)+wave*.003f-.44f+ridges*.0038f)*2.9f)
                *Clamp01((shore-4)/12)*(.25f+ridges*.0075f);
        }
    }

    // Cache the same fields for terrain vertices, walking, boats and construction.
    internal sealed class GeneratedMap
    {
        internal readonly Landscape settings;
        readonly float[] coast=new float[Count],ridge=new float[Count];
        internal readonly Tile[] tiles=new Tile[Count];
        internal readonly int center;

        internal GeneratedMap(Landscape spec){
            if(!spec.Valid)throw new System.IO.InvalidDataException("Unknown landscape settings");
            settings=spec;
            for(int i=0;i<Count;i++)spec.Sample(i%N,i/N,out coast[i],out ridge[i]);
            // Keep all four corners of buildable tiles on flat, dry ground.
            // Find a continuous starting square, preferring sites near a bank.
            var run=new int[Count];
            float best=float.MinValue;
            for(int i=0;i<Count;i++){
                int x=i%N,z=i/N;
                if(x==0||z==0||x==N-1||z==N-1){tiles[i].land=Land.Sea;continue;}
                Land land=Land.Plain;
                for(int j=-1;j<=1;j++)for(int k=-1;k<=1;k++){
                    int p=i+j*N+k;
                    if(coast[p]<.6f)land=Land.Sea;
                    else if(ridge[p]>0&&land==Land.Plain)land=Land.Ridge;
                }
                tiles[i].land=land;
                if(land!=Land.Plain)continue;
                int side=run[i]=1+Min(run[i-1],Min(run[i-N],run[i-N-1]));
                int at=i-Min(10,side/2)*(N+1);
                float score=Min(side,21)*100-Abs(coast[at]-18)-.16f*(Abs(at%N-256)+Abs(at/N-256));
                if(score>best){best=score;center=at;}
            }
        }
        static float Field(float[] values,float x,float z){
            int a=FloorToInt(x),b=FloorToInt(z);
            if(a<0||a>=N-1||b<0||b>=N-1)return 0;
            int i=Index(a,b);
            return Lerp(Lerp(values[i],values[i+1],x-a),Lerp(values[i+N],values[i+N+1],x-a),z-b);
        }
        internal float Shore(float x,float z)=>x<0||z<0||x>=N-1||z>=N-1?-5:Field(coast,x,z);
        internal float Hill(float x,float z)=>Field(ridge,x,z);
        internal int Trees(int x,int z){
            float w=settings.Woods(x,z);
            return settings.forest==0||w<0?0:w<.2f?2:4;
        }
    }
}
