using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Displays live order data, inventory changes and the village shortcuts.</summary>
[DefaultExecutionOrder(200)]
public sealed class WorkshopHudV2 : MonoBehaviour
{
    internal const string DogName = "七坨";
    const int BackgroundWidth = 128;
    static int dismissedFrame = -1;
    internal static bool DismissedThisFrame => dismissedFrame == Time.frameCount;
    internal static void ConsumeDismissal() => dismissedFrame = Time.frameCount;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDismissal() => dismissedFrame = -1;

    GameObject bagNews;
    WorkshopDayOverlay dayOverlay;
    UnityAction openJournal;
    GameObject hud;
    GameObject bookNews;
    GameObject modal;
    RectTransform frame;
    int openedFrame;
    InventoryPaperView inventoryPaper;
    TMP_Text funds;
    TMP_Text clock;
    TMP_Text day;
    TMP_Text body;
    RectTransform preferences;
    TMP_Text volume;
    Text motion;
    bool escapedFromWorld;
    float bagPulse, bookPulse;
    RawImage portrait;
    float portraitStart = -1f;
    Button swapBlank, dogTrail;
    Text trailCaption;
    WorkshopJourney.Errand nose;
    Button closePage;
    RawImage background;
    Button save;
    Button menu;
    Button load;
    System.IDisposable settingsPause;
    RenderTexture backdrop;
    PlayerController player;
    bool playerEnabled;
    bool cursorVisible;
    CursorLockMode cursorLock;
    string activePage;
    WorkshopOrder displayedOrder;
    int orderRevision = -1;
    int curtainRevision = -1;

    public void Build(WorkshopDayOverlay overlay, UnityAction journalAction = null, UnityAction openMap = null)
    {
        dayOverlay = overlay;
        openJournal = journalAction;
        RectTransform root = WorkshopStoryUI.Region(transform, "新版常驻HUD", new Rect(0, 0, 1, 1));
        hud = root.gameObject;
        var settingsIcon = Icon(root, "设置图标", new Rect(.022f, .895f, .045f, .083f), () => Open("设置"));
        var timeIcon = Icon(root, "时间控制图标", new Rect(.073f, .895f, .045f, .083f), ToggleClock);
        HudSlipHint.Attach(settingsIcon, "设置与存档  ·  Esc", overlay, 1);
        HudSlipHint.Attach(timeIcon, "时钟与收工  ·  T", overlay, 2);
        var footerAsset=Resources.Load<WorkshopFooterView>("Hud2/WorkshopFooter");
        if(footerAsset==null)throw new System.InvalidOperationException("Missing Hud2/WorkshopFooter prefab.");
        var footer=Instantiate(footerAsset,root,false);
        footer.name="右下HUD预制体";
        var shell=(RectTransform)footer.transform;
        shell.anchorMin=Vector2.zero;shell.anchorMax=Vector2.one;shell.pivot=new Vector2(.5f,.5f);
        shell.offsetMin=shell.offsetMax=Vector2.zero;shell.localScale=Vector3.one;
        if (openMap != null)
        {
            // Leave the painted frame, coin, amount and clock at their authored positions.
            var icons = new[] { footer.backpack, footer.journal, footer.xiaoPi, footer.dog };
            for (int i = 0; i < icons.Length; i++)
            {
                var rt = (RectTransform)icons[i].transform;
                var slot = FooterSlot(i);
                rt.anchorMin = slot.min;
                rt.anchorMax = slot.max;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            var face = WorkshopStoryUI.Region(footer.dog.transform.parent, "地图图标", FooterSlot(4));
            var ink = face.gameObject.AddComponent<FoldedMapIcon>();
            var button = face.gameObject.AddComponent<PointerButton>();
            button.targetGraphic = ink;
            button.navigation = new Navigation {mode = Navigation.Mode.None};
            button.onClick.AddListener(() =>
            {
                if (GameFlowModalState.IsInteractionBlocked || FeatureTutorialOverlay.ConsumesInput) return;
                overlay.ClockExpanded = false;
                openMap();
            });
            HudSlipHint.Attach(button, "地图  ·  M", overlay);
        }
        footer.backpack.onClick.AddListener(()=>Open("背包"));
        footer.journal.onClick.AddListener(()=>Open("手册"));
        footer.xiaoPi.onClick.AddListener(()=>Open("小皮"));
        footer.dog.onClick.AddListener(()=>Open(DogName));
        HudSlipHint.Attach(footer.backpack, "背包  ·  B", overlay);
        HudSlipHint.Attach(footer.journal, "手册与落款  ·  N", overlay);
        HudSlipHint.Attach(footer.xiaoPi, "小皮  ·  P", overlay);
        HudSlipHint.Attach(footer.dog, "七坨  ·  Q 找线索", overlay);
        if(journalAction!=null)footer.journal.name="打开手册";
        bookNews = HandbookInk.Add(footer.journal.transform,"手册新记号",new Rect(.75f,.74f,.2f,.23f),
            HandbookInk.Motif.Dot).gameObject;
        bookNews.SetActive(false);
        funds=footer.funds;clock=footer.clock;day=footer.day;
        clock.raycastTarget = true;
        var dial = clock.gameObject.AddComponent<Button>();
        dial.transition = Selectable.Transition.None;
        dial.navigation = new Navigation { mode = Navigation.Mode.None };
        dial.onClick.AddListener(ToggleClock);
        gameObject.AddComponent<FeatureTutorialOverlay>().Initialize(this, overlay, footer);
        bagNews = HandbookInk.Add(footer.backpack.transform, "背包新物品", new Rect(.75f,.74f,.2f,.23f),
            HandbookInk.Motif.Dot).gameObject;
        bagNews.SetActive(false);
        BuildModal();
    }

#if UNITY_EDITOR
    public static void BuildFooterForMigration(Transform root)
    {
        // A single fixed reference-size group keeps artwork and text together at every aspect ratio.
        var footer=WorkshopStoryUI.Region(root,"右下HUD布局",new Rect(1,0,0,0));
        footer.pivot=new Vector2(1,0);footer.sizeDelta=new Vector2(1161.6f,151.2f);
        // Preserve footer geometry; render it above the dialogue's overlay (320).
        var footerCanvas=footer.gameObject.AddComponent<Canvas>();
        footerCanvas.overrideSorting=true;footerCanvas.sortingOrder=321;
        footer.gameObject.AddComponent<GraphicRaycaster>();
        var strip=Art(footer, "常驻右下底边栏", FooterRect(.395f, 0, .605f, .14f));
        ((RectTransform)strip.transform.parent).anchoredPosition += new Vector2(24,-18);
        Icon(footer, "背包图标", FooterRect(.47f, .015f, .06f, .09f), () => {});
        var journal = Icon(footer, "手册图标", FooterRect(.54f, .015f, .06f, .09f), () => {});

        Icon(footer, "小皮图标", FooterRect(.61f, .015f, .065f, .09f), () => {});
        Icon(footer, "七坨图标", FooterRect(.68f, .015f, .06f, .09f), () => {});
        Art(footer, "CurrencyIcon", FooterRect(.77f, .058f, .028f, .05f));
        var funds = Label(footer, "资金", FooterRect(.805f, .052f, .09f, .067f), 36, TextAlignmentOptions.MidlineLeft);
        var clock = Label(footer, "时间", FooterRect(.90f, .048f, .095f, .065f), 57);
        clock.font = GameUIFontSettings.Current.boldTMP;
        var day = Label(footer, "天数", FooterRect(.90f, .002f, .095f, .055f), 36);
    }
#endif

    static Rect FooterSlot(int index) => new Rect(.129f + .096f * index, .10714f, .082f, .64286f);

    void BuildModal()
    {
        var root = WorkshopStoryUI.Region(transform, "随身界面", new Rect(0, 0, 1, 1));
        modal = root.gameObject;
        WorkshopStoryUI.Panel(root, "遮罩", new Rect(0, 0, 1, 1), new Color32(26, 19, 13, 195), true);
        background = WorkshopStoryUI.Region(root, "背景虚化", new Rect(0, 0, 1, 1)).gameObject.AddComponent<RawImage>();
        background.color = new Color(.65f, .65f, .65f, 1);
        background.raycastTarget = false;
        background.enabled = false;

        frame = Art(root, "深色框", new Rect(.27f, .12f, .46f, .78f)).rectTransform;
        body = Label(frame, "内容", new Rect(.075f,.165f,.85f,.21f), 28);
        body.color = WorkshopStoryUI.Ink;
        body.enableAutoSizing = true;
        body.fontSizeMin = 19;
        body.fontSizeMax = 28;
        body.lineSpacing = 6;
        portrait = Art(frame, "小皮头像", new Rect(.095f,.411f,.81f,.46f));
        closePage = WorkshopStoryUI.Button(frame, "关闭", "返回游戏", new Rect(.313f,.056f,.374f,.077f),
            WorkshopStoryUI.Green, 25, Close);
        swapBlank = WorkshopStoryUI.Button(frame, "找小皮换帘", $"青竹 ×1 ＋ {WorkshopOrder.BlankPrice} 元换帘",
            new Rect(.445f,.056f,.46f,.077f), WorkshopStoryUI.Wood, 23, () =>
            {
                if (activePage == "小皮" && InWorkshop && WorkshopOrder.Current?.TryExchangeBlank() == true)
                    Close();
            });
        dogTrail = WorkshopStoryUI.Button(frame,"跟着七坨","跟它去",new Rect(.445f,.056f,.46f,.077f),
            WorkshopStoryUI.Green,25,FollowDog);
        trailCaption = dogTrail.GetComponentInChildren<Text>(true);
        BuildPreferences();
        save = Icon(frame, "保存图标", new Rect(.273f,.578f,.454f,.136f), SaveFromSettings);
        load = Icon(frame, "读取图标", new Rect(.273f,.385f,.454f,.136f), OpenSaveList);
        menu = Icon(frame, "主菜单图标", new Rect(.273f,.192f,.454f,.136f),
            () => GamePersistence.SaveMenuUI.Instance.AskReturnToMenu(ReturnToMenu));
        modal.SetActive(false);
    }

    void BuildPreferences()
    {
        preferences = PaperUI.Region(frame, "随身设置", new Rect(.105f,.742f,.79f,.221f));
        PaperUI.Text(preferences,"配乐","配乐音量",new Rect(0,.55f,.42f,.34f),26);
        volume = PaperUI.Text(preferences,"音量","",new Rect(.561f,.55f,.30f,.34f),27);
        PaperUI.Arrow(preferences,"调低配乐",new Rect(.413f,.533f,.15f,.375f),90,() => AdjustVolume(-1));
        PaperUI.Arrow(preferences,"调高配乐",new Rect(.859f,.533f,.15f,.375f),-90,() => AdjustVolume(1));
        PaperUI.Text(preferences,"印谱","手册动效",new Rect(0,.123f,.42f,.34f),26);
        var toggle = WorkshopStoryUI.Button(preferences,"切换手册动效","",new Rect(.485f,.145f,.45f,.292f),
            WorkshopStoryUI.Green,23,() =>
            {
                HandbookInk.ReduceMotion = !HandbookInk.ReduceMotion;
                RefreshPreferences();
            });
        motion = toggle.GetComponentInChildren<Text>();
        HandbookInk.Add(preferences,"分栏",new Rect(.025f,.012f,.95f,.012f),HandbookInk.Motif.Rule);
    }

    void AdjustVolume(int direction)
    {
        SceneBgmController.SetMusicVolume((Mathf.RoundToInt(SceneBgmController.MusicVolume * 10f) + direction) / 10f);
        RefreshPreferences();
    }

    void RefreshPreferences()
    {
        volume.text = Mathf.RoundToInt(SceneBgmController.MusicVolume*100f) + "%";
        motion.text = HandbookInk.ReduceMotion ? "减弱" : "标准";
    }

    public void Open(string page)
    {
        if (activePage != null)
        {
            Close();
            return;
        }
        if (WorkshopOrder.Current == null || GameFlowModalState.IsModalOpen || SceneTransitionState.IsLoading ||
            GamePersistence.GameSessionBootstrap.IsSwitching)
            return;

        dayOverlay.ClockExpanded = false;
        if (page == "手册")
        {
            openJournal?.Invoke();
            return;
        }

        activePage = page;
        openedFrame = Time.frameCount;
        player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            playerEnabled = player.enabled;
            player.enabled = false;
        }
        cursorVisible = Cursor.visible;
        cursorLock = Cursor.lockState;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        GameFlowModalState.Acquire(this);

        bool isPerson = page is "小皮" or DogName;
        bool isInventory = page == "背包";
        bool isSettings = page == "设置";
        if (isSettings) settingsPause = GamePersistence.SaveSafety.Pause("设置菜单已打开。");
        bool exchange = page == "小皮" && InWorkshop && WorkshopOrder.Current.CanExchangeBlank;
        swapBlank.gameObject.SetActive(exchange);
        closePage.GetComponentInChildren<Text>(true).text = exchange ? "自己编" : "返回游戏";
        dogTrail.gameObject.SetActive(false);
        SplitFooter(exchange);
        portrait.gameObject.SetActive(isPerson);
        if (isPerson)
        {
            SetArt(portrait, page + "头像");
            portraitStart = Time.unscaledTime;
            RevealPortrait();
        }
#if UNITY_EDITOR
        // Segment rehearsals have no save context, including when leaving a minigame.
        if (isSettings) save.interactable = load.interactable = menu.interactable = !SegmentPractice.Active;
#endif
        save.gameObject.SetActive(isSettings);
        load.gameObject.SetActive(isSettings);
        menu.gameObject.SetActive(isSettings);
        preferences.gameObject.SetActive(isSettings);
        if (isSettings) RefreshPreferences();
        body.gameObject.SetActive(isPerson);
        frame.gameObject.SetActive(!isInventory);
        RefreshPage(WorkshopOrder.Current);
        modal.transform.SetAsLastSibling();
        modal.SetActive(true);
        CaptureBackground();
        if (isInventory && inventoryPaper == null) {
            var area = WorkshopStoryUI.Region(modal.transform, "新版背包", new Rect(.23f,.06f,.54f,.88f));
            inventoryPaper = area.gameObject.AddComponent<InventoryPaperView>(); inventoryPaper.Build();
        }
        if (inventoryPaper != null) inventoryPaper.gameObject.SetActive(isInventory);
        if (isInventory) inventoryPaper.OpenFirstPage();
    }

    void SplitFooter(bool two)
    {
        var back=(RectTransform)closePage.transform;
        back.anchorMin = new Vector2(two ? .095f : .313f, .056f);
        back.anchorMax = new Vector2(two ? .41f : .687f, .133f);
    }

    void FollowDog()
    {
        var order=WorkshopOrder.Current;
        if (activePage != DogName || order == null || !WorkshopJourney.Available(order,nose)) return;
        order.PinOuting(nose == order.CurrentOuting() ? WorkshopJourney.Errand.None : nose);
        Close();
    }

    void CaptureBackground()
    {
        Camera sceneCamera = Camera.main;
        if (sceneCamera == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            return;

        int height = Mathf.Clamp(Mathf.RoundToInt(BackgroundWidth / Mathf.Max(.25f,sceneCamera.aspect)), 24, 320);
        if (backdrop && backdrop.height != height) ReleaseBackdrop();
        if (!backdrop)
        {
            backdrop = new RenderTexture(BackgroundWidth, height, 0)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                name = "随身页 · 远景", hideFlags = HideFlags.HideAndDontSave
            };
            backdrop.Create();
        }

        // Sample the foliage and small roof tiles before reducing the scene.
        // Only the final still frame is kept while reading. No per-frame blur.
        var previous = sceneCamera.targetTexture;
        var active = RenderTexture.active;
        RenderTexture full = null, half = null, soft = null;
        try
        {
            full = RenderTexture.GetTemporary(BackgroundWidth*4, height*4, 24);
            half = RenderTexture.GetTemporary(BackgroundWidth*2, height*2, 0);
            soft = RenderTexture.GetTemporary(BackgroundWidth/2, height/2, 0);
            full.filterMode = half.filterMode = soft.filterMode = FilterMode.Bilinear;
            soft.wrapMode = TextureWrapMode.Clamp;
            sceneCamera.targetTexture = full;
            sceneCamera.Render();
            Graphics.Blit(full,half);
            Graphics.Blit(half,backdrop);
            Graphics.Blit(backdrop,soft);
            Graphics.Blit(soft,backdrop);
            background.texture = backdrop;
            background.enabled = true;
        }
        finally
        {
            sceneCamera.targetTexture = previous;
            RenderTexture.active = active;
            if (soft) RenderTexture.ReleaseTemporary(soft);
            if (half) RenderTexture.ReleaseTemporary(half);
            if (full) RenderTexture.ReleaseTemporary(full);
        }
    }

    public void Close()
    {
        if (activePage == null)
            return;

        ConsumeDismissal();
        activePage = null;
        settingsPause?.Dispose(); settingsPause = null;
        modal.SetActive(false);
        background.enabled = false;
        if (player != null)
            player.enabled = playerEnabled;
        player = null;
        Cursor.visible = cursorVisible;
        Cursor.lockState = cursorLock;
        GameFlowModalState.Release(this, waitForInteractRelease: false);
    }

    void ToggleClock()
    {
        if (!GameFlowModalState.IsModalOpen && !SceneTransitionState.IsLoading)
            dayOverlay.ClockExpanded = !dayOverlay.ClockExpanded;
    }

    void ReturnToMenu()
    {
        Close();
        EndSession();
    }

    internal static void EndSession()
    {
        BambooCraftSession.ResetForNewGame();
        GreenBambooBag.ClearForNewGame();
        WorkshopInventory.StartFirstDay();
        WorkshopOrder.Current = null;
        SceneManager.LoadScene("MainMenu");
    }

    void OpenSaveList()
    {
        GamePersistence.SaveMenuUI.Instance.OpenList(true, () =>
        {
            // A failed scene load may have disabled/closed the original settings view during rollback.
            if (this != null && activePage == null) Open("设置");
        });
    }

    void SaveFromSettings()
    {
        // Synchronous capture: keep the view/player lock, release only this menu's safety restrictions for the call.
        settingsPause?.Dispose(); settingsPause = null;
        GameFlowModalState.Release(this, false);
        GamePersistence.SaveRequestResult result = null;
        try { result = GamePersistence.SaveManager.Instance?.SaveManual(); }
        finally
        {
            GameFlowModalState.Acquire(this);
            settingsPause = GamePersistence.SaveSafety.Pause("设置菜单已打开。");
        }
        GamePersistence.SaveMenuUI.Instance.Notify(result == null ? "当前游戏会话尚未就绪。" :
            result.Success ? "保存成功" : "保存失败：" + result.Message);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (hud == null)
            return;

        if (DismissedThisFrame || GamePersistence.SaveMenuUI.ConsumesInput || FeatureTutorialOverlay.ConsumesInput ||
            GamePersistence.GameSessionBootstrap.IsSwitching) return;

        if (activePage != null)
        {
            if (activePage == DogName && Time.frameCount != openedFrame && keyboard != null)
            {
                if (keyboard.qKey.wasPressedThisFrame) { Close(); return; }
            }
            bool bag = activePage == "背包";
            if (Time.frameCount != openedFrame && (keyboard?.escapeKey.wasPressedThisFrame == true ||
                (activePage == "小皮" && keyboard?.pKey.wasPressedThisFrame == true) ||
                (bag && keyboard?.bKey.wasPressedThisFrame == true) ||
                SharedGameUI.PressedOutside(bag ? inventoryPaper.Board : frame)))
                Close();
            return;
        }

        if (!hud.activeSelf || keyboard == null)
            return;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (dayOverlay.ClockExpanded) dayOverlay.ClockExpanded = false;
            else if (escapedFromWorld && !GameFlowModalState.IsInteractionBlocked && !VillageSpottedGrove.IsSneaking)
                Open("设置");
        }
        else if (keyboard.tKey.wasPressedThisFrame && escapedFromWorld && !GameFlowModalState.IsInteractionBlocked)
            ToggleClock();
        else if (keyboard.qKey.wasPressedThisFrame && escapedFromWorld && !GameFlowModalState.IsInteractionBlocked)
            Open(DogName);
        else if (keyboard.pKey.wasPressedThisFrame && escapedFromWorld && !GameFlowModalState.IsInteractionBlocked)
            Open("小皮");
        else if (keyboard.bKey.wasPressedThisFrame)
            Open("背包");
    }

    void RevealPortrait()
    {
        float t = HandbookInk.ReduceMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - portraitStart) / .28f);
        float tilt = Mathf.Sin(t * Mathf.PI) * (1f - t);
        portrait.rectTransform.localRotation = Quaternion.Euler(0,0,tilt * (activePage == DogName ? -5 : 2.5f));
        portrait.rectTransform.localScale = Vector3.one * (1f - .06f * (1f-t)*(1f-t) + .043f * tilt);
        if (t >= 1f) portraitStart = -1f;
    }

    void LateUpdate()
    {
        if (portraitStart >= 0f && activePage is ("小皮" or DogName)) RevealPortrait();
        WorkshopOrder order = WorkshopOrder.Current;
        if (hud == null)
            return;

        bool visible = order != null && order.CurrentPhase != WorkshopOrder.Phase.Opening &&
            activePage == null && (!GameFlowModalState.IsModalOpen || FeatureTutorialOverlay.IsShowing) &&
            !SceneTransitionState.IsLoading;
        if (hud.activeSelf != visible)
            hud.SetActive(visible);
        // A press that dismisses another interaction must not also bring up settings.
        escapedFromWorld = visible && !GameFlowModalState.IsModalOpen && !FeatureTutorialOverlay.ConsumesInput &&
            !GamePersistence.SaveMenuUI.ConsumesInput && !VillageSpottedGrove.IsSneaking;
        if (order == null)
            return;

        Notice(bagNews, order.BagUnread, visible, ref bagPulse);
        Notice(bookNews, order.HasBookNews, visible, ref bookPulse);
        if (displayedOrder != order || orderRevision != order.Revision || curtainRevision != order.CurtainRevision)
        {
            displayedOrder = order;
            orderRevision = order.Revision;
            curtainRevision = order.CurtainRevision;
            funds.text = order.Funds.ToString();
            clock.text = $"{order.Hour:00}:{order.Minute:00}";
            day.text = order.DayName;
            if (activePage != null)
                RefreshPage(order);
        }

    }

    static void Notice(GameObject dot, bool active, bool visible, ref float elapsed)
    {
        if (dot.activeSelf != active)
        {
            dot.SetActive(active);
            elapsed = 0;
            dot.transform.localScale = Vector3.one;
        }
        const float duration = .38f;
        if (!active || !visible || elapsed >= duration) return;
        elapsed = HandbookInk.ReduceMotion ? duration : Mathf.Min(duration, elapsed + Time.unscaledDeltaTime);
        dot.transform.localScale = Vector3.one * (1f + .33f * Mathf.Sin(Mathf.PI * elapsed / duration));
    }

    static bool InWorkshop => SceneManager.GetActiveScene().name == SceneTransitionState.WorkshopSceneName;

    void RefreshPage(WorkshopOrder order)
    {
        if (order == null)
            return;
        switch (activePage)
        {
            case "小皮":
                if (swapBlank.gameObject.activeSelf)
                {
                    body.text = "“这张 B 级帘坯，你接着刷。”\n" +
                        $"<color=#71321F><b>换后　你 {order.Funds - WorkshopOrder.BlankPrice} 元　小皮 {order.XiaoPiFunds + WorkshopOrder.BlankPrice} 元</b></color>\n" +
                        "<size=82%>工钱归小皮，今天不能再动他的水桶。</size>";
                    break;
                }
                string note = order.CanOfferBlank
                    ? !InWorkshop ? "“带根青竹来工坊，我有张帘坯。”"
                    : order.Funds < WorkshopOrder.BlankPrice ? $"“工钱得 {WorkshopOrder.BlankPrice} 元。这回得你自己编。”"
                    : $"“带一根青竹和 {WorkshopOrder.BlankPrice} 元来换 B 级帘坯。”"
                    : order.TookBlank ? "“咱俩合做，收尾就看你的了。”"
                    : order.XiaoPiSabotaged ? "“奇怪，今天桶里的水怎么白了？”" :
                    order.CanCollectDried ? "“你那张干了，再不收，我可先交了。”" :
                    order.Days <= 3 && order.DeliveredCount == 0 && order.IsDrying ?
                        $"“头张交了，第二张我能帮忙。\n一根青竹，另加 {WorkshopOrder.BlankPrice} 元工钱。”" :
                    order.IsDrying ? "“等它干，不如出门溜达一圈。”" :
                    order.Days == 4 ? "“转一转帘子再试，哪边薄就看清了。”" :
                    order.Days == 5 ? "“今天换你当师傅了。”" :
                    "“比手艺我奉陪，别动我的过水桶。”";
                body.text = $"<color=#76381F><b>小皮</b></color>　<size=84%>攒了 {order.XiaoPiFunds} 元</size>\n{note}";
                break;
            case DogName:
                nose = WorkshopJourney.DogTrail(order);
                bool trail = nose != WorkshopJourney.Errand.None;
                dogTrail.gameObject.SetActive(trail);
                SplitFooter(trail);
                if (trail) trailCaption.text = nose == order.CurrentOuting() ? "不跟了" : "跟它去";
                string clue = nose switch
                {
                    WorkshopJourney.Errand.Notice => "它把王老板的告示叼来了。",
                    WorkshopJourney.Errand.Review => "徐姐在茶摊喊它，它耳朵竖起来了。",
                    WorkshopJourney.Errand.Scuffle => order.JobDone(WorkshopOrder.StreetJob.Review)
                        ? "北街贴了你的好评，它冲着纸叫。"
                        : "它扯扯你裤脚，跑向北街铁匠铺。",
                    WorkshopJourney.Errand.Register => "它从村口叼来了一张补贴表。",
                    _ when order.HasPawPrint => "它爪上沾了纸浆。把纸举到光下看看。",

                    _ when order.JobDone(WorkshopOrder.StreetJob.Scholarship) => "牌子还叼着，尾巴已经翘到天上。",
                    _ when order.JobDone(WorkshopOrder.StreetJob.Scuffle) => "送货回执压在爪下，谁来都不给。",
                    _ when order.JobDone(WorkshopOrder.StreetJob.Review) => "守着那张五星好评，睡着都在摇尾巴。",
                    _ => "竹丝往嘴里一叼，就算开工了。"
                };
                body.text = $"<color=#76381F><b>{DogName}</b></color>　<size=84%>攒了 {order.XiaoBaiFunds} 元</size>\n{clue}";
                break;
            case "设置":
                body.text = "";
                break;
        }
    }

    void OnDisable() => Close();

    void OnDestroy() => ReleaseBackdrop();

    void ReleaseBackdrop()
    {
        if (!backdrop) return;
        if (background) background.texture = null;
        backdrop.Release();
        Destroy(backdrop);
        backdrop = null;
    }

    public static RawImage Art(Transform parent, string name, Rect anchors) =>
        HudArtwork.Art(parent, name, anchors);

    internal static void SetArt(RawImage image, string name) => HudArtwork.SetArt(image, name);

    static Button Icon(Transform parent, string name, Rect area, UnityAction action)
    {
        var hit = WorkshopStoryUI.Panel(parent, name + "按钮", area, Color.clear, true);
        hit.canvasRenderer.cullTransparentMesh = false;
        var icon = Art(hit.transform, name, new Rect(0, 0, 1, 1));
        var button = hit.gameObject.AddComponent<Button>();
        button.targetGraphic = icon;
        button.onClick.AddListener(action);
        return button;
    }

    static Rect FooterRect(float x,float y,float width,float height) =>
        new Rect((x-.395f)/.605f,y/.14f,width/.605f,height/.14f);

    static TMP_Text Label(Transform parent, string name, Rect anchors, float size,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var text = WorkshopStoryUI.Region(parent, name, anchors).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = GameUIFontSettings.Current?.regularTMP ?? TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }
}
