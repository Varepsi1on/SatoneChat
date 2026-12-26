using System;
using System.Collections.Generic;
using System.Linq;
using Bulbul;
using Skin=DecorationService.DecorationSkinType;

namespace SatoneChat {
    // Only localized, known game values enter the request. No arbitrary Unity object names.
    internal sealed class RoomFrame {
        internal readonly Dictionary<string,string> items=new Dictionary<string,string>();
        internal readonly List<string> details=new List<string>();
        static readonly string[] views="烟花|深海|书本|风铃|樱花|雪|小雨|大雨|雷雨|飞机|热气球|白天|傍晚|夜晚|多云|鲸鱼|温泉|宇宙A|蒸汽机车|蓝色蝴蝶|城市|水母|甜点|极光|郁金香|摩天轮|新绿|宇宙B|海平线|流星雨".Split('|');
        internal void Windows(int daytime,Func<WindowViewType,bool> active) {
            if(daytime>=11 && daytime<=14)items["窗外时段"]=views[daytime];
            var list=new List<string>();
            for(int i=0;i<views.Length;i++)
                if((i<11 || i>14) && active((WindowViewType)i))list.Add(views[i]);
            items["窗景"]=list.Count==0?"无附加景物":string.Join("、",list);
        }
        static readonly Skin[] skins=(Skin[])Enum.GetValues(typeof(Skin));
        // Legacy skins use small indices. Later variants use model * 1000 + color.
        static readonly Dictionary<int,string[]> models=new Dictionary<int,string[]>();
        static RoomFrame(){
            void Add(int model,string key,string shape,string colors=""){
                models[model]=new[]{key}.Concat(colors.Split('|').Select(c=>c+shape)).ToArray();
            }
            Add(1002,"杯子","方柄杯","绿网格|紫色图案|藏青图案|棕色");
            Add(1003,"杯子","带碟茶杯","深蓝金边|青蓝金边|白粉金纹|黑白");
            Add(1004,"杯子","小熊主题杯");
            Add(1005,"杯子","配杯垫马克杯","红色行星|黑色|灰色|白色");
            Add(2001,"耳机","普通耳机","红银|黑色|棕色|浅灰");
            Add(2002,"耳机","猫耳耳机","红色|深蓝粉耳|橙白|银白");
            Add(3001,"眼镜","细框眼镜","红色|黑色|灰色|棕色");
            Add(3002,"眼镜","方框眼镜","红色|黑色|灰色|棕色");
            Add(3003,"眼镜","圆框眼镜","红色|黑色|灰色|棕色");
            Add(3004,"眼镜","特殊款眼镜");
            Add(4002,"观测仪","","多元宇宙观测仪A|多元宇宙观测仪B");
            Add(6001,"键盘","键盘","黑色|绿色|红色|橙灰");
            Add(6002,"键盘","键盘","蓝灰|白色|黑白|木色");
            Add(6003,"键盘","发光键盘","黑红|白蓝|红白|金黄");
            Add(7001,"台灯","折臂台灯","灰色|绿色|红色|蓝紫");
            Add(7002,"台灯","复古台灯","棕色|白色|红色|橙色");
            Add(7003,"台灯","环形台灯","白色|青色|红色|金色");
            Add(8001,"桌子","直角书桌","灰粉|红棕|白色|黑色");
            Add(8002,"桌子","书桌","浅木|粉木|米白|深木纹");
            Add(8003,"桌子","弧形桌","黑红|黑蓝|白红|白蓝");
            Add(9001,"椅子","高背椅","黑红|黑蓝|黑白|红白");
            Add(9002,"椅子","圆背椅","黑红|黑蓝|红白|蓝白");
            Add(9003,"椅子","扶手椅","灰黑|米色|红色|棕色");
            Add(10001,"咖啡机","咖啡机","红色|黑色|白色|青色");
            Add(11001,"徽章","徽章","企鹅|渐变|浅蓝");
            Add(12001,"收音机前","八音盒");
            Add(12002,"收音机前","桌钟");
        }
        static readonly string[] legacy={"蓝灰米白马克杯","深灰粉马克杯","白蓝马克杯","红银普通耳机","红色猫耳耳机","红色细框眼镜","没戴眼镜","蓝色书堆","紫色书堆","粉色书堆","橙红书堆","橙色书堆"};
        internal void Decorations(DecorationsData data){
            var choices=data?.DecorationDic;
            if(choices==null)return;
            var chosen=new Dictionary<string,string>();
            foreach(Skin skin in skins){
                if(!choices.TryGetValue(skin,out var value) || value?.IsActive?.CurrentValue!=true)continue;
                int id=(int)skin;
                if(id>=0 && id<legacy.Length)
                    chosen[id<3?"杯子":id<5?"耳机":id<7?"眼镜":"书本"]=legacy[id];
                else if(id==5001000)chosen["书本"]="绘本";
                else if(models.TryGetValue(id/1000,out var row) && id%1000>0 && id%1000<row.Length)
                    chosen[row[0]]=row[id%1000];
            }
            if(chosen.Count==0)return;
            foreach(string k in new[]{"收音机前","徽章","咖啡机","观测仪"})
                if(!chosen.ContainsKey(k))chosen[k]="未摆放";
            foreach(var kv in chosen)items[kv.Key]=kv.Value;
        }
        internal string Changes(RoomFrame before){
            if(before==null)return "";
            var changes=new List<string>();
            foreach(var pair in items)
                if(before.items.TryGetValue(pair.Key,out string old) && old!=pair.Value)
                    changes.Add(pair.Key+"从「"+old+"」变成「"+pair.Value+"」");
            return string.Join("，",changes);
        }
        internal string Describe(RoomFrame before,string recent){
            var list=items.Where(x=>x.Value!="未摆放").Select(x=>x.Key+"="+x.Value).Concat(details);
            string now=string.Join("，",list);
            if(now=="")return "";
            string diff=Changes(before);
            return "此刻你这边的布置（不一定全在镜头内）："+now+"。"+
                (diff==""?"":"本次通话中与上次了解时相比："+diff+"。")+
                (recent=="" || recent==diff?"":"刚才变化："+recent+"。");
        }
    }

    // Compare with the last answered turn, separately from the short burst of edits.
    internal sealed class RoomChanges {
        internal RoomFrame shared,latest;
        RoomFrame start;
        float changedAt;
        bool eligible;
        internal void Observe(RoomFrame frame,float now,bool open){
            if(shared==null)shared=frame;
            if(!open)Pause();
            else if(eligible && frame.Changes(latest)!=""){
                if(start==null || now-changedAt>60)start=latest;
                changedAt=now;
            }
            latest=frame;
            eligible=open;
        }
        internal void Pause(){start=null;eligible=false;}
        internal bool Ready(float now,float lastLead){
            if(start==null)return false;
            if(now-changedAt>60 || now-lastLead<180 || latest.Changes(start)==""){
                start=null;return false;
            }
            return now-changedAt>=7;
        }
        internal string Context(bool automatic){
            return latest?.Describe(shared,automatic?latest.Changes(start):"")??"";
        }
    }
}
