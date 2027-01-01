using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        const string SoundKey="Audio.Enabled";
        AudioSource ambience, feedback;
        AudioClip surf,build,click,quayOpen;
        // Reusable, camera-relative beds. No source per vehicle or resident.
        const int BedCount=7;
        readonly AudioSource[] streetBeds=new AudioSource[BedCount];
        readonly float[] gains=new float[BedCount],pans=new float[BedCount];
        float nextMix;
        void AddSound(int channel,Vector3 offset,Vector3 right,float gain){
            gains[channel]+=gain;
            pans[channel]+=gain*Mathf.Clamp(Vector3.Dot(right,offset)/Mathf.Sqrt(64+offset.sqrMagnitude),-.86f,.86f);
        }
        void MixStreets(){
            if(quiet)return;
            if(Time.unscaledTime>=nextMix){
                nextMix=Time.unscaledTime+.12f;
                for(int i=0;i<BedCount;i++)gains[i]=pans[i]=0;
                if(traffic!=null&&cam&&cam.cullingMask!=0&&distance<245){
                    var visible=traffic.Street;
                    var eye=cam.transform.position;
                    var right=cam.transform.right;
                    for(int j=0;j<visible.Count;j++){
                        ref var person=ref visible.Items[j];
                        int channel=person.Kind==StreetKind.Driver||onFoot&&person.Kind==StreetKind.Bus?0:
                            person.Activity==StreetActivity.Construction&&person.GardenStop?1:
                            person.Activity==StreetActivity.Eating||person.Activity==StreetActivity.Serving||
                            person.Activity==StreetActivity.Clearing?2:
                            person.Activity==StreetActivity.Conversation||person.Activity==StreetActivity.Ordering||
                            person.Activity==StreetActivity.TakingOrder||person.Activity==StreetActivity.Checkout?4:-1;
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
                        if(channel==4)weight*=Mathf.Clamp01(1-d2/1024)*.54f;
                        AddSound(channel,delta,right,weight);
                    }
                    gains[3]=Mathf.Max(0,traffic.Rain-traffic.Snow)*Mathf.InverseLerp(245,45,distance);
                    // In Live Paris the loaded city is a checkpoint, not the
                    // neighbourhood under the spectator camera.
                    if(!LiveViewer&&sim!=null){
                        int x=Mathf.RoundToInt(eye.x/Grid.Size),z=Mathf.RoundToInt(eye.z/Grid.Size);
                        float birds=Mathf.Clamp01(Mathf.Min(clock-5,21-clock))*
                            (1-Mathf.Clamp01(traffic.Rain+traffic.Snow));
                        if(birds>0)for(int u=x-3;u<=x+3;u++)for(int v=z-3;v<=z+3;v++){
                            if(Grid.At(tiles,u,v)!=Kind.Park)continue;
                            var delta=Grid.Pos(u,v)-eye;
                            AddSound(5,delta,right,.48f*birds*Mathf.Clamp01(1-delta.sqrMagnitude/2704));
                        }
                        if(metro!=null&&Pace!=0){
                            var trains=metro.RollingStock;
                            for(int j=0;j<trains.Count;j++){
                                ref var coach=ref trains.Items[j];
                                var delta=coach.Position-eye;
                                if(delta.sqrMagnitude>10000)continue;
                                float near=Mathf.Clamp01(1-delta.sqrMagnitude/10000);
                                AddSound(6,delta,right,.47f*near*near*(1-Mathf.Clamp01(coach.DoorFraction)));
                            }
                        }
                    }
                }
            }
            float blend=1-Mathf.Exp(-5*Time.unscaledDeltaTime);
            for(int i=0;i<BedCount;i++){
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
            quayOpen=Clip("Opening day",15840,p=>{
                float hit=Mathf.Exp(-36*p)+.6f*Mathf.Exp(-55*Mathf.Abs(p-.19f));
                return .55f*hit*Mathf.Sin(324*p-89*p*p)+.35f*Noise()*hit+
                    .13f*Noise()*Mathf.Sin(Mathf.PI*p)*Mathf.Sin(41*p);
            });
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
            // Overlapping breath and vowel resonances with independent
            // envelopes. No spoken words or per-actor sources.
            float hush=0;
            Bed(4,Clip("Conversation",144000,p=>{
                hush=.74f*hush+.26f*Noise();
                float t=p*6;
                float Voice(float start,float rate,float pitch){
                    float a=(t-start)*rate;
                    if(a<0||a>=1)return 0;
                    float amp=Mathf.Sin(a*Mathf.PI)*(.55f+.45f*Mathf.Sin(a*27+2*Mathf.Sin(a*13)));
                    float phase=t*pitch+1.7f*Mathf.Sin(a*15);
                    return amp*(.18f*hush+.072f*Mathf.Sin(phase)+.045f*Mathf.Sin(3*phase)+.027f*Mathf.Sin(7*phase));
                }
                return Voice(.11f,.47f,783)+Voice(1.89f,.73f,1115)+Voice(3.06f,.49f,809)+Voice(4.44f,.69f,1202);
            }));
            float breeze=0;
            Bed(5,Clip("Park canopy",192000,p=>{
                float t=8*p;
                float Chirp(float start,float duration,float frequency){
                    float a=(t-start)/duration;
                    if(a<0||a>=1)return 0;
                    float env=Mathf.Sin(Mathf.PI*a);
                    return env*env*.092f*Mathf.Sin(frequency*duration*(a+.17f*a*a)+6*Mathf.Sin(8*a));
                }
                breeze=.89f*breeze+.11f*Noise();
                return .21f*breeze*Mathf.Sin(p*Mathf.PI)+Chirp(.64f,.14f,12450)+Chirp(.85f,.096f,14300)+
                    Chirp(3.28f,.17f,10900)+Chirp(5.88f,.19f,12900)+Chirp(6.13f,.12f,12100);
            }));
            float rail=0;
            Bed(6,Clip("Rail joints",96000,p=>{
                rail=.936f*rail+.064f*Noise();
                float t=Mathf.Repeat(7*p,1);
                float joint=Mathf.Exp(-23*t)+Mathf.Exp(-21*Mathf.Abs(t-.26f));
                return (.62f*rail+joint*(.2f*Noise()+.23f*Mathf.Sin(239*t)))*Mathf.Clamp01(180*Mathf.Min(p,1-p));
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
        void DisposeSound(){foreach(var bed in streetBeds)if(bed){Destroy(bed.clip);Destroy(bed);}StopTrack();Destroy(surf);Destroy(build);Destroy(click);Destroy(quayOpen);}
    }
}
