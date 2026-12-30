using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] channels={"Harbor ambience","Construction","Interface","Local player"};
        readonly int[] levels=new int[4];
        readonly List<string> tracks=new();
        AudioSource music;
        UnityWebRequest loadingTrack;
        string trackError;
        int track;
        bool trackPaused;
        void ReadLevels(){
            for(int i=0;i<levels.Length;i++)levels[i]=Clamp(SettingValue("Level."+i,i==3?50:100),0,100);
        }
        void ChangeLevel(int index,int value){
            levels[index]=Clamp(value,0,100);
            StoreSetting("Level."+index,levels[index]);FlushSettings();
            UpdateSound();
            if(index==1)PlayBuild();
        }
        static AudioType FormatOf(string path)=>Path.GetExtension(path).ToLowerInvariant() switch{
            ".wav"=>AudioType.WAV,".ogg"=>AudioType.OGGVORBIS,".mp3"=>AudioType.MPEG,_=>AudioType.UNKNOWN
        };
        void FindTracks(string testFolder=null){
            var previous=tracks.Count>0?tracks[track]:null;
            tracks.Clear();
            string folder=diagnostic&&testFolder!=null?testFolder:Path.Combine(SaveFolder,"Music");
            try{
                if(Directory.Exists(folder))foreach(string file in Directory.EnumerateFiles(folder)){
                    if(FormatOf(file)==AudioType.UNKNOWN)continue;
                    var info=new FileInfo(file);
                    if(info.Length>0&&info.Length<=100*1024*1024&&(info.Attributes&FileAttributes.ReparsePoint)==0)tracks.Add(file);
                    if(tracks.Count>=128)break;
                }
            }catch(IOException){tracks.Clear();}catch(UnauthorizedAccessException){tracks.Clear();}
            tracks.Sort(StringComparer.OrdinalIgnoreCase);
            track=tracks.IndexOf(previous);
            if(track<0){StopTrack();track=0;}
        }
        void StopTrack(){
            if(loadingTrack!=null){loadingTrack.Abort();loadingTrack=null;}
            if(music){
                music.Stop();
                if(music.clip){var old=music.clip;music.clip=null;Destroy(old);}
            }
            trackPaused=false;trackError=null;
        }
        IEnumerator ReadTrack(string path){
            // Paths come only from the flat, local Music directory. No URLs,
            // playlists, remote streams or automatic playback on discovery.
            var uri=new Uri(Path.GetFullPath(path));
            if(!uri.IsFile||uri.IsUnc)yield break;
            using var request=UnityWebRequestMultimedia.GetAudioClip(uri.AbsoluteUri,FormatOf(path));
            loadingTrack=request;
            yield return request.SendWebRequest();
            if(loadingTrack!=request)yield break;
            loadingTrack=null;
            AudioClip audio=null;
            if(request.result==UnityWebRequest.Result.Success)audio=DownloadHandlerAudioClip.GetContent(request);
            if(!audio||audio.loadState==AudioDataLoadState.Failed){
                if(audio)Destroy(audio);
                trackError="Cannot play this file. Try another recording.";yield break;
            }
            music.clip=audio;music.loop=true;music.Play();
        }
        void ToggleTrack(){
            if(tracks.Count==0||loadingTrack!=null)return;
            if(!music.clip){StartCoroutine(ReadTrack(tracks[track]));return;}
            trackPaused=!trackPaused;
            if(trackPaused)music.Pause();else music.UnPause();
        }
        void SelectTrack(int step){
            bool play=music.isPlaying||loadingTrack!=null;
            StopTrack();track=(track+step+tracks.Count)%tracks.Count;
            if(play)ToggleTrack();
        }
        void MixerSheet(float x,float y){
            Txt(R(x,y,390,42),"Sound levels",18,White,true);
            if(Button(R(x+516,y,195,38),quiet?"Sound off":"Sound on",!quiet))ToggleSound();
            int count=tracks.Count==0?3:4;
            for(int i=0;i<count;i++){
                float top=y+74+i*64;
                Txt(R(x,top,196,39),channels[i],15,White,true);
                if(Button(R(x+206,top,43,39),"−"))ChangeLevel(i,levels[i]-5);
                for(int j=0;j<20;j++)Fill(R(x+256+j*15,top+10,12,19),j*5<levels[i]?(quiet?Muted:Mint):Line,4);
                var bar=R(x+255,top,304,39);
                if(Action(bar))ChangeLevel(i,5*RoundToInt(20*(mouseUI.x-bar.x)/bar.width));
                if(Button(R(x+569,top,43,39),"+"))ChangeLevel(i,levels[i]+5);
                Txt(R(x+623,top,84,39),levels[i]+"%",16,Pearl,true,2);
            }
            if(tracks.Count>0){
                Fill(R(x,y+350,712,145),Recess,13);
                Txt(R(x+20,y+361,666,29),Path.GetFileNameWithoutExtension(tracks[track]),17,White,true);
                Txt(R(x+20,y+392,668,24),trackError??(loadingTrack!=null?"Opening recording…":
                    $"{track+1} of {tracks.Count}    ·    Repeats until stopped"+(quiet?"    ·    Sound is off":"")),14,trackError==null?Muted:Rose);
                if(Button(R(x+16,y+438,128,40),"Previous"))SelectTrack(-1);
                if(PrimaryButton(R(x+157,y+438,186,40),loadingTrack!=null?"Opening…":trackPaused?"Resume":music.clip?"Pause":"Play"))ToggleTrack();
                if(Button(R(x+357,y+438,134,40),"Stop"))StopTrack();
                if(Button(R(x+506,y+438,147,40),"Next"))SelectTrack(1);
            }else{
                Fill(R(x,y+293,712,1),Line);
                Txt(R(x,y+323,704,32),"Local recordings",16,White,true);
                Txt(R(x,y+364,700,30),"Add your own MP3, OGG or WAV files in Music beside your saves.",15,Muted);
                Txt(R(x,y+392,700,30),"Reopen Audio to see playback controls. Nothing plays automatically.",15,Muted);
            }
            if(PrimaryButton(R(x+548,y+540,164,39),"Done"))BackToSettings();
        }
    }
}
