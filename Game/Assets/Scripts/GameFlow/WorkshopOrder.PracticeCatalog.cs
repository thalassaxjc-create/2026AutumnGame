#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using static SegmentPractice;
using static SceneTransitionState;
using Role = VillageMarketDialogue.Role;
using Step = BambooCraftProgress.Step;
using State = GameStateSnapshots.Prepared;

// All titles, prerequisites and entry points for the searchable editor window.
public sealed partial class WorkshopOrder
{
    internal static IReadOnlyList<Entry> PracticeEntries()
    {
        var entries = new List<Entry>();
        const string World = WorldScenePath, Shop = WorkshopScenePath;
        void Add(string group, int day, string title, string hint, Action<PlayerController> open = null,
            Action<State> setup = null, string scene = World, Start phase = Start.Production)
            => entries.Add(new Entry(group, title, day, scene, hint, phase, setup, open));

        void Person(int day, string title, string name, Start phase = Start.Production, Action<State> setup = null)
            => Add("人物对话", day, title, "进入对话，可继续选择与推进剧情。",
                p => Talk<TemporaryDialogueEntryPoint>(p, name), setup, phase: phase);

        void InYard(PlayerController p) =>
            MoveNear(p, GameObject.Find("舅舅").transform.position + Vector3.back * 1.6f);

        Add("五天主线", 1, "返乡 · 正式开场 CG", "长按空格可跳过，放完后从村口继续。", PlayIntro, phase: Start.Village);
        Add("五天主线", 1, "村口 · 返乡插画序章", "单独查看村庄的开场插画和字幕。", phase: Start.Opening);
        Add("五天主线", 1, "村口 · 进村前", "从牌楼自由行动，找村口大爷。", phase: Start.Village);
        Person(1, "村口大爷 · 返乡问答", "村口大爷", Start.Village);
        Person(1, "舅舅 · 未拜访大爷时的提醒", "舅舅", Start.Village);
        string[] topics = { "继承权争夺战", "龟纹与单丝路", "朱边青与深褐", "一新两旧", "艾琳来访" };
        for (int d = 1; d <= LastStoryDay; d++)
        {
            int day = d;
            string topic = topics[d - 1];
            if (day > 1)
                Add("五天主线", day, "清晨 · " + topic, "昨日账目、今日街闻与院子开场。", InYard, phase: Start.Morning);
            Add("五天主线", day, "舅舅 · " + topic, "从接当日主线的对话开始。",
                p => Talk<TemporaryDialogueEntryPoint>(p, "舅舅"), phase: Start.Home);
            Person(day, "舅舅 · 接单后闲聊", "舅舅");
            Person(day, "小皮 · " + topic, "小皮");
            if (day <= 4)
                Add("五天主线", day, "电脑接单 · " + topic, "关闭电脑后可继续当日生产。",
                    p => SegmentPractice.OpenComputer(p), scene: Shop, phase: Start.Order);
            if (day <= 3)
            {
                for (int n = 0; n < 2; n++)
                {
                    int sheet = n;
                    Add("五天主线", day, "电脑交付 · 第" + (n + 1) + "张", "背包已放好本张订单需要的成品。",
                        p => SegmentPractice.OpenComputer(p), s => {
                            for (int j = 0; j <= sheet; j++)
                            {
                                s.Order.PracticeCurtain(s.Order.RequestedSheet(j));
                                if (j < sheet) Check(s.Order.Submit(), "上一张交单");
                            }
                        }, Shop);
                }
            }
            Add("收工与结局", day, day == 5 ? "五日总账 · 继承权" : "日账 · " + topic,
                "查看收入与名次，确认后继续。", InYard, s => s.Order.PracticeReport());
        }
        Person(1, "七坨 · 叼着竹丝", "小白");
        Add("采竹与篾竹", 1, "竹林 · 砍青竹", "在可采竹旁按空格。", p => Harvest(p, false));
        Add("采竹与篾竹", 1, "竹林 · 倒下与拾取", "青竹倒下后，按空格拾取。", p => Harvest(p, true));

        void Bamboo(string title, Step step, bool knife = false, bool comb = false)
            => Add("采竹与篾竹", 1, title, step == Step.PlaceBamboo ? "空格放青竹，V 放斑竹。" : "从这道工序开始，可继续加工。",
                OpenBamboo, s => {
                    s.GreenBamboo = 2;
                    s.Order.SpottedBamboo = 1;
                    s.Order.HasUpgradedKnife = knife;
                    s.Order.HasDrawingComb = comb;
                    if (step != Step.PlaceBamboo) s.Tracked = s.Craft = BambooCraftProgress.CreatePractice(step, knife, comb);
                }, Shop);
        Bamboo("篾竹台 · 放竹", Step.PlaceBamboo);
        Bamboo("劈竹", Step.Splitting);
        Bamboo("剐竹青 · 刮青", Step.Scraping);
        Bamboo("剐竹青 · 宽刃篾刀", Step.Scraping, knife: true);
        Bamboo("过剑门", Step.GatePassing);
        Bamboo("过剑门 · 宽刃篾刀", Step.GatePassing, knife: true);
        Bamboo("抽竹丝", Step.Drawing);
        Bamboo("抽竹丝 · 双排丝梳", Step.Drawing, comb: true);

        void Rhythm(int day, bool weave, bool quick, bool shuttle = false)
        {
            string name = weave ? "编帘" : "刷大漆";
            string version = shuttle ? "自动绑线木梭" : quick ? "第二张短挑战" : "整曲";
            Add("编帘与刷漆", day, name + " · " + version,
                weave ? "空格开始，F / J 操作。确认成绩后可接着生产。" : "空格开始，F / J 操作。开始前按 C 可进入音频校准。",
                p => OpenRhythm(p, weave), s => {
                    var o = s.Order;
                    o.HasAutomaticShuttle = shuttle;
                    if (quick)
                    {
                        o.PracticeCurtain(o.RequestedSheet(0));
                        Check(o.Submit(), "第一张交单");
                        o.festival.WovenToday = o.festival.CoatedToday = 1;
                    }
                    if (weave) s.Tracked = s.Craft = BambooCraftProgress.PracticeThreads(BambooCraftProgress.ThreadsPerBatch);
                    else
                    {
                        o.festival.WovenToday++;
                        o.PracticeCurtain(state: CurtainState.Woven);
                    }
                }, Shop);
        }
        for (int day = 1; day <= 4; day++)
        {
            Rhythm(day, true, false);
            Rhythm(day, false, false);
            if (day == 4) continue;
            Rhythm(day, true, true);
            Rhythm(day, false, true);
        }
        Rhythm(1, true, false, true);
        void Rack(int day, bool collect) => Add("阴干与装饰", day,
            collect ? "晾晒架 · 收帘入包" : "晾晒架 · 挂帘阴干", collect ? "按 E 收取，继续交单或加工。" : "按 E 放上漆帘。",
            p => MoveNear(p, Required<DryingStationTrigger>().transform.position + Vector3.back * .7f),
            s => s.Order.PracticeRack(collect), Shop);
        for (int day = 1; day <= 4; day++) { Rack(day, false); Rack(day, true); }
        Add("阴干与装饰", 1, "晾晒架 · 即将阴干", "约一分钟游戏时间后，可从架上收帘。",
            p => MoveNear(p, Required<DryingStationTrigger>().transform.position + Vector3.back * .7f),
            s => {
                s.Order.PracticeRack(false);
                Check(s.Order.BeginDrying(), "放上晾晒架");
                s.Order.AdvanceTime(s.Order.RemainingDryingMinutes - 1);
            }, Shop);
        void Pattern(CurtainPatternKind kind) => Add("阴干与装饰", 2,
            "纹样 · " + (kind == CurtainPatternKind.None ? "选样" : CurtainPatternDesign.Get(kind).Name), "已备好一张阴干素帘。",
            p => OpenPattern(p, kind), s => s.Order.PracticeCurtain(), Shop);
        Pattern(CurtainPatternKind.None);
        foreach (var kind in CurtainPatternDesign.Choices) Pattern(kind);
        void Trim(CurtainEdgeStyle style) => Add("阴干与装饰", 3,
            "上漆边 · " + (style == CurtainEdgeStyle.None ? "选样" : CurtainEdgePalette.Get(style).Name), "已备好一张阴干素帘。",
            p => OpenTrim(p, style), s => s.Order.PracticeCurtain(), Shop);
        Trim(CurtainEdgeStyle.None);
        foreach (var style in CurtainEdgePalette.Choices) Trim(style);

        void Market(string title, int day, Role role, string hint, Action<State> setup = null,
            Action<VillageMarketDialogue> next = null, Start phase = Start.Production)
            => Add("集市与支线", day, title, hint, p => {
                var conversation = Talk<VillageMarketDialogue>(p, role: role);
                next?.Invoke(conversation);
            }, setup, role == Role.XiaoPiBucket ? Shop : World, phase);
        Market("王老板 · 初见", 1, Role.TeaOwner, "尚未拜访舅舅。", phase: Start.Village);
        Market("府上管事 · 初见", 1, Role.OfficialSteward, "尚未拜访舅舅。", phase: Start.Village);
        Market("王老板 · 再次问候", 1, Role.TeaOwner, "见过王老板，还没去找舅舅。", s => s.Order.TeaOwnerGreeted = true, phase: Start.Village);
        Market("府上管事 · 再次问候", 1, Role.OfficialSteward, "见过管事，还没去找舅舅。", s => s.Order.OfficialStewardGreeted = true, phase: Start.Village);
        Market("王老板 · 茶摊拼字", 1, Role.TeaOwner, "写告示，贴出后富商次日到访。");
        Market("茶摊 · 已贴告示", 1, Role.TeaOwner, "听王老板透露富商的消息。", s => Check(s.Order.TryFinishTeaNotice(), "贴告示"));
        Market("茶摊 · 打听验纸消息", 2, Role.TeaOwner, "直接进入府上差事页。", next: m => m.OpenTeaTip());
        Market("府上管事 · 夜间接活", 2, Role.OfficialSteward, "已打听到消息，时间为 18:00。", s => s.Order.PracticeNight(true));
        Market("府上 · 斜光验纸", 2, Role.OfficialSteward, "直接进入逐张分拣。", s => s.Order.PracticeNight(true), m => m.OpenOfficialInspection());
        Market("府上 · 最后一张验纸", 2, Role.OfficialSteward, "前五张已分对，判断最后一张后看结算。",
            s => s.Order.PracticeInspection(PaperInspectionRound.SheetCount - 1), m => m.OpenOfficialInspection());
        Market("府上管事 · 验纸后查收入", 2, Role.OfficialSteward, "正确分完六张，听管事报酬劳。",
            s => s.Order.PracticeInspection(PaperInspectionRound.SheetCount));
        Market("集市东头富商 · 询价", 2, Role.Collector, "已贴过告示，还没有罗纹帘。", s => {
            s.Order.TeaNoticeAccepted = s.Order.TeaNoticeCompleted = true;
            s.Order.collectorVisitDay = 2;
        });
        Market("集市东头富商 · 卖罗纹帘", 2, Role.Collector, "已备好 A 级罗纹帘。", s => s.Order.PracticeCollector(QualityGrade.A));
        Market("集市东头富商 · 品质不足", 2, Role.Collector, "拿 B 级罗纹帘询价。", s => s.Order.PracticeCollector(QualityGrade.B));
        Market("铁匠铺 · 工具和卖竹", 2, Role.Blacksmith, "已备好资金与青竹。", s => s.GreenBamboo = 2);
        Market("杂货商 · 买卖斑竹", 2, Role.GoodsMerchant, "已备好资金与斑竹。", s => s.Order.SpottedBamboo = 2);
        Market("李婶 · 斑竹地", 1, Role.LiAunt, "初次交谈。");
        Market("李婶 · 斑竹被偷后", 2, Role.LiAunt, "偷竹成功后的对话。",
            s => Check(s.Order.BeginSpottedBambooAttempt() && s.Order.TryResolveSpottedBambooTheft(false), "斑竹已采"));
        Add("集市与支线", 2, "斑竹地 · 躲黄狗", "已开锁，从入口开始潜行。", p => Required<VillageSpottedGrove>().PreviewVisit(p, false));
        Add("集市与支线", 2, "斑竹地 · 限时砍竹", "直接开始倒计时，连按空格掩声。", p => Required<VillageSpottedGrove>().PreviewVisit(p, true));
        Add("集市与支线", 2, "斑竹地 · 被黄狗发现", "直接看被抓和赔礼的结果。", p => Required<VillageSpottedGrove>().PreviewResult(p, true));
        Add("集市与支线", 2, "斑竹地 · 得手", "直接看两根斑竹入包的结果。", p => Required<VillageSpottedGrove>().PreviewResult(p, false));
        Add("集市与支线", 2, "村口 · 黑衣小贩出摊", "从 17:59 开始，观察到点出现和提醒。",
            p => MoveNear(p, GameObject.Find("村口大爷").transform.position + Vector3.left * 2),
            s => s.Order.AdvanceTime(NightMarketOpeningHour * 60 - 1 - s.Order.minuteOfDay));
        Market("黑衣小贩 · 夜市", 2, Role.NightTrader, "18:00，带有正常竹丝和残次竹丝。",
            s => { s.Order.PracticeNight(); s.Tracked = s.Craft = BambooCraftProgress.PracticeThreads(ThreadBundle, ScrapBundle); });
        Market("小皮的水桶 · 倒增白剂", 2, Role.XiaoPiBucket, "已从夜市购入增白剂。",
            s => { s.Order.PracticeNight(); Check(s.Order.TryBuyBrightener(), "购买增白剂"); });

        string[] reviews = { "服务态度", "交货速度", "最后一句", "改稿与署名" };
        for (int i = 0; i < reviews.Length; i++)
        {
            int row = i;
            Add("北街奇遇", 2, "小白的五星好评 · " + reviews[i], "茶客徐姐请你代笔。", p => Talk<NorthStreetDialogue>(p, "茶客徐姐"),
                s => { for (int j = 0; j < row; j++) s.Order.DraftReview(j, 1); });
        }
        foreach (bool remove in new[] { false, true })
            Add("北街奇遇", 2, "小白的五星好评 · " + (remove ? "徐姐补署名" : "原稿照发"), "从徐姐付稿费的对话开始。",
                p => Talk<NorthStreetDialogue>(p, "茶客徐姐").SignReview(remove),
                s => { for (int j = 0; j < 3; j++) s.Order.DraftReview(j, 1); });
        Add("北街奇遇", 3, "北街风波 · 斗殴前对话", "阿旺冒用七坨的名字。", p => Talk<NorthStreetDialogue>(p, "北街阿旺"));
        Add("北街奇遇", 3, "北街风波 · 好评被冒用", "已完成徐姐的代写任务。", p => Talk<NorthStreetDialogue>(p, "北街阿旺"),
            s => s.Order.PracticeReview());
        Add("北街奇遇", 3, "北街过招 · 街头斗殴", "直接开始抢回回执。", p => Talk<NorthStreetDialogue>(p, "北街阿旺").StartMatch());
        for (int i = 0; i < 3; i++)
        {
            int round = i;
            Add("北街奇遇", 4, "请证明你不是狗 · 第" + (i + 1) + "问", "村口登记员发放返乡补贴。",
                p => Talk<NorthStreetDialogue>(p, "补贴登记员"),
                s => { for (int j = 0; j < round; j++) Check(s.Order.AnswerRegistrar(true), "登记"); });
        }

        foreach (bool review in new[] { false, true })
            Add("北街奇遇", 4, "请证明你不是狗 · " + (review ? "好评作证" : "回执作证"), "登记员发放补贴，七坨叼着奖牌路过。",
                p => Talk<NorthStreetDialogue>(p, "补贴登记员"), s => {
                    if (review) s.Order.PracticeReview();
                    for (int j = 0; j < 3; j++) Check(s.Order.AnswerRegistrar(true), "登记");
                });

        WorkshopCustomerDialogue Guest(PlayerController p, string name) => Talk<WorkshopCustomerDialogue>(p, name);
        Add("老周返修", 4, "老周 · 新帘要求", "先听老周讲试捞要求。", p => Guest(p, "老周"), phase: Start.Order);
        void Zhou(string title, ZhouPoint at, bool follows = true, bool pull = false, QualityGrade grade = QualityGrade.A) =>
            Add("老周返修", 4, title, "院中交接，后续可连着做。", p => {
                var guest = Guest(p, "老周");
                if (pull) guest.BeginPull(Current);
            }, s => s.Order.PrepareZhou(at, follows, grade));
        Zhou("院子 · 交新帘试捞", ZhouPoint.Trial);
        Zhou("下帘试捞 · 稳水线", ZhouPoint.Trial, pull: true);
        Zhou("薄角跟帘转 · 拉平松边", ZhouPoint.Diagnose);
        Zhou("薄角留原地 · 调夹架", ZhouPoint.Diagnose, follows: false);
        Zhou("旧帘 · 补断线", ZhouPoint.Thread);
        Zhou("旧帘 · 压翘边", ZhouPoint.Warp);
        Zhou("三张验收 · 达标", ZhouPoint.Accept);
        Zhou("三张验收 · 未达标", ZhouPoint.Accept, grade: QualityGrade.C);

        foreach (bool batch in new[] { false, true })
            Add("老周返修", 4, batch ? "一起按样验 · 回执" : "分开验收 · 回执", "查看实收金额，听老周向舅舅讨烟。",
                p => Guest(p, "老周").Sign(Current, batch), s => s.Order.PrepareZhou(ZhouPoint.Accept));

        const string Lesson = "艾琳教学";
        Add(Lesson, 5, "艾琳 · 选样帘", "备齐前几天的五种留样，可选加教扎花。", p => Guest(p, "艾琳"));
        Add(Lesson, 5, "艾琳 · 跟随去工坊", "从院子出发。", InYard, s => s.Order.PracticeLesson(LessonBeat.Scrape));
        Add(Lesson, 5, "示范刮青", "进入师徒刮青环节。", OpenBamboo, s => s.Order.PracticeLesson(LessonBeat.Scrape), Shop);
        Add(Lesson, 5, "示范编素帘", "进入师徒编帘环节。", p => OpenRhythm(p, true), s => s.Order.PracticeLesson(LessonBeat.Weave), Shop);
        Add(Lesson, 5, "加教扎花", "已选择加教纹样。", p => OpenPattern(p, CurtainPatternKind.TiedFlower),
            s => s.Order.PracticeLesson(LessonBeat.Pattern, extra: true), Shop);
        foreach (string fault in new[] { "就这样", "反过来", "贴样稿" })
            Add(Lesson, 5, "扎花点评 · " + fault, "向艾琳解释纹样结果。", p => Guest(p, "艾琳"),
                s => s.Order.PracticeLesson(LessonBeat.Advice, extra: true, fault: fault), Shop);
        void Paper(string title, int step, bool pull = false) => Add(Lesson, 5, title, "可继续完成后面的制纸步骤。",
            p => { var guest = Guest(p, "艾琳"); if (pull) guest.BeginPull(Current); },
            s => s.Order.PracticeLesson(LessonBeat.Advice, step), Shop);
        Paper("提醒放平", 0);
        Paper("捞纸 · 稳水线", 0, true);
        Paper("揭纸", 1);
        Paper("盖村印", 2);
        Paper("纸的去向 · 带走、挂起或夹进手册", 3);
        Add(Lesson, 5, "工坊 · 看挂起来的纸", "已把纸留在工坊。", setup: s => s.Order.PracticePaper(PaperDestination.Workshop), scene: Shop);
        Add(Lesson, 5, "手册 · 夹进来的纸", "查看盖印后留在手册的记录。", p => Required<WorkshopHudV2>().Open("手册"),
            s => s.Order.PracticePaper(PaperDestination.Journal), Shop);
        Add(Lesson, 5, "舅舅 · 教学后交谈", "从院中对话进入总账。", p => Talk<TemporaryDialogueEntryPoint>(p, "舅舅"),
            s => s.Order.PracticePaper());

        void Ending(string title, int rank, bool? share = null, bool? stay = null,
            PaperDestination destination = PaperDestination.Visitor) =>
            Add("收工与结局", 5, title, "使用临时五日账目，进入对应的结局分支。",
                p => {
                    var overlay = Required<WorkshopDayOverlay>();
                    overlay.Refresh(true);
                    overlay.LeaveReport();
                    if (share.HasValue) overlay.ChooseEnding(share.Value);
                    if (stay.HasValue) overlay.ChooseEnding(stay.Value);
                }, s => s.Order.PracticeReport(rank, destination));
        Ending("记录留在哪 · 独得第一", 1);
        Ending("记录留在哪 · 并列第一", 0);
        Ending("记录留在哪 · 未夺冠", 2);
        Ending("明天去哪儿 · 记录留工坊", 1, true);
        Ending("明天去哪儿 · 随身带记录", 1, false);
        Ending("留村结局 · 下一张帘", 1, true, true);
        Ending("出村结局 · 路还长", 1, false, false);
        Ending("留村结局 · 带走记录、纸留工坊", 1, false, true, PaperDestination.Workshop);
        Ending("出村结局 · 记录留工坊、纸夹手册", 1, true, false, PaperDestination.Journal);
        Add("收工与结局", 5, "未完成教学 · 午夜结算", "未完成教学时的日账和结局。", InYard,
            s => s.Order.AdvanceTime(s.Order.MinutesUntilClose));
        Add("收工与结局", 1, "小皮被扣款 · 午夜结算", "水桶支线对日账的影响。", InYard, s => {
            s.Order.Brightener = 1;
            Check(s.Order.TrySabotageXiaoPi(), "水桶");
            s.Order.AdvanceTime(s.Order.MinutesUntilClose);
        });

        const string UI = "界面与引导";
        Add(UI, 2, "工坊电脑 · 网店", "查看交易与库存。", p => SegmentPractice.OpenComputer(p, true), s => s.GreenBamboo = 3, Shop);
        foreach (string page in new[] { "背包", "手册", "小皮", WorkshopHudV2.DogName, "设置" })
            Add(UI, 3, page, "查看本次试玩的临时数据。", p => Required<WorkshopHudV2>().Open(page), s => {
                s.GreenBamboo = 2;
                s.Order.SpottedBamboo = 1;
                s.Order.PracticeCurtain(s.Order.RequestedSheet(0));
                s.Order.Journal.Meet("舅舅", s.Order.DayName, WorldSceneName);
            });
        Add(UI, 1, "新手引导 · 背包", "单独播放背包教学。", p => FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Backpack));
        Add(UI, 1, "新手引导 · 手册", "单独播放手册教学。", p => FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Handbook));
        Add(UI, 1, "新手引导 · 时间控制", "单独播放时钟教学。", p => FeatureTutorialOverlay.Request(FeatureTutorialOverlay.TimeControl));
        Add(UI, 2, "舅舅家 · 室内", "自由查看正屋和两侧出口。", scene: HomeScenePath);
        Add(UI, 2, "工坊 · 自由操作", "已备青竹、斑竹、竹丝和各阶段帘子。", setup: s => {
            s.GreenBamboo = 4;
            s.Order.SpottedBamboo = 2;
            s.Tracked = s.Craft = BambooCraftProgress.PracticeThreads(300);
            s.Order.PracticeCurtain(state: CurtainState.Woven);
            s.Order.PracticeCurtain(state: CurtainState.Lacquered);
            s.Order.PracticeCurtain();
        }, scene: Shop);
        return entries.AsReadOnly();
    }
}
#endif
