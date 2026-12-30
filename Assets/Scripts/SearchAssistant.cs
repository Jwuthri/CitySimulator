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

        // Search and talks share one set of models, keys and addresses.
        void LoadProviders(){
            if(!assistantLoaded){
                provider=Mathf.Clamp(PlayerPrefs.GetInt("Search.Provider"),0,SearchProvider.Labels.Length-1);
                models=(string[])SearchProvider.Defaults.Clone();
                for(int i=0;i<models.Length;i++)models[i]=PlayerPrefs.GetString("Search.Model."+i,models[i]);
                // The default before Claude Haiku 5.5. Any other saved model is the player's choice.
                if(models[(int)SearchBackend.Claude]=="claude-haiku-4-5")models[(int)SearchBackend.Claude]=SearchProvider.Defaults[(int)SearchBackend.Claude];
                customBase=PlayerPrefs.GetString("Search.Base","http://localhost:1234/v1");
                assistantLoaded=true;
            }
        }
        void OpenAssistant(){
            LoadProviders();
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

        GUIStyle FieldStyle()=>new GUIStyle{font=normal,fontSize=14,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,richText=false,
            padding=new RectOffset(8,8,0,0),normal={textColor=White},focused={textColor=White}};
        string AssistantInput(int which,float x,float y,float width,string caption,string value,bool secret=false){
            var r=R(x+96,y,width-96,31);
            Fill(r,Soft,7);Txt(R(x,y,94,31),caption,13,Muted,true);
            assistantField??=FieldStyle();
            GUI.SetNextControlName("ai-"+which+caption);
            return secret?GUI.PasswordField(r,value??"","•"[0],512,assistantField):GUI.TextField(r,value,256,assistantField);
        }

        // Model, address and key of one provider, or how to sign in to its CLI.
        void ProviderFields(int which,float x,float y,float width){
            var backend=(SearchBackend)which;
            if(backend>=SearchBackend.Codex){
                Txt(R(x,y+4,width-8,29),"Uses the CLI’s current login and default model.",14,White);
                Txt(R(x,y+34,width-8,29),"Sign in from Terminal. No key needed here.",14,Muted);
                return;
            }
            models[which]=AssistantInput(which,x,y,width,"Model",models[which]);
            if(backend==SearchBackend.Ollama){
                Txt(R(x,y+39,width-8,26),"Use a model from ollama list on localhost:11434.",14,Muted);return;
            }
            if(backend==SearchBackend.Compatible){
                string next=AssistantInput(which,x,y+36,width,"Base URL",customBase);
                if(next!=customBase){customBase=next;sessionKeys[which]="";}
                sessionKeys[which]=AssistantInput(which,x,y+72,width,"API key",sessionKeys[which],true);return;
            }
            sessionKeys[which]=AssistantInput(which,x,y+36,width,"API key",sessionKeys[which],true);
            string env=SearchProvider.Keys[which];
            bool entered=!string.IsNullOrWhiteSpace(sessionKeys[which]);
            bool found=!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(env));
            Txt(R(x,y+70,width,29),entered?"Key entered for this session only":found?"Using "+env:"Paste a session key or set "+env,13,entered||found?Mint:Muted);
        }

        void SelectProvider(int index){
            provider=index;assistantStatus=null;GUI.FocusControl(null);
        }

        void DrawAssistant(){
            Card(AssistantBox,13);
            Txt(R(38,203,345,25),"Search with "+SearchProvider.Labels[provider],16,White,true);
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
            ProviderFields(provider,38,311,386);
            GUI.enabled=previous;
            Txt(R(38,418,388,25),busy?"Searching…":assistantStatus??"Sends your question and filter instructions. Fees may apply.",13,assistantStatus!=null&&!busy?Gold:Muted);
            if(Button(R(38,453,176,34),busy?"Cancel":"Local search")){CloseAssistant();focusSearch=true;return;}
            if(!busy&&PrimaryButton(R(223,453,201,34),"Search"))AskProvider();
        }
    }
}
