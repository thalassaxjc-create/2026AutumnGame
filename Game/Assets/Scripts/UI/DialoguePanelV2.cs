using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class DialoguePanelV2 : MonoBehaviour, IPointerClickHandler
{
    const int ChoiceCount = 8;
    readonly Button[] choices = new Button[ChoiceCount];
    readonly Text[] choiceLabels = new Text[ChoiceCount];
    Text body;
    Text hint;
    RawImage portrait;
    ScrollRect scroll;
    RectTransform viewport;
    RectTransform strip;
    Text speakerLabel;
    string fallback;
    string shownPortrait;
    Action<int> choose;

    Action advance;

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && !data.dragging && choose == null &&
            RectTransformUtility.RectangleContainsScreenPoint(strip, data.position, data.pressEventCamera))
            advance?.Invoke();
    }

    public void Build(Image panel, Text existing, Action next)
    {
        advance = next;
        strip = panel.rectTransform;
        strip.anchorMin = new Vector2(.095f, .042f);
        strip.anchorMax = new Vector2(.905f, .31f);
        strip.offsetMin = strip.offsetMax = Vector2.zero;
        panel.color = Color.clear;
        DialogueInk.Back(strip, "对话背景");
        speakerLabel = WorkshopStoryUI.Label(strip, "说话人", "", new Rect(.19f,.706f,.72f,.191f),
            36, DialogueInk.Gold, TextAnchor.MiddleLeft, true);
        body = existing;
        body.alignment = TextAnchor.UpperLeft;
        body.fontSize = 30;
        body.color = DialogueInk.Ivory;
        body.lineSpacing = 1.14f;
        body.resizeTextForBestFit = false;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        var area = WorkshopStoryUI.Panel(strip, "台词滚动区域", new Rect(.19f, .22f, .75f, .465f),
            Color.clear, true);
        area.canvasRenderer.cullTransparentMesh = false;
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

        scroll.movementType = ScrollRect.MovementType.Clamped;
        portrait = HudArtwork.Art(strip, "头像背景", new Rect(.035f, .116f, .136f, .768f));
        hint = WorkshopStoryUI.Label(strip, "推进提示", "", new Rect(.18f, .061f, .76f, .122f),
            21, DialogueInk.Mist, TextAnchor.MiddleRight);
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            var button = WorkshopStoryUI.Button(panel.transform, "剧情选项 " + i, "",
                new Rect(.065f, .49f, .87f, .06f), Color.clear, 23, () => choose?.Invoke(index));
            var label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.color = DialogueInk.Ivory;
            DialogueInk.Style(button);
            choices[i] = button;
            choiceLabels[i] = label;
            button.gameObject.SetActive(false);
        }
    }

    public void ResetSpeaker(string value) => fallback = value;

    public void Display(string[] lines, int index, bool selecting, string[] options, Action<int> confirmChoice)
    {
        choose = selecting ? confirmChoice : null;
        index = Mathf.Clamp(index, 0, lines.Length - 1);
        string speaker = Speaker(lines[index]);
        string line = lines[index];
        bool systemNotice = !selecting && line.StartsWith("【主线任务");
        string asset = selecting ? "主角头像" : PortraitFor(speaker);
        bool hasPortrait = asset != null && !systemNotice;
        portrait.transform.parent.gameObject.SetActive(hasPortrait);
        float left = hasPortrait ? .19f : .06f;
        strip.anchorMax = new Vector2(.905f, selecting && options.Length > 4 ? .41f : .31f);
        speakerLabel.rectTransform.anchorMin = new Vector2(left, .706f);
        speakerLabel.text = selecting ? "我" : systemNotice ? "主线任务" : speaker;
        viewport.anchorMin = new Vector2(left, .205f);
        viewport.anchorMax = new Vector2(.937f, .68f);
        viewport.gameObject.SetActive(!selecting);
        if (hasPortrait && asset != shownPortrait)
        {
            shownPortrait = asset;
            HudArtwork.SetArt(portrait, asset);
        }

        int visibleChoices = selecting ? Mathf.Min(options.Length, choices.Length) : 0;
        for (int i = 0; i < choices.Length; i++)
        {
            bool visible = i < visibleChoices;
            choices[i].gameObject.SetActive(visible);
            if (!visible)
                continue;

            var rect = (RectTransform)choices[i].transform;
            int columns = visibleChoices > 3 ? 2 : 1;
            int rows = (visibleChoices + columns - 1) / columns;
            float spacing = Mathf.Min(.208f, .515f / rows);
            float top = .69f - (i / columns) * spacing;
            float x = left + i % columns * .38f;
            rect.anchorMin = new Vector2(x, top - spacing + .018f);
            rect.anchorMax = new Vector2(x + (columns == 2 ? .365f : .735f), top);
            choiceLabels[i].text = "　" + options[i];
        }
        hint.text = selecting ? "" : (index + 1 < lines.Length || options?.Length > 0) ? "点击继续" : "点击结束";
        if (selecting)
        {
            body.text = "";
            return;
        }

        // Only the current line is spoken; previous pages stay out of the reading area.
        int separator = line.IndexOf('：');
        if (systemNotice) line = line.Substring(line.IndexOf('】') + 1).Trim();
        else if (separator >= 0 && separator < 12 && line.Substring(0, separator) == speaker)
            line = line.Substring(separator + 1).TrimStart();
        body.text = line;
        scroll.StopMovement();
        Canvas.ForceUpdateCanvases();
        body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(viewport.rect.height, body.preferredHeight));
        scroll.verticalNormalizedPosition = 1f;
    }

    string Speaker(string line)
    {
        int split = line.IndexOf('：');
        return split >= 0 && split < 12 ? line.Substring(0, split) : fallback;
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
