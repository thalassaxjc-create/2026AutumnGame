using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GamePersistence
{
    public sealed partial class SaveMenuUI
    {
        MainMenuController titleOwner;
        RectTransform note;
        TMP_Text question;
        Button cancelButton, acceptButton;
        TitleSlip cancelSlip, acceptSlip;
        Image veil, shade;
        static readonly Color Veil = new(0, 0, 0, .52f);
        static readonly Color Shade = new(0, 0, 0, .28f);

        void BuildConfirmation()
        {
            veil = overlay.GetComponent<Image>();
            shade = confirmation.GetComponent<Image>();
            veil.canvasRenderer.cullTransparentMesh = shade.canvasRenderer.cullTransparentMesh = false;
            var box = confirmationBox = SharedGameUI.Region(confirmation.transform, "确认纸张", new Rect(.28f, .31f, .44f, .38f));
            note = CraftDeskGraphic.Note(box, "存档笺", new Rect(0, 0, 1, 1));
            question = Text(box, "确认标题", "", new Rect(.05f,.655f,.90f,.213f), 46);
            question.font = GameUIFontSettings.Current.boldTMP;
            question.color = new Color32(34, 30, 25, 255);
            question.alignment = TextAlignmentOptions.Center;
            question.enableAutoSizing = true;
            question.fontSizeMin = 21;
            question.fontSizeMax = 47;
            confirmText = Text(box, "确认正文", "", new Rect(.045f,.40f,.91f,.235f), 27);
            confirmText.alignment = TextAlignmentOptions.Center;
            confirmText.enableAutoSizing = true;
            confirmText.fontSizeMin = 15;
            confirmText.fontSizeMax = 28;
            cancelButton = Button(box, "取消", "取消", new Rect(.142f, .086f, .287f, .245f), CancelConfirmation);
            acceptButton = Button(box, "确认", "确认", new Rect(.571f, .086f, .287f, .245f), Confirm);
            cancelSlip = MakeSlip(cancelButton);
            acceptSlip = MakeSlip(acceptButton);
            SharedGameUI.Region(cancelSlip.transform, "取消笔迹", new Rect(0,0,1,1))
                .gameObject.AddComponent<TitleCancelInk>().raycastTarget = false;
        }

        static TitleSlip MakeSlip(Button button)
        {
            var slip = SharedGameUI.Region(button.transform, "手绘纸签", new Rect(0,0,1,1)).gameObject.AddComponent<TitleSlip>();
            slip.raycastTarget = false;
            slip.transform.SetAsFirstSibling();
            MenuButtonMotion.Attach(button);
            return slip;
        }

        static void StyleAction(Button button, TitleSlip art, RawImage sample, string caption, bool original)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.font = GameUIFontSettings.Current.boldTMP;
            label.text = caption;
            label.fontSize = sample ? 46 : 30;
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = label.fontSize;
            label.color = sample || !original ? new Color32(34,30,25,255) : SharedGameUI.Paper;
            label.gameObject.SetActive(!sample);
            art.gameObject.SetActive(sample);
            if (sample)
            {
                art.Show(sample, original);
                button.GetComponent<Image>().color = Color.clear;
                button.targetGraphic = art;
            }
            else
            {
                button.targetGraphic = button.GetComponent<Image>();
                button.image.color = original ? SharedGameUI.Green : new Color32(224,204,157,255);
            }
        }

        void ShowQuestion(string content, bool onTitle)
        {
            ReleaseTitle();
            int split = content.IndexOf('\n');
            question.text = split < 0 ? content : content.Substring(0,split);
            confirmText.text = split < 0 ? "" : content.Substring(split+1).Trim();
            if (onTitle) titleOwner = FindFirstObjectByType<MainMenuController>();
            note.gameObject.SetActive(!titleOwner);
            bool exit = onTitle && question.text.Contains("合上");
            if (titleOwner)
            {
                titleOwner.ShowTitleChoices(false);
                veil.color = shade.color = Color.clear;
                AlignWithTitle();
            }
            else
            {
                Place(new Rect(.266f, .292f, .468f, .416f));
            }
            StyleAction(cancelButton, cancelSlip, titleOwner ? titleOwner.StartSlip : null, "取消", false);
            StyleAction(acceptButton, acceptSlip, titleOwner ? (exit ? titleOwner.ExitSlip : titleOwner.StartSlip) : null,
                exit ? "退出" : onTitle ? "开始" : "确认", true);
        }

        void Place(Rect area)
        {
            if (confirmationBox.anchorMin == area.min && confirmationBox.anchorMax == area.max) return;
            confirmationBox.anchorMin = area.min;
            confirmationBox.anchorMax = area.max;
            confirmationBox.offsetMin = confirmationBox.offsetMax = Vector2.zero;
        }

        // Mirror the main menu's 16:9 Expand canvas, including the gutters on tall and ultrawide screens.
        void AlignWithTitle()
        {
            var size = ((RectTransform)confirmation.transform).rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            float fit = Mathf.Min(size.x / 1920, size.y / 1080);
            Place(new Rect(.5f - 873 * fit / size.x, .5f - 515 * fit / size.y,
                990 * fit / size.x, 427 * fit / size.y));
        }

        void OnRectTransformDimensionsChange()
        {
            if (titleOwner && confirmationBox) AlignWithTitle();
        }

        void ReleaseTitle()
        {
            if (titleOwner) titleOwner.ShowTitleChoices(true);
            titleOwner = null;
            if (veil) veil.color = Veil;
            if (shade) shade.color = Shade;
            if (cancelSlip) cancelSlip.texture = null;
            if (acceptSlip) acceptSlip.texture = null;
        }
    }
}
