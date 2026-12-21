using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SatoneChat {
    public sealed partial class Panel {
        RectTransform toolsBar,history,dialogue,dock,notice;
        Text caption,hoverText;
        RectTransform tooltip;
        readonly RectTransform[] controls=new RectTransform[4];
        int hovered=-1;
        float hoverAt;
        CanvasGroup subtitleAlpha,tabAlpha;
        Sprite wash,pill;
        Image sendIcon;
        ScrollRect subtitles;
        float lastCaption,lastNotice,layoutCheck,offset;
        float tabUntil;
        string priorPrompt="",currentJa;
        RectTransform music;
        readonly Vector3[] corners=new Vector3[4];

        // A dark, feathered band like the ordinary RoomScene dialogue.
        Sprite Texture(int w,int h,Func<float,float,float> opacity,int border=0) {
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
                tex.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(opacity(i+.5f,j+.5f))));
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,Vector4.one*border);
        }
        static float Stroke(Vector2 p,float x,float y,float u,float v,float width=2.05f){
            var d=new Vector2(u-x,v-y);var a=p-new Vector2(x,y);
            return width+.5f-(a-d*Mathf.Clamp01(Vector2.Dot(a,d)/Mathf.Max(.01f,d.sqrMagnitude))).magnitude;
        }
        Sprite Symbol(string kind){
            return Texture(64,64,(x,y)=>{
                var p=new Vector2(x,y);
                float d=(p-new Vector2(32,32)).magnitude;
                if(kind=="history") {
                    float ring=(x<20 && y>35 && y<48)?0:2.5f-Mathf.Abs(d-22);
                    return Mathf.Max(ring,Stroke(p,9,52,9,40),Stroke(p,9,40,21,40),
                        Stroke(p,32,44,32,31),Stroke(p,32,31,41,25));
                }
                if(kind=="send")
                    return Mathf.Max(Stroke(p,7,32,56,32,2.5f),Stroke(p,37,51,56,32,2.5f),Stroke(p,37,13,56,32,2.5f));
                if(kind=="menu")return Mathf.Max(4.5f-d,Stroke(p,13,32,13,32,4),Stroke(p,51,32,51,32,4));
                if(kind=="stop")return Mathf.Min(16.5f-Mathf.Abs(x-32),16.5f-Mathf.Abs(y-32));
                float capsule=2.55f-Mathf.Abs((p-new Vector2(32,Mathf.Clamp(y,33,48))).magnitude-9);
                float arc=y<=32?2.55f-Mathf.Abs(d-18):0;
                return Mathf.Max(capsule,arc,Stroke(p,14,32,14,35),Stroke(p,50,32,50,35),
                    Stroke(p,32,14,32,6),Stroke(p,24,6,40,6));
            });
        }
        Image Icon(Transform parent,string kind,float x,float y,float size) {
            var r=Box(parent,kind,x,y,size,size,"#FFFDF5");
            var im=r.GetComponent<Image>();im.type=Image.Type.Simple;im.sprite=Symbol(kind);im.raycastTarget=false;
            return im;
        }
        Text Control(Transform parent,string kind,float x,float width,Action fn) {
            var t=ButtonAt(parent,"",x,5,width,44,fn,"#FFFFFF01");
            var r=(RectTransform)t.transform.parent;
            controls[kind=="history"?0:kind=="menu"?1:kind=="mic"?2:3]=r;
            var im=r.GetComponent<Image>();im.sprite=pill;im.color=Color.white;
            var b=r.GetComponent<Button>();
            var colors=b.colors;
            colors.normalColor=C("#FFFFFF00");colors.highlightedColor=C("#FFFFFF24");
            colors.pressedColor=C("#FFFFFF42");colors.selectedColor=colors.normalColor;
            colors.fadeDuration=.12f;b.colors=colors;
            var icon=Icon(r,kind,(width-24)/2,10,24);
            if(kind=="send")sendIcon=icon;
            if(kind=="mic"){micIcon=icon;micShape=icon.sprite;stopShape=Symbol("stop");}
            return t;
        }
        RectTransform Band(Transform parent,string name,float width,float height,string color){
            var r=Box(parent,name,0,0,width,height,color);
            var im=r.GetComponent<Image>();im.sprite=wash;im.type=Image.Type.Simple;im.raycastTarget=false;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,0);
            return r;
        }
        void BuildDock(){
            tabUntil=Time.unscaledTime+8;
            wash=Texture(256,48,(x,y)=>Mathf.SmoothStep(0,1,Mathf.Min(x,256-x)/36f)*
                Mathf.SmoothStep(0,1,Mathf.Min(y,48-y)/7f));
            pill=Texture(64,64,(x,y)=>32f-new Vector2(x-32,y-32).magnitude,31);
            var opener=ButtonAt(transform,"聊聊   F8",0,0,104,34,()=>Open(true),"#12141F92","#FFFEFA");
            tab=(RectTransform)opener.transform.parent;tab.GetComponent<Image>().sprite=pill;
            tab.anchorMin=tab.anchorMax=tab.pivot=new Vector2(.5f,0);
            tabAlpha=tab.gameObject.AddComponent<CanvasGroup>();tabAlpha.alpha=.66f;

            panel=Box(transform,"Conversation",0,0,0,0);
            panel.anchorMax=Vector2.one;panel.anchorMin=Vector2.zero;
            panel.offsetMin=panel.offsetMax=Vector2.zero;
            chat=Box(panel,"Dialogue",0,0,808,0);
            chat.anchorMin=chat.anchorMax=chat.pivot=new Vector2(.5f,0);
            offset=130;
            chat.anchoredPosition=tab.anchoredPosition=Vector2.up*offset;
            dialogue=Band(chat,"Subtitle",808,64,"#10121CAD");
            dialogue.anchoredPosition=Vector2.up*64;
            subtitleAlpha=dialogue.gameObject.AddComponent<CanvasGroup>();
            var window=Box(dialogue,"Subtitle viewport",74,11,660,42,"#FFFFFF01");
            window.gameObject.AddComponent<RectMask2D>();
            subtitles=window.gameObject.AddComponent<ScrollRect>();
            subtitles.viewport=window;subtitles.horizontal=false;subtitles.scrollSensitivity=26;
            subtitles.movementType=ScrollRect.MovementType.Clamped;
            var body=Box(window,"Spoken line",0,0,660,42,"#FFFFFF01");
            var replay=body.gameObject.AddComponent<Button>();
            replay.targetGraphic=body.GetComponent<Image>();
            replay.navigation=new Navigation{mode=Navigation.Mode.None};
            replay.onClick.AddListener(()=>{
                if(Speaking)Silence();
                else if(!String.IsNullOrEmpty(currentJa))Speak(currentJa);
                else if(!busy)Layer(1);
            });
            subtitles.content=body;
            caption=Label(body,"",0,0,660,42,24,Ink,TextAnchor.MiddleCenter);
            caption.lineSpacing=1.09f;
            var shade=caption.gameObject.AddComponent<Shadow>();
            shade.effectColor=C("#00000094");shade.effectDistance=new Vector2(0,-1.2f);

            dock=Box(chat,"Composer",74,-54,660,54,"#161B27BC");
            dock.GetComponent<Image>().sprite=pill;
            var glint=Box(dock,"Highlight",27,0,606,1,"#FFFFFF4F").GetComponent<Image>();
            glint.type=Image.Type.Simple;glint.sprite=wash;glint.raycastTarget=false;
            Control(dock,"history",7,44,()=>Layer(history.gameObject.activeSelf?0:1));
            Control(dock,"menu",52,44,()=>Layer(toolsBar.gameObject.activeSelf?0:2));
            Box(dock,"Separator",102,17,1,20,"#FFFFFF4D").GetComponent<Image>().raycastTarget=false;
            field=InputAt(dock,"和聪音说点什么……",108,3,444,48,false);
            field.onEndEdit.AddListener(s=>{
                if(!field.wasCanceled && Input.compositionString.Length==0 &&
                   (Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))) Send(false);
            });
            field.onValueChanged.AddListener(s=>{
                if(!busy && toolsBar.gameObject.activeSelf)Layer(0);
                if(prompt && prompt.text==DraftNotice && !HasDraft(s))prompt.text="";
            });
            Box(dock,"Separator",557,17,1,20,"#FFFFFF4D").GetComponent<Image>().raycastTarget=false;
            Control(dock,"mic",564,42,ToggleCall);
            submit=Control(dock,"send",609,44,()=>{if(busy)Cancel();else Send(false);});
            submit.fontSize=14;

            history=Box(chat,"Log",74,-444,660,380,"#171B26D6");
            Label(history,"通话记录",22,4,345,36,17,Green);
            ButtonAt(history,"返回",574,6,72,30,()=>Layer(0));
            var mask=Box(history,"Window",10,42,640,328,"#FFFFFF01");
            mask.gameObject.AddComponent<RectMask2D>();
            scroll=mask.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=32;scroll.viewport=mask;
            feed=Box(mask,"History",0,0,640,328);scroll.content=feed;
            toolsBar=Box(chat,"Controls",98,-114,612,48,"#171B26DA");
            VoiceControls();
            ButtonAt(toolsBar,"听她说",214,6,92,36,()=>Send(true));
            gestureSwitch=ButtonAt(toolsBar,state.gestures?"动作开":"动作关",312,6,92,36,ToggleGestures);
            ButtonAt(toolsBar,"设置",410,6,92,36,()=>Settings(true));
            ButtonAt(toolsBar,"收起",508,6,94,36,()=>Open(false));
            notice=Band(chat,"Status",492,38,"#12151FDB");
            prompt=Label(notice,"",34,0,424,38,15,Ink,TextAnchor.MiddleCenter);
            tooltip=Box(chat,"Tip",0,0,120,30,"#121722DF");
            tooltip.GetComponent<Image>().raycastTarget=false;
            hoverText=Label(tooltip,"",0,0,120,30,14,Ink,TextAnchor.MiddleCenter);
            tooltip.gameObject.SetActive(false);
            notice.gameObject.SetActive(false);
            Layer(0);
        }
        void Layer(int mode){
            history.gameObject.SetActive(mode==1);
            toolsBar.gameObject.SetActive(mode==2);
            dialogue.gameObject.SetActive(mode==0 && caption.text.Length>0);
            if(mode==1){scroll.StopMovement();scroll.verticalNormalizedPosition=0;}
        }
        void RefreshDialogue(){
            var rows=state.Here();
            var last=rows.Count==0?null:rows[rows.Count-1];
            currentJa=busy?null:last?.ja;
            string line=busy?(String.IsNullOrEmpty(pending)?"……":pending):last?.reply??"";
            caption.text=line;
            caption.fontSize=busy?20:24;
            float height=Mathf.Max(40,Mathf.Ceil(caption.preferredHeight)+6);
            float visible=Mathf.Min(148,height);
            caption.rectTransform.sizeDelta=subtitles.content.sizeDelta=new Vector2(660,height);
            subtitles.viewport.sizeDelta=new Vector2(660,visible);
            dialogue.sizeDelta=new Vector2(808,visible+22);
            subtitles.StopMovement();subtitles.content.anchoredPosition=Vector2.zero;
            dialogue.gameObject.SetActive(line.Length!=0 && !history.gameObject.activeSelf && !toolsBar.gameObject.activeSelf);
            sendIcon.enabled=!busy;
            submit.text=busy?"取消":"";
            CallStatus();
            lastCaption=Time.unscaledTime;
            subtitleAlpha.alpha=0;
        }
        void Hover(){
            int over=-1;
            for(int i=0;i<controls.Length;i++)
                if(RectTransformUtility.RectangleContainsScreenPoint(controls[i],Input.mousePosition)){over=i;break;}
            if(over!=hovered){hovered=over;hoverAt=Time.unscaledTime;}
            bool visible=over>=0 && Time.unscaledTime-hoverAt>.38f;
            tooltip.gameObject.SetActive(visible);
            if(!visible)return;
            hoverText.text=over==0?"通话记录":over==1?"语音与设置":over==2?(Calling?"结束语音通话":"语音通话") :busy?"取消发送":"发送  ↵";
            float center=controls[over].anchoredPosition.x+controls[over].sizeDelta.x/2;
            tooltip.anchoredPosition=new Vector2(center+14,-86);
        }
        void UpdateDock(){
            // The PC music player lives at bottom centre, with a different scale from this canvas.
            if(Time.unscaledTime>=layoutCheck){
                layoutCheck=Time.unscaledTime+.5f;
                if(!music)music=GameObject.Find("UI_FacilityMusic")?.transform as RectTransform;
                offset=Mathf.Max(28,sh*.145f/canvas.scaleFactor);
                if(music && music.gameObject.activeInHierarchy){
                    music.GetWorldCorners(corners);
                    var original=music.GetComponentInParent<Canvas>();
                    if(original && original.rootCanvas.renderMode==RenderMode.ScreenSpaceOverlay){
                        float musicTop=corners[1].y/canvas.scaleFactor;
                        if(musicTop>0 && musicTop<sh*.23f/canvas.scaleFactor)offset=Mathf.Max(offset,musicTop+20);
                    }
                }
                offset=Mathf.Min(offset,sh/canvas.scaleFactor-492);
                chat.anchoredPosition=tab.anchoredPosition=Vector2.up*offset;
            }
            if(!panel.gameObject.activeSelf){
                var pointer=Input.mousePosition;
                bool near=Mathf.Abs(pointer.x-sw*.5f)<300*canvas.scaleFactor && pointer.y<sh*.30f;
                float alpha=RectTransformUtility.RectangleContainsScreenPoint(tab,pointer)?1:
                    near||Time.unscaledTime<tabUntil?.66f:0;
                tabAlpha.alpha=Mathf.MoveTowards(tabAlpha.alpha,alpha,4*Time.unscaledDeltaTime);
                tabAlpha.blocksRaycasts=tabAlpha.alpha>.05f;
                return;
            }
            subtitleAlpha.alpha=Mathf.SmoothStep(0,1,(Time.unscaledTime-lastCaption)/.19f);
            if(!chat.gameObject.activeInHierarchy)return;
            Hover();
            if(priorPrompt!=prompt.text){
                priorPrompt=prompt.text;
                lastNotice=Time.unscaledTime;
            }
            bool hint=!busy && priorPrompt.Length>0 && !priorPrompt.Contains("回车发送") &&
                !priorPrompt.Contains("气泡可重听") && priorPrompt!="正在等聪音回话……" &&
                (confirmTranslation!=null || translation!=null || Time.unscaledTime-lastNotice<5);
            notice.gameObject.SetActive(hint);
            float top=history.gameObject.activeSelf?444:toolsBar.gameObject.activeSelf?114:
                dialogue.gameObject.activeSelf?64+dialogue.sizeDelta.y:54;
            notice.anchoredPosition=Vector2.up*(top+4);
        }
    }
}

