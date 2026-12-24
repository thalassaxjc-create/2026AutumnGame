using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class VillageMarketDialogue : MonoBehaviour, IDialogueEntryPoint, IDialogueAvailability
{
    public enum Role { Blacksmith, TeaOwner, LiAunt, GoodsMerchant, Collector, NightTrader, XiaoPiBucket, OfficialSteward }

    const string TeaTitle = "茶摊的大学问";
    static readonly string[] TeaWords =
    {
        "骗走旧物的人", "请乡亲们", "上好的", "留意", "今晚", "一只茶杯", "以鉴宝为由", "送来"
    };
    static readonly int[] CorrectTeaOrder = { 1, 3, 6, 0 };

    [SerializeField] Role role;
    [SerializeField] GameObject appearance;

    readonly List<int> chosenWords = new(4);
    VillageActivityView view;
    PaperInspectionView paperInspectionView;
    NpcCharacter character;
    Action closedCallback;
    CursorLockMode previousCursorLock;
    bool previousCursorVisible;
    string feedback;
    bool viewingOfficialTip;
    bool firstGreeting;
    int displayedOrderRevision = -1;
    int displayedInventoryRevision = -1;

    public Role MerchantRole => role;
    internal GameObject BodyRoot => role == Role.XiaoPiBucket ? null : appearance;
    static bool BeforeFirstUncle(WorkshopOrder order) => order.Days == 1 &&
        order.CurrentPhase is WorkshopOrder.Phase.Village or WorkshopOrder.Phase.Home;

    public bool IsDialogueAvailable => WorkshopOrder.Current is { } order
        ? role switch
        {
            Role.TeaOwner => BeforeFirstUncle(order) || order.CanVisitTeaStall,
            Role.LiAunt => order.CanVisitSpottedGrove,
            Role.Collector => order.CollectorVisiting,
            Role.NightTrader => order.BlackMarketOpen,
            Role.XiaoPiBucket => order.CanDoSideQuests && order.HasCompletedFirstWeave,
            Role.Blacksmith or Role.GoodsMerchant => BeforeFirstUncle(order) || order.CanExplore,
            Role.OfficialSteward => BeforeFirstUncle(order) || order.OfficialStewardAvailable,
            _ => order.CanExplore
        }
        : false;

    // A shop stays usable even when all its conversations are known.
    internal bool? OutstandingRequest(WorkshopOrder order)
    {
        if (BeforeFirstUncle(order) && role is Role.TeaOwner or Role.OfficialSteward)
            return null;
        return role switch
        {
            Role.TeaOwner => !order.TeaNoticeCompleted ||
                (order.OfficialTipUnlocked && !order.HasOfficialTip && !order.OfficialJobCompleted),
            Role.OfficialSteward => order.CanInspectOfficialPaper,
            Role.Collector => order.CollectorAvailable,
            // With no bottle, the bucket only has one explanation to read.
            Role.XiaoPiBucket when order.XiaoPiSabotaged => false,
            Role.XiaoPiBucket when order.CanSabotageXiaoPi => true,
            _ => null
        };
    }

    public void Configure(Role value, GameObject model)
    {
        role = value;
        appearance = model;
    }

    void Awake()
    {
        character = GetComponent<NpcCharacter>();
        UpdateAppearance();
    }

    void Update()
    {
        UpdateAppearance();
        if (closedCallback != null && role is Role.NightTrader or Role.XiaoPiBucket)
        {
            if (!IsDialogueAvailable)
            {
                Close();
                return;
            }
            if (displayedOrderRevision != (WorkshopOrder.Current?.Revision ?? -1) ||
                displayedInventoryRevision != WorkshopInventory.Revision)
                Refresh();
        }
        if (closedCallback != null && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }

    void UpdateAppearance()
    {
        if (role is not (Role.NightTrader or Role.Collector or Role.OfficialSteward))
            return;
        bool visible = role == Role.OfficialSteward || IsDialogueAvailable || closedCallback != null;
        if (appearance != null && appearance.activeSelf != visible)
            appearance.SetActive(visible);
        character?.SetNameplateVisible(visible);
    }

    public bool TryBeginDialogue(NpcDialogueInteraction source, Action onDialogueClosed)
    {
        if (!IsDialogueAvailable || closedCallback != null)
            return false;
        var order = WorkshopOrder.Current;
        firstGreeting = false;
        if (BeforeFirstUncle(order))
        {
            if (role == Role.TeaOwner)
            {
                firstGreeting = !order.TeaOwnerGreeted;
                order.TeaOwnerGreeted = true;
            }
            else if (role == Role.OfficialSteward)
            {
                firstGreeting = !order.OfficialStewardGreeted;
                order.OfficialStewardGreeted = true;
            }
        }
        if (role == Role.TeaOwner && !BeforeFirstUncle(order))
            WorkshopOrder.Current?.AcceptTeaNotice();
        view ??= new VillageActivityView(transform, Close, alignSideDialogueBackground: true);
        feedback = null;
        viewingOfficialTip = false;
        chosenWords.Clear();
        closedCallback = onDialogueClosed;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Refresh();
        view.Root.SetActive(true);
        return true;
    }

    void Close()
    {
        if (closedCallback == null)
            return;
        if (paperInspectionView != null)
            paperInspectionView.Hide();
        view.Root.SetActive(false);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        Action callback = closedCallback;
        closedCallback = null;
        callback();
    }

    void OnDisable() => Close();

    string Message(string description) => string.IsNullOrEmpty(feedback) ? description : $"<color=#FFD589>{feedback}</color>";

    void Refresh()
    {
        var order = WorkshopOrder.Current;
        displayedOrderRevision = order?.Revision ?? -1;
        displayedInventoryRevision = WorkshopInventory.Revision;
        if (order == null)
        {
            view.SetContent("小皮的编帘水桶", $"小皮在这里给编帘用的线过水。\n想找增白剂，可以从村口开始正式游戏，{WorkshopOrder.NightMarketOpeningHour:00}:00 后找牌楼旁的黑衣小贩。");
            view.SetExpandedBody();
            return;
        }

        if (BeforeFirstUncle(order) && role is (Role.Blacksmith or Role.GoodsMerchant))
        {
            if (role == Role.Blacksmith)
                view.SetContent("铁匠", "铁匠：回来啦？你舅舅那把篾刀刚磨好。等你接了活，来挑把趁手的家伙。");
            else
                view.SetContent("杂货商", "杂货商：还记得这带斑点的竹子吗？编花纹帘可少不了它。接了活就来找我吧。");
            return;
        }

        if (BeforeFirstUncle(order) && role is (Role.TeaOwner or Role.OfficialSteward))
        {
            view.SetContent(role == Role.TeaOwner ? "王老板" : "府上管事",
                role == Role.TeaOwner
                    ? (firstGreeting ? "王老板：哟，大学生回来啦！一路辛苦，得空来喝碗茶。" : "王老板：去看你舅舅吧，茶摊随时欢迎你。")
                    : (firstGreeting ? "府上管事：这不是师傅家的外甥吗？回来了，一路辛苦。" : "府上管事：你舅舅在院里呢，快去看看他吧。"));
            return;
        }

        switch (role)
        {
            case Role.Blacksmith:
                ShowBlacksmith(order);
                break;

            case Role.TeaOwner:
                if (viewingOfficialTip)
                    ShowOfficialTip(order);
                else
                    ShowTea(order);
                break;

            case Role.OfficialSteward:
                ShowOfficialSteward(order);
                break;

            case Role.LiAunt:
                string grove = order.SpottedGroveHarvested ? "竹丛少了两根。谁动了我的斑竹？" :
                    order.GroveAttemptEnded ? "还敢来？黄狗可记得你的味道。" :
                    "我家的斑竹有黄狗看着。想做花纹帘，去集市买，一百元一根。";
                view.SetContent("李婶的斑竹", "李婶：" + grove);
                break;

            case Role.GoodsMerchant:
                view.SetContent("集市杂货摊", Message($"整张帘用斑竹，舅舅按<color=#FFD589>双倍价</color>验收。\n斑竹 {order.SpottedBamboo} 根    余额 {order.Funds} 元"));
                view.SetOption(0, $"买 1 根斑竹  ¥{WorkshopOrder.SpottedBambooPurchasePrice}",
                    () => Trade(order.TryBuySpottedBamboo, "买入 1 根斑竹。"),
                    order.CanExplore && order.Funds >= WorkshopOrder.SpottedBambooPurchasePrice);
                view.SetOption(1, $"卖 1 根斑竹  +¥{WorkshopOrder.SpottedBambooSalePrice}",
                    () => Trade(order.TrySellSpottedBamboo, $"卖出斑竹，收入 {WorkshopOrder.SpottedBambooSalePrice} 元。"),
                    order.CanExplore && order.SpottedBamboo > 0);
                break;

            case Role.Collector:
                ShowCollector(order);
                break;

            case Role.NightTrader:
                view.SetContent("夜市交易", Message($"残丝 {WorkshopInventory.DefectiveThreads} 根    竹丝 {WorkshopInventory.BambooThreads} 根    增白剂 {order.Brightener} 瓶\n增白剂会伤纸，别让旁人看见。"));
                view.SetOption(0, $"卖 {WorkshopOrder.ScrapBundle} 根残次竹丝  +¥{WorkshopOrder.ScrapBundlePrice}",
                    () => Trade(() => order.TrySellThreads(true), $"卖出一把残次竹丝，收入 {WorkshopOrder.ScrapBundlePrice} 元。"),
                    order.BlackMarketOpen && WorkshopInventory.DefectiveThreads >= WorkshopOrder.ScrapBundle);
                view.SetOption(1, $"卖 {WorkshopOrder.ThreadBundle} 根竹丝  +¥{WorkshopOrder.ThreadBundlePrice}",
                    () => Trade(() => order.TrySellThreads(false), $"卖出一捆竹丝，收入 {WorkshopOrder.ThreadBundlePrice} 元。"),
                    order.BlackMarketOpen && WorkshopInventory.BambooThreads >= WorkshopOrder.ThreadBundle);
                view.SetOption(2, $"买特效增白剂  ¥{WorkshopOrder.BrightenerPrice}",
                    () => Trade(order.TryBuyBrightener, "增白剂收好了。小皮的水桶就在编帘台旁。"),
                    order.BlackMarketOpen && order.Funds >= WorkshopOrder.BrightenerPrice);
                break;

            case Role.XiaoPiBucket:
                view.SetContent("小皮的编帘水桶", Message(order.XiaoPiSabotaged
                    ? "水面已经发白，今晚验货小皮要少拿 100 元。"
                    : "倒入一瓶增白剂，帘子会发白。小皮今晚会被扣 100 元。" +
                      (order.Brightener == 0 ? $"\n{WorkshopOrder.NightMarketOpeningHour:00}:00 后，村口小贩有卖。" : "")));
                view.SetExpandedBody();
                if (!order.XiaoPiSabotaged)
                    view.SetPrimary("偷偷倒入 1 瓶", () => Trade(order.TrySabotageXiaoPi, "用掉了 1 瓶增白剂。"),
                        order.CanSabotageXiaoPi);
                break;
        }
    }

    void ShowBlacksmith(WorkshopOrder order)
    {
        string receipt = string.IsNullOrEmpty(feedback) ? $"青竹 {WorkshopInventory.GreenBamboo} 根，每根回收 {WorkshopOrder.GreenBambooSalePrice} 元" : feedback;
        view.SetContent("铁匠铺", $"余额 {order.Funds} 元　·　{receipt}");
        view.SetOption(0, "卖 1 根青竹", () => Trade(order.TrySellGreenBamboo, $"卖出青竹，收入 {WorkshopOrder.GreenBambooSalePrice} 元。"),
            order.CanExplore && WorkshopInventory.GreenBamboo > 0);
        view.SetOption(1, order.HasDrawingComb ? "双排丝梳 · 已装备" : $"双排丝梳  ¥{WorkshopOrder.DrawingCombPrice}",
            () => Trade(order.TryBuyDrawingComb, "双排丝梳已装到篾竹台。"),
            !order.HasDrawingComb && order.Funds >= WorkshopOrder.DrawingCombPrice);
        view.SetOption(2, order.HasUpgradedKnife ? "篾刀 · 已装备" : $"好一点的篾刀  ¥{WorkshopOrder.KnifeUpgradePrice}",
            () => Trade(order.TryBuyKnifeUpgrade, "黄铜嵌边篾刀已装到篾竹台。"),
            !order.HasUpgradedKnife && order.Funds >= WorkshopOrder.KnifeUpgradePrice);
        view.SetOption(3, order.HasAutomaticShuttle ? "木梭 · 已装备" : $"自动绑线木梭  ¥{WorkshopOrder.ShuttleUpgradePrice}",
            () => Trade(order.TryBuyShuttleUpgrade, "自动绑线木梭已装到编帘台。"),
            !order.HasAutomaticShuttle && order.Funds >= WorkshopOrder.ShuttleUpgradePrice);
        view.ShowTool(1, false, "双排并抽，下一批只需抽丝一次，一轮处理 100 根。", comb: true);
        view.ShowTool(2, false, "一次剐青四片。剑门减到五道，刀口更宽。");
        view.ShowTool(3, true, $"编帘可获 S+，成品综合 S+ 加价 {order.SPlusPremiumPercent}%。");
    }

    internal void OpenTeaTip()
    {
        viewingOfficialTip = true;
        feedback = null;
        Refresh();
    }

    void ShowOfficialTip(WorkshopOrder order)
    {
        string description = order.OfficialJobCompleted ? "府上的纸验完了，管事已经结清工钱。"
            : order.HasOfficialTip
            ? $"<color=#FFD589>{WorkshopOrder.OfficialOpeningHour:00}:00 后</color>，到中街溪边的府门找管事验纸。"
            : $"府里缺个验纸的人。付了茶钱，我给你带个准信。\n茶钱 <color=#FFD589>{WorkshopOrder.OfficialTipPrice} 元</color>　身上 {order.Funds} 元";
        view.SetContent("府上的消息", Message(description));
        view.SetHeaderAction("返回告示", () => { viewingOfficialTip = false; feedback = null; Refresh(); });
        if (!order.HasOfficialTip)
            view.SetPrimary($"打听消息  ¥{WorkshopOrder.OfficialTipPrice}",
                () => Trade(order.TryBuyOfficialTip, $"{WorkshopOrder.OfficialOpeningHour:00}:00 后，到中街溪边的府门找管事验纸。"), order.CanBuyOfficialTip);
    }

    void ShowOfficialSteward(WorkshopOrder order)
    {
        if (order.OfficialJobCompleted)
        {
            view.SetContent("高官府上 · 验纸", $"管事：这批纸已经分好了，本次到账 {order.OfficialJobPay} 元。\n余额 ¥{order.Funds}");
            return;
        }
        string description = $"帮我验一验这 {PaperInspectionRound.SheetCount} 张宣纸。<color=#FFD589>分对一张 {WorkshopOrder.OfficialPaperPay} 元</color>。";
        if (!order.CanInspectOfficialPaper) description += "明晚再来吧。";
        view.SetContent("高官府上 · 验纸", description);
        string action = order.OfficialInspection?.Inspected > 0 ? "继续验纸" : "开始验纸";
        view.SetPrimary(action, OpenOfficialInspection, order.CanInspectOfficialPaper);
    }

    internal void OpenOfficialInspection()
    {
        var order = WorkshopOrder.Current;
        var inspection = order?.OpenOfficialInspection();
        if (inspection == null)
        {
            Refresh();
            return;
        }
        view.Root.SetActive(false);
        paperInspectionView ??= PaperInspectionView.Create(transform, Close);
        paperInspectionView.Open(order, inspection);
    }

    void ShowTeaTipButton(WorkshopOrder order)
    {
        if (!order.OfficialTipUnlocked || order.OfficialJobCompleted) return;
        string label = order.HasOfficialTip ? "府上差事" : "打听消息";
        if (order.TeaNoticeCompleted)
            view.SetPrimary(label, OpenTeaTip);
        else
            view.SetHeaderAction(label, OpenTeaTip);
    }

    void ShowTea(WorkshopOrder order)
    {
        if (order.TeaNoticeCompleted)
        {
            string tip = order.CollectorComingTomorrow ? "明天去<color=#FFD589>集市东头</color>，有富商收 A 级以上的罗纹帘。"
                : order.CollectorVisiting ? "富商就在<color=#FFD589>集市东头</color>，收 A 级以上的罗纹帘。" : "";
            string news = order.OfficialTipUnlocked && !order.HasOfficialTip && !order.OfficialJobCompleted
                ? "府里有个<color=#FFD589>验纸的差事</color>，想打听打听吗？"
                : "告示贴好了！这下乡亲们不会上当了。";
            view.SetContent(TeaTitle, string.IsNullOrEmpty(tip) ? news : news + "\n" + tip);
            ShowTeaTipButton(order);
            return;
        }

        string sentence = string.Join("  ", chosenWords.ConvertAll(index => TeaWords[index]));
        for (int i = chosenWords.Count; i < CorrectTeaOrder.Length; i++) sentence += "  ____";
        bool complete = chosenWords.Count == CorrectTeaOrder.Length;
        bool valid = complete;
        for (int i = 0; i < chosenWords.Count; i++)
            valid &= chosenWords[i] == CorrectTeaOrder[i];
        string advice = complete && !valid ? "句子还不通顺，先想想这张告示是写给谁的。"
            : "有人借鉴宝骗走了我的茶壶。帮我挑<color=#FFD589>四个词组</color>，写张告示提醒乡亲们。";
        if (order.OfficialTipUnlocked && !order.HasOfficialTip && !order.OfficialJobCompleted)
            advice += "  <color=#FFD589>也能打听府上的消息。</color>";
        view.SetContent(TeaTitle, Message(advice));
        for (int i = 0; i < TeaWords.Length; i++)
        {
            int index = i;
            view.SetOption(i, TeaWords[i], () =>
            {
                if (chosenWords.Count < CorrectTeaOrder.Length && !chosenWords.Contains(index))
                    chosenWords.Add(index);
                feedback = null;
                ShowTea(order);
            }, !chosenWords.Contains(i) && chosenWords.Count < CorrectTeaOrder.Length);
        }
        view.SetClear(() =>
        {
            chosenWords.Clear();
            feedback = null;
            ShowTea(order);
        }, chosenWords.Count > 0);
        view.SetTeaDraft($"{sentence}", () =>
        {
            if (chosenWords.Count > 0) chosenWords.RemoveAt(chosenWords.Count - 1);
            feedback = null;
            ShowTea(order);
        }, chosenWords.Count > 0);
        view.SetPrimary("贴告示", () => PostTeaNotice(order), valid);
        ShowTeaTipButton(order);
    }

    void PostTeaNotice(WorkshopOrder order)
    {
        if (chosenWords.Count != CorrectTeaOrder.Length)
            return;
        for (int i = 0; i < CorrectTeaOrder.Length; i++)
            if (chosenWords[i] != CorrectTeaOrder[i]) return;
        if (order.TryFinishTeaNotice())
        {
            WorkshopReceipt.Show("茶水费", WorkshopOrder.TeaNoticeReward);
            feedback = null;
        }
        else feedback = "天晚了，得等明早再贴。";
        Refresh();
    }

    void ShowCollector(WorkshopOrder order)
    {
        WorkshopOrder.QualityGrade? grade = order.CollectorCurtainGrade;
        bool eligible = grade.HasValue && grade.Value <= WorkshopOrder.QualityGrade.A;
        if (order.CollectorBoughtToday)
        {
            view.SetContent("富商收购罗纹帘", "今天这一张就够了。多谢！");
            return;
        }
        string offer = eligible ? $"报价 {order.CollectorOffer} 元" : "暂无符合要求的帘子";
        view.SetContent("富商收购罗纹帘", Message(
            $"富商：收一张<color=#FFD589>A 级及以上的罗纹帘</color>，底价 {WorkshopOrder.CollectorBasePrice} 元。\n" +
            $"手上罗纹帘 {(grade.HasValue ? WorkshopOrder.GradeText(grade.Value) : "无")}    {offer}"));
        view.SetPrimary("出售罗纹帘", () => Trade(order.TrySellToCollector, null), order.CollectorAvailable && eligible);
    }

    void Trade(Func<bool> transact, string success, string failure = "当前无法交易。")
    {
        int before = WorkshopOrder.Current.Funds;
        bool done = transact();
        int paid = WorkshopOrder.Current.Funds - before;
        feedback = done ? success : failure;
        if (done && paid > 0)
        {
            feedback = null;
            WorkshopReceipt.Show(role == Role.Collector ? "帘款" : "货款", paid);
        }
        Refresh();
    }
}
