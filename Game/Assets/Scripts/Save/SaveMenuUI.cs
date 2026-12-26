using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GamePersistence
{
    /// <summary>Shared list/confirmations for the title screen and settings. Repository and session services own all data.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SaveMenuUI : MonoBehaviour
    {
        static SaveMenuUI instance;
        static int escapeFrame = -1;
        public static bool ConsumesInput => (instance != null && instance.IsOpen) || escapeFrame == Time.frameCount;
        public static SaveMenuUI Instance
        {
            get
            {
                if (instance == null) instance = FindFirstObjectByType<SaveMenuUI>(FindObjectsInactive.Include);
                if (instance == null)
                {
                    var root = new GameObject("共用存档界面", typeof(RectTransform));
                    DontDestroyOnLoad(root); instance = root.AddComponent<SaveMenuUI>(); instance.Build();
                }
                return instance;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; escapeFrame = -1; }

        public bool IsOpen => overlay != null && overlay.activeSelf;
        public bool IsBusy { get; private set; }
        public bool ConfirmationOpen => confirmation != null && confirmation.activeSelf;
        public SaveFileStore StoreOverride { get; set; }
        public SessionSceneAccess SceneAccessOverride { get; set; }
        public IntroCGSettings IntroSettingsOverride { get; set; }
        SaveFileStore store;
        GameObject overlay, list, confirmation;
        RectTransform content, confirmationBox;
        TMP_Text status, confirmText, toast;
        ScrollRect scroll;
        CanvasGroup controls;
        IDisposable pause;
        IntroCGPlayer activeIntro;
        Action returnToOwner;
        Action confirmed;
        bool inGame;
        bool oldCursor;
        CursorLockMode oldCursorLock;
        float toastUntil;

        SaveFileStore Repository => StoreOverride ?? (store ??= new SaveFileStore(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings")));

        void Build()
        {
            SharedGameUI.ConfigureOverlay(gameObject, 1000);
            // EventSystem remains owned by the active scene; never create a second input module.
            overlay = SharedGameUI.Panel(transform, "存档遮罩", new Rect(0, 0, 1, 1), new Color(0, 0, 0, .52f), true).gameObject;
            controls = overlay.AddComponent<CanvasGroup>();
            list = SharedGameUI.Region(overlay.transform, "存档列表", new Rect(.20f, .10f, .60f, .80f)).gameObject;
            Paper(list.transform);
            Text(list.transform, "列表标题", "读取游戏", new Rect(.07f, .88f, .65f, .075f), 38);
            status = Text(list.transform, "列表状态", "", new Rect(.07f, .785f, .86f, .08f), 23);
            status.enableAutoSizing = true; status.fontSizeMin = 15; status.fontSizeMax = 23;
            var viewport = SharedGameUI.Panel(list.transform, "滚动窗口", new Rect(.065f, .19f, .87f, .59f), new Color(1, 1, 1, .06f), true);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = SharedGameUI.Region(viewport.transform, "存档条目", new Rect(0, 0, 1, 1));
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
            Button(list.transform, "返回", "返回", new Rect(.72f, .055f, .20f, .08f), () => Close(true));
            Text(list.transform, "Esc返回提示", "ESC 返回", new Rect(.07f, .055f, .5f, .08f), 22);

            confirmation = SharedGameUI.Panel(overlay.transform, "确认遮罩", new Rect(0, 0, 1, 1), new Color(0, 0, 0, .28f), true).gameObject;
            var box = confirmationBox = SharedGameUI.Region(confirmation.transform, "确认纸张", new Rect(.28f, .31f, .44f, .38f));
            Paper(box);
            confirmText = Text(box, "确认正文", "", new Rect(.09f, .34f, .82f, .55f), 27);
            Button(box, "取消", "取消", new Rect(.09f, .10f, .35f, .17f), CancelConfirmation);
            Button(box, "确认", "确认", new Rect(.56f, .10f, .35f, .17f), Confirm);
            toast = Text(transform, "保存反馈", "", new Rect(.24f, .82f, .52f, .11f), 27);
            toast.alignment = TextAlignmentOptions.Center; toast.color = SharedGameUI.Paper;
            toast.enableAutoSizing = true; toast.fontSizeMin = 18; toast.fontSizeMax = 27;
            toast.gameObject.SetActive(false); overlay.SetActive(false); confirmation.SetActive(false);
        }

        static void Paper(Transform parent)
        {
            var art = HudArtwork.Art(parent, "深色框", new Rect(0, 0, 1, 1));
            art.transform.SetAsFirstSibling();
            // The same paper and brush border as the existing settings menu; stretch only the UI panel container.
            var fitter = art.GetComponent<AspectRatioFitter>();
            if (fitter != null) { fitter.enabled = false; Destroy(fitter); }
            var rect = art.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            art.raycastTarget = false;
        }

        static TMP_Text Text(Transform parent, string name, string value, Rect area, int size)
        {
            var text = SharedGameUI.Region(parent, name, area).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = GameUIFontSettings.Current.regularTMP;
            text.fontSize = size; text.text = value; text.color = SharedGameUI.Ink;
            text.alignment = TextAlignmentOptions.MidlineLeft; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }
        static Button Button(Transform parent, string name, string caption, Rect area, UnityAction action)
        {
            var image = SharedGameUI.Panel(parent, name, area, SharedGameUI.Green, true);
            image.canvasRenderer.cullTransparentMesh = false;
            var label = Text(image.transform, "文字", caption, new Rect(.04f, .02f, .92f, .96f), 25);
            label.color = SharedGameUI.Paper; label.alignment = TextAlignmentOptions.Center;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(action);
            return button;
        }

        void Open(Action back, bool fromGame)
        {
            if (IsOpen || IsBusy) return;
            inGame = fromGame; returnToOwner = back;
            oldCursor = Cursor.visible; oldCursorLock = Cursor.lockState;
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
            pause = SaveSafety.Pause("存档菜单已打开。"); GameFlowModalState.Acquire(this);
            overlay.SetActive(true); controls.interactable = true;
            toast.gameObject.SetActive(false);
            list.SetActive(false); confirmation.SetActive(false);
        }
        public void OpenList(bool fromGame, Action back = null)
        {
            if (IsOpen || IsBusy) return;
            Open(back, fromGame); list.SetActive(true); RefreshList();
        }
        public void AskNewGame()
        {
            if (IsOpen || IsBusy) return;
            Open(null, false);
            Ask("开始新的周目？\n\n历史手动存档会保留。三个自动存档槽会随新周目游玩逐渐覆盖旧记录。", () => StartCoroutine(Launch(null)));
        }
        public void AskReturnToMenu(Action action)
        {
            if (IsOpen || IsBusy) return;
            Open(null, true);
            Ask("返回主菜单？\n尚未保存的进度可能丢失。", () => { Close(false); action?.Invoke(); });
        }

        public void ContinueLatest()
        {
            if (IsOpen || IsBusy) return;
            Open(null, false);
            var latest = Repository.LatestValid();
            if (latest.Success) StartCoroutine(Launch(latest.Value));
            else if (latest.Error == SaveError.NoValidSave) StartCoroutine(Launch(null));
            else Error(latest.Message);
        }
        void RefreshList()
        {
            foreach (Transform child in content) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            var entries = Repository.List();
            if (!entries.Success) { status.text = "无法读取存档列表：" + entries.Message; return; }
            status.text = entries.Value.Count == 0 ? "暂无存档，开始游戏后可创建存档。" : "选择存档继续游戏";
            float height = Mathf.Max(scroll.viewport.rect.height, entries.Value.Count * 125);
            content.sizeDelta = new Vector2(0, height);
            for (int i = 0; i < entries.Value.Count; i++) AddRow(entries.Value[i], i);
            scroll.verticalNormalizedPosition = 1;
        }

        void AddRow(SaveListEntry entry, int index)
        {
            var image = SharedGameUI.Panel(content, "存档 " + entry.EntryId, new Rect(0, 0, 1, 1),
                entry.Kind == SaveKind.Automatic ? new Color(.96f, .94f, .84f, .7f) : new Color(1, .98f, .89f, .8f), true);
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -index * 125); rect.sizeDelta = new Vector2(0, 112);
            var read = Button(image.transform, "读取存档", "", new Rect(.01f, .02f, .80f, .96f), () =>
            {
                Ask(inGame ? "读取该存档？\n尚未保存的进度会丢失。" : "读取该存档并继续游戏？", () => Read(entry));
            });
            read.GetComponent<Image>().color = new Color(1, 1, 1, 0);
            read.interactable = entry.IsValid;
            Text(read.transform, "游戏日期", entry.IsValid ? $"第 {entry.GameDay:00} 天" : "无法读取的存档", new Rect(.035f, .49f, .92f, .47f), 31);
            Text(read.transform, "保存时间", entry.SavedAtUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "时间未知",
                new Rect(.035f, .07f, .62f, .37f), 21);
            var kind = Text(read.transform, "存档类型", entry.IsValid ? (entry.Kind == SaveKind.Automatic ? "自动存档" : "手动存档") : ErrorCaption(entry.Error),
                new Rect(.65f, .07f, .32f, .37f), 20);
            kind.alignment = TextAlignmentOptions.MidlineRight;
            Button(image.transform, "删除存档", "删除", new Rect(.835f, .23f, .15f, .54f), () =>
                Ask("永久删除这条存档及其备份？\n此操作无法撤销。", () => Delete(entry)));
        }
        static string ErrorCaption(SaveError error) => error == SaveError.FutureVersion || error == SaveError.OlderVersion || error == SaveError.UnsupportedSnapshotVersion
            ? "版本不支持" : "存档损坏／不可用";
        void Read(SaveListEntry entry)
        {
            var read = Repository.ReadById(entry.SaveId);
            if (!read.Success) { Error(read.Message); return; }
            StartCoroutine(Launch(read.Value));
        }
        void Delete(SaveListEntry entry)
        {
            if (IsBusy) return;
            IsBusy = true;
            var result = Repository.Delete(entry.EntryId);
            IsBusy = false;
            confirmation.SetActive(false); confirmed = null; RefreshList();
            if (!result.Success) status.text = "删除失败：" + result.Message;
        }
        void Ask(string message, Action yes)
        {
            if (IsBusy) return;
            confirmed = yes; confirmText.text = message; confirmation.SetActive(true);
        }
        void Confirm()
        {
            if (IsBusy) return;
            var action = confirmed; confirmed = null; action?.Invoke();
        }
        void CancelConfirmation()
        {
            if (IsBusy) return;
            confirmed = null; confirmation.SetActive(false);
            if (!list.activeSelf) Close(true);
        }

        IEnumerator Launch(SaveRecord record)
        {
            if (IsBusy) yield break;
            var introSettings = record == null
                ? IntroSettingsOverride ?? Resources.Load<IntroCGSettings>(IntroCGPlayer.SettingsPath) : null;
            if (record == null && (introSettings == null || !introSettings.IsValid))
            {
                Error("开头 CG 素材或序列缺失，未启动新周目。"); yield break;
            }
            IsBusy = true; controls.interactable = false;
            if (ConfirmationOpen) confirmText.text = "正在加载，请稍候……";
            else { list.SetActive(true); status.text = "正在加载，请稍候……"; }
            if (record == null)
            {
                activeIntro = IntroCGPlayer.Create(introSettings);
                yield return activeIntro.Play();
            }
            // The loader installs state directly. Release only our own modal; the old scene releases settings on disable.
            pause?.Dispose(); pause = null; GameFlowModalState.Release(this, false);
            var operation = record == null ? GameSessionBootstrap.StartNewGame(scenes: SceneAccessOverride, openingAlreadyShown: true)
                : GameSessionBootstrap.Load(record, scenes: SceneAccessOverride);
            yield return operation;
            if (activeIntro != null) { activeIntro.gameObject.SetActive(false); Destroy(activeIntro.gameObject); activeIntro = null; }
            IsBusy = false; controls.interactable = true;
            if (operation.Result.Success) { Close(false); yield break; }
            if (inGame) returnToOwner?.Invoke();
            pause = SaveSafety.Pause("存档菜单已打开。"); GameFlowModalState.Acquire(this);
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
            Error(operation.Result.Message);
        }
        void Error(string message)
        {
            confirmation.SetActive(false); confirmed = null; list.SetActive(true);
            RefreshList(); status.text = message;
        }
        public void Close(bool returnToPrevious = true)
        {
            if (IsBusy || !IsOpen) return;
            var back = returnToOwner; returnToOwner = null;
            overlay.SetActive(false); confirmed = null;
            pause?.Dispose(); pause = null; GameFlowModalState.Release(this, false);
            if (!GameSessionBootstrap.IsSwitching) { Cursor.visible = oldCursor; Cursor.lockState = oldCursorLock; }
            if (returnToPrevious) back?.Invoke();
        }
        public void Notify(string message)
        {
            toast.text = message; toastUntil = Time.unscaledTime + 4;
            toast.gameObject.SetActive(true); toast.transform.SetAsLastSibling();
        }
        // Keep the blocking overlay active until the EventSystem has processed the press.
        void LateUpdate()
        {
            if (!IsOpen || IsBusy || escapeFrame == Time.frameCount) return;
            var panel = ConfirmationOpen ? confirmationBox : (RectTransform)list.transform;
            if (SharedGameUI.PressedOutside(panel)) DismissTopPanel();
        }

        void Update()
        {
            if (toast != null && toast.gameObject.activeSelf && Time.unscaledTime >= toastUntil) toast.gameObject.SetActive(false);
            if (!IsOpen || IsBusy || Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            DismissTopPanel();
        }

        void DismissTopPanel()
        {
            escapeFrame = Time.frameCount;
            if (ConfirmationOpen) CancelConfirmation(); else Close(true);
        }
        void OnDestroy()
        {
            if (activeIntro != null) Destroy(activeIntro.gameObject);
            pause?.Dispose(); GameFlowModalState.Release(this, false);
            if (instance == this) instance = null;
        }
    }
}
