using System;
using System.Text;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using U=UnityEngine.Object;

namespace SatoneChat {
    public sealed partial class Panel {
        // Only inspect the timer phase. Unknown versions keep the chat independent.
        static string Timer() {
            try {
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
                var ty=Type.GetType("Bulbul.PomodoroTimerUI, Assembly-CSharp");
                if(ty==null)return "";
                var ui=U.FindObjectOfType(ty);
                if(!ui)return "";
                var svc=ty.GetField("_pomodoroService",flags)?.GetValue(ui);
                if(svc==null)return "";
                string value=svc.GetType().GetField("_mainState",flags)?.GetValue(svc)?.ToString();
                if(value=="Work")return "番茄钟专注中，简短些。";
                if(value=="Rest" || value=="Break")return "番茄钟休息中。";
                if(value=="Pause")return "番茄钟已暂停。";
            } catch {}
            return "";
        }
        float nextCheck, lastLead=-1000;
        string previousTimer="";
        const string DraftNotice="请先发送或移走草稿";
        // Check the whole draft. Never strip joiners or selectors from visible text/emoji.
        static bool HasDraft(string value) {
            for(int i=0;i<value.Length;i++){
                char c=value[i];
                if(char.IsWhiteSpace(c) || char.IsControl(c) ||
                   char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format ||
                   (c>='\uFE00' && c<='\uFE0F') || c=='\u2800' || c=='\u3164' ||
                   c=='\u115F' || c=='\u1160' || c=='\uFFA0' || c=='\u034F')continue;
                return true;
            }
            return false;
        }
        bool DraftPresent() {
            if(HasDraft(field.text))return true;
            // A nonempty InputField hides the placeholder, including live mic status.
            if(field.text.Length!=0)field.text="";
            if(prompt.text==DraftNotice)prompt.text="";
            return false;
        }
        void WarnDraft(){prompt.text=DraftNotice;lastNotice=Time.unscaledTime;}
        void WatchBreak() {
            if(Calling || !state.onBreak || !chat.gameObject.activeInHierarchy || state.key.Length==0){
                previousTimer="";return;
            }
            float now=Time.realtimeSinceStartup;
            if(now<nextCheck)return;
            nextCheck=now+2;
            string timer=Timer();
            bool start=previousTimer.StartsWith("番茄钟专注") && timer=="番茄钟休息中。";
            previousTimer=timer;
            if(start && !busy && !field.isFocused && Input.compositionString.Length==0 &&
               !HasDraft(field.text) && now-lastLead>180 && Application.isFocused) {
                lastLead=now;
                Send(true);
            }
        }
        RoomReader reader;
        RoomChanges roomChanges=new RoomChanges();
        RoomFrame sentFrame;
        float nextRoomCheck;
        void ResetRoom(){
            if(reader!=null || roomChanges.latest!=null)roomChanges=new RoomChanges();
            reader=null;sentFrame=null;nextRoomCheck=0;
        }
        RoomFrame Snapshot(bool sending){
            try{
                if(reader==null || !reader.Loaded)reader=new RoomReader();
                if(!reader.Loaded || (!sending && (reader.Editing || !RoomInputAllowed())))return null;
                return reader.Read(sending);
            } catch{return null;}
        }
        bool CanStartScene(){
            return state.onScene && !string.IsNullOrEmpty(state.key) && !busy && !Calling && !Speaking &&
                chat.gameObject.activeInHierarchy && !history.gameObject.activeSelf && !toolsBar.gameObject.activeSelf &&
                !field.isFocused && !HasDraft(field.text) && Input.compositionString.Length==0 &&
                Application.isFocused && RoomIsQuiet() && !Timer().StartsWith("番茄钟专注");
        }
        void WatchRoom(){
            bool watching=chat.gameObject.activeInHierarchy && Application.isFocused && !Calling;
            // Take one baseline even when the chat starts folded. Never queue hidden edits.
            if(!watching)roomChanges.Pause();
            if((!watching || !state.onScene) && roomChanges.latest!=null)return;
            float now=Time.realtimeSinceStartup;
            if(now<nextRoomCheck)return;
            nextRoomCheck=now+1.25f;
            var frame=Snapshot(false);
            if(frame==null)return;
            roomChanges.Observe(frame,now,watching && state.onScene && !busy);
            if(roomChanges.Ready(now,lastLead) && CanStartScene()){
                var live=Snapshot(true);
                if(live==null)return;
                roomChanges.Observe(live,now,true);
                if(!roomChanges.Ready(now,lastLead))return;
                lastLead=now;
                Send(true,live);
            }
        }
        void Send(bool lead,RoomFrame scene=null) {
            if(busy || !chat.gameObject.activeInHierarchy) return;
            if(string.IsNullOrEmpty(state.key)){Settings(true);return;}
            bool draft=DraftPresent();
            if(!lead && !draft)return;
            if(lead && draft){WarnDraft();return;}
            string text=field.text.Trim();
            if(text.Contains(state.key) || System.Text.RegularExpressions.Regex.IsMatch(text,@"sk-[a-zA-Z0-9_\-]{15,}")){
                prompt.text="请勿把密钥发到聊天里";return;
            }
            bool sceneLead=scene!=null;
            sentFrame=scene??Snapshot(true);
            if(sentFrame!=null)roomChanges.latest=sentFrame;
            string context=sentFrame==null?"":roomChanges.Context(sceneLead);
            roomChanges.Pause();
            Silence();
            Layer(0);
            pending=lead?"":text;
            if(!lead)React("listen",2.6f);
            busy=true;submit.text="取消";field.text="";field.interactable=false;
            prompt.text="正在等聪音回话……";Refresh();
            StartCoroutine(Ask(context,sceneLead));
        }
        void Cancel() {
            if(request!=null) request.Abort();
            StopAllCoroutines();
            Finish(null,"已取消");
        }
        void Finish(string reply,string note,string ja=null,string cue=null) {
            if(reply!=null && sentFrame!=null)roomChanges.shared=sentFrame;
            sentFrame=null;
            request?.Dispose();request=null;
            busy=false;field.interactable=true;submit.text="发送";
            if(reply==null) {EndCall();field.text=pending;StopReaction();}
            else {
                cue=Expression.Choose(cue,pending,reply);
                state.Add(pending,reply,ja,cue);
                React(cue,Mathf.Clamp(reply.Length*.09f,2.1f,5.5f));
                if(state.autoVoice && ja==null) note="本次只有中文字幕";
                if(!Save()) note="本轮未能保存到本机";
            }
            pending=null;prompt.text=note;
            Refresh();
            if(reply!=null && state.autoVoice && Room()) {
                if(ja!=null) Speak(ja);
                else StartCoroutine(Translate(state.log[state.log.Count-1]));
            }
        }
        UnityWebRequest Post(string body) {
            string url="https://api.deepseek.com/chat/completions";
            var post=new UnityWebRequest(url,"POST",new DownloadHandlerBuffer(),new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)));
            post.timeout=65;post.redirectLimit=0;
            post.SetRequestHeader("Authorization","Bearer "+state.key);
            post.SetRequestHeader("Content-Type","application/json; charset=utf-8");
            return post;
        }
        IEnumerator Ask(string context,bool sceneLead) {
            UnityWebRequestAsyncOperation op;
            try {
                request=Post(Core.Body(state,persona,pending,Timer(),DateTime.Now,context,sceneLead,Calling));
                op=request.SendWebRequest();
            } catch {Finish(null,"请求失败，请检查设置");yield break;}
            yield return op;
            if(request.result!=UnityWebRequest.Result.Success) {Finish(null,Core.Error(request.responseCode));yield break;}
            string reply=Core.Parse(request.downloadHandler.text,out var ja,out var issue,out var cue);
            if(reply==null)UnityEngine.Debug.LogWarning("[SatoneChat] "+issue+" HTTP "+request.responseCode);
            Finish(reply,reply==null?issue:"点她的气泡可重听",ja,cue);
        }
        void OnDestroy(){
            EndCall();
            StopReaction();
            CloseVoice();
            request?.Abort();request?.Dispose();request=null;
        }
    }
}
