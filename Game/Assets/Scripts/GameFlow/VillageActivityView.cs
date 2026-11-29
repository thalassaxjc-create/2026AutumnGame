using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Shared screen for market conversations and short village activities.</summary>
internal sealed class VillageActivityView
{
    const int OptionCount = 8;
    readonly Text title;
    readonly Text body;
    readonly Button[] options = new Button[OptionCount];
    readonly Text[] optionLabels = new Text[OptionCount];
    readonly Button primary;
    readonly Text primaryLabel;
    readonly Button secondary;

    internal GameObject Root { get; }

    internal VillageActivityView(Transform parent, UnityAction close)
    {
        Root = new GameObject("村里活动", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Root.transform.SetParent(parent, false);
        var canvas = Root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = Root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        WorkshopStoryUI.EnsureEventSystem(Root.transform);
        var dim = WorkshopStoryUI.Panel(Root.transform, "遮罩", new Rect(0, 0, 1, 1),
            new Color32(26, 19, 13, 166), true);
        var card = WorkshopStoryUI.Panel(dim.transform, "告示与交易", new Rect(.702f, .12f, .263f, .88f),
            new Color32(45,40,36,225)).transform;
        var portrait=WorkshopHudV2.Art(card,"头像背景",new Rect(.055f,.60f,.89f,.37f));
        string speaker=parent.GetComponent<NpcCharacter>()?.DisplayName;
        string portraitName=speaker switch{"小皮"=>"小皮头像","七坨"=>"七坨头像","村口大爷"=>"大爷头像","舅舅"=>"舅舅头像",_=>null};
        portrait.texture=portraitName==null?null:Resources.Load<Texture2D>("Hud2/"+portraitName);
        portrait.color=portrait.texture!=null?Color.white:new Color(.72f,.88f,.95f);
        title = WorkshopStoryUI.Label(card, "标题", "", new Rect(.055f, .53f, .89f, .06f),
            28, WorkshopStoryUI.Paper, TextAnchor.MiddleLeft, true);
        body = WorkshopStoryUI.Label(card, "说明", "", new Rect(.055f, .32f, .89f, .20f),
            24, WorkshopStoryUI.Paper, TextAnchor.UpperLeft);

        for (int i = 0; i < options.Length; i++)
        {
            options[i] = WorkshopStoryUI.Button(card, "选项", "",
                new Rect(.06f + (i % 2) * .45f, .26f - (i / 2) * .05f, .43f, .046f),
                Color.clear, 22, NoAction);
            optionLabels[i] = options[i].GetComponentInChildren<Text>();
            optionLabels[i].color=Color.white;options[i].targetGraphic=optionLabels[i];
            var colors=options[i].colors;colors.normalColor=colors.selectedColor=Color.white;colors.highlightedColor=colors.pressedColor=new Color32(247,85,35,255);options[i].colors=colors;
        }
        WorkshopStoryUI.Button(card, "离开", "离开  Esc", new Rect(.06f, .035f, .27f, .078f),
            WorkshopStoryUI.Wood, 26, close);
        secondary = WorkshopStoryUI.Button(card, "清空词组", "清空", new Rect(.37f, .035f, .22f, .078f),
            WorkshopStoryUI.Wood, 26, NoAction);
        primary = WorkshopStoryUI.Button(card, "确认动作", "", new Rect(.64f, .035f, .30f, .078f),
            WorkshopStoryUI.Green, 27, NoAction);
        primaryLabel = primary.GetComponentInChildren<Text>();
        Root.SetActive(false);
    }

    internal void SetContent(string heading, string description)
    {
        title.text = heading;
        SetBody(description);
        foreach (Button option in options)
            option.gameObject.SetActive(false);
        primary.gameObject.SetActive(false);
        secondary.gameObject.SetActive(false);
    }

    internal void SetBody(string description) => body.text = description;

    internal void SetOption(int index, string caption, UnityAction action, bool enabled = true) =>
        Bind(options[index], optionLabels[index], caption, action, enabled);

    internal void SetPrimary(string caption, UnityAction action, bool enabled = true) =>
        Bind(primary, primaryLabel, caption, action, enabled);

    internal void SetClear(UnityAction action, bool enabled) => Bind(secondary, null, "清空", action, enabled);

    static void Bind(Button button, Text label, string caption, UnityAction action, bool enabled)
    {
        if (label != null)
            label.text = caption;
        button.gameObject.name = caption;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
        button.interactable = enabled;
        button.gameObject.SetActive(true);
    }

    static void NoAction() { }
}
