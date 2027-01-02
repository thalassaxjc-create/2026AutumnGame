using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamePersistence;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class SaveMenuUITests
{
    const string TempKey = "SaveMenuTests.Directory";
    static WorkshopOrderSettings Rules => Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
    static string DirectoryPath => SessionState.GetString(TempKey, "");
    static SaveFileStore store;
    sealed class Clock : SaveManager.IFrameClock
    {
        public double Delta;
        public bool Focused => true;
        public double DeltaSeconds { get { double delta = Delta; Delta = 0; return delta; } }
    }
    static int stamp;
    static DateTimeOffset Now() => new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero).AddMinutes(++stamp);
    static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(x => x.name == name);

    static void Prepare()
    {
        SessionState.SetString(TempKey, Path.Combine(Path.GetTempPath(), "GameSaveMenuTests-" + Guid.NewGuid().ToString("N")));
        SessionState.SetBool("SaveMenuTests.Practice", SessionState.GetBool(WorkshopPracticeMode.PreferenceKey, false));
        SessionState.SetBool("SaveMenuTests.Preview", SessionState.GetBool("BambooHarvest.StartPreview", false));
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, false); SessionState.SetBool("BambooHarvest.StartPreview", false);
        EditorSceneManager.OpenScene(MainMenuSetup.ScenePath);
    }
    static void Inject()
    {
        stamp = 0; store = new SaveFileStore(Rules, DirectoryPath, utcNow: Now);
        SaveMenuUI.Instance.StoreOverride = store;
        // Menu regression uses a short sequence; IntroCGTests verifies the complete reading cadence.
        var intro = Object.Instantiate(Resources.Load<IntroCGSettings>(IntroCGPlayer.SettingsPath));
        foreach (var line in intro.lines) line.holdSeconds = .01f;
        intro.pictureFadeSeconds = intro.captionFadeSeconds = .01f;
        intro.titleFadeInSeconds = intro.titleHoldSeconds = intro.titleFadeOutSeconds = .01f;
        SaveMenuUI.Instance.IntroSettingsOverride = intro;
        SessionState.SetInt("SaveMenuTests.Background", (int)InputSystem.settings.backgroundBehavior);
        SessionState.SetInt("SaveMenuTests.Input", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
    }
    static IEnumerator Frames(int count = 3) { for (int i = 0; i < count; i++) yield return null; }
    static void Click(Button button)
    {
        Assert.That(button.IsInteractable(), Is.True, button.name);
        Canvas.ForceUpdateCanvases();
        Vector3[] corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
        var pointer = new PointerEventData(EventSystem.current) { position = (corners[0] + corners[2]) / 2, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        Assert.That(hits.Count, Is.GreaterThan(0), button.name + " raycast hit");
        Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(button), button.name + " blocked by " + hits[0].gameObject.name);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    static IEnumerator WaitReady()
    {
        double deadline = EditorApplication.timeSinceStartup + 30;
        while (SaveMenuUI.Instance.IsBusy && EditorApplication.timeSinceStartup < deadline) yield return null;
        Assert.That(SaveMenuUI.Instance.IsBusy, Is.False,
            $"scene={SceneManager.GetActiveScene().path} switching={GameSessionBootstrap.IsSwitching} loading={SceneTransitionState.IsLoading} scenes={SceneManager.sceneCount}");
        yield return Frames();
    }
    static IEnumerator StartWorld()
    {
        Click(Find("开始游戏")); yield return WaitReady();
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.WorldScenePath));
        SaveManager.Instance.ConfigureStore(store);
        Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();
        var order = WorkshopOrder.Current;
        order.CloseIntroduction(WorkshopOrder.Phase.Village); order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer(); GameFlowModalState.NotifyInteractReleased();
        yield return Frames();
    }
    static IEnumerator Escape() => TapMenu(Key.Escape);
    static IEnumerator TapMenu(Key key)
    {
        var keyboard = InputSystem.devices.OfType<Keyboard>().FirstOrDefault(x => x.name == "SaveMenuTestKeyboard")
            ?? InputSystem.AddDevice<Keyboard>("SaveMenuTestKeyboard");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); yield return Frames(2);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return Frames(2);
    }
    static IEnumerator Screenshot(string file)
    {
        yield return Frames();
        // Batch-mode GameView does not present a screen. Render the live Play-mode canvases through Unity's graphics device.
        var camera = Camera.main;
        bool owned = camera == null;
        if (owned) { camera = new GameObject("Save UI capture camera").AddComponent<Camera>(); camera.backgroundColor = Color.white; camera.clearFlags = CameraClearFlags.SolidColor; }
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(x => x.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var previousCameras = canvases.Select(x => x.worldCamera).ToArray();
        var previousDistances = canvases.Select(x => x.planeDistance).ToArray();
        var target = new RenderTexture(1920, 1080, 24); Texture2D image = null;
        var previousTarget = camera.targetTexture; var previousActive = RenderTexture.active;
        try
        {
            target.Create(); camera.targetTexture = target;
            foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = camera.nearClipPlane + 1; }
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
            image = new Texture2D(1920, 1080, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply();
            File.WriteAllBytes(Path.GetFullPath("Logs/BambooHarvest/" + file), image.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = RenderMode.ScreenSpaceOverlay; canvases[i].worldCamera = previousCameras[i]; canvases[i].planeDistance = previousDistances[i]; }
            camera.targetTexture = previousTarget; RenderTexture.active = previousActive;
            if (image != null) Object.Destroy(image); target.Release(); Object.Destroy(target); if (owned) Object.Destroy(camera.gameObject);
            Canvas.ForceUpdateCanvases();
        }
    }

    static void AssertConfirmationBounds()
    {
        Canvas.ForceUpdateCanvases();
        var panel = (RectTransform)SaveMenuUI.Instance.transform.Find("存档遮罩/确认遮罩/确认纸张");
        var outer = new Vector3[4];
        panel.GetWorldCorners(outer);
        Assert.IsFalse(GameObject.Find("新游戏"), "确认时不应叠上原来的四个菜单按钮");
        Assert.That(panel.GetComponentsInChildren<TitleSlip>().Length, Is.EqualTo(2));
        Assert.That(panel.GetComponentsInChildren<TitleSlip>().All(x=>x.texture), Is.True);
        Assert.That(panel.GetComponentsInChildren<TMP_Text>().Where(x=>x.isActiveAndEnabled).All(x=>!x.isTextTruncated), Is.True);
        Assert.That(panel.GetComponentsInChildren<Button>().Length, Is.EqualTo(2));
        foreach (var child in panel.GetComponentsInChildren<Button>())
        {
            var corners = new Vector3[4]; ((RectTransform)child.transform).GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Assert.That(corner.x, Is.InRange(outer[0].x, outer[2].x));
                Assert.That(corner.y, Is.InRange(outer[0].y, outer[2].y));
            }
        }
    }

    [UnityTest]
    public IEnumerator TitleMenuGridEmptyListAndNewGameConfirmationAreClickable()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return Frames();
        Assert.That(Object.FindFirstObjectByType<MainMenuController>().GetComponentsInChildren<Button>().Length, Is.EqualTo(4));
        yield return Screenshot("save-stage5-main-menu.png");
        yield return TapMenu(Key.RightArrow);
        var pointer = GameObject.Find("菜单选中印");
        Assert.IsNotNull(pointer);
        Assert.AreEqual("新游戏",pointer.transform.parent.name);
        yield return Screenshot("night-menu-key.png");
        yield return TapMenu(Key.Enter);
        Assert.IsTrue(SaveMenuUI.Instance.ConfirmationOpen);
        yield return TapMenu(Key.Enter);
        Assert.IsTrue(SaveMenuUI.Instance.ConfirmationOpen, "第一次回车不能跨过存档确认");
        yield return TapMenu(Key.LeftArrow);
        yield return TapMenu(Key.Enter);
        Assert.IsTrue(SaveMenuUI.Instance.ConfirmationOpen, "方向键和回车不能代替鼠标作决定");
        yield return WorkshopOrderSceneTests.PointerTap("取消");
        Assert.IsFalse(SaveMenuUI.Instance.IsOpen);
        Assert.IsNotNull(GameObject.Find("新游戏"));
        yield return WorkshopOrderSceneTests.PointerTap("退出游戏");
        Assert.IsTrue(SaveMenuUI.Instance.ConfirmationOpen);
        yield return WorkshopOrderSceneTests.PointerTap("取消");
        Assert.IsFalse(SaveMenuUI.Instance.IsOpen);
        Click(Find("读取游戏"));
        Assert.IsTrue(SaveMenuUI.Instance.IsOpen);
        yield return Escape();
        Click(Find("读取游戏")); yield return Frames();
        Assert.That(Find("返回"), Is.Not.Null);
        Assert.That(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(x => x.text.Contains("暂无存档")), Is.True);
        yield return Escape(); Assert.That(SaveMenuUI.Instance.IsOpen, Is.False);
        Click(Find("新游戏")); Assert.That(SaveMenuUI.Instance.ConfirmationOpen, Is.True);
        yield return Escape(); Assert.That(SaveMenuUI.Instance.IsOpen, Is.False);
        yield return WorkshopOrderSceneTests.PointerTap("新游戏");
        AssertConfirmationBounds();
        yield return Screenshot("save-stage5-new-game-confirm.png");
        yield return WorkshopOrderSceneTests.PointerTap("确认");
        yield return WaitReady();
        Assert.That(WorkshopOrder.Current.Days, Is.EqualTo(1));
        Assert.That(Object.FindFirstObjectByType<OpeningSequence>(), Is.Null);
        Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.True);
    }

    [UnityTest]
    public IEnumerator SettingsSaveSharedListConfirmationEscapeDeleteAndReturnMenuWork()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return StartWorld();
        Click(Find("设置图标按钮")); yield return Frames();
        Assert.That(SaveSafety.CanAccumulate(true), Is.False);
        var clock = new Clock(); SaveManager.Instance.FrameClock = clock;
        double active = GameSessionBootstrap.GetSaveContext().ActivePlaySeconds;
        clock.Delta = 60; yield return Frames();
        Assert.That(GameSessionBootstrap.GetSaveContext().ActivePlaySeconds, Is.EqualTo(active));
        Click(Find("保存图标按钮")); yield return Frames();
        var records = store.List().Value; Assert.That(records.Count, Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(x => x.text == "保存成功"), Is.True);
        var snapshot = store.ReadById(records[0].SaveId).Value.Snapshot;
        for (int i = 0; i < 6; i++) Assert.That(store.SaveManual(snapshot, GameSessionBootstrap.GetSaveContext()).Success, Is.True);
        Assert.That(store.SaveAutomatic(snapshot, GameSessionBootstrap.GetSaveContext()).Success, Is.True);
        Click(Find("读取图标按钮")); yield return Frames();
        clock.Delta = 60; yield return Frames();
        Assert.That(GameSessionBootstrap.GetSaveContext().ActivePlaySeconds, Is.EqualTo(active));
        Assert.That(Object.FindObjectsByType<ScrollRect>(FindObjectsSortMode.None).Any(x => x.content.rect.height > x.viewport.rect.height), Is.True);
        Assert.That(SaveSafety.CanAccumulate(true), Is.False);
        yield return Screenshot("save-stage5-save-list.png");
        var rows = SaveMenuUI.Instance.GetComponentsInChildren<Button>().Where(x => x.name == "读取存档").ToArray();
        Click(rows[0]); Assert.That(SaveMenuUI.Instance.ConfirmationOpen, Is.True);
        yield return Escape(); Assert.That(SaveMenuUI.Instance.IsOpen, Is.True); Assert.That(SaveMenuUI.Instance.ConfirmationOpen, Is.False);
        var deletion = SaveMenuUI.Instance.GetComponentsInChildren<Button>().First(x => x.name == "删除存档");
        Click(deletion); yield return Frames(); Click(Find("取消")); Assert.That(store.List().Value.Count, Is.EqualTo(8));
        Click(deletion); yield return Frames(); Click(Find("确认")); yield return Frames(); Assert.That(store.List().Value.Count, Is.EqualTo(7));
        yield return Escape(); Assert.That(SaveMenuUI.Instance.IsOpen, Is.False);
        Assert.That(Find("保存图标按钮"), Is.Not.Null);
        yield return Screenshot("save-stage5-settings.png");
        Click(Find("主菜单图标按钮")); yield return Escape();
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.WorldScenePath));
        Click(Find("主菜单图标按钮")); yield return Frames(); Click(Find("确认")); yield return Frames(6);
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainMenu"));
        Assert.That(store.List().Value.Count, Is.EqualTo(7));
    }

    [UnityTest]
    public IEnumerator ContinueSkipsCorruptFileAndNewRunKeepsHistoricalManualSaves()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return StartWorld();
        var first = SaveManager.Instance.SaveManual(); Assert.That(first.Success, Is.True, first.Message);
        WorkshopOrder.Current.AdvanceTime(12); yield return Frames();
        var second = SaveManager.Instance.SaveManual(); Assert.That(second.Success, Is.True, second.Message);
        File.WriteAllText(Path.Combine(DirectoryPath, "manual", Guid.NewGuid().ToString("N") + ".sav"), "broken");
        Click(Find("设置图标按钮")); Click(Find("主菜单图标按钮")); yield return Frames(); Click(Find("确认")); yield return Frames(6);
        Click(Find("开始游戏")); yield return WaitReady();
        Assert.That(WorkshopOrder.Current.Hour * 60 + WorkshopOrder.Current.Minute, Is.EqualTo(second.Record.GameMinute));
        Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(second.Record.PlaythroughId));
        SaveManager.Instance.ConfigureStore(store);
        Click(Find("设置图标按钮")); Click(Find("主菜单图标按钮")); yield return Frames(); Click(Find("确认")); yield return Frames(6);
        Click(Find("新游戏")); yield return Frames(); Click(Find("确认")); yield return WaitReady();
        Assert.That(GameSessionBootstrap.PlaythroughId, Is.Not.EqualTo(second.Record.PlaythroughId));
        Assert.That(store.ReadById(first.SaveId).Success && store.ReadById(second.SaveId).Success, Is.True);
    }

    sealed class BrokenScene : SessionSceneAccess
    { public override AsyncOperation Load(string path) => throw new IOException("Injected scene failure"); }

    sealed class DeniedDisk : SaveFileAccess
    { public override void WriteNewDurably(string path, byte[] data) => throw new UnauthorizedAccessException("测试写入权限不足"); }

    [UnityTest]
    public IEnumerator SettingsShowsSaveFailureAndUnsafeReasonWithoutLeavingMenu()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return StartWorld();
        SaveManager.Instance.ConfigureStore(new SaveFileStore(Rules, DirectoryPath, new DeniedDisk()));
        Click(Find("设置图标按钮")); Click(Find("保存图标按钮")); yield return Frames();
        Assert.That(store.List().Value.Count, Is.Zero);
        Assert.That(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(x => x.text.Contains("保存失败")), Is.True);
        SaveManager.Instance.ConfigureStore(store);
        using (SaveSafety.Block("测试交易尚未结束"))
        {
            Click(Find("保存图标按钮")); yield return Frames();
            Assert.That(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(x => x.text.Contains("测试交易尚未结束")), Is.True);
        }
        Assert.That(store.List().Value.Count, Is.Zero);
        Click(Find("保存图标按钮")); yield return Frames(); Assert.That(store.List().Value.Count, Is.EqualTo(1));
        Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.False);
    }

    [UnityTest]
    public IEnumerator SettingsReadFailureReturnsToUsableMenuAndSuccessfulReadRestoresScene()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return StartWorld();
        var saved = SaveManager.Instance.SaveManual(); Assert.That(saved.Success, Is.True, saved.Message);
        Click(Find("设置图标按钮")); Click(Find("读取图标按钮")); yield return Frames();
        SaveMenuUI.Instance.SceneAccessOverride = new BrokenScene();
        Click(Find("读取存档")); yield return Frames(); Click(Find("确认")); yield return WaitReady();
        Assert.That(SaveMenuUI.Instance.IsOpen, Is.True);
        Assert.That(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(x => x.text.Contains("失败")), Is.True);
        yield return Escape(); Assert.That(Find("保存图标按钮").IsInteractable(), Is.True);
        Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.False);
        Click(Find("读取图标按钮")); yield return Frames(); SaveMenuUI.Instance.SceneAccessOverride = null;
        Click(Find("读取存档")); yield return Frames(); Click(Find("确认")); yield return WaitReady();
        Assert.That(SaveMenuUI.Instance.IsOpen, Is.False);
        Assert.That(WorkshopOrder.Current.Hour * 60 + WorkshopOrder.Current.Minute, Is.EqualTo(saved.Record.GameMinute));
        Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.True);
    }

    [UnityTest]
    public IEnumerator CorruptRowsCannotLoadAndMainMenuListCanReadValidEntry()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return StartWorld();
        var saved = SaveManager.Instance.SaveManual(); Assert.That(saved.Success, Is.True, saved.Message);
        File.WriteAllText(Path.Combine(DirectoryPath, "manual", Guid.NewGuid().ToString("N") + ".sav"), "corrupt");
        Click(Find("设置图标按钮")); Click(Find("主菜单图标按钮")); yield return Frames(); Click(Find("确认")); yield return Frames(6);
        Click(Find("读取游戏")); yield return Frames();
        var reads = SaveMenuUI.Instance.GetComponentsInChildren<Button>().Where(x => x.name == "读取存档").ToArray();
        Assert.That(reads.Count(x => !x.interactable), Is.EqualTo(1));
        yield return TapMenu(Key.UpArrow);
        yield return TapMenu(Key.Enter);
        Assert.IsFalse(SaveMenuUI.Instance.ConfirmationOpen, "只点击有效存档时才确认读取");
        Click(reads.Single(x=>x.interactable)); yield return Frames();
        Assert.IsTrue(SaveMenuUI.Instance.ConfirmationOpen);
        yield return TapMenu(Key.RightArrow);
        yield return Screenshot("night-save-key.png");
        yield return TapMenu(Key.LeftArrow);
        yield return TapMenu(Key.Enter);
        Assert.IsTrue(SaveMenuUI.Instance.ConfirmationOpen);
        Click(Find("取消")); yield return Frames();
        Assert.IsTrue(SaveMenuUI.Instance.IsOpen);
        Assert.IsFalse(SaveMenuUI.Instance.ConfirmationOpen);
        Click(reads.Single(x => x.interactable)); yield return Frames(); Click(Find("确认")); yield return WaitReady();
        Assert.That(SaveMenuUI.Instance.IsOpen, Is.False);
        Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(saved.Record.PlaythroughId));
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying)
        {
                if (SaveMenuUI.Instance.IntroSettingsOverride != null) Object.Destroy(SaveMenuUI.Instance.IntroSettingsOverride);
            if (SessionState.GetInt("SaveMenuTests.Background", -1) >= 0)
                InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)SessionState.GetInt("SaveMenuTests.Background", 0);
            if (SessionState.GetInt("SaveMenuTests.Input", -1) >= 0)
                InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt("SaveMenuTests.Input", 0);
            var keyboard = InputSystem.devices.FirstOrDefault(x => x.name == "SaveMenuTestKeyboard"); if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            Time.timeScale = 1; yield return new ExitPlayMode();
        }
        GameFlowModalState.NotifyInteractReleased();
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, SessionState.GetBool("SaveMenuTests.Practice", false));
        SessionState.SetBool("BambooHarvest.StartPreview", SessionState.GetBool("SaveMenuTests.Preview", false));
        string directory = DirectoryPath; SessionState.EraseString(TempKey);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            string full = Path.GetFullPath(directory);
            Assert.That(Path.GetDirectoryName(full), Is.EqualTo(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)).IgnoreCase);
            Assert.That(Path.GetFileName(full), Does.StartWith("GameSaveMenuTests-")); Directory.Delete(full, true);
        }
        SessionState.EraseInt("SaveMenuTests.Background"); SessionState.EraseInt("SaveMenuTests.Input");
        SessionState.EraseBool("SaveMenuTests.Practice"); SessionState.EraseBool("SaveMenuTests.Preview");
    }
}
