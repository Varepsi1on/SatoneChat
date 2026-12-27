using System.Reflection;
using Bulbul;
using UnityEngine;
using U=UnityEngine.Object;

namespace SatoneChat {
    public sealed partial class Panel {
        enum Phase { Unknown, Off, Work, Rest, PausedWork, PausedRest, CountUp, CountUpPaused }
        HeroineAI timerOwner;
        PomodoroTimerUI pomodoroUI;
        CountupTimerUI countupUI;
        Phase previousTimer;

        static object TimerField(object owner,string name){
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            return owner?.GetType().GetField(name,flags)?.GetValue(owner);
        }
        // The character and the timer controls share the same injected services.
        // Prefer the character so hiding or changing the timer panel has no effect.
        T ReadClock<T,TView>(string name,ref TView view) where T:class where TView:Component {
            var clock=timerOwner ? TimerField(timerOwner,name) as T : null;
            if(clock!=null)return clock;
            if(!view)view=U.FindObjectOfType<TView>(true);
            return view ? TimerField(view,name) as T : null;
        }
        Phase Timer(){
            try{
                if(!timerOwner)timerOwner=U.FindObjectOfType<HeroineAI>();
                var pom=ReadClock<PomodoroService,PomodoroTimerUI>("_pomodoroService",ref pomodoroUI);
                // IsCurrentWorking() alone also matches a paused work interval.
                var state=TimerField(pom,"_mainState")?.ToString();
                switch(state){
                    case "Work":return Phase.Work;
                    case "Rest":case "Break":return Phase.Rest;
                    case "Pause":return pom.IsCurrentResting()?Phase.PausedRest:Phase.PausedWork;
                }
                var up=ReadClock<CountupService,CountupTimerUI>("_countupService",ref countupUI);
                switch(TimerField(up,"_mainState")?.ToString()){
                    case "Work":return Phase.CountUp;
                    case "Pause":return Phase.CountUpPaused;
                }
                return state=="Idle" ? Phase.Off : Phase.Unknown;
            }catch{return Phase.Unknown;}
        }
        static bool Working(Phase phase)=>phase==Phase.Work || phase==Phase.CountUp;
        static string TimerContext(Phase phase){
            const string focus="对方正在专心工作。自然地陪着，尽量简短，不催进度、不主动岔开话题。对方有具体问题时认真回答，不猜工作内容。";
            switch(phase){
                case Phase.Work:return "番茄钟已开启，处于工作时段。"+focus;
                case Phase.Rest:return "番茄钟已开启，目前是休息时段，工作倒计时不在走。可以放松聊两句，不催对方开工。";
                case Phase.PausedWork:return "番茄钟的工作时段已暂停，尚未进入休息时段。别猜对方为什么暂停。";
                case Phase.PausedRest:return "番茄钟的休息时段已暂停，尚未恢复工作计时。";
                case Phase.CountUp:return "目前用的是正计时，番茄钟未开启。"+focus;
                case Phase.CountUpPaused:return "正计时已暂停，番茄钟未开启。别猜对方正在做什么。";
                case Phase.Off:return "番茄钟未开启。没开计时也可能在工作，不要假定对方在休息。";
                default:return "暂时无法确认计时状态，别猜番茄钟是否开启。";
            }
        }
    }
}
