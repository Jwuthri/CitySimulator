using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool assistantOpen,assistantLoaded;
        int provider;
        string[] models;
        readonly string[] sessionKeys=new string[SearchProvider.Labels.Length];
        string customBase,assistantStatus;
        CancellationTokenSource translationCancel;
        Task<string> translation;
        GUIStyle assistantField;
        Rect AssistantTab=>R(382,136,58,44);
        Rect AssistantBox=>R(22,196,418,306);

        void OpenAssistant(){
            if(!assistantLoaded){
                provider=Mathf.Clamp(PlayerPrefs.GetInt("Search.Provider"),0,SearchProvider.Labels.Length-1);
                models=(string[])SearchProvider.Defaults.Clone();
                for(int i=0;i<models.Length;i++)models[i]=PlayerPrefs.GetString("Search.Model."+i,models[i]);
                customBase=PlayerPrefs.GetString("Search.Base","http://localhost:1234/v1");
                assistantLoaded=true;
            }
            assistantOpen=typing=focusSearch=true;
        }

        void StopTranslation(){
            translationCancel?.Cancel();
            translationCancel?.Dispose();
            translationCancel=null;translation=null;assistantStatus=null;
        }

        void CloseAssistant(){
            StopTranslation();assistantOpen=false;
        }

        void AskProvider(){
            if(translation!=null)return;
            if(string.IsNullOrWhiteSpace(searchText)){assistantStatus="Type your question in the search bar first.";return;}
            var backend=(SearchBackend)provider;
            if(backend==SearchBackend.Compatible){
                try{SearchProvider.Endpoint(backend,customBase);}
                catch(InvalidDataException e){assistantStatus=e.Message;return;}
                PlayerPrefs.SetString("Search.Base",customBase.Trim());
            }
            PlayerPrefs.SetInt("Search.Provider",provider);
            PlayerPrefs.SetString("Search.Model."+provider,models[provider]);
            PlayerPrefs.Save();
            translationCancel=new CancellationTokenSource(TimeSpan.FromSeconds(60));
            translation=SearchProvider.Translate(backend,models[provider],(sessionKeys[provider]??"").Trim(),customBase,searchText,translationCancel.Token);
        }

        void PollTranslation(){
            if(translation==null||!translation.IsCompleted)return;
            try{
                string expression=translation.GetAwaiter().GetResult();
                CloseAssistant();
                searchText=expression;query=new CityQuery(expression);highlight=0;focusSearch=typing=true;
                RefreshSearch(true);
            }catch(Exception ex){
                bool timeout=translationCancel?.IsCancellationRequested==true;
                StopTranslation();
                assistantStatus=timeout?"Timed out. Check the provider and retry.":
                    ex is InvalidDataException?ex.Message:"Cannot reach provider. Check setup and retry.";
            }
        }

        string AssistantInput(float y,string caption,string value,bool secret=false){
            var r=R(134,y,290,31);
            Fill(r,Soft,7);Txt(R(38,y,94,31),caption,13,Muted,true);
            if(assistantField==null){
                assistantField=new GUIStyle(searchStyle){fontSize=14,padding=new RectOffset(8,8,0,0)};
            }
            GUI.SetNextControlName("ai-"+provider+caption);
            return secret?GUI.PasswordField(r,value??"","•"[0],512,assistantField):GUI.TextField(r,value,256,assistantField);
        }

        void SelectProvider(int index){
            provider=index;assistantStatus=null;GUI.FocusControl(null);
        }

        void DrawAssistant(){
            Card(AssistantBox,13);
            Txt(R(38,203,345,25),"Translate with "+SearchProvider.Labels[provider],16,White,true);
            if(Sym(R(400,201,28,28),24,"Close AI search")){CloseAssistant();focusSearch=true;return;}
            bool busy=translation!=null;
            var previous=GUI.enabled;
            GUI.enabled=!busy;
            for(int i=0;i<SearchProvider.Labels.Length;i++){
                int col=i<4?i:i-4;
                float width=i<4?98:131;
                if(Button(R(36+col*width,i<4?236:272,width-5,31),SearchProvider.Labels[i],provider==i)&&!busy){
                    SelectProvider(i);
                }
            }
            var backend=(SearchBackend)provider;
            if(backend>=SearchBackend.Codex){
                Txt(R(38,315,378,29),"Uses the CLI’s current login and default model.",14,White);
                Txt(R(38,345,378,29),"Sign in from Terminal. No key needed here.",14,Muted);
            }else{
                models[provider]=AssistantInput(311,"Model",models[provider]);
                if(backend==SearchBackend.Compatible){
                    string next=AssistantInput(347,"Base URL",customBase);
                    if(next!=customBase){customBase=next;sessionKeys[provider]="";}
                }
                if(backend==SearchBackend.Ollama){
                    Txt(R(38,350,378,26),"Use a model from ollama list on localhost:11434.",14,Muted);
                }else{
                    sessionKeys[provider]=AssistantInput(backend==SearchBackend.Compatible?383:347,"API key",sessionKeys[provider],true);
                    if(backend!=SearchBackend.Compatible){
                        string env=SearchProvider.Keys[provider];
                        bool entered=!string.IsNullOrWhiteSpace(sessionKeys[provider]);
                        bool found=!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(env));
                        string hint=entered?"Key entered for this session only":found?"Using "+env:"Paste a session key or set "+env;
                        Txt(R(38,381,390,29),hint,13,entered||found?Mint:Muted);
                    }
                }
            }
            GUI.enabled=previous;
            Txt(R(38,418,388,25),busy?"Translating…":assistantStatus??"Sends your question and filter instructions. Fees may apply.",13,assistantStatus!=null&&!busy?Gold:Muted);
            if(Button(R(38,453,176,34),busy?"Cancel":"Local search")){CloseAssistant();focusSearch=true;return;}
            if(!busy&&PrimaryButton(R(223,453,201,34),"Translate"))AskProvider();
        }
    }
}
