using System;
using System.Collections.Generic;
using System.Reflection;
using Bulbul;
using UnityEngine;
using U=UnityEngine.Object;

namespace SatoneChat {
    // Cache room components for one scene only. Read public state, never switch presets.
    internal sealed class RoomReader {
        readonly RoomGameManager room=U.FindObjectOfType<RoomGameManager>();
        readonly WindowViewService window=U.FindObjectOfType<WindowViewService>(true);
        readonly WindowController opening=U.FindObjectOfType<WindowController>(true);
        readonly FacilityDecoration decor=U.FindObjectOfType<FacilityDecoration>(true);
        readonly FacilityEnvironment environment=U.FindObjectOfType<FacilityEnvironment>(true);
        readonly CostumeChangeService outfit=U.FindObjectOfType<CostumeChangeService>(true);
        readonly HatChangeService hat=U.FindObjectOfType<HatChangeService>(true);
        readonly HeroineService actor=U.FindObjectOfType<HeroineService>();
        readonly RoomCameraManager camera=U.FindObjectOfType<RoomCameraManager>();
        readonly FireworksSoundService sound=U.FindObjectOfType<FireworksSoundService>(true);
        internal bool Loaded=>room;
        internal bool Editing=> (decor && decor.IsActive?.CurrentValue==true) ||
            (environment && environment.IsActive?.CurrentValue==true) || (outfit && outfit.IsChangingCostume);
        static T Service<T>(Component owner,string field) where T:class {
            return owner ? owner.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(owner) as T:null;
        }
        static readonly Dictionary<string,string> clothing=new Dictionary<string,string>{
            {"Default_1","平时的外套"},{"Polo_1","Polo衫第一款"},{"Polo_2","Polo衫第二款"},
            {"Tee_1","T恤第一款"},{"Tee_2","T恤第二款"},{"Overalls_1","背带装"}
        };
        static readonly Dictionary<string,string> hats=new Dictionary<string,string>{
            {"None","没戴帽子"},{"MagicalPrincess_Beret","贝雷帽"},{"HalloweenHat","万圣节帽子"}
        };
        static readonly Dictionary<string,string> actions=new Dictionary<string,string>{
            {"WorkPC","用电脑"},{"WorkBook","看书学习"},{"WorkReport","写报告"},{"BreakMovie","看电影"},
            {"BreakReadBook","读书休息"},{"BreakListenMusic","听音乐"},{"BreakTeaTime","喝茶休息"},
            {"BreakSleep","打盹"},{"BreakForward","休息"},{"WildStretchFullBody","伸懒腰"},
            {"WildStretchShoulder","活动肩膀"},{"WildTea","喝茶"},{"MoveLocation","换位置"},
            {"BedBreakReadBook","读书"},{"BedBreakStuffedToy","抱玩偶"},{"StairsWork","学习"},
            {"StairsBreak","休息"},{"BedWorkLaptop","用笔记本电脑"},{"SittingStairsBreakReadBook","读书"},
            {"StairsCleaning","打扫"},{"SittingStairsBreakDrink","喝东西"},{"BedBreakPlayGame","玩游戏"},
            {"SittingStairsWorkLaptop","用笔记本电脑"}
        };
        static readonly Dictionary<string,string> props=new Dictionary<string,string>{
            {"m_penguin","企鹅玩偶扣扣"},{"m_radio","收音机"},{"m_plant","绿植"},{"m_plant_desktop","桌上绿植"},
            {"m_bookshelf","书架"},{"m_books","书堆"},{"m_bed","床"},{"m_monitor","显示器"},{"m_Couch","沙发"},
            {"m_mouse","鼠标"},{"m_Space_shuttle","航天飞机模型"},{"m_laptop","笔记本电脑"},
            {"m_textbook","教科书"},{"m_pens","笔筒"},{"m_music_box","八音盒"},{"m_dlc1_fishlight","鱼形灯"}
        };
        readonly Dictionary<Renderer,string> candidates=new Dictionary<Renderer,string>();
        bool scanned;
        void InView(RoomFrame frame){
            if(!camera || !camera.RoomCamera)return;
            if(!scanned){
                foreach(var r in U.FindObjectsOfType<Renderer>(true)){
                    if(r.gameObject.scene!=room.gameObject.scene)continue;
                    for(var t=r.transform;t;t=t.parent){
                        string key=t.name;
                        if(key.StartsWith("m_books (",StringComparison.Ordinal))key="m_books";
                        if(!props.TryGetValue(key,out var name))continue;
                        candidates[r]=name;
                        break;
                    }
                }
                scanned=true;
            }
            var planes=GeometryUtility.CalculateFrustumPlanes(camera.RoomCamera);
            var names=new HashSet<string>();
            foreach(var pair in candidates){
                var r=pair.Key;
                if(r && r.enabled && r.gameObject.activeInHierarchy && r.isVisible &&
                   GeometryUtility.TestPlanesAABB(planes,r.bounds))names.Add(pair.Value);
            }
            if(names.Count>0)frame.details.Add("镜头范围内（可能有遮挡）="+string.Join("、",names));
        }
        static readonly string[] sounds="无线电杂音|粉红噪声|唱片底噪|深海|风声|烟花|烟花|风铃|小雨|大雨|雷雨|锅里炖煮|蟋蟀|蛙鸣|群蛙|蝉鸣|寒蝉|斑鸠|鸟鸣|鲸声|温泉|蒸汽机车|海浪|空调|烹饪|城市|水母|壁炉|溪流|海边|雨点轻敲|棕色噪声|白噪声".Split('|');
        void Ambience(RoomFrame frame){
            var audio=Service<RoomAmbientSoundService>(sound,"_ambientSoundService");
            if(audio==null)return;
            var names=new HashSet<string>();
            for(int i=0;i<sounds.Length;i++)
                if(audio.CurrentVolume((AmbientSoundType)i)>0)names.Add(sounds[i]);
            if(names.Count>0)frame.details.Add("游戏环境音（不代表真实天气）="+string.Join("、",names));
        }
        internal RoomFrame Read(bool sending){
            var f=new RoomFrame();
            // A missing or not-yet-initialized facility must not disable other observations.
            try{if(window)f.Windows((int)window.CurrentTimeOfDayType.CurrentValue,window.IsActiveWindow);}catch{}
            try{if(opening)f.items["窗户"]=opening.CurrentWindowState==WindowController.WindowState.Open?"开着":"关着";}catch{}
            try{
                if(room)f.Decorations(SaveDataManager.Instance.DecorationSaveData);
            }catch{}
            try{if(outfit && !outfit.IsChangingCostume && clothing.TryGetValue(outfit.CurrentSkinType.ToString(),out var c))f.items["衣服"]=c;}catch{}
            try{if(hat && hats.TryGetValue(hat.CurrentHatType.CurrentValue.ToString(),out var h))f.items["帽子"]=h;}catch{}
            if(!sending)return f;
            try{
                var location=Service<HeroineLocationService>(room,"_heroineLocationService");
                switch(location?.DisplayLocation.CurrentValue.ToString()){
                    case "Desk":f.details.Add("你在书桌边");break;
                    case "Bed":f.details.Add("你在床边");break;
                    case "Stairs":f.details.Add("你在楼梯处");break;
                }
            }catch{}
            try{if(actor && actions.TryGetValue(actor.GetCurrentAIState().ToString(),out var action))f.details.Add("正在"+action);}catch{}
            try{InView(f);}catch{}
            try{Ambience(f);}catch{}
            return f;
        }
    }
}
