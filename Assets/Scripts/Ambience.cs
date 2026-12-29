using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        const string SoundKey="Audio.Enabled";
        AudioSource ambience, feedback;
        AudioClip surf,build,click;
        // Low filtered wind and a distant break on the beach, synthesized at startup.
        void InitSound()
        {
            ambience=gameObject.AddComponent<AudioSource>();
            feedback=gameObject.AddComponent<AudioSource>();
            var rng=new System.Random(927);
            float Noise()=> (float)rng.NextDouble()*2-1;
            AudioClip Clip(string name,int samples,System.Func<float,float> signal){
                float[] data=new float[samples];
                for(int i=0;i<data.Length;i++)data[i]=signal((float)i/samples);
                var c=AudioClip.Create(name,samples,1,24000,false);c.SetData(data,0);return c;
            }
            float swell=0,wind=0;
            surf=Clip("Harbor breeze",24000*12,p=>{
                swell=swell*.988f+.012f*Noise();wind=wind*.73f+.27f*Noise();
                float wave=.48f-.25f*Mathf.Cos(12.56637f*p)-.2f*Mathf.Cos(18.84956f*p);
                return (swell*1.8f+.13f*wind*wave)*(.5f+wave)*Mathf.Clamp01(150*Mathf.Min(p,1-p));
            });
            build=Clip("Construction",6500,p=>Mathf.Exp(-12*p)*(.47f*Mathf.Sin(183*p-88*p*p)+.23f*Noise())+.25f*Noise()*Mathf.Exp(-34*Mathf.Abs(p-.32f)));
            click=Clip("Button",1200,p=>Mathf.Exp(-10*p)*(.18f*Noise()+.15f*Mathf.Sin(478*p)));
            SetSound(!diagnostic&&PlayerPrefs.GetInt(SoundKey,0)!=0);
            ambience.clip=surf;ambience.loop=true;ambience.volume=.08f;ambience.Play();
        }
        void SetSound(bool enabled)
        {
            quiet=!enabled;
            ambience.mute=feedback.mute=quiet;
        }
        void ToggleSound()
        {
            SetSound(quiet);
            if(diagnostic)return;
            PlayerPrefs.SetInt(SoundKey,quiet?0:1);
            PlayerPrefs.Save();
        }
        void UpdateSound(){ambience.volume=.047f+.085f*Mathf.InverseLerp(670,60,distance);}
        void PlayBuild(){if(!quiet)feedback.PlayOneShot(build,.42f);}
        void Click(){if(!quiet)feedback.PlayOneShot(click,.38f);}
        void DisposeSound(){Destroy(surf);Destroy(build);Destroy(click);}
    }
}
