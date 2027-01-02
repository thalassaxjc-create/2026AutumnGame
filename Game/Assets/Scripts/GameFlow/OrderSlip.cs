using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Stop = WorkshopJourney.Stop;
using Errand = WorkshopJourney.Errand;
using Phase = WorkshopOrder.Phase;
using static WorkshopStoryUI;

// Browsing, previewing a route, and tracking it are distinct. Only the
// explicit tracking action may change the destination, never quest state.
internal sealed class OrderSlip
{
    const int Capacity = (int)Errand.Tools + 1;
    readonly Transform host;
    readonly Button opener;
    readonly Errand[] entries = new Errand[Capacity];
    readonly Button[] rows = new Button[Capacity];
    readonly Text[] names = new Text[Capacity], marks = new Text[Capacity];
    readonly JourneyWash[] focuses = new JourneyWash[Capacity];
    readonly CurtainPatternGraphic[] swatches = new CurtainPatternGraphic[2];
    readonly Text[] swatchNames = new Text[2];
    readonly Color32 gold = DialogueInk.Gold, pale = DialogueInk.Ivory;
    readonly Color32 muted = new(182,199,184,255), line = new(219,209,172,78);
    readonly Color32 ink = new(21,37,35,255);
    GameObject page;
    SettlementExitController gate;
    RectTransform sheet, details, map;
    Text day, target, action, note, progress, track, empty, section;
    RouteSheet trail;
    int count, selected, shownFrame, closedFrame = -1;
    float opened;
    WorkshopOrder order;
    bool requested, requestedMap;
    internal void RequestMap() => requestedMap = true;
    WorkshopJourney.Cue primary;
    bool LookingAtMap => map && map.gameObject.activeSelf;
    bool IsWorld => host.gameObject.scene.name == SceneTransitionState.WorldSceneName;

    internal bool Showing => gate && gate.IsSettlementActive;

    internal OrderSlip(Transform parent, QuestRibbon ribbon)
    {
        host = parent;
        ribbon.raycastTarget = true;
        opener = ribbon.gameObject.AddComponent<PointerButton>();
        opener.targetGraphic = ribbon;
        opener.navigation = new Navigation {mode=Navigation.Mode.None};
        opener.transition = Selectable.Transition.None;
        opener.onClick.AddListener(() => requested=true);
    }

    internal void Tick(WorkshopOrder story, WorkshopJourney.Cue cue, string task, bool allow)
    {
        var k = Keyboard.current;
        opener.interactable = allow && !Showing;
        bool charts = requestedMap || k?.mKey.wasPressedThisFrame == true;
        requestedMap = false;
        bool toggle = requested || k?.tabKey.wasPressedThisFrame == true;
        requested = false;
        if (Showing)
        {
            if (Time.frameCount==shownFrame) return;
            if (SceneTransitionState.IsLoading || story != order || order.DayEnded || k?.escapeKey.wasPressedThisFrame==true)
            {
                Close();
                return;
            }
            if (LookingAtMap)
            {
                if (charts) Close();
                else if (toggle) Switch(false);
                else if (k?.pageUpKey.wasPressedThisFrame==true) Cycle(-1);
                else if (k?.pageDownKey.wasPressedThisFrame==true) Cycle(1);
                else if (k?.gKey.wasPressedThisFrame==true) Commit();
                else if (k?.spaceKey.wasPressedThisFrame==true) trail.Recenter();
                return;
            }
            float t = HandbookInk.ReduceMotion ? 1 : Mathf.Clamp01((Time.unscaledTime-opened)*6.5f);
            details.anchoredPosition = Vector2.right * (14f * (1-Mathf.SmoothStep(0,1,t)));
            if (toggle) Close();
            return;
        }
        if ((!toggle && !charts) || !allow || Time.frameCount == closedFrame || (!charts && string.IsNullOrEmpty(task))) return;
        if (!page) Build();
        page.transform.SetAsLastSibling();
        if (!gate.BeginSettlement(page)) return;
        order = story;
        primary = cue;
        selected = 0;
        count = 1;
        if (CanList(order))
            for (int i=1; i<Capacity; i++)
            {
                var job = (Errand)i;
                if (!WorkshopJourney.Available(order,job)) continue;
                if (order.CurrentOuting()==job) selected=count;
                entries[count++]=job;
            }
        Switch(charts);
    }

    internal static bool CanList(WorkshopOrder o) =>
        o.CurrentPhase is not (Phase.Village or Phase.Home) && !(o.Days == 5 && !o.LessonPrepared);

    void Close()
    {
        if (!Showing) return;
        closedFrame = Time.frameCount;
        gate.CloseAndResume();
    }

    void Switch(bool toMap)
    {
        if (!Showing) return;
        shownFrame = Time.frameCount;
        sheet.gameObject.SetActive(!toMap);
        if (toMap && !map) BuildMap();
        if (map) map.gameObject.SetActive(toMap);
        gate.AllowMapWalking(toMap);
        if (!toMap) order.ReadJourneyHints(primary.Place);
        Select(selected);
    }

    void Cycle(int delta)
    {
        if (count > 1) Select((selected + count + delta) % count);
    }

    void Commit()
    {
        if (!Showing) return;
        order.PinOuting(entries[selected]);
        Close();
    }

    string Headline(Errand job) => job switch
    {
        Errand.Notice => "茶摊的大学问",
        Errand.Review => "七坨的五星好评",
        Errand.Scuffle => "北街过招",
        Errand.Register => "请证明你不是狗",
        Errand.Collector => order.CanSellToCollector ? "富商收帘" : "辨认罗纹",
        Errand.Paper => "府上验纸",
        Errand.Tip => "茶摊听闻",
        Errand.Tools => "一把双排丝梳",
        _ => order.CurrentPhase switch
        {
            Phase.Village => "故乡重逢",
            Phase.Home => order.Days==1 ? "舅舅的约定" : "院里来客",
            _ => order.Days==1 ? "第一笔生意" : order.OrderName
        }
    };

    string Objective(Errand job) => job switch
    {
        Errand.None => primary.Line,
        Errand.Notice => order.TeaNoticeAccepted ? "替王老板写好茶摊的告示" : "去茶摊问王老板要写什么",
        Errand.Review => "找徐姐，替她写一条好评",
        Errand.Scuffle => "去北街向阿旺讨回回执",
        Errand.Register => "找登记员核对返乡补贴名单",
        Errand.Collector => order.CanSellToCollector ? "带一张罗纹帘去东市" : "帮富商从样帘里挑出罗纹",
        Errand.Paper => "到东府帮管事验纸",
        Errand.Tip => "向王老板打听东府的消息",
        Errand.Tools => "去北街铁匠铺买一把双排丝梳",
        _ => ""
    };

    string Reward(Errand job) => job switch
    {
        Errand.Notice => "茶水费   30 元",
        Errand.Review => "稿费   15 元",
        Errand.Scuffle => order.JobDone(WorkshopOrder.StreetJob.Review) ? "有人拿你的好评在北街揽客。" : "有人冒用七坨的名字揽客。",
        Errand.Register => "补贴   20 元",
        Errand.Collector => order.CanSellToCollector ? $"收购价   {order.CollectorOffer} 元   ·   至少 A 级" : $"酬劳   {WorkshopOrder.SwatchReward} 元",
        Errand.Paper => $"每张   {WorkshopOrder.OfficialPaperPay} 元",
        Errand.Tip => $"消息费   {WorkshopOrder.OfficialTipPrice} 元",
        Errand.Tools => $"售价   {WorkshopOrder.DrawingCombPrice} 元   ·   每批少抽一轮丝",
        _ => ""
    };

    internal static string WorkLabel(WorkshopOrder o, Stop step)
    {
        if (o.DryingCurtains > 1 && step is Stop.Wait or Stop.Rack) return "两张在架上";
        if (o.IsDrying && step is Stop.Bench or Stop.Loom or Stop.Brush) return "第二张";
        return o.CurrentSheetNumber == 1 ? "第一张" : "第二张";
    }

    internal static string Reason(WorkshopOrder o, Stop stop)
    {
        if (o.CurrentPhase == Phase.Village) return "刚回村，先问清去舅舅家的路。";
        if (o.CurrentPhase == Phase.Home) return o.Days==1 ? "舅舅叫你回家，说有件事想当面讲。" : "院里来了新消息，听听今天谁要用帘。";
        if (o.CanTakeReserve) return "铁匠肯匀你一根青竹，记账 15 元。手头钱不够也能先拿去开工。";
        if (stop==Stop.Clock && o.CurrentPhase==Phase.Production) return "今天剩的时间不够交这单。提前收工会放弃未交的工钱。";
        if (o.CurrentPhase == Phase.OrderComplete)
            return o.IsTeachingDay ? "第一张纸有了去处。回院子，听舅舅说完。" : "货款已经入账。今天还能逛逛，或备些明天的材料。";
        if (o.IsTeachingDay) return o.PaperLesson ? "艾琳想带走一张亲手捞的纸。你的手势，她会跟着学。" : "让艾琳试着织一次，收梭后看看她哪里还生疏。";
        if (o.ZhouOrder) return "老周要先用新帘找出薄角的缘故，再把旧帘交给你修。";
        if (o.Days==4) return "修好旧帘，照纸坊要的样子再加工。";
        if (stop==Stop.Wait)
        {
            if (o.RemainingDryingMinutes >= o.MinutesUntilClose) return "这张帘要在架上过夜。明天再来收，今天的工钱就赶不上了。";
            if (o.DeliveredCount + o.DryingCurtains < o.RequiredSheets)
                return "头一张在晾。去取下一根青竹，或趁这会儿上街走走。";
            return o.Days switch {
                2 => "帘干了去架上取，送到纹样台。对照样帘，别织重了。",
                3 => "等漆收干再取下，对照样子包边。朱边青用红边，深褐用靛蓝边。",
                _ => "等漆收干，回晾晒架取下。到工坊电脑交单，货款才会到账。"
            };
        }
        if (o.CanOfferBlank && o.Funds >= WorkshopOrder.BlankPrice)
            return o.CanExchangeBlank
                ? $"竹子有了。自己编，或在工坊按 P 请小皮编，给他 {WorkshopOrder.BlankPrice} 元。"
                : $"再取一根青竹，自己编或在工坊按 P 托小皮编。工钱 {WorkshopOrder.BlankPrice} 元给他。";
        return o.Days switch {
            2 => "纸坊要比两种帘纹。普通青竹就够，两张先做哪张都行。",
            3 => "体验馆要一红一蓝两种包边，在漆台旁对着样帘选色。",
            _ => "五天后比谁攒得多。一根青竹能做一张，交一张就收一张的钱。"
        };
    }

    void Select(int index)
    {
        if (!Showing || index<0 || index>=count) return;
        selected = index;
        var job = entries[index];
        if (LookingAtMap)
        {
            trail.Show(primary,job);
            return;
        }
        opened = Time.unscaledTime;
        day.text = order.DayName;
        var tracked = order.CurrentOuting();
        for (int i=0;i<Capacity;i++)
        {
            rows[i].gameObject.SetActive(i<count);
            if (i>=count) continue;
            bool active = tracked==entries[i];
            names[i].text = Headline(entries[i]);
            names[i].color = i==selected ? gold : pale;
            focuses[i].gameObject.SetActive(i==selected);
            marks[i].text = active ? "◆  追踪中" : "";
        }
        empty.gameObject.SetActive(count==1);
        section.text = count>1 ? $"支线    {count-1}" : "支线";
        bool main = job==Errand.None;
        bool commission = main && order.CurrentPhase is not (Phase.Village or Phase.Home);
        bool samples = commission && order.Days is 2 or 3;
        target.text = Headline(job);
        action.text = Objective(job);
        note.text = main ? Reason(order,primary.Place) : Reward(job);
        progress.text = commission && order.Days==1 ?
            $"普通宣纸帘    ·    已交 {order.DeliveredCount} / {order.RequiredSheets} 张" : samples ? $"已交付    {order.DeliveredCount} / {order.RequiredSheets}" :
            commission && order.IsTeachingDay && order.LessonPrepared && order.PaperLesson ?
            "示范用帘    " + WorkshopOrder.SampleAt(order.SelectedSample).Name : "";
        for (int i=0;i<2;i++)
        {
            swatches[i].gameObject.SetActive(samples);
            swatchNames[i].gameObject.SetActive(samples);
            if (!samples) continue;
            var model = order.RequestedSheet(i);
            swatches[i].Show(model.Pattern,isSample:true,showGuide:false,finish:model.Edge);
            swatchNames[i].text = order.IsSheetDelivered(i) ? model.Name+"  ·  已交" : model.Name;
            swatchNames[i].color = order.IsSheetDelivered(i) ? muted : pale;
        }
        track.text = tracked==job ? "" : main ? "追踪主线" : "追踪支线";
        track.transform.parent.gameObject.SetActive(tracked!=job);
    }

    Text Link(Transform root,string name,string label,Rect area,UnityEngine.Events.UnityAction press, bool active=false)
    {
        var b = WorkshopStoryUI.Button(root,name,label,area,Color.clear,23,press);
        var word = b.GetComponentInChildren<Text>();
        word.color = active ? gold : muted;
        b.targetGraphic = word;
        var colors = b.colors;
        colors.colorMultiplier=1.25f;
        colors.normalColor=colors.selectedColor=new Color(.8f,.8f,.8f);
        colors.highlightedColor=Color.white;
        colors.disabledColor=colors.normalColor;
        b.colors=colors;
        return word;
    }

    void Build()
    {
        var mount = Region(host,"旅途",new Rect(0,0,1,1));
        gate = mount.gameObject.AddComponent<SettlementExitController>();
        page = Panel(mount,"任务与地图",new Rect(0,0,1,1),new Color32(9,18,18,45),true).gameObject;
        sheet = Region(page.transform,"任务日志",new Rect(0,0,1,1));
        JourneyWash.Add(sheet,JourneyWash.Finish.Page);
        Label(sheet,"标题","任 务",new Rect(.074f,.84f,.21f,.105f),61,pale,TextAnchor.MiddleLeft,true);
        day = Label(sheet,"日期","",new Rect(.298f,.858f,.102f,.064f),24,muted,TextAnchor.MiddleRight);
        Panel(sheet,"眉线",new Rect(.074f,.822f,.856f,.0015f),line);
        Panel(sheet,"题签",new Rect(.074f,.82f,.062f,.004f),gold);
        Label(sheet,"主线","主线",new Rect(.074f,.745f,.15f,.056f),25,gold,TextAnchor.MiddleLeft);
        section = Label(sheet,"支线","",new Rect(.074f,.574f,.19f,.056f),25,gold,TextAnchor.MiddleLeft);
        empty = Label(sheet,"空白","暂无支线",new Rect(.093f,.496f,.253f,.068f),25,muted,TextAnchor.MiddleLeft);
        for (int i=0;i<Capacity;i++)
        {
            int row = i;
            float y = i==0 ? .659f : .508f-(i-1)*.055f;
            float h = i==0 ? .075f : .054f;
            var b = WorkshopStoryUI.Button(sheet,"任务条目"+i,"",new Rect(.074f,y,.33f,h),
                new Color(1,1,1,.001f),i==0?33:27,()=>Select(row));
            rows[i] = b;
            var colors=b.colors;
            colors.highlightedColor=new Color(1,.88f,.68f,.085f);
            colors.pressedColor=new Color(1,.88f,.68f,.14f);
            b.GetComponent<Image>().color=Color.white;
            colors.normalColor=colors.selectedColor=Color.clear;
            colors.fadeDuration=.085f;
            b.colors=colors;
            focuses[i]=JourneyWash.Add(b.transform,JourneyWash.Finish.Focus);
            focuses[i].transform.SetAsFirstSibling();
            var t = names[i] = b.GetComponentInChildren<Text>();
            t.alignment=TextAnchor.MiddleLeft;
            t.rectTransform.anchorMin=new Vector2(.05f,0);
            t.rectTransform.anchorMax=new Vector2(.752f,1);
            marks[i]=Label(b.transform,"追踪","",new Rect(.733f,.04f,.24f,.92f),20,gold,TextAnchor.MiddleRight);
        }
        Panel(sheet,"分栏",new Rect(.438f,.144f,.00073f,.626f),line);
        details=Region(sheet,"任务详情",new Rect(.49f,.145f,.422f,.643f));
        Text Detail(string id, float y, float h,int size,Color color,bool bold=false)
            => Label(details,id,"",new Rect(0,y,1,h),size,color,TextAnchor.MiddleLeft,bold);
        target=Detail("任务名",.78f,.18f,52,pale,true);
        action=Detail("当前目标",.566f,.166f,33,gold,true);
        note=Detail("缘由",.357f,.157f,26,pale);
        note.lineSpacing=1.2f;
        progress=Detail("交付",.216f,.094f,22,muted);
        for (int i=0;i<2;i++)
        {
            float x=.444f+i*.277f;
            swatches[i]=Region(details,"样帘"+i,new Rect(x,.1f,.238f,.218f)).gameObject.AddComponent<CurtainPatternGraphic>();
            swatchNames[i]=Label(details,"样名","",new Rect(x-.013f,.013f,.264f,.081f),21,pale);
        }
        Panel(sheet,"尾线",new Rect(.074f,.119f,.856f,.0015f),line);
        track=Link(sheet,"追踪任务","",new Rect(.608f,.034f,.156f,.071f),Commit,true);
        Link(sheet,"关闭任务","返回",new Rect(.790f,.034f,.152f,.071f),Close);
        page.SetActive(false);
    }

    void BuildMap()
    {
        map=Region(page.transform,"河湾地图",new Rect(0,0,1,1));
        Panel(map,"底色",new Rect(0,0,1,1),ink,true);
        var space=Region(map,"图面",new Rect(0,0,1,1));
        var viewport=Region(space,"实景",new Rect(0,0,1,1));
        viewport.gameObject.AddComponent<RectMask2D>();
        var picture=viewport.gameObject.AddComponent<RawImage>();
        picture.raycastTarget=false;
        if (IsWorld) picture.color=new Color32(232,239,236,255);
        trail=Region(viewport,"行迹",new Rect(0,0,1,1)).gameObject.AddComponent<RouteSheet>();
        trail.raycastTarget=false;
        trail.Bind(picture);
        var closeMap = WorkshopStoryUI.Button(map,"关闭地图","收起地图",new Rect(.873f,.911f,.11f,.066f),ink,24,Close);
        DialogueInk.Style(closeMap);
    }

}
