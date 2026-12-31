using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal static class PhotoImport
    {
        // Run off the Unity thread. The Mac's decoder handles HEIC and bounds
        // the image before Unity allocates a texture. No user path is code.
        internal static byte[] Choose(){
            const string script=@"on run argv
                try
                    activate
                    set chosen to choose file with prompt ""Choose a facade or storefront image"" of type {""public.jpeg"", ""public.png"", ""public.heic""}
                on error number -128
                    return
                end try
                set src to quoted form of POSIX path of chosen
                set dst to quoted form of item 1 of argv
                do shell script ""/usr/bin/sips -Z 1600 -s format png "" & src & "" --out "" & dst
                return
            end run";
            string path=Path.Combine(Path.GetTempPath(),"tidehaven-"+Guid.NewGuid().ToString("N")+".png");
            string Quote(string text)=>"\""+text.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
            try{
                var start=new ProcessStartInfo("/usr/bin/osascript","-e "+Quote(script)+" "+Quote(path)){
                    UseShellExecute=false,RedirectStandardError=true,CreateNoWindow=true};
                using var picker=Process.Start(start);
                picker.StandardError.ReadToEnd();
                picker.WaitForExit();
                if(picker.ExitCode!=0)throw new IOException("Cannot decode this photo.");
                return File.Exists(path)?File.ReadAllBytes(path):null;
            }finally{if(File.Exists(path))File.Delete(path);}
        }

        // Fit a unit square to the four facade corners with a homography.
        // Points start at the lower left and run counterclockwise in UV space.
        internal static Texture2D Rectify(Texture2D source,Vector2[] corners){
            var a=corners[0];var b=corners[1];var c=corners[2];var d=corners[3];
            float Cross(Vector2 u,Vector2 v)=>u.x*v.y-u.y*v.x;
            for(int i=0;i<4;i++){
                var u=corners[(i+1)%4]-corners[i];
                var v=corners[(i+2)%4]-corners[(i+1)%4];
                if(Cross(u,v)<.002f)return null;
            }
            var diff=a-b+c-d;
            float det=Cross(b-c,d-c);
            float g=Cross(diff,d-c)/det,h=Cross(b-c,diff)/det;
            var dx=b*(1+g)-a;var dy=d*(1+h)-a;
            const int n=PhotoFacade.Size;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=(x+.5f)/n,v=(y+.5f)/n;
                var p=(a+dx*u+dy*v)/(1+g*u+h*v);
                pixels[y*n+x]=source.GetPixelBilinear(Clamp01(p.x),Clamp01(p.y));
            }
            var result=new Texture2D(n,n,TextureFormat.RGB24,false);
            result.SetPixels32(pixels);result.Apply();
            return result;
        }

        // Scores repeated dark bays against lighter piers and spandrels.
        // Ambiguous or low-contrast photos fall back to the surveyed dimensions.
        static int Repeats(float[] profile,float meters,int limit){
            int guess=Clamp(RoundToInt(meters/3.25f),1,limit);
            float best=.018f;
            int count=guess;
            for(int k=Max(1,FloorToInt(meters/6));k<=Min(limit,CeilToInt(meters/1.5f));k++){
                float phase=2*PI*k/profile.Length;
                float response=0;
                for(int j=0;j<profile.Length;j++)response+=profile[j]*Cos((j+.5f)*phase);
                float rank=response/profile.Length-.016f*Abs(k-guess)/guess;
                if(rank>best){best=rank;count=k;}
            }
            return count;
        }

        // Measure each opening separately. Bright mullions can split a dark
        // pane, so use its outer limits. Blank masonry stays flush. A ground
        // floor opening that reaches the pavement gets a threshold, no sill.
        internal static byte[] Openings(Color32[] pixels,int rows,int columns){
            const int n=PhotoFacade.Size;
            var result=new byte[rows*columns*4];
            var x=new float[n];var y=new float[n];var sorted=new float[n];
            int measured=0;
            bool Band(float[] profile,int width,int depth,int offset,bool ground){
                Array.Copy(profile,sorted,width);
                Array.Sort(sorted,0,width);
                float low=sorted[width/6],high=sorted[width*4/5];
                if(high-low<18*depth)return false;
                float level=Lerp(low,high,.43f);
                int start=0,end=width-1;
                while(start<end&&profile[start]>level)start++;
                while(end>start&&profile[end]>level)end--;
                if(end-start+1<width*.20f||start>width*.58f||end<width*.42f)return false;
                result[offset]=(byte)(ground&&start<width*.09f?0:Clamp(RoundToInt(255f*start/width),12,145));
                result[offset+1]=(byte)Clamp(RoundToInt(255f*(end+1)/width),108,243);
                return true;
            }
            for(int j=0;j<rows;j++)for(int i=0;i<columns;i++){
                int u=i*n/columns,v=j*n/rows,w=(i+1)*n/columns-u,h=(j+1)*n/rows-v;
                Array.Clear(x,0,w);Array.Clear(y,0,h);
                for(int b=0;b<h;b++)for(int a=0;a<w;a++){
                    var p=pixels[u+a+(v+b)*n];
                    float light=.299f*p.r+.587f*p.g+.114f*p.b;
                    x[a]+=light;y[b]+=light;
                }
                int at=4*(j*columns+i);
                if(Band(x,w,h,at,false)&&Band(y,h,w,at+2,j==0))measured++;
            }
            return measured==0?null:result;
        }

        internal static PhotoFacade Analyze(Texture2D image,MapFeature f,int face){
            const int n=PhotoFacade.Size;
            var pixels=image.GetPixels32();
            var x=new float[n];var y=new float[n];
            float sum=0;
            for(int i=0;i<pixels.Length;i++){
                Color32 p=pixels[i];
                float lum=(.299f*p.r+.587f*p.g+.114f*p.b)/(255*n);
                x[i%n]+=lum;y[i/n]+=lum;sum+=lum;
            }
            // Use brighter wall samples so glass and doorways don't turn
            // the other sides nearly black.
            float threshold=sum/n*255;
            int r=0,g=0,b=0,count=0;
            foreach(var p in pixels){
                if(.299f*p.r+.587f*p.g+.114f*p.b<threshold)continue;
                r+=p.r;g+=p.g;b+=p.b;count++;
            }
            if(count==0){r=pixels[0].r;g=pixels[0].g;b=pixels[0].b;count=1;}
            int rows=Repeats(y,f.height-f.minHeight,PhotoFacade.MaxRows);
            int columns=Repeats(x,PhotoFacade.Width(f,face),PhotoFacade.MaxColumns);
            return new PhotoFacade{generated=f.generated,tile=f.tile,seed=f.seed,face=face,relief=true,roof=1,
                wall=(r/count<<16)|(g/count<<8)|(b/count),
                rows=rows,columns=columns,openings=Openings(pixels,rows,columns),
                jpeg=Convert.ToBase64String(image.EncodeToJPG(91))};
        }
    }
}
