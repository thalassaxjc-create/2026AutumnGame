using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public sealed class DialoguePanelV2 : MonoBehaviour
{
    const int ChoiceCount = 8;
    readonly Button[] choices = new Button[ChoiceCount];
    readonly Text[] choiceLabels = new Text[ChoiceCount];
    Text body;
    Text hint;
    RawImage portrait;
    ScrollRect scroll;
    RectTransform viewport;
    RectTransform backgroundRect;
    string fallback;
    string shownPortrait;
    Action<int> choose;

    public void Build(Image panel, Text existing)
    {
        panel.rectTransform.anchorMin = new Vector2(.702f, .12f);
        panel.rectTransform.anchorMax = new Vector2(.965f, 1f);
        // Keep the existing content geometry (especially portrait size) unchanged.
        // Extend only the background behind the foreground footer.
        panel.color = Color.clear;
        var background=WorkshopStoryUI.Panel(panel.transform,"对话背景",new Rect(0,0,1,1),new Color32(45,40,36,225));
        backgroundRect=background.rectTransform;backgroundRect.SetAsFirstSibling();
        OnRectTransformDimensionsChange();

        body = existing;
        body.alignment = TextAnchor.UpperLeft;
        body.fontSize = 25;
        body.resizeTextForBestFit = false;
        var area = WorkshopStoryUI.Panel(panel.transform, "台词滚动区域", new Rect(.055f, .22f, .89f, .35f),
            Color.clear, true);
        viewport = area.rectTransform;
        area.gameObject.AddComponent<RectMask2D>();
        body.transform.SetParent(viewport, false);
        body.rectTransform.anchorMin = new Vector2(0f, 1f);
        body.rectTransform.anchorMax = Vector2.one;
        body.rectTransform.pivot = new Vector2(0f, 1f);
        body.rectTransform.anchoredPosition = Vector2.zero;
        body.rectTransform.sizeDelta = Vector2.zero;

        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = body.rectTransform;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 32;

        portrait = WorkshopHudV2.Art(panel.transform, "头像背景", new Rect(.055f, .60f, .89f, .37f));
        hint = WorkshopStoryUI.Label(panel.transform, "推进提示", "", new Rect(.055f, .13f, .89f, .07f),
            22, body.color, TextAnchor.LowerRight);
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            var button = WorkshopStoryUI.Button(panel.transform, "剧情选项 " + i, "",
                new Rect(.065f, .49f, .87f, .06f), Color.clear, 23, () => choose?.Invoke(index));
            var label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.color = Color.white;
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Color.white;
            colors.highlightedColor = colors.pressedColor = new Color32(247, 85, 35, 255);
            button.colors = colors;
            choices[i] = button;
            choiceLabels[i] = label;
            button.gameObject.SetActive(false);
        }
    }

    void OnRectTransformDimensionsChange()
    {
        if(backgroundRect==null)return;
        float height=((RectTransform)transform).rect.height;
        backgroundRect.offsetMin=new Vector2(0,-height*.12f);
    }

    public void ResetSpeaker(string value) => fallback = value;

    public void Display(string[] lines, int index, bool selecting, string[] options, int selected,
        string closeHint, Action<int> confirmChoice)
    {
        choose = selecting ? confirmChoice : null;
        index = Mathf.Clamp(index, 0, lines.Length - 1);
        string speaker = Speaker(lines[index]);
        bool systemNotice=!selecting&&lines[index].StartsWith("【主线任务");
        portrait.gameObject.SetActive(!systemNotice);
        viewport.anchorMax=new Vector2(.945f,systemNotice ? .92f : .57f);
        string asset = selecting ? "主角头像" : PortraitFor(speaker) ?? "头像背景";
        if (asset != shownPortrait)
        {
            shownPortrait = asset;
            WorkshopHudV2.SetArt(portrait, asset);
        }

        int visibleChoices = selecting ? Mathf.Min(options.Length, choices.Length) : 0;
        for (int i = 0; i < choices.Length; i++)
        {
            bool visible = i < visibleChoices;
            choices[i].gameObject.SetActive(visible);
            if (!visible)
                continue;

            var rect = (RectTransform)choices[i].transform;
            float spacing = Mathf.Min(.077f, .35f / visibleChoices);
            float top = .57f - i * spacing;
            rect.anchorMin = new Vector2(.065f, top - spacing + .002f);
            rect.anchorMax = new Vector2(.935f, top);
            choiceLabels[i].text = $"{(i == selected ? "▶ " : "")}[{i + 1}] {options[i]}";
        }
        hint.text = selecting ? "W/S 或方向键选择，E / Enter 确认" : closeHint;
        if (selecting)
        {
            body.text = "";
            return;
        }

        int first = index;
        while (first > 0 && Speaker(lines[first - 1]) == speaker)
            first--;
        var conversation = new StringBuilder();
        for (int i = first; i <= index; i++)
        {
            if (i > first)
                conversation.Append("\n\n");
            conversation.Append(Format(lines[i]));
        }

        body.text = conversation.ToString();
        Canvas.ForceUpdateCanvases();
        body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(viewport.rect.height, body.preferredHeight));
        scroll.verticalNormalizedPosition = 0f;
    }

    string Speaker(string line)
    {
        int split = line.IndexOf('：');
        return split >= 0 && split < 12 ? line.Substring(0, split) : fallback;
    }

    static string Format(string line)
    {
        int split = line.IndexOf('：');
        return split >= 0 && PortraitFor(line.Substring(0, split)) == "主角头像" ? line.Substring(split) : line;
    }

    internal static string PortraitFor(string speaker) => speaker switch
    {
        "村口大爷" => "大爷头像",
        "舅舅" or "舅爷" => "舅舅头像",
        "小皮" => "小皮头像",
        WorkshopHudV2.DogName => "七坨头像",
        "主角" or "主人公" or "我" => "主角头像",
        _ => null
    };
}
