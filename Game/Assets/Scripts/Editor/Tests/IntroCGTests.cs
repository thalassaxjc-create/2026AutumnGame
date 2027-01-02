using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GamePersistence;
using NUnit.Framework;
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

public sealed class IntroCGTests
{
    const string Prefix = "IntroCGTests.";
    static IntroCGSettings Settings => Resources.Load<IntroCGSettings>(IntroCGPlayer.SettingsPath);
    static IntroCGPlayer Player => Object.FindFirstObjectByType<IntroCGPlayer>();
    static Keyboard keyboard;
    static SaveFileStore store;
    static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(x => x.name == name);
    static IEnumerator Frames(int count = 3) { for (int i = 0; i < count; i++) yield return null; }
    static void Prepare()
    {
        SessionState.SetString(Prefix + "Directory", Path.Combine(Path.GetTempPath(), "GameIntroCGTests-" + Guid.NewGuid().ToString("N")));
        SessionState.SetBool(Prefix + "Practice", SessionState.GetBool(WorkshopPracticeMode.PreferenceKey, false));
        SessionState.SetBool(Prefix + "Preview", SessionState.GetBool("BambooHarvest.StartPreview", false));
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, false); SessionState.SetBool("BambooHarvest.StartPreview", false);
        EditorSceneManager.OpenScene(MainMenuSetup.ScenePath);
    }
    static void Inject()
    {
        store = new SaveFileStore(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"), SessionState.GetString(Prefix + "Directory", ""));
        SaveMenuUI.Instance.StoreOverride = store;
        SessionState.SetInt(Prefix + "Background", (int)InputSystem.settings.backgroundBehavior);
        SessionState.SetInt(Prefix + "Input", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>("IntroCGTestKeyboard");
    }
    static void Space(bool held) => InputSystem.QueueStateEvent(keyboard, held ? new KeyboardState(Key.Space) : new KeyboardState());
    static void Click(Button button)
    {
        Assert.That(button.IsInteractable(), Is.True, button.name); Canvas.ForceUpdateCanvases();
        Vector3[] corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
        var pointer = new PointerEventData(EventSystem.current) { position = (corners[0] + corners[2]) / 2, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        Assert.That(hits.Count, Is.GreaterThan(0)); Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(button));
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    static IEnumerator Ready()
    {
        double deadline = EditorApplication.timeSinceStartup + 40;
        while (SaveMenuUI.Instance.IsBusy && EditorApplication.timeSinceStartup < deadline)
        {
            if (Player != null) Assert.That(Camera.allCamerasCount, Is.GreaterThan(0), "CG/loading must always have a rendering camera");
            yield return null;
        }
        Assert.That(SaveMenuUI.Instance.IsBusy, Is.False); yield return Frames();
    }
    static IEnumerator UntilLine(int index)
    {
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (Player != null && Player.LineIndex < index && EditorApplication.timeSinceStartup < deadline) yield return null;
        Assert.That(Player, Is.Not.Null); Assert.That(Player.LineIndex, Is.EqualTo(index));
        yield return new WaitForSecondsRealtime(.35f);
    }
    [Test]
    public void ExactTenCaptionsAndOriginalTextureDimensions()
    {
        Assert.That(Settings.IsValid, Is.True);
        var expected = File.ReadAllLines("Assets/Art/IntroCG/开头cg台词.txt").Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => Regex.Replace(x, "^[1-7][:：]", "")).ToArray();
        Assert.That(Settings.lines.Select(x => x.caption), Is.EqualTo(expected));
        Assert.That(Settings.lines.Select(x => x.picture.name), Is.EqualTo(new[] { "1", "1", "2", "2", "3", "4", "5", "6", "7", "7" }));
        Assert.That(Settings.lines.Select(x => x.holdSeconds), Is.EqualTo(new[] { 3.5f, 3, 3, 3, 4.5f, 4, 3.5f, 3.5f, 3.5f, 4.5f }));
        Assert.That(Settings.title.width, Is.EqualTo(3508)); Assert.That(Settings.title.height, Is.EqualTo(2480));
        foreach (var texture in Settings.lines.Select(x => x.picture).Append(Settings.title).Distinct())
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None));
        }
    }
    [UnityTest]
    public IEnumerator AutomaticFullSequenceAndOriginalOpening()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return Frames();
        SaveMenuUI.Instance.AskNewGame(); yield return Frames(); Click(Find("确认"));
        SaveMenuUI.Instance.AskNewGame(); yield return UntilLine(0);
        Assert.That(Object.FindObjectsByType<IntroCGPlayer>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuSetup.ScenePath));
        Assert.That(Object.FindFirstObjectByType<PlayerController>(), Is.Null);
        Assert.That(GameSessionBootstrap.IsSwitching, Is.False); Assert.That(Time.timeScale, Is.Zero);
        Assert.That(SaveSafety.CanAccumulate(true), Is.False);
        Assert.That(SaveSafety.Check(out _), Is.Not.EqualTo(SaveBlockReason.None));
        yield return Capture("intro-cg-01-first.png");
        var firstImage = Player.Picture; var firstTexture = Player.Picture.texture;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return Frames(); Space(false);
        yield return UntilLine(1);
        Assert.That(Player.Picture, Is.SameAs(firstImage)); Assert.That(Player.Picture.texture, Is.SameAs(firstTexture));
        yield return Capture("intro-cg-01-second.png");
        for (int i = 2; i < 10; i++)
        {
            yield return UntilLine(i);
            Assert.That(Player.Caption.text, Is.EqualTo(Settings.lines[i].caption));
            Assert.That(Player.Picture.texture, Is.SameAs(Settings.lines[i].picture));
            if (i == 4) yield return Capture("intro-cg-4x3.png", 1600, 1200);
            if (i == 7) yield return Capture("intro-cg-ultrawide.png", 2560, 1080);
        }
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (!Player.ShowingTitle && EditorApplication.timeSinceStartup < deadline) yield return null;
        Assert.That(Player.ShowingTitle, Is.True); yield return new WaitForSecondsRealtime(1);
        yield return Capture("intro-cg-title.png");
        Assert.That(Player.transform.Find("标题留白/正式标题原图").GetComponent<RawImage>().texture, Is.SameAs(Settings.title));
        Assert.That(Time.timeScale, Is.Zero); Assert.That(SaveSafety.CanAccumulate(true), Is.False);
        yield return Ready(); AssertOriginalOpening();
    }
    [UnityTest]
    public IEnumerator RealHoldResetsAndSkipsCG()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return Frames();
        SaveMenuUI.Instance.ContinueLatest(); yield return UntilLine(0);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P)); yield return Frames(); Space(false);
        yield return new WaitForSecondsRealtime(Settings.lines[0].holdSeconds+1);
        Assert.That(Player.LineIndex,Is.Zero,"暂停后可以慢慢读");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Enter)); yield return Frames(); Space(false);
        Assert.AreEqual(0, Player.LineIndex, "回车不翻页");
        yield return WorkshopOrderSceneTests.TapScreen(new Vector2(Screen.width*.5f, Screen.height*.5f));
        yield return UntilLine(1);
        Assert.IsFalse(Player.WasSkipped);
        Space(true); yield return new WaitForSecondsRealtime(.7f);
        Assert.That(Player.SkipProgress, Is.InRange(.3f, .8f)); yield return Capture("intro-cg-hold-progress.png");
        Space(false); yield return Frames(); Assert.That(Player.SkipProgress, Is.Zero); Assert.That(Player.WasSkipped, Is.False);
        Space(true); yield return new WaitForSecondsRealtime(.05f); Space(false); yield return Frames();
        Assert.That(Player.WasSkipped, Is.False);
        Space(true); yield return new WaitForSecondsRealtime(1.2f); Assert.That(Player.IsPlaying, Is.True);
        yield return new WaitForSecondsRealtime(.4f); Assert.That(Player == null || Player.WasSkipped, Is.True);
        Assert.That(Player, Is.Not.Null);
        Assert.That(Player.ShowingTitle, Is.True);
        // Continue holding Space: it must not consume the title as well.
        yield return new WaitForSecondsRealtime(1);
        Assert.That(Player.ShowingTitle, Is.True);
        Assert.That(Player.transform.Find("标题留白/正式标题原图").GetComponent<CanvasGroup>().alpha, Is.GreaterThan(.9f));
        Space(false); yield return Ready(); AssertOriginalOpening();
    }
    [UnityTest]
    public IEnumerator TitleSkipAndBothLoadRoutesBypassCG()
    {
        Prepare(); yield return new EnterPlayMode(); Inject(); yield return Frames();
        var fast = Object.Instantiate(Settings);
        foreach (var line in fast.lines) line.holdSeconds = .01f;
        fast.pictureFadeSeconds = fast.captionFadeSeconds = .01f; fast.titleHoldSeconds = 2;
        SaveMenuUI.Instance.IntroSettingsOverride = fast;
        SaveMenuUI.Instance.AskNewGame(); yield return Frames(); Click(Find("确认"));
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (Player != null && !Player.ShowingTitle && EditorApplication.timeSinceStartup < deadline) yield return null;
        Assert.That(Player.ShowingTitle, Is.True);
        Space(true); yield return new WaitForSecondsRealtime(.7f);
        Assert.That(Player.SkipProgress, Is.Zero); Assert.That(Player.ShowingTitle, Is.True);
        yield return new WaitForSecondsRealtime(1); Space(false); yield return Ready(); AssertOriginalOpening();
        Object.Destroy(fast); SaveMenuUI.Instance.IntroSettingsOverride = null;
        Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();
        var order = WorkshopOrder.Current;
        order.CloseIntroduction(WorkshopOrder.Phase.Village); order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer(); GameFlowModalState.NotifyInteractReleased(); yield return Frames();
        SaveManager.Instance.ConfigureStore(store);
        var saved = SaveManager.Instance.SaveManual(); Assert.That(saved.Success, Is.True, saved.Message);
        string profile = GameSessionBootstrap.PlaythroughId;
        SaveMenuUI.Instance.ContinueLatest(); Assert.That(Player, Is.Null);
        yield return Ready(); Assert.That(Player, Is.Null); Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(profile));
        SaveMenuUI.Instance.OpenList(true); yield return Frames(); Click(Find("读取存档"));
        yield return Frames(); Click(Find("确认")); Assert.That(Player, Is.Null);
        yield return Ready(); Assert.That(Player, Is.Null); Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(profile));
        Assert.That(WorkshopOrder.Current.CurrentPhase, Is.EqualTo(saved.Record.Snapshot.Order.CurrentPhase));
        var actor = Object.FindFirstObjectByType<PlayerController>(); Assert.That(actor.enabled, Is.True);
        Vector3 before = actor.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W)); yield return new WaitForSecondsRealtime(.25f);
        Space(false); yield return Frames(); float moved = Vector3.Distance(before, actor.transform.position);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S)); yield return new WaitForSecondsRealtime(.25f);
        Space(false); yield return Frames();
        Assert.That(Mathf.Max(moved, Vector3.Distance(before, actor.transform.position)), Is.GreaterThan(.1f));
    }
    static void AssertOriginalOpening()
    {
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.WorldScenePath));
        Assert.That(Player, Is.Null); Assert.That(GameSessionBootstrap.Generation, Is.EqualTo(1));
        Assert.That(Resources.FindObjectsOfTypeAll<Texture2D>().Count(x => x.name == "IntroCG.SkipCircle"), Is.Zero);
        Assert.That(Resources.FindObjectsOfTypeAll<Sprite>().Count(x => x.name == "IntroCG.SkipCircle"), Is.Zero);
        Assert.That(Object.FindObjectsByType<OpeningSequence>(FindObjectsSortMode.None).Count(x => x.IsPlaying), Is.Zero);
        Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.True);
        Assert.That(GameFlowModalState.IsModalOpen, Is.False);
        Assert.That(WorkshopOrder.Current.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Village)); Assert.That(Time.timeScale, Is.EqualTo(1));
        var context = GameSessionBootstrap.GetSaveContext();
        Assert.That(context.ActivePlaySeconds, Is.LessThan(2)); Assert.That(context.AutoSaveElapsedSeconds, Is.LessThan(2));
    }
    // Capture live Play-mode canvases at target resolutions; never leave temporary render resources allocated.
    static IEnumerator Capture(string filename, int width = 1920, int height = 1080)
    {
        yield return Frames();
        var camera = Camera.main; bool ownCamera = camera == null;
        if (ownCamera) { camera = new GameObject("CG截图相机").AddComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black; }
        var oldTarget = camera.targetTexture; var previous = RenderTexture.active;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(x => x.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras = canvases.Select(x => x.worldCamera).ToArray(); var distances = canvases.Select(x => x.planeDistance).ToArray();
        var texture = new RenderTexture(width, height, 24); Texture2D image = null;
        try
        {
            texture.Create(); camera.targetTexture = texture;
            foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = camera.nearClipPlane + 1; }
            Canvas.ForceUpdateCanvases(); Player.Caption.ForceMeshUpdate(); Assert.That(Player.Caption.isTextOverflowing, Is.False);
            camera.Render(); RenderTexture.active = texture;
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            File.WriteAllBytes(Path.GetFullPath("Logs/BambooHarvest/" + filename), image.EncodeToPNG());
            Color edge = image.GetPixel(width - 5, height / 2); Assert.That(Mathf.Max(edge.r, edge.g, edge.b), Is.LessThan(.01f));
            var ring = (RectTransform)Player.transform.Find("长按跳过/长按进度");
            Vector3[] corners = new Vector3[4]; ring.GetWorldCorners(corners);
            Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, (corners[0] + corners[2]) / 2);
            Assert.That(center.x, Is.InRange(width * .9f, width - 8)); Assert.That(center.y, Is.InRange(8, height * .13f));
            int bright = 0;
            for (int x = (int)center.x - 20; x <= center.x + 20 && x < width; x++)
                for (int y = (int)center.y - 20; y <= center.y + 20 && y < height; y++)
                    if (x >= 0 && y >= 0 && image.GetPixel(x, y).r > .1f) bright++;
            if (!Player.ShowingTitle) Assert.That(bright, Is.GreaterThan(20), "Skip ring must be visibly rendered");
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = RenderMode.ScreenSpaceOverlay; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance = distances[i]; }
            camera.targetTexture = oldTarget; RenderTexture.active = previous;
            if (image != null) Object.Destroy(image); texture.Release(); Object.Destroy(texture);
            if (ownCamera) Object.Destroy(camera.gameObject); Canvas.ForceUpdateCanvases();
        }
    }
    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying)
        {
            if (SessionState.GetInt(Prefix + "Background", -1) >= 0) InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)SessionState.GetInt(Prefix + "Background", 0);
            if (SessionState.GetInt(Prefix + "Input", -1) >= 0) InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt(Prefix + "Input", 0);
            var device = InputSystem.devices.FirstOrDefault(x => x.name == "IntroCGTestKeyboard"); if (device != null) InputSystem.RemoveDevice(device);
            yield return new ExitPlayMode();
        }
        GameFlowModalState.NotifyInteractReleased();
        if (SessionState.GetString(Prefix + "Directory", "") == "") yield break;
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, SessionState.GetBool(Prefix + "Practice", false));
        SessionState.SetBool("BambooHarvest.StartPreview", SessionState.GetBool(Prefix + "Preview", false));
        string path = Path.GetFullPath(SessionState.GetString(Prefix + "Directory", ""));
        Assert.That(Path.GetDirectoryName(path), Is.EqualTo(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)).IgnoreCase);
        Assert.That(Path.GetFileName(path), Does.StartWith("GameIntroCGTests-"));
        if (Directory.Exists(path)) Directory.Delete(path, true);
        SessionState.EraseString(Prefix + "Directory"); SessionState.EraseBool(Prefix + "Practice"); SessionState.EraseBool(Prefix + "Preview");
        SessionState.EraseInt(Prefix + "Background"); SessionState.EraseInt(Prefix + "Input");
    }
}
