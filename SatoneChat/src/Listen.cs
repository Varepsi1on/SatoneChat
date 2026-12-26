using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using Process=System.Diagnostics.Process;
using StartInfo=System.Diagnostics.ProcessStartInfo;

namespace SatoneChat {
    public sealed partial class Panel {
        // Each call gets its own pipe and queue. A late result cannot enter a later call.
        sealed class Listener:IDisposable {
            readonly Process child;
            readonly Queue<string> events=new Queue<string>();
            public Listener(string path) {
                string args="-I -u -X utf8 listen.py";
                child=Process.Start(new StartInfo{
                    FileName=Path.Combine(path,"runtime","Scripts","python.exe"),
                    WorkingDirectory=path,Arguments=args,UseShellExecute=false,CreateNoWindow=true,
                    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
                });
                try {
                    child.ErrorDataReceived+=(o,e)=>{};
                    child.BeginErrorReadLine();
                    var output=child.StandardOutput;
                    ThreadPool.QueueUserWorkItem(_=>{
                        try {
                            string line;
                            while((line=output.ReadLine())!=null){
                                lock(events)events.Enqueue(line.Trim());
                            }
                        }catch{}
                        finally{lock(events)events.Enqueue("EXIT");}
                    });
                }catch{Dispose();throw;}
            }
            public void Write(string line){
                child.StandardInput.WriteLine(line);
                child.StandardInput.Flush();
            }
            public string Read(){lock(events)return events.Count==0?null:events.Dequeue();}
            public void Dispose(){
                try{child.StandardInput.Close();}catch{}
                try{child.Dispose();}catch{}
            }
        }

        Image micIcon;
        Sprite micShape,stopShape;
        Listener listener;
        bool Calling=>listener!=null;
        bool callConsent,loaded;
        int sequence,activeTurn;
        float confirmCallUntil,resumeAfter,pingAt,callTimeout;
        string micPhase;
        Bulbul.RoomGameManager callRoom;
        const string Consent="文字自动发给 DeepSeek 并计费，再点麦克风开始";
        void ToggleCall(){
            if(Calling){EndCall("语音通话已结束");return;}
            if(!chat.gameObject.activeInHierarchy || busy)return;
            if(string.IsNullOrEmpty(state.key)){Settings(true);return;}
            if(!File.Exists(Path.Combine(voicePath,"asr","runtime","Scripts","python.exe")) ||
                !File.Exists(Path.Combine(voicePath,"asr","model","model.bin"))){VoiceSetup();return;}
            if(Input.compositionString.Length>0){prompt.text="请先完成输入法选字";return;}
            if(field.isFocused)field.DeactivateInputField();
            if(DraftPresent()){WarnDraft();return;}
            float now=Time.realtimeSinceStartup;
            if(!callConsent && (now>=confirmCallUntil || prompt.text!=Consent)){
                prompt.text=Consent;lastNotice=Time.unscaledTime;
                confirmCallUntil=now+5;
                return;
            }
            callConsent=true;
            Layer(0);
            prompt.text="";
            try{
                listener=new Listener(Path.Combine(voicePath,"asr"));
                loaded=false;
                activeTurn=0;
                resumeAfter=now;
                callTimeout=now+45;
                micPhase="正在准备语音……";
                micIcon.sprite=stopShape;
                micIcon.color=C("#FFB39F");
                CallStatus();
            }catch{EndCall("无法启动语音识别，请检查本地语音组件");}
        }
        void EndCall(string note=null){
            confirmCallUntil=0;
            if(prompt && prompt.text==Consent)prompt.text="";
            var old=listener;
            listener=null;
            activeTurn=0;
            old?.Dispose();
            if(micIcon && field){
                micIcon.sprite=micShape;
                micIcon.color=C("#FFFDF5");
                CallStatus();
            }
            if(note!=null && prompt){prompt.text=note;lastNotice=Time.unscaledTime;}
        }
        void OnApplicationFocus(bool focused){if(!focused)EndCall();}
        void OnApplicationPause(bool paused){if(paused)EndCall();}

        void CallStatus(){
            var ph=(Text)field.placeholder;
            if(!Calling){
                ph.text=busy?"正在等聪音回话……":waitingForGame?"等游戏台词说完……":"和聪音说点什么……";
                ph.color=C(Mute);
                return;
            }
            string status=busy?"正在等聪音回话……":translation!=null?"正在补译日语……":
                waitingForGame?"等游戏台词说完……":pendingAudio!=null?"聪音准备开口……":
                Speaking?"聪音在说话 · 点字幕可打断":micPhase;
            if(ph.text!=status){
                ph.text=status;
                ph.color=C(status=="正在听……" || status=="你在说话……"?"#C8F5E4":Green);
            }
        }
        bool RoomInputAllowed(){
            if(!callRoom)callRoom=UnityEngine.Object.FindObjectOfType<Bulbul.RoomGameManager>();
            return callRoom && callRoom.CurrentMainState==Bulbul.RoomGameManager.MainState.Idle;
        }
        bool RoomIsQuiet(){
            try{return RoomInputAllowed() && RoomActor.QuietRoom(callRoom) && !NativeVoicePlaying();}
            catch(Exception e){ReactionIssue(e);return false;}
        }
        void PollCall(){
            if(!Calling)return;
            try{
                if(!Application.isFocused){EndCall();return;}
                if(!chat.gameObject.activeInHierarchy || field.isFocused ||
                   Input.compositionString.Length>0 || DraftPresent()){
                    EndCall();return;
                }
                float now=Time.realtimeSinceStartup;
                bool pause=busy || Speaking || history.gameObject.activeSelf || toolsBar.gameObject.activeSelf || !RoomIsQuiet();
                if(pause){
                    if(activeTurn!=0){
                        activeTurn=0;
                        listener.Write("PAUSE");
                    }
                    micPhase="通话中 · 暂停收音";
                    resumeAfter=now+.45f;
                }
                string line;
                while(Calling && (line=listener.Read())!=null){
                    if(line=="EXIT"){EndCall("语音识别已退出，请重新开启通话");return;}
                    if(line=="READY"){loaded=true;continue;}
                    string[] parts=line.Split(' ');
                    if(activeTurn==0 || parts.Length<2 || !int.TryParse(parts[1],out var id) || id!=activeTurn)continue;
                    switch(parts[0]){
                        case "LIVE":micPhase="正在听……";callTimeout=now+120;break;
                        case "SPEECH":
                            micPhase="你在说话……";callTimeout=now+30;
                            React("listen",4f);
                            break;
                        case "DECODE":micPhase="正在识别……";callTimeout=now+20;break;
                        case "EMPTY":
                            activeTurn=0;prompt.text="没听清，再说一次吧";lastNotice=Time.unscaledTime;break;
                        case "LONG":EndCall("这句超过 24 秒，未发送。请分成短句再说");return;
                        case "DEVICE":EndCall("无法收音，请检查 Windows 默认麦克风和桌面应用权限");return;
                        case "TEXT":
                            activeTurn=0;
                            string text=Encoding.UTF8.GetString(Convert.FromBase64String(parts[2])).Trim();
                            if(text.Length==0 || text.Length>field.characterLimit){EndCall("识别结果异常，未发送");return;}
                            field.text=text;
                            Send(false);
                            if(!busy)EndCall();
                            return;
                        default:EndCall("识别中断，已停止通话");return;
                    }
                }
                if((!loaded || activeTurn!=0) && now>callTimeout){
                    EndCall(micPhase=="正在听……"?"两分钟没有说话，已结束通话":"语音识别超时，请重新开启通话");
                    return;
                }
                if(loaded && !pause && activeTurn==0 && now>=resumeAfter){
                    activeTurn=++sequence;
                    listener.Write("GO "+activeTurn);
                    micPhase="正在连接麦克风……";
                    callTimeout=now+15;
                    pingAt=now+.65f;
                }else if(activeTurn!=0 && now>=pingAt){
                    listener.Write("PING");pingAt=now+.65f;
                }
                CallStatus();
            }catch{EndCall("语音通话中断，请检查本地语音组件");}
        }
    }
}
