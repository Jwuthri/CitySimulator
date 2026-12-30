using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        const string SoundKey="Audio.Enabled";
        AudioSource ambience, feedback;
        AudioClip surf,build,click;
        // Four reusable, camera-relative beds. No source per vehicle or resident.
        readonly AudioSource[] streetBeds=new AudioSource[4];
        readonly float[] gains=new float[4],pans=new float[4];
        float nextMix;
        void MixStreets(){
            if(quiet)return;
            if(Time.unscaledTime>=nextMix){
                nextMix=Time.unscaledTime+.12f;
                for(int i=0;i<4;i++)gains[i]=pans[i]=0;
                if(traffic!=null&&cam&&cam.cullingMask!=0&&distance<245){
                    var visible=traffic.Street;
                    var eye=cam.transform.position;
                    var right=cam.transform.right;
                    for(int j=0;j<visible.Count;j++){
                        ref var person=ref visible.Items[j];
                        int channel=person.Kind==StreetKind.Driver||onFoot&&person.Kind==StreetKind.Bus?0:
                            person.Activity==StreetActivity.Construction&&person.GardenStop?1:
                            person.Activity==StreetActivity.Eating||person.Activity==StreetActivity.Serving||
                            person.Activity==StreetActivity.Clearing?2:-1;
                        if(channel<0)continue;
                        var delta=person.Position-eye;
                        float d2=delta.sqrMagnitude;
                        if(d2>22500)continue;
                        float weight=Mathf.Clamp01(1-d2/22500)/(1+d2/(channel==0?1650:650));
                        if(channel==0)weight*=.035f+.18f*Mathf.Clamp01(person.Speed*.24f);
                        if(onFoot){
                            if(channel==0&&Pace==0)continue;
                            weight*=Mathf.Clamp01(1-d2/4900)*(person.Kind==StreetKind.Bus?2.2f:1.4f);
                        }
                        gains[channel]+=weight;
                        pans[channel]+=weight*Mathf.Clamp(Vector3.Dot(right,delta)/42,-.85f,.85f);
                    }
                    gains[3]=(traffic.Rain-traffic.Snow)*Mathf.InverseLerp(245,45,distance);
                }
            }
            float blend=1-Mathf.Exp(-5*Time.unscaledDeltaTime);
            for(int i=0;i<4;i++){
                var source=streetBeds[i];
                float target=Mathf.Min(1,gains[i])*levels[0]*.00145f;
                source.volume=Mathf.Lerp(source.volume,target,blend);
                source.panStereo=Mathf.Lerp(source.panStereo,pans[i]/Mathf.Max(.001f,gains[i]),blend);
                if(target>0&&!source.isPlaying)source.Play();
                else if(target==0&&source.volume<.0002f&&source.isPlaying)source.Stop();
            }
        }
        // Low filtered wind and a distant break on the beach, synthesized at startup.
        void InitSound()
        {
            ambience=gameObject.AddComponent<AudioSource>();
            feedback=gameObject.AddComponent<AudioSource>();
            music=gameObject.AddComponent<AudioSource>();
            ReadLevels();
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
            void Bed(int index,AudioClip clip){
                var src=streetBeds[index]=gameObject.AddComponent<AudioSource>();
                src.playOnAwake=false;src.loop=true;src.volume=0;src.clip=clip;
            }
            float motor=0,road=0,shower=0;
            Bed(0,Clip("Rolling tyres",96000,p=>{
                motor=.982f*motor+.018f*Noise();road=.8f*road+.2f*Noise();
                return (motor*1.45f+.22f*road)*(.72f+.23f*Mathf.Sin(12.56637f*p))*Mathf.Clamp01(120*Mathf.Min(p,1-p));
            }));
            Bed(1,Clip("Pneumatic drill",72000,p=>{
                float hit=Mathf.Repeat(p*37,1);
                return p>.04f&&p<.66f?Mathf.Exp(-10*hit)*(.48f*Noise()+.42f*Mathf.Sin(hit*49)):0;
            }));
            Bed(2,Clip("Cafe crockery",120000,p=>{
                float t=p*5;
                float ring(float start){
                    float x=t-start;
                    return x<0||x>.25f?0:Mathf.Exp(-31*x)*(.28f*Mathf.Sin(12136*x)+.17f*Mathf.Sin(18849*x));
                }
                return ring(.42f)+ring(.51f)+ring(2.53f)+ring(4.18f);
            }));
            Bed(3,Clip("Pavement rain",96000,p=>{
                shower=.56f*shower+.44f*Noise();
                return (.29f*shower+.04f*Noise())*Mathf.Clamp01(120*Mathf.Min(p,1-p));
            }));
            SetSound(!diagnostic&&PlayerPrefs.GetInt(SoundKey,0)!=0);
            ambience.clip=surf;ambience.loop=true;ambience.volume=.08f;ambience.Play();
        }
        void SetSound(bool enabled)
        {
            quiet=!enabled;
            foreach(var bed in streetBeds)if(bed)bed.mute=quiet;
            ambience.mute=feedback.mute=music.mute=quiet;
        }
        void ToggleSound()
        {
            SetSound(quiet);
            if(diagnostic)return;
            PlayerPrefs.SetInt(SoundKey,quiet?0:1);
            PlayerPrefs.Save();
        }
        void UpdateSound(){MixStreets();ambience.volume=(.047f+.085f*Mathf.InverseLerp(670,60,distance))*levels[0]/100;music.volume=.55f*levels[3]/100;}
        void PlayBuild(){if(!quiet)feedback.PlayOneShot(build,.42f*levels[1]/100);}
        void Click(){if(!quiet)feedback.PlayOneShot(click,.38f*levels[2]/100);}
        void DisposeSound(){foreach(var bed in streetBeds)if(bed){Destroy(bed.clip);Destroy(bed);}StopTrack();Destroy(surf);Destroy(build);Destroy(click);}
    }
}
