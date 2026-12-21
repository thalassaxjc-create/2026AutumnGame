using System.Collections.Generic;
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
    const int GainLimit = 6;
    const int BackgroundWidth = 128;

    static readonly string[] MaterialNames =
    {
        "青竹", "粗竹片", "精竹片", "残次竹片", "竹条", "残次竹条", "竹丝", "残次竹丝"
    };

    readonly List<(string text, float until)> gains = new(GainLimit);
    readonly TMP_Text[] gainLabels = new TMP_Text[GainLimit];
    WorkshopDayOverlay dayOverlay;
    UnityAction openJournal;
    GameObject hud;
    GameObject bookNews;
    GameObject modal;
    InventoryPaperView inventoryPaper;
    TMP_Text funds;
    TMP_Text clock;
    TMP_Text day;
    TMP_Text body;
    TMP_Text secondColumn;
    RawImage portrait;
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
    int[] previousStock;
    int previousSpotted;
    int previousBrightener;
    int previousDried;
    WorkshopOrder displayedOrder;
    int orderRevision = -1;
    int curtainRevision = -1;

    public void Build(WorkshopDayOverlay overlay, UnityAction journalAction = null)
    {
        dayOverlay = overlay;
        openJournal = journalAction;
        RectTransform root = WorkshopStoryUI.Region(transform, "新版常驻HUD", new Rect(0, 0, 1, 1));
        hud = root.gameObject;
        Icon(root, "设置图标", new Rect(.022f, .895f, .045f, .083f), () => Open("设置"));
        Icon(root, "时间控制图标", new Rect(.073f, .895f, .045f, .083f), ToggleClock);
        var footerAsset=Resources.Load<WorkshopFooterView>("Hud2/WorkshopFooter");
        if(footerAsset==null)throw new System.InvalidOperationException("Missing Hud2/WorkshopFooter prefab.");
        var footer=Instantiate(footerAsset,root,false);
        footer.name="右下HUD预制体";
        // Only the outer shell follows the screen. Child layout stays authored in the prefab.
        var shell=(RectTransform)footer.transform;
        shell.anchorMin=Vector2.zero;shell.anchorMax=Vector2.one;shell.pivot=new Vector2(.5f,.5f);
        shell.offsetMin=shell.offsetMax=Vector2.zero;shell.localScale=Vector3.one;
        footer.backpack.onClick.AddListener(()=>Open("背包"));
        footer.journal.onClick.AddListener(()=>Open("手册"));
        footer.xiaoPi.onClick.AddListener(()=>Open("小皮"));
        footer.dog.onClick.AddListener(()=>Open(DogName));
        if(journalAction!=null)footer.journal.name="打开手册";
        bookNews = HandbookInk.Add(footer.journal.transform,"手册新记号",new Rect(.75f,.74f,.2f,.23f),
            HandbookInk.Motif.Dot).gameObject;
        bookNews.SetActive(false);
        funds=footer.funds;clock=footer.clock;day=footer.day;
        gameObject.AddComponent<FeatureTutorialOverlay>().Initialize(this, overlay, footer);
        for (int i = 0; i < gainLabels.Length; i++)
        {
            gainLabels[i] = Label(root, "材料获得提示 " + i,
                new Rect(0, 1, 0, 0), 25, TextAlignmentOptions.MidlineLeft);
            var rect = gainLabels[i].rectTransform;
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(650, 36);
        }

        LayoutGains(204);
        previousStock = ReadStock();
        previousSpotted = WorkshopOrder.Current?.SpottedBamboo ?? 0;
        previousBrightener = WorkshopOrder.Current?.Brightener ?? 0;
        previousDried = WorkshopOrder.Current?.DriedCurtains ?? 0;
        WorkshopInventory.Changed += OnStockChanged;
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

    void BuildModal()
    {
        var root = WorkshopStoryUI.Region(transform, "随身界面", new Rect(0, 0, 1, 1));
        modal = root.gameObject;
        WorkshopStoryUI.Panel(root, "遮罩", new Rect(0, 0, 1, 1), new Color32(26, 19, 13, 195), true);
        background = WorkshopStoryUI.Region(root, "背景虚化", new Rect(0, 0, 1, 1)).gameObject.AddComponent<RawImage>();
        background.color = new Color(.65f, .65f, .65f, 1);
        background.raycastTarget = false;
        background.enabled = false;

        Art(root, "深色框", new Rect(.27f, .12f, .46f, .78f));
        body = Label(root, "内容", new Rect(.34f, .24f, .30f, .49f), 29, TextAlignmentOptions.TopLeft);
        secondColumn = Label(root, "成品与其他材料", new Rect(.51f, .29f, .13f, .43f),
            26, TextAlignmentOptions.TopLeft);
        body.color = secondColumn.color = WorkshopStoryUI.Ink;
        body.lineSpacing = secondColumn.lineSpacing = 2f;
        portrait = Art(root, "小皮头像", new Rect(.38f, .36f, .24f, .35f));
        WorkshopStoryUI.Button(root, "关闭", "关闭", new Rect(.52f, .17f, .10f, .05f),
            WorkshopStoryUI.Green, 25, Close);
        save = Icon(root, "保存图标", new Rect(.4325f, .61f, .135f, .13f), SaveFromSettings);
        load = Icon(root, "读取图标", new Rect(.4325f, .425f, .135f, .13f), OpenSaveList);
        menu = Icon(root, "主菜单图标", new Rect(.4325f, .24f, .135f, .13f),
            () => GamePersistence.SaveMenuUI.Instance.AskReturnToMenu(ReturnToMenu));
        modal.SetActive(false);
    }

    public void Open(string page)
    {
        if (activePage != null)
        {
            Close();
            return;
        }
        if (WorkshopOrder.Current == null || GameFlowModalState.IsModalOpen || SceneTransitionState.IsLoading)
            return;

        dayOverlay.ClockExpanded = false;
        if (page == "手册")
        {
            openJournal?.Invoke();
            return;
        }

        activePage = page;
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
        portrait.gameObject.SetActive(isPerson);
        if (isPerson)
            SetArt(portrait, page + "头像");
#if UNITY_EDITOR
        // Segment rehearsals have no save context, including when leaving a minigame.
        if (isSettings) save.interactable = load.interactable = menu.interactable = !SegmentPractice.Active;
#endif
        save.gameObject.SetActive(isSettings);
        load.gameObject.SetActive(isSettings);
        menu.gameObject.SetActive(isSettings);
        secondColumn.gameObject.SetActive(isInventory);
        body.rectTransform.anchorMin = isPerson ? new Vector2(.37f, .255f) : new Vector2(.375f, .29f);
        body.rectTransform.anchorMax = isPerson ? new Vector2(.63f, .335f) : new Vector2(isInventory ? .50f : .625f, .72f);
        body.alignment = isPerson ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;
        body.fontSize = isInventory ? 26 : 29;
        RefreshPage(WorkshopOrder.Current);
        modal.transform.SetAsLastSibling();
        modal.SetActive(true);
        CaptureBackground();
        if (inventoryPaper == null) {
            var area = WorkshopStoryUI.Region(modal.transform, "新版背包", new Rect(.23f,.06f,.54f,.88f));
            inventoryPaper = area.gameObject.AddComponent<InventoryPaperView>(); inventoryPaper.Build();
        }
        inventoryPaper.gameObject.SetActive(isInventory);
        body.gameObject.SetActive(!isInventory); secondColumn.gameObject.SetActive(false);
        modal.transform.Find("深色框显示区域")?.gameObject.SetActive(!isInventory);
        modal.transform.Find("深色框")?.gameObject.SetActive(!isInventory);
        modal.transform.Find("关闭")?.gameObject.SetActive(!isInventory);
    }

    void CaptureBackground()
    {
        Camera sceneCamera = Camera.main;
        if (sceneCamera == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            return;

        if (backdrop == null)
        {
            int height = Mathf.Max(1, Mathf.RoundToInt(BackgroundWidth / sceneCamera.aspect));
            backdrop = new RenderTexture(BackgroundWidth, height, 16) { filterMode = FilterMode.Bilinear };
            backdrop.Create();
        }

        var previous = sceneCamera.targetTexture;
        try
        {
            sceneCamera.targetTexture = backdrop;
            sceneCamera.Render();
            background.texture = backdrop;
            background.enabled = true;
        }
        finally
        {
            sceneCamera.targetTexture = previous;
        }
    }

    public void Close()
    {
        if (activePage == null)
            return;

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
        if (hud == null || keyboard == null)
            return;

        if (GamePersistence.SaveMenuUI.ConsumesInput || FeatureTutorialOverlay.ConsumesInput) return;

        if (activePage != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
                Close();
            return;
        }

        if (!hud.activeSelf)
            return;
        if (keyboard.escapeKey.wasPressedThisFrame)
            dayOverlay.ClockExpanded = false;
        else if (keyboard.bKey.wasPressedThisFrame)
            Open("背包");
    }

    void LateUpdate()
    {
        WorkshopOrder order = WorkshopOrder.Current;
        if (hud == null)
            return;

        bool visible = order != null && order.CurrentPhase != WorkshopOrder.Phase.Opening &&
            activePage == null && (!GameFlowModalState.IsModalOpen || NpcDialogueInteraction.AnyDialogueOpen || FeatureTutorialOverlay.IsShowing) &&
            !SceneTransitionState.IsLoading;
        if (hud.activeSelf != visible)
            hud.SetActive(visible);
        if (order == null)
            return;

        if (displayedOrder != order || orderRevision != order.Revision || curtainRevision != order.CurtainRevision)
        {
            bookNews.SetActive(order.HasBookNews);
            if (displayedOrder == null || displayedOrder == order)
                AddGain("阴干素帘", order.DriedCurtains - previousDried);
            previousDried = order.DriedCurtains;
            displayedOrder = order;
            orderRevision = order.Revision;
            curtainRevision = order.CurtainRevision;
            AddGain("斑竹", order.SpottedBamboo - previousSpotted);
            AddGain("增白剂", order.Brightener - previousBrightener);
            previousSpotted = order.SpottedBamboo;
            previousBrightener = order.Brightener;
            funds.text = order.Funds.ToString();
            clock.text = $"{order.Hour:00}:{order.Minute:00}";
            day.text = $"天数 {order.Days:00}";
            if (activePage != null)
                RefreshPage(order);
        }

        for (int i = gains.Count - 1; i >= 0; i--)
        {
            if (!visible)
                gains[i] = (gains[i].text, gains[i].until + Time.unscaledDeltaTime);
            else if (gains[i].until < Time.unscaledTime)
                gains.RemoveAt(i);
        }
        for (int i = 0; i < gainLabels.Length; i++)
        {
            string label = i < gains.Count ? gains[i].text : "";
            if (gainLabels[i].text != label)
                gainLabels[i].text = label;
        }
    }

    void RefreshPage(WorkshopOrder order)
    {
        if (order == null)
            return;
        switch (activePage)
        {
            case "背包":
                body.text = $"材料\n完整青竹 ×{WorkshopInventory.GreenBamboo}\n粗竹片 ×{WorkshopInventory.RoughPieces}" +
                    $"\n精竹片 ×{WorkshopInventory.FinePieces}\n残次竹片 ×{WorkshopInventory.DefectivePieces}" +
                    $"\n竹条 ×{WorkshopInventory.BambooRods}\n残次竹条 ×{WorkshopInventory.DefectiveRods}" +
                    $"\n竹丝 ×{WorkshopInventory.BambooThreads}\n残次竹丝 ×{WorkshopInventory.DefectiveThreads}" +
                    $"\n其中斑竹丝 ×{WorkshopInventory.SpottedThreads}";
                secondColumn.text = $"斑竹 ×{order.SpottedBamboo}\n增白剂 ×{order.Brightener}\n\n成品" +
                    $"\n编好帘 ×{order.WovenCurtains}\n漆帘 ×{order.LacqueredCurtains}" +
                    $"\n阴干素帘 ×{order.PlainCurtains}\n花纹／包边帘 ×{order.FinishedCurtains}";
                break;
            case "小皮":
                body.text = $"小皮  ¥{order.XiaoPiFunds}";
                break;
            case DogName:
                body.text = $"{DogName}  ¥{order.XiaoBaiFunds}";
                break;
            case "设置":
                body.text = "";
                break;
        }
    }

    static int[] ReadStock() => new[]
    {
        WorkshopInventory.GreenBamboo, WorkshopInventory.RoughPieces, WorkshopInventory.FinePieces,
        WorkshopInventory.DefectivePieces, WorkshopInventory.BambooRods, WorkshopInventory.DefectiveRods,
        WorkshopInventory.BambooThreads, WorkshopInventory.DefectiveThreads
    };

    void OnStockChanged()
    {
        int[] next = ReadStock();
        for (int i = 0; i < next.Length; i++)
            AddGain(MaterialNames[i], next[i] - previousStock[i]);
        previousStock = next;
        if (activePage == "背包")
            RefreshPage(WorkshopOrder.Current);
    }

    internal void LayoutGains(float top)
    {
        for (int i = 0; i < gainLabels.Length; i++)
            gainLabels[i].rectTransform.anchoredPosition = new Vector2(46, -top - 40 * i);
    }

    internal float GainsBottom => gains.Count == 0 ? 0 :
        -gainLabels[0].rectTransform.anchoredPosition.y + gains.Count * 40;

    internal void ReserveGains(List<Rect> occupied, float canvasHeight)
    {
        foreach (var line in gainLabels)
        {
            if (!line.isActiveAndEnabled || string.IsNullOrEmpty(line.text)) continue;
            Vector2 origin = line.rectTransform.anchoredPosition;
            occupied.Add(new Rect(origin.x, canvasHeight + origin.y - 36, Mathf.Min(650, line.preferredWidth + 12), 36));
        }
    }

    void AddGain(string material, int quantity)
    {
        if (quantity <= 0)
            return;

        if (gains.Count == GainLimit)
            gains.RemoveAt(0);
        gains.Add(($"获得 {material} ×{quantity}", Time.unscaledTime + 5f + gains.Count * .6f));
    }

    void OnEnable()
    {
        if (previousStock == null)
            return;

        previousStock = ReadStock();
        WorkshopInventory.Changed += OnStockChanged;
    }

    void OnDisable()
    {
        WorkshopInventory.Changed -= OnStockChanged;
        Close();
    }

    void OnDestroy()
    {
        if (backdrop == null)
            return;

        backdrop.Release();
        Destroy(backdrop);
    }

    public static RawImage Art(Transform parent, string name, Rect anchors)
    {
        var region = WorkshopStoryUI.Region(parent, name + "显示区域", anchors);
        var image = WorkshopStoryUI.Region(region, name, new Rect(0, 0, 1, 1)).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        SetArt(image, name);
        return image;
    }

    internal static void SetArt(RawImage image, string name)
    {
        var texture = name == "读取图标" ? Resources.Load<Texture2D>("SaveUI/读取图标") : Resources.Load<Texture2D>("Hud2/" + name);
        image.texture = texture;
        if (texture == null)
            return;

        Rect crop = name switch
        {
            "七坨图标" => new Rect(817, 1428, 850, 870),
            "主菜单图标" or "保存图标" => new Rect(813, 1093, 1888, 692),
            "读取图标" => new Rect(805, 1086, 1913, 711),
            "小皮图标" => new Rect(650, 1574, 1113, 667),
            "常驻右下底边栏" => new Rect(41, 557, 1186, 150),
            "手册图标" => new Rect(820, 1320, 676, 732),
            "时间控制图标" => new Rect(1475, 1092, 685, 648),
            "背包图标" => new Rect(801, 1448, 848, 773),
            "设置图标" => new Rect(1403, 1125, 726, 734),
            _ => new Rect(0, 0, texture.width, texture.height)
        };
        image.uvRect = name switch
        {
            "七坨头像" => new Rect(.20715513f, .13873916f, .58256522f, .68830560f),
            "主角头像" => new Rect(.20699891f, .13870665f, .58256522f, .68837863f),
            "大爷头像" or "小皮头像" => new Rect(.20699891f, .13870665f, .58272145f, .68837863f),
            "头像背景" => new Rect(.20703125f, .13867188f, .58268229f, .68847656f),
            "深色框" => new Rect(.16586922f, .01993620f, .66905901f, .96331738f),
            "舅舅头像" => new Rect(.20703125f, .13873916f, .58265625f, .68830560f),
            _ => new Rect(crop.x / texture.width, crop.y / texture.height,
                crop.width / texture.width, crop.height / texture.height)
        };
        var fitter = image.GetComponent<AspectRatioFitter>();
        fitter.aspectRatio = image.uvRect.width * texture.width / (image.uvRect.height * texture.height);
    }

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
