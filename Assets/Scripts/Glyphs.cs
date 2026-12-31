using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    // Small vector symbols rasterized once, at twice the common Retina display density.
    static class Glyphs
    {
        const int S=96;
        static readonly Dictionary<int,Texture2D> atlas=new Dictionary<int, Texture2D>();
        public static void Dispose(){ foreach(var t in atlas.Values)Object.Destroy(t);atlas.Clear(); }
        public static Texture2D Get(int key)
        {
            if(atlas.TryGetValue(key,out var tex))return tex;
            var pixels=new Color32[S*S];byte tone=255;
            void Set(int x,int y,float a){
                var idx=(S-1-y)*S+x;var col=pixels[idx];
                if(tone==0){col.a=(byte)(col.a*(1-a));pixels[idx]=col;}
                else pixels[idx]=new Color32(tone,tone,tone,(byte)Max(col.a,a*255));
            }
            void L(float x,float y,float u,float v,float w=1.8f)
            {
                x*=4;y*=4;u*=4;v*=4;float r=w*2;
                float a=u-x,b=v-y,k=1/Max(.0001f,a*a+b*b);
                int x1=Min(S,CeilToInt(Max(u,x)+r+1)),y1=Min(S,CeilToInt(Max(v,y)+r+1));
                for(int j=Max(0,FloorToInt(Min(v,y)-r-1));j<y1;j++)for(int i=Max(0,FloorToInt(Min(u,x)-r-1));i<x1;i++){
                    float dx=i+.5f-x,dy=j+.5f-y,p=Clamp01((dx*a+dy*b)*k);
                    float d=r+.5f-Sqrt((dx-a*p)*(dx-a*p)+(dy-b*p)*(dy-b*p));
                    if(d>0)Set(i,j,Min(d,1));
                }
            }
            void Line(params float[] p){for(int i=2;i<p.Length;i+=2)L(p[i-2],p[i-1],p[i],p[i+1],1.55f);}
            void Area(params float[] p)
            {
                for(int j=0;j<S;j++)for(int i=0;i<S;i++){
                    bool inside=false;float x=(i+.5f)/4,y=(j+.5f)/4;
                    for(int a=0,b=p.Length-2;a<p.Length;b=a,a+=2)
                        if((p[a+1]>y)!=(p[b+1]>y) && x<(p[b]-p[a])*(y-p[a+1])/(p[b+1]-p[a+1])+p[a])inside=!inside;
                    if(inside)Set(i,j,1);
                }
            }
            void Dot(float x,float y,float r)=>L(x,y,x,y,r*2);
            void Circle(float x,float y,float r,float stroke=1.8f){
                for(int i=0;i<30;i++){
                    float a=PI*2*i/30,b=a+PI/15;
                    L(x+Cos(a)*r,y+Sin(a)*r,x+Cos(b)*r,y+Sin(b)*r,stroke);
                }
            }
            if(key>=100&&key<=200){
                int count=key-100;
                float angle=PI*.75f;
                for(int i=0;i<count;i++){
                    float next=angle+PI*.015f;
                    L(12+Cos(angle)*9,12+Sin(angle)*9,12+Cos(next)*9,12+Sin(next)*9,2.05f);
                    angle=next;
                }
            }
            switch(key){
                case 70:Circle(13,12,8.5f);Line(13,7,13,12,16.5f,14);Line(1.5f,8,4.5f,12,8,8.5f);break;
                case 64:
                    for(int j=0;j<S/2;j++)for(int i=0;i<S;i++){
                        float dx=i+.5f-S/2,dy=S/2-j-.5f;
                        Set(i,j,Clamp01(Min(S/2-Sqrt(dx*dx+dy*dy),dy*.5f-Abs(dx)*.866025f-.35f)));
                    }
                    break;
                case 65:case 66:case 67:{
                    int n=key==65?1:key==66?3:5;
                    float y=15-n*2.15f;
                    tone=180;Area(2,y+4,12,y+8,12,23,2,19);
                    tone=130;Area(12,y+8,22,y+4,22,19,12,23);
                    tone=255;Area(2,y+4,12,y,22,y+4,12,y+8);
                    for(int k=0;k<n;k++){
                        float h=18-k*2.15f;
                        L(3,h,11,h+3.2f,.8f);L(13,h+3.2f,21,h,.8f);
                    }
                    break;
                }
                case 53:Line(4,12,10,18,21,5);break;
                case 54:Line(8,4,3,9,8,14);Line(3,9,15,9,20,11,21,15,19,19,14,20,10,20);break;
                case 55:Line(3,5,21,5,21,19,3,19,3,5);L(9,5,9,19);L(15,5,15,19);break;
                case 56:Line(3,5,21,5,21,19,3,19,3,5);break;
                case 57:Line(3,8,13,3,21,9,17,20,5,18,3,8);Dot(3,8,2);Dot(13,3,2);Dot(21,9,2);Dot(17,20,2);Dot(5,18,2);break;
                case 58:Line(3,5,21,5,21,19,3,19,3,5);L(10,5,10,19);L(3,12,21,12);L(16,12,16,19);break;
                case 59:Line(5,8,1,12,5,16);Line(19,8,23,12,19,16);L(1,12,23,12);break;
                case 60:Line(8,5,12,1,16,5);Line(8,19,12,23,16,19);L(12,1,12,23);break;
                case 61:Line(12,2,22,7,22,17,12,22,2,17,2,7,12,2);Line(2,7,12,12,22,7);L(12,12,12,22);break;
                case 62:Line(3,15,11,7,21,12,14,20,3,15);L(6,12,17,17);L(10,18,18,10);break;
                case 63:Circle(8,12,5);Circle(16,12,5);L(12,14,12,20);break;
                case 52:Area(12,1,15,8,23,9,17,14,19,22,12,18,5,22,7,14,1,9,9,8);break;
                case 49:Line(4,6,20,6);Line(6,7,7,21,17,21,18,7);Line(9,6,9,3,15,3,15,6);Line(10,10,10,17);Line(14,10,14,17);break;
                case 50:Line(12,2,21,6,20,14,17,18,12,22,7,18,4,14,3,6,12,2);Line(8,12,11,15,16,9);break;
                case 51:Line(10,21,6,19,4,14,6,8,9,11,12,6,12,2,17,7,20,13,19,18,15,21,10,21);Line(10,20,10,17,13,13,15,17,14,21);break;
                case 48:Dot(5,12,2);Dot(12,12,2);Dot(19,12,2);break;
                case 0: Line(4,3,20,11,13,13,10,21,4,3);break;
                case 1: Line(3,21,8,3);Line(21,21,16,3);for(int y=4;y<20;y+=6)Line(12,y,12,y+3);break;
                case 2: Line(2,11,12,3,22,11);Line(5,9,5,21,10,21,10,14,14,14,14,21,19,21,19,9);break;
                case 3: Line(2,10,5,3,19,3,22,10,20,12,17,10,15,12,12,10,9,12,7,10,4,12,2,10);
                    Line(4,12,4,21,20,21,20,12);Line(14,21,14,15,17,15,17,21);Line(12,4,12,10);break;
                case 4: Line(2,21,2,9,8,12,8,8,15,12,16,3,20,3,22,21,2,21);for(int i=0;i<3;i++)Line(6+i*5,17,7+i*5,17);break;
                case 5: Line(2,17,9,2,16,17,2,17);Line(9,17,9,21);Line(13,10,16,5,22,17,16,17);Line(18,17,18,20);break;
                case 6: Line(14,2,4,14,11,14,9,22,20,9,13,9,14,2);break;
                case 7: Line(12,2,19,12,19,16,17,20,14,22,10,22,7,20,5,16,5,12,12,2);Line(8,15,9,17,11,18);break;
                case 8: Line(2,8,12,3,22,8,12,13,2,8);Line(5,10,5,17,12,20,19,17,19,10);Line(22,8,22,15);break;
                case 9: Line(9,3,15,3,15,9,21,9,21,15,15,15,15,21,9,21,9,15,3,15,3,9,9,9,9,3);break;
                case 10: Line(2,16,4,14,14,14,16,16,16,18,14,20,4,20,2,18,2,16);Line(3,14,3,9,8,9,8,4,14,4,16,14);
                    Line(8,9,15,9);Line(16,17,20,17);Line(19,11,22,20);Line(6,17,12,17);break;
                case 11: Line(2,20,2,10,8,10,8,20,8,4,15,2,15,20,15,8,22,8,22,20,2,20);break;
                case 41: Line(2,21,22,21);Line(4,18,20,18);for(int x=6;x<=18;x+=4)Line(x,10,x,18);
                    Line(2,8,12,3,22,8,2,8);break;
                case 42: Line(3,3,21,3,21,21,3,21,3,3);Line(9,17,9,7,14,7,16,9,16,11,14,13,9,13);break;
                case 43: Line(3,6,12,19,21,6);break;
                case 44: Line(3,7,21,7,21,20,3,20,3,7);Line(8,7,8,4,16,4,16,7);
                    Line(3,11,10,14,14,14,21,11);L(12,12,12,15);break;
                case 45: Area(12,1,20,12,20,17,17,21,12,23,7,21,4,17,4,12);
                    tone=0;Area(14,6,7,15,11,15,10,20,17,11,13,11);break;
                case 12: Line(6,9,12,15,18,9);break;
                case 13: L(8,5,8,19,3.6f);L(16,5,16,19,3.6f);break;
                case 14: Area(6,4,20,12,6,20);break;
                case 15: Area(2,5,12,12,2,19);Area(12,5,22,12,12,19);break;
                case 16: for(int i=0;i<3;i++)Area(1+i*7,5,9+i*7,12,1+i*7,19);break;
                case 17: Dot(12,12,5.2f);for(int i=0;i<8;i++){float a=PI*i/4;L(12+Cos(a)*8,12+Sin(a)*8,12+Cos(a)*10,12+Sin(a)*10);}break;
                case 18: Circle(12,12,9);Line(8,15,10,17,14,17,16,15);Dot(9,10,1.1f);Dot(15,10,1.1f);break;
                case 19: Dot(9,8,4);L(5,18,13,18,6);L(7,16,11,16,6);tone=190;Dot(17,8,3);L(18,16,20,19,4);break;
                case 20: Circle(12,12,9);L(12,5.8f,12,18.2f,1.4f);Line(15,8,10,8,8.7f,10,10,12,14,12,15.3f,14,14,16,9,16);break;
                case 21: Line(2,8,12,3,22,8,12,13,2,8);Line(2,12,12,17,22,12);Line(2,16,12,21,22,16);break;
                case 22: Line(5,12,19,12);Line(12,5,12,19);break;
                case 23: Line(5,12,19,12);break;
                // Waterfront skyline and the two harbour channels.
                case 46:
                    Area(2,14,2,8,7,6,7,14);Area(9,14,9,3,15,1,15,14);Area(17,14,17,6,22,8,22,14);
                    Line(2,17,7,16,17,18,22,17);Line(2,21,7,20,17,22,22,21);break;
                case 47: Circle(10,10,7);L(15,15,21,21);break;
                case 24: Line(6,6,18,18);Line(18,6,6,18);break;
                case 25: Circle(12,12,9);Line(9,9,10,7,14,7,15,9,14,11,12,12,12,13);Dot(12,16.5f,1);break;
                case 26: Line(8,4,3,9,8,14);Line(4,9,15,9,19,11,20,15,18,19,14,20);break;
                case 27: Area(12,1,20,21,12,17,4,21);tone=130;Area(12,1,20,21,12,17);break;
                case 28: Line(4,19,4,13);Line(11,19,11,5);Line(18,19,18,9);break;
                case 29: Dot(11.5f,12,9);tone=0;Dot(16,8,8);break;
                case 30: Line(2,12,5,12,8,6,12,19,16,10,18,12,22,12);break;
                case 32: Line(4,21,4,16,5,12,7,9,10,6,14,4,20,4);Line(11,21,11,17,12,14,14,12,17,11,21,11);Dot(7.5f,18,1);Dot(9,13,1);Dot(13,9,1);Dot(18,7.5f,1);break;
                case 33: Area(4,4,7,2,17,2,20,4,20,19,4,19);L(6,18,6,21,3);L(18,18,18,21,3);tone=0;Area(6,6,18,6,18,13,6,13);Dot(7.5f,16,1.3f);Dot(16.5f,16,1.3f);L(10,4,14,4,1);break;
                case 38: Dot(12,12,10.5f);tone=0;Line(6,17,6,7,12,14,18,7,18,17);break;
                case 39: Line(2,11,12,3,22,11);Line(5,9,5,21,19,21,19,9);Line(9,17,9,14);Line(12,17,12,12);Line(15,17,15,10);break;
                case 37: Area(3,6,21,6,12,19);break;
                case 36: Line(16,4,21,9,16,14);Line(20,9,9,9,5,11,4,15,6,19,10,20);break;
                case 35:
                    Line(6,21,6,7,4,7,10,2,21,7,6,7);L(10,3,10,21);L(3,21,13,21);
                    L(18,7,18,14,1.5f);Area(15,14,21,14,21,18,15,18);tone=155;
                    Line(6,8,10,11,6,14,10,17,6,20);break;
                case 40: Area(4,4,7,2,17,2,20,4,20,15,17,18,7,18,4,15);Line(8,17,4,22);Line(16,17,20,22);Line(6,20,18,20);tone=0;Area(6,5,18,5,18,11,6,11);Dot(8,14,1.4f);Dot(16,14,1.4f);break;
                case 34: Line(2,6,8,3,16,6,22,3,22,18,16,21,8,18,2,21,2,6);Line(8,3,8,18);Line(16,6,16,21);break;
                case 31: Line(2,19,6,19,8,17,14,17,16,19,22,19);L(3,13,21,13);Dot(12,12,5);L(12,2,12,4);Line(4,5,5,7);Line(20,5,19,7);break;
            }
            tex=new Texture2D(S,S,TextureFormat.RGBA32,true){filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(true,true);atlas[key]=tex;return tex;
        }
    }
}
