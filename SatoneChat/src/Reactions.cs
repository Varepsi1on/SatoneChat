using System;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Bulbul;
using DG.Tweening;
using ActionState=HeroineAI.ActionStateType;

namespace SatoneChat {
    internal static class Expression {
        // Values in the room controller's Facial layer. Never accept numeric animation IDs from chat.
        internal static int Face(string cue) {
            switch(cue){
                case "nod":return 2;
                case "smile":return 10;
                case "joy":return 5;
                case "shy":return 14;
                case "think":return 8;
                case "ask":return 7;
                case "surprise":return 6;
                case "care":return 15;
                case "no":return 1;
                case "wink":return 9;
                case "calm":return 1;
                default:return 0;
            }
        }
        internal static string Choose(string cue,string user,string reply){
            user=user??"";
            if(!Regex.IsMatch(user,"不要|别|不许") && !Regex.IsMatch(reply,"不想|不行|才不|拒绝|下次吧")){
                if(Regex.IsMatch(user,"眨(一眨|一下|个|眨)?眼"))return "wink";
                if(Regex.IsMatch(user,"点(一点|一下|个|点)?头"))return "nod";
                if(Regex.IsMatch(user,"摇(一摇|一下|个|摇)?头"))return "no";
                if(Regex.IsMatch(user,"歪(一歪|一下|个|歪)?头"))return "ask";
                if(Regex.IsMatch(user,"笑一个|笑一笑|对我笑"))return "smile";
            }
            if(Regex.IsMatch(user,"好难过|很难过|伤心|失恋|好累|撑不住|好痛|去世|好孤独|想哭|很焦虑|很痛苦|好害怕") &&
                !Regex.IsMatch(reply,"恭喜|太好了"))return "care";
            if(Face(cue)!=0)return cue;
            if(Regex.IsMatch(reply,"辛苦|别勉强|不用勉强|难受|心疼|没关系|慢慢来|别着急|好好休息"))return "care";
            if(Regex.IsMatch(reply,"害羞|不好意思|脸红|夸我|被你这么|别这么看"))return "shy";
            if(Regex.IsMatch(reply,"太棒|恭喜|好开心|太好了|做到了|成功啦|真厉害"))return "joy";
            if(Regex.IsMatch(reply,"没想到|吓了一跳|真的假的|居然|^咦[？！…]"))return "surprise";
            if(Regex.IsMatch(reply,"开玩笑|逗你的|嘿嘿|秘密哦"))return "wink";
            if(Regex.IsMatch(reply,"我想想|想一想|唔|怎么说呢|也许|说不定|拿不准|琢磨"))return "think";
            if(Regex.IsMatch(reply,"我不同意|不太同意|才没有|我可没|才不是|我不这么想"))return "no";
            if(Regex.IsMatch(reply,"[？?]"))return "ask";
            if(Regex.IsMatch(reply,"^嗯|好呀|好啊|可以呀|说好了|没错|我也是|同意|当然"))return "nod";
            if(Regex.IsMatch(reply,"你好|回来|晚安|早安|谢谢|哈哈|喜欢|见到你|一起吧"))return "smile";
            return "calm";
        }
        static float Beat(float t,float start,float duration){
            float x=Mathf.Clamp01((t-start)/duration);
            float s=Mathf.Sin(x*Mathf.PI);
            return s*s;
        }
        // Angles in degrees, in the character's current facing frame. All curves end at zero.
        internal static Vector3 Pose(string cue,float t){
            float tilt=Beat(t,.08f,2.5f);
            switch(cue){
                case "nod":return new Vector3(7*Beat(t,.15f,.52f)+3.3f*Beat(t,.68f,.46f),0,0);
                case "joy":return new Vector3(-3*Beat(t,.04f,.55f)+6*Beat(t,.5f,.53f),0,3*tilt);
                case "surprise":return new Vector3(-6*Beat(t,0,.74f),0,0);
                case "shy":return new Vector3(6*tilt,-7*tilt,3*tilt);
                case "no":return new Vector3(0,7*Beat(t,0,1.45f)*Mathf.Sin(t*8.5f),0);
                case "think":return new Vector3(-2*tilt,5*tilt,-6*tilt);
                case "ask":return new Vector3(0,0,7*tilt);
                case "care":return new Vector3(4*Beat(t,.12f,1.1f),0,-3*tilt);
                case "wink":return new Vector3(2*Beat(t,.1f,.63f),0,5*Beat(t,.03f,1.1f));
                case "smile":return new Vector3(3*Beat(t,.2f,.8f),0,3*tilt);
                default:return Vector3.zero;
            }
        }
        internal static bool Voiced(float[] data,int start){
            int end=Math.Min(data.Length,start+960);
            if(start<0 || start>=end)return false;
            float power=0;
            for(int i=start;i<end;i+=4)power+=data[i]*data[i];
            return power>(end-start)*.25f*.012f*.012f;
        }
    }

    // Only use overlays. The original action state machine and all desk/prop animations keep running.
    internal sealed class RoomActor {
        static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly FieldInfo AnimatorField=typeof(HeroineService).GetField("_animator",Hidden);
        static readonly FieldInfo LookId=typeof(HeroineLookDirectionService).GetField("lookRequestId",Hidden);
        static readonly FieldInfo ServiceField=typeof(RoomGameManager).GetField("_heroineService",Hidden);
        internal static bool QuietRoom(RoomGameManager room){
            if(!room || room.CurrentMainState!=RoomGameManager.MainState.Idle)return false;
            var heroine=ServiceField?.GetValue(room) as HeroineService;
            return heroine && heroine.isActiveAndEnabled && heroine.IsFinishedVoice;
        }
        readonly RoomGameManager room;
        readonly HeroineService hero;
        readonly HeroineLookDirectionService eyes;
        readonly Animator animator;
        readonly Transform head;
        readonly ActionState pose;
        long? look;
        bool mouth;
        int face;
        Quaternion original,applied;
        bool rotated;
        static readonly int Facial=Animator.StringToHash("Facial"),Talk=Animator.StringToHash("Enable_Talk");
        internal static RoomActor Find(){
            var manager=UnityEngine.Object.FindObjectOfType<RoomGameManager>();
            if(!manager || manager.CurrentMainState!=RoomGameManager.MainState.Idle)return null;
            var service=ServiceField?.GetValue(manager) as HeroineService;
            if(!service || !service.isActiveAndEnabled)return null;
            var rig=AnimatorField?.GetValue(service) as Animator;
            if(!rig || !rig.isInitialized || !rig.runtimeAnimatorController)return null;
            var actor=new RoomActor(manager,service,rig);
            if(!actor.Available() || rig.GetBool(Talk) || rig.GetInteger(Facial)!=0)return null;
            return actor;
        }
        internal RoomActor(RoomGameManager manager,HeroineService service,Animator rig){
            room=manager;hero=service;animator=rig;
            if(hero)eyes=hero.LookDirectionService;
            if(room)pose=hero.GetCurrentAIState();
            if(rig.isHuman)head=rig.GetBoneTransform(HumanBodyBones.Head);
        }
        internal static bool Seated(ActionState state){
            switch(state){
                case ActionState.WorkPC:case ActionState.WorkBook:case ActionState.WorkReport:
                case ActionState.BreakForward:case ActionState.BreakListenMusic:
                case ActionState.BreakMovie:case ActionState.BreakReadBook:
                case ActionState.BedBreakReadBook:case ActionState.BedBreakStuffedToy:
                case ActionState.BedWorkLaptop:case ActionState.SittingStairsWorkLaptop:
                case ActionState.SittingStairsBreakReadBook:case ActionState.StairsWork:
                case ActionState.StairsBreak:return true;
                default:return false;
            }
        }
        internal bool Available(){
            if(!room || !hero || !animator || !animator.isActiveAndEnabled || !animator.isInitialized ||
               room.CurrentMainState!=RoomGameManager.MainState.Idle || !hero.IsFinishedVoice ||
               hero.GetCurrentAIState()!=pose || !Seated(pose) || hero.IsSleeping() || hero.IsMovingLocation() ||
               hero.IsPlayingPomodoroAction() || hero.IsPlayingClickReactionAnimation() || !hero.IsPossibleTalk()) return false;
            int clip=(int)hero.GetCurrentAnimationType();
            if(clip==203 || clip==256 || clip==304)return false; // sipping while working
            if(look.HasValue && (!eyes || (long)LookId.GetValue(eyes)!=look.Value))return false;
            return animator.GetInteger(Facial)==face && animator.GetBool(Talk)==mouth;
        }
        internal void Attend(float weight){
            if(!eyes || LookId==null || (!look.HasValue && !eyes.IsLookInitDirection()))return;
            hero.ChangeLookScaleByManual(weight,.48f,Ease.InOutSine,0f);
            look=(long)LookId.GetValue(eyes);
        }
        internal void SetFace(int value){
            if(face==value)return;
            if(value==0)hero.InitHeroineFacial();
            else hero.ChangeHeroineFacialAnimation(value);
            face=value;
        }
        internal void SetMouth(bool open){
            if(mouth==open)return;
            animator.SetBool(Talk,open);mouth=open;
        }
        internal void Gesture(Vector3 angles){
            if(!head || angles.sqrMagnitude<.0001f)return;
            var frame=eyes && eyes.HeadTransform ? eyes.HeadTransform:head;
            Quaternion basis=frame.rotation;
            original=head.localRotation;
            head.rotation=basis*Quaternion.Euler(angles)*Quaternion.Inverse(basis)*head.rotation;
            applied=head.localRotation;rotated=true;
        }
        internal void Restore(){
            if(rotated && head && head.localRotation.Equals(applied))head.localRotation=original;
            rotated=false;
        }
        internal void Release(){
            Restore();
            if(!hero || !animator || !animator.isInitialized)return;
            if(mouth && hero.IsFinishedVoice && animator.GetBool(Talk))SetMouth(false);
            if(face!=0 && animator.GetInteger(Facial)==face && hero.IsFinishedVoice &&
                (!look.HasValue || !eyes || (long)LookId.GetValue(eyes)==look.Value))hero.InitHeroineFacial();
            if(look.HasValue && eyes && (long)LookId.GetValue(eyes)==look.Value)hero.LookInitSlowly(look);
        }
    }

    public sealed partial class Panel {
        RoomActor actor;
        Text gestureSwitch;
        float started,until,voiceHold,strength;
        float[] speech;
        string expression;
        bool warned;
        void ToggleGestures(){
            state.gestures=!state.gestures;
            gestureSwitch.text=state.gestures?"动作开":"动作关";
            if(!state.gestures)StopReaction();
            if(!Save())prompt.text="动作设置仅本次有效";
        }
        void ReactionIssue(Exception e){
            if(warned)return;
            warned=true;
            UnityEngine.Debug.LogWarning("[SatoneChat] reaction unavailable: "+e.GetType().Name);
        }
        void React(string cue,float duration){
            if(!state.gestures || !Room())return;
            try{
                if(actor!=null && !actor.Available())StopReaction();
                if(actor==null)actor=RoomActor.Find();
                if(actor==null)return;
                bool focus=Timer().StartsWith("番茄钟专注");
                strength=focus ? .5f : 1f;
                if(cue=="listen" && expression!=null && until>Time.unscaledTime)return;
                started=Time.unscaledTime;
                until=started+duration;
                expression=cue;
                actor.Attend((cue=="listen" ? .65f : cue=="think" ? .74f : .96f)*strength);
                if(cue!="listen")actor.SetFace(Expression.Face(cue));
            }catch(Exception e){ReactionIssue(e);StopReaction();}
        }
        void OnSpokenLine(string line,float[] pcm){
            if(!state.gestures)return;
            var t=state.log.FindLast(x=>x.stage==state.stage && x.ja==line);
            string cue=t?.cue??Expression.Choose(null,t?.user,t?.reply??"");
            if(actor==null || expression!=cue)React(cue,2f);
            if(actor==null)return;
            speech=pcm;voiceHold=0;
            until=Time.unscaledTime+(pcm.Length-speaker.timeSamples)/24000f+.45f;
        }
        void VoiceEnded(){
            if(speech==null)return;
            speech=null;
            until=Time.unscaledTime+.32f;
        }
        void UpdateReaction(){
            if(actor==null)return;
            try{
                actor.Restore();
                float now=Time.unscaledTime;
                if(!Room() || !state.gestures || now>=until || !actor.Available()){StopReaction();return;}
                float t=now-started;
                if((expression=="wink" && t>.63f)||(expression=="surprise" && t>.95f)||
                   (expression=="joy" && t>1.8f))actor.SetFace(2);
                if(speech!=null && speaker && speaker.isPlaying && Expression.Voiced(speech,speaker.timeSamples))
                    voiceHold=now+.10f;
                actor.SetMouth(speech!=null && now<voiceHold);
            }catch(Exception e){ReactionIssue(e);StopReaction();}
        }
        void LateUpdate(){
            if(!canvas || !canvas.enabled)return;
            KeyboardShortcut();
            PollVoice();
            // Process mic results after UI clicks so stopping wins over a same-frame transcript.
            PollCall();
            if(actor==null)return;
            try{
                float t=Time.unscaledTime-started;
                actor.Gesture(Expression.Pose(expression,t)*strength*Mathf.Clamp01((until-Time.unscaledTime)*4f));
            }catch(Exception e){ReactionIssue(e);StopReaction();}
        }
        void StopReaction(){
            var old=actor;actor=null;speech=null;expression=null;
            try{old?.Release();}catch(Exception e){ReactionIssue(e);}
        }
        void OnDisable(){EndCall();StopReaction();}
    }
}
