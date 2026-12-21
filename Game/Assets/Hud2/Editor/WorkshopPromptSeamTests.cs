using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using GamePersistence;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class WorkshopPromptSeamTests
{
    static readonly Vector3[] Corners = new Vector3[4];
    static PlayerController Player => Object.FindFirstObjectByType<PlayerController>();
    static void Prepare()
    {
        SessionState.SetBool("PromptSeam.Practice", SessionState.GetBool(WorkshopPracticeMode.PreferenceKey, false));
        SessionState.SetBool("PromptSeam.Preview", SessionState.GetBool("BambooHarvest.StartPreview", false));
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, false); SessionState.SetBool("BambooHarvest.StartPreview", false);
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
    }
    static IEnumerator Begin(bool workshop)
    {
        yield return GameSessionBootstrap.StartNewGame();
        Object.FindFirstObjectByType<OpeningSequence>().CompleteImmediately();
        var order = WorkshopOrder.Current;
        order.CloseIntroduction(WorkshopOrder.Phase.Village); order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer(); order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        GameFlowModalState.NotifyInteractReleased();
        if (workshop)
        {
            var craft = new BambooCraftProgress().CaptureSnapshot();
            craft.Stage = BambooCraftProgress.Step.CraftFinished; craft.ThreadCount = 100;
            craft.GatesCompleted = craft.PerfectGates = craft.GatePassCount;
            craft.DrawingGroupsCompleted = BambooCraftProgress.FinishingGroups;
            craft.FinishedInBatch = BambooCraftProgress.PiecesPerBatch;
            craft.preparationCharged = craft.finishingCharged = true;
            BambooCraftSession.RestoreSnapshot(craft); WorkshopInventory.CaptureCraft(BambooCraftSession.Current);
            Assert.That(order.Begin(WorkshopOrder.Stage.Weaving), Is.True);
            order.ConfirmWeaving(new WeavingMinigameController.WeavingResult { grade = WeavingMinigameController.WeavingGrade.B, gameMinutes = 60 });
            Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance), Is.True);
            while (SceneTransitionState.IsLoading) yield return null;
        }
        yield return Frames();
        SceneTransitionState.MustLeaveTrigger = SceneTransitionState.WaitForInteractRelease = false;
        GameFlowModalState.NotifyInteractReleased();
    }
    static IEnumerator Frames(int count = 4) { for (int i = 0; i < count; i++) yield return null; }
    static void Teleport(Vector3 position)
    {
        var body = Player.GetComponent<CharacterController>(); body.enabled = false;
        Player.transform.position = position; body.enabled = true; Physics.SyncTransforms();
    }
    static void EnterStation(LacquerStationTrigger station)
    {
        var body = Player.GetComponent<CharacterController>();
        Teleport(station.GetComponent<BoxCollider>().bounds.center - Player.transform.TransformVector(body.center));
        // A teleported CharacterController needs an actual Move to report trigger contacts reliably in batch mode.
        body.Move(Vector3.down * .05f);
        Physics.SyncTransforms();
        // UI-only integration boundary: invoke the existing trigger callback after positioning inside its real bounds.
        // This checks the original guarded entry and UI, not keyboard walking/PhysX trigger delivery.
        Assert.That(station.GetComponent<BoxCollider>().bounds.Intersects(body.bounds), Is.True);
        station.SendMessage("OnTriggerEnter", body);
    }
    static Rect Bounds(RectTransform rect)
    {
        var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera ?? Camera.main;
        rect.GetWorldCorners(Corners);
        var points = Corners.Select(p => RectTransformUtility.WorldToScreenPoint(camera, p)).ToArray();
        return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
    }
    static RawImage Icon(string name) => Object.FindObjectsByType<RawImage>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(x => x.name == name);

    [UnityTest]
    public IEnumerator WorkshopMarkersKeepCaptionsReadableAndExistingStationEntryWorks()
    {
        Prepare(); yield return new EnterPlayMode(); yield return Begin(true);
        var station = Object.FindFirstObjectByType<LacquerStationTrigger>();
        EnterStation(station);
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return Frames();
        Assert.That(InteractionPromptUI.IsVisible, Is.True,
            $"modal={GameFlowModalState.IsInteractionBlocked}, available={WorkshopOrder.Current.CanPlay(WorkshopOrder.Stage.Lacquer)}, near={typeof(LacquerStationTrigger).GetField("playerInRange", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(station) != null}");
        Assert.That(InteractionPromptUI.CurrentMessage, Does.Contain("刷"));
        var red = Icon("工坊红色叹号"); var yellow = Icon("工坊黄色叹号");
        Assert.That(red.enabled && red.gameObject.activeInHierarchy, Is.True);
        Assert.That(red.texture.name, Is.EqualTo("红色叹号")); Assert.That(yellow.texture.name, Is.EqualTo("黄色叹号"));
        Assert.That(InteractionPromptUI.TryGetWorldPromptBounds(station.transform, out Rect text), Is.True);
        Assert.That(Bounds(red.rectTransform).yMax, Is.LessThan(text.yMin - 1));
        yield return Capture("prompt-seam-workshop.png");
        var prompt = Object.FindFirstObjectByType<InteractionPromptUI>();
        var label = (Text)typeof(InteractionPromptUI).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(prompt);
        int size = label.fontSize; var font = label.font; var color = label.color;
        // Freeze only the station's UI Update while exercising multiline text through the original shared prompt.
        station.enabled = false;
        InteractionPromptUI.ShowAt("第一行：先确认当前材料\n第二行：这是换行后的工坊条件提示\n第三行：文字下方仍应留出感叹号间距", station.transform);
        yield return Frames();
        Assert.That(InteractionPromptUI.TryGetWorldPromptBounds(station.transform, out text), Is.True);
        Assert.That(Bounds(red.rectTransform).yMax, Is.LessThan(text.yMin - 1));
        Assert.That(label.fontSize, Is.EqualTo(size)); Assert.That(label.font, Is.SameAs(font)); Assert.That(label.color, Is.EqualTo(color));
        yield return Capture("prompt-seam-multiline.png");
        station.enabled = true;
        Teleport(station.transform.position + Vector3.right * 12); yield return new WaitForFixedUpdate(); yield return Frames();
        EnterStation(station); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return Frames();
        station.OpenMinigame(); yield return Frames();
        Assert.That(station.IsMinigameOpen, Is.True); Assert.That(red.enabled, Is.False);
        Teleport(station.transform.position + Vector3.right * 12); yield return new WaitForFixedUpdate(); yield return Frames();
        Assert.That(station.IsMinigameOpen, Is.False);
    }

    [UnityTest]
    public IEnumerator YellowMarkerAndOriginalNpcPromptAlternateWithoutChangingWorldNpcs()
    {
        Prepare(); yield return new EnterPlayMode(); yield return Begin(false);
        Assert.That(Object.FindObjectsByType<WorkshopMarkerGraphic>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        WorkshopOrderTests.WeaveCurtain(WorkshopOrder.Current, WeavingMinigameController.WeavingGrade.B);
        Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance), Is.True);
        while (SceneTransitionState.IsLoading) yield return null;
        var merchant = Object.FindObjectsByType<VillageMarketDialogue>(FindObjectsSortMode.None).Single(x => x.MerchantRole == VillageMarketDialogue.Role.XiaoPiBucket);
        Teleport(merchant.transform.position + Vector3.right * 8); yield return Frames();
        var yellow = Icon("工坊黄色叹号"); Assert.That(yellow.enabled && yellow.gameObject.activeInHierarchy, Is.True);
        var nameplate = merchant.transform.Find("Nameplate/Name").GetComponent<Text>();
        Assert.That(nameplate.gameObject.activeInHierarchy, Is.False, "远处只显示未读标记，隐藏水桶文字");
        yield return Capture("prompt-seam-yellow.png");
        Teleport(merchant.transform.position + Vector3.right * .8f); yield return Frames();
        var npc = merchant.GetComponent<NpcDialogueInteraction>();
        Assert.That(npc.PlayerIsInRange, Is.True); Assert.That(yellow.enabled, Is.False);
        Assert.That(nameplate.gameObject.activeInHierarchy, Is.True);
        Assert.That(Bounds(nameplate.rectTransform).width, Is.GreaterThan(0));
        bool hasPrompt = false;
        foreach (var text in merchant.GetComponentsInChildren<Text>()) if (text.text == npc.PromptText && text.enabled) hasPrompt = true;
        Assert.That(hasPrompt, Is.True);
        Assert.That(npc.TryBeginInteraction(), Is.True); yield return Frames();
        Assert.That(merchant.GetComponentsInChildren<DialogueInk>().Count(x=>x.name=="支线深色背景"), Is.EqualTo(1));
        merchant.SendMessage("Close"); yield return Frames();
        Assert.That(npc.IsDialogueOpen, Is.False); Assert.That(Player.enabled, Is.True);
        Teleport(merchant.transform.position + Vector3.right * 8); yield return Frames();
        Assert.That(yellow.gameObject.activeInHierarchy && yellow.enabled, Is.False, "相同话题不再提醒");
    }

    [UnityTest]
    public IEnumerator ConversationSitsLowAndCentredAtThreeAspectRatios()
    {
        Prepare(); yield return new EnterPlayMode(); yield return Begin(false);
        var merchant = Object.FindObjectsByType<VillageMarketDialogue>(FindObjectsSortMode.None).Single(x => x.MerchantRole == VillageMarketDialogue.Role.LiAunt);
        Teleport(merchant.transform.position + Vector3.right * .8f); yield return Frames();
        Assert.That(merchant.GetComponent<NpcDialogueInteraction>().TryBeginInteraction(), Is.True); yield return Frames();
        var background = (RectTransform)merchant.GetComponentsInChildren<DialogueInk>().Single(x => x.name == "支线深色背景").transform;
        var card = (RectTransform)background.parent;
        Assert.That(card.anchorMin, Is.EqualTo(new Vector2(.095f, .04f)));
        Assert.That(card.anchorMax.x, Is.EqualTo(.905f).Within(.0001f));
        Assert.That(card.anchorMax.y, Is.LessThan(.5f));
        var body = card.GetComponentsInChildren<Text>().Single(x => x.name == "说明").rectTransform; var min = body.anchorMin; var max = body.anchorMax;
        Assert.That(Object.FindFirstObjectByType<WorkshopFooterView>(), Is.Null);
        Assert.That(Bounds(background).yMin, Is.EqualTo(Bounds(card).yMin).Within(.1f));
        Assert.That(Bounds(background).yMax, Is.EqualTo(Bounds(card).yMax).Within(.1f));
        foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(1600, 1200) })
        {
            yield return Capture($"prompt-seam-side-{size.x}x{size.y}.png", size, background);
            Assert.That(body.anchorMin, Is.EqualTo(min)); Assert.That(body.anchorMax, Is.EqualTo(max));
        }
        card.Find("离开").GetComponent<Button>().onClick.Invoke(); yield return Frames();
        Assert.That(Player.enabled, Is.True);
    }

    static IEnumerator Capture(string file, Vector2Int? dimensions = null, RectTransform bar = null)
    {
        yield return Frames();
        var size = dimensions ?? new Vector2Int(1920, 1080);
        var camera = Camera.main; var oldTarget = camera.targetTexture; var previous = RenderTexture.active;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(x => x.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras = canvases.Select(x => x.worldCamera).ToArray(); var distances = canvases.Select(x => x.planeDistance).ToArray();
        var texture = new RenderTexture(size.x, size.y, 24); Texture2D image = null;
        try
        {
            texture.Create(); camera.targetTexture = texture;
            foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = camera.nearClipPlane + 1; }
            Canvas.ForceUpdateCanvases();
            foreach (var marker in Object.FindObjectsByType<WorkshopMarkerGraphic>(FindObjectsSortMode.None)) marker.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            if (bar != null)
            {
                var rect = Bounds(bar);
                Assert.That(rect.center.x, Is.EqualTo(size.x * .5f).Within(2));
                Assert.That(rect.yMin, Is.GreaterThan(0));
                Assert.That(rect.yMax, Is.LessThan(size.y * .5f));
            }
            camera.Render(); RenderTexture.active = texture;
            image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); image.Apply();
            File.WriteAllBytes(Path.GetFullPath("Logs/BambooHarvest/" + file), image.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = RenderMode.ScreenSpaceOverlay; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance = distances[i]; }
            camera.targetTexture = oldTarget; RenderTexture.active = previous;
            if (image != null) Object.Destroy(image); texture.Release(); Object.Destroy(texture); Canvas.ForceUpdateCanvases();
        }
    }
    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying) { Time.timeScale = 1; yield return new ExitPlayMode(); }
        GameFlowModalState.NotifyInteractReleased();
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, SessionState.GetBool("PromptSeam.Practice", false));
        SessionState.SetBool("BambooHarvest.StartPreview", SessionState.GetBool("PromptSeam.Preview", false));
        SessionState.EraseBool("PromptSeam.Practice"); SessionState.EraseBool("PromptSeam.Preview");
    }
}
