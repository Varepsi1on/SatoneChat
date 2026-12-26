using System;
using System.Collections;
using System.IO;
using System.Text;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using U=UnityEngine.Object;

namespace SatoneChat {
    public sealed partial class Panel:MonoBehaviour {
        static Panel instance;
        public static void Boot() {
            if(instance) return;
            var root=new GameObject("SatoneChat",typeof(RectTransform));
            U.DontDestroyOnLoad(root);
            instance=root.AddComponent<Panel>();
        }
        const int W=428,H=600;
        const string Paper="#1D202BEF",Ink="#FFFCF6",Mute="#E6E5E1CF",Green="#FFF2D8",Pale="#FFFFFF25",Warm="#FFFFFF16";
        Font face;
        Sprite shape;
        Canvas canvas;
        RectTransform panel,tab,chat,options,feed;
        Text prompt,info,model,phase,clear,submit,lead,sceneButton;
        InputField field,secret;
        ScrollRect scroll;
        State state;
        int pendingStage;
        bool pendingPro,pendingBreak,pendingScene,confirm,busy,broken;
        string path,persona,pending;
        UnityWebRequest request;
        int sw,sh;
        bool Room() {
            return SceneManager.GetSceneByName("RoomScene").isLoaded;
        }
        void Start() {
            try {
                path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SatoneChat","session.bin");
                persona=File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath),"SatoneChat","聪音.txt"));
                try { state=Vault.Read(path); } catch {state=new State(); broken=true;}
                Build();
                Resize();
                canvas.enabled=Room();
                UnityEngine.Debug.Log("[SatoneChat] ready");
            } catch(Exception e) {
                UnityEngine.Debug.LogError("[SatoneChat] initialization: "+e.GetType().Name);
                enabled=false;
            }
        }
        void Resize() {
            sw=Screen.width;sh=Screen.height;
            canvas.scaleFactor=Mathf.Max(.1f,Mathf.Min(sw/840f,sh/(H+36f),Mathf.Max(.84f,sh/900f)));
        }
        void Update() {
            UpdateReaction();
            bool room=Room();
            canvas.enabled=room;
            if(!room) {
                ResetRoom();
                StopReaction();
                if(engine!=null) CloseVoice();
                if(panel.gameObject.activeSelf) Open(false);
                return;
            }
            if(sw!=Screen.width || sh!=Screen.height) Resize();
            if(Input.GetKeyDown(KeyCode.F8)) Open(!panel.gameObject.activeSelf);
            UpdateDock();
            if(!EnterPressed() && !Input.GetKeyDown(KeyCode.Escape)){WatchBreak();WatchRoom();}
            if(!panel.gameObject.activeSelf) return;
            if(Input.GetKeyDown(KeyCode.Escape) && Input.compositionString.Length==0) {
                if(options.gameObject.activeSelf) Settings(false);
                else if(toolsBar.gameObject.activeSelf || history.gameObject.activeSelf) Layer(0);
                else Open(false);
            }
        }
        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex,out var col);return col; }
        Sprite Rounded() {
            var tex=new Texture2D(32,32,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;
            for(int x=0;x<32;x++) for(int y=0;y<32;y++) {
                float dx=Mathf.Max(0,Mathf.Abs(x-15.5f)-3.5f),dy=Mathf.Max(0,Mathf.Abs(y-15.5f)-3.5f);
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(12.5f-Mathf.Sqrt(dx*dx+dy*dy))));
            }
            tex.Apply();
            return Sprite.Create(tex,new Rect(0,0,32,32),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(13,13,13,13));
        }
        RectTransform Box(Transform parent,string name,float x,float y,float w,float h,string fill=null) {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            if(fill!=null) {
                var im=r.gameObject.AddComponent<Image>();
                im.color=C(fill);im.sprite=shape;im.type=Image.Type.Sliced;
            }
            return r;
        }
        Text Label(Transform parent,string s,float x,float y,float w,float h,int size=16,string color=Ink,TextAnchor align=TextAnchor.MiddleLeft) {
            var t=Box(parent,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            t.font=face;t.fontSize=size;t.color=C(color);t.supportRichText=false;
            t.raycastTarget=false;t.alignment=align;t.text=s;
            return t;
        }
        Text ButtonAt(Transform p,string s,float x,float y,float w,float h,Action fn,string fill=Warm,string color=Ink) {
            var r=Box(p,"Button",x,y,w,h,fill);
            var b=r.gameObject.AddComponent<Button>();
            b.targetGraphic=r.GetComponent<Image>();
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            b.onClick.AddListener(()=>fn());
            return Label(r,s,1,0,w-2,h,15,color,TextAnchor.MiddleCenter);
        }
        InputField InputAt(Transform p,string hint,int x,int y,int w,int h,bool key) {
            var r=Box(p,"Input",x,y,w,h,key?"#00000040":"#00000001");
            var text=Label(r,"",12,4,w-24,h-8,key?16:18);
            var ph=Label(r,hint,12,4,w-24,h-8,key?15:17,Mute);
            var f=r.gameObject.AddComponent<InputField>();
            f.targetGraphic=r.GetComponent<Image>();
            f.textComponent=text;f.placeholder=ph;
            if(key) f.contentType=InputField.ContentType.Password;
            else f.lineType=InputField.LineType.MultiLineSubmit;
            f.characterLimit=key?256:600;
            f.caretColor=C(Green);f.selectionColor=C("#8DBEBB80");
            f.navigation=new Navigation{mode=Navigation.Mode.None};
            return f;
        }
        void Build() {
            face=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","Arial"},18);
            if(!face) face=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            shape=Rounded();
            canvas=gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32700;
            gameObject.AddComponent<GraphicRaycaster>();
            BuildDock();
            options=Box(panel,"Options",0,0,W,H,Paper);
            options.anchorMin=options.anchorMax=options.pivot=new Vector2(.5f,.5f);
            Label(options,"通话设置",20,10,300,38,21,Green);
            ButtonAt(options,"关闭",344,12,64,32,()=>Settings(false));
            var settingsBody=Box(options,"Preferences",0,58,W,542);
            Label(settingsBody,"DeepSeek  API Key",20,8,384,26,16,Green);
            secret=InputAt(settingsBody,"粘贴密钥",18,43,392,46,true);
            Label(settingsBody,"只在本机填写，由 Windows 当前用户加密保存。",20,95,392,26,14,Mute);
            Label(settingsBody,"模型",20,136,105,40);
            model=ButtonAt(settingsBody,"",145,136,265,40,()=>{pendingPro=!pendingPro;ShowChoice();},Pale,Green);
            Label(settingsBody,"故事进度",20,190,115,40);
            phase=ButtonAt(settingsBody,"",145,190,265,40,()=>{pendingStage=(pendingStage+1)%Core.Names.Length;ShowChoice();},Pale,Green);
            Label(settingsBody,"休息时主动聊",20,244,120,40);
            lead=ButtonAt(settingsBody,"",145,244,265,40,()=>{pendingBreak=!pendingBreak;ShowChoice();},Pale,Green);
            Label(settingsBody,"换景时主动聊",20,289,120,36);
            sceneButton=ButtonAt(settingsBody,"",145,289,265,36,()=>{pendingScene=!pendingScene;ShowChoice();},Pale,Green);
            Label(settingsBody,"聊天保存在本机。人设、房间状态、时间、计时和部分历史随消息发给 DeepSeek，按用量计费。",20,328,388,43,13);
            info=Label(settingsBody,"",20,371,388,48,14,"#FFBEAB");
            clear=ButtonAt(settingsBody,"清空当前进度聊天",18,422,194,38,Clear,Warm,"#FFBEAB");
            ButtonAt(settingsBody,"移除密钥",224,422,186,38,()=>{secret.text="";state.key="";info.text=Save()?"已移除密钥":"无法写入本机";});
            ButtonAt(settingsBody,"返回",18,477,128,44,()=>Settings(false));
            ButtonAt(settingsBody,"保存并返回",156,477,254,44,SaveSettings,"#F0EBDF","#2B2930");
            options.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
        }
        void Open(bool on) {
            if(!on){EndCall();roomChanges.Pause();}
            panel.gameObject.SetActive(on); tab.gameObject.SetActive(!on);
            if(on) {
                Settings(!busy && string.IsNullOrEmpty(state.key));
                if(state.autoVoice)try{StartVoice();}catch{VoiceError();}
            }
            else {secret.text="";Layer(0);tabUntil=Time.unscaledTime+2;}
        }
        void Settings(bool show) {
            if(busy && show) {prompt.text="请等回复，或先点取消";return;}
            if(show){EndCall();roomChanges.Pause();}
            options.gameObject.SetActive(show);chat.gameObject.SetActive(!show);
            Layer(0);
            pendingPro=state.pro;pendingStage=state.stage;pendingBreak=state.onBreak;pendingScene=state.onScene;confirm=false;
            secret.text="";
            ((Text)secret.placeholder).text=state.key.Length>0?"已保存，留空不更改":"粘贴 DeepSeek 密钥";
            ShowChoice();
            info.text=broken?"无法读取加密文件。请备份后移走 session.bin 再重启。":"";
            if(!show) {
                if(!busy)prompt.text=state.key.Length==0?"请先在设置中填写密钥":Core.Names[state.stage]+" · 回车发送";
                Refresh();
            }
        }
        void ShowChoice(){
            model.text=pendingPro?"DeepSeek V4 Pro  ›":"DeepSeek Flash  ›";
            phase.text=Core.Names[pendingStage]+"  ›";
            lead.text=pendingBreak?"开启 · 番茄钟转休息时":"关闭";
            sceneButton.text=pendingScene?"开启 · 仅空闲时，会计费":"关闭";
            confirm=false;clear.text="清空当前进度聊天";
        }
        bool Save(){
            if(broken) return false;
            try {Vault.Write(path,state);return true;} catch {return false;}
        }
        void SaveSettings() {
            string key=secret.text.Trim();
            if(key.Length>0 && (!key.StartsWith("sk-") || key.Length<12 || System.Text.RegularExpressions.Regex.IsMatch(key,@"[^\x21-\x7e]"))) {
                info.text="请检查密钥是否完整，不要包含空格。";return;
            }
            if(key.Length>0) state.key=key;
            if(state.stage!=pendingStage){Silence();StopReaction();field.text="";ResetRoom();}
            state.onScene=pendingScene;
            state.pro=pendingPro;state.stage=pendingStage;state.onBreak=pendingBreak;
            bool saved=Save();
            Settings(false);
            if(!saved)prompt.text="未能保存，仅本次有效";
        }
        void Clear() {
            if(!confirm) {clear.text="确定清空「"+Core.Names[pendingStage]+"」？";confirm=true;return;}
            Silence();
            StopReaction();
            state.log.RemoveAll(t=>t.stage==pendingStage);
            info.text=Save()?"已清空所选进度的聊天":"无法保存，请检查文件权限";
            ShowChoice();
        }
        float Bubble(float y,string msg,bool mine,string ja=null) {
            var r=Box(feed,"Message",0,y,556,40,mine?"#F5E3C023":"#FFFFFF10");
            if(!String.IsNullOrEmpty(ja)){
                var b=r.gameObject.AddComponent<Button>();
                b.navigation=new Navigation{mode=Navigation.Mode.None};
                b.targetGraphic=r.GetComponent<Image>();
                b.onClick.AddListener(()=>Speak(ja));
            }
            var t=Label(r,msg,14,9,528,24,17,Ink,TextAnchor.UpperLeft);
            float w=Mathf.Clamp(Mathf.Ceil(t.preferredWidth)+7,36,528);
            t.rectTransform.sizeDelta=new Vector2(w,25);
            float h=Mathf.Ceil(t.preferredHeight)+5;
            t.rectTransform.sizeDelta=new Vector2(w,h);
            r.sizeDelta=new Vector2(w+28,h+19);
            r.anchoredPosition=new Vector2(mine?604-w:8,-y);
            return y+h+30;
        }
        void Refresh() {
            foreach(Transform r in feed){r.gameObject.SetActive(false);Destroy(r.gameObject);}
            RefreshDialogue();
            float y=6;
            var here=state.Here();
            if(here.Count==0 && !busy) {
                Label(feed,"和聪音聊聊",8,124,624,40,21,Green,TextAnchor.MiddleCenter);
                Label(feed,"说说手边的事，或点「听她说」让她先开口。\nAI 对话独立于原剧情。",8,169,624,64,15,Mute,TextAnchor.MiddleCenter);
            }
            string date="";
            for(int i=Math.Max(0,here.Count-20);i<here.Count;i++) {
                var t=here[i];
                if(date!=t.when.Substring(0,10)) {
                    date=t.when.Substring(0,10);
                    Label(feed,date,0,y,640,28,13,Mute,TextAnchor.MiddleCenter);y+=32;
                }
                if(t.user.Length>0)y=Bubble(y,t.user,true);
                y=Bubble(y,t.reply,false,t.ja);
            }
            if(busy) {
                if(pending.Length>0)y=Bubble(y,pending,true);
                y=Bubble(y,"……",false);
            }
            feed.sizeDelta=new Vector2(640,Mathf.Max(328,y));
            scroll.StopMovement();feed.anchoredPosition=new Vector2(0,Mathf.Max(0,y-328));
        }
    }
}


