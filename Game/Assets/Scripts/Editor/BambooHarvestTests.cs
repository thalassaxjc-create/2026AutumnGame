using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class BambooHarvestTests
{
    const string EvidencePath = "Logs/BambooHarvest";

    [Test]
    public void WorldInteractionClipsAreReadyForImmediatePlayback()
    {
        foreach (string path in WorldInteractionAudioSetup.AssetPaths)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.That(clip, Is.Not.Null, path);
            Assert.That(clip.channels, Is.EqualTo(1), path);
            Assert.That(clip.frequency, Is.EqualTo(44100), path);
            Assert.That(clip.length, Is.InRange(.05f, .5f), path);
            var settings = ((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings;
            Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM), path);
            Assert.That(settings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), path);
            Assert.That(settings.preloadAudioData, Is.True, path);
        }
    }

    [Test]
    public void WorldSceneHasExactlySixHarvestableStalks()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        GameObject forest = GameObject.Find("BambooForest");
        Assert.That(forest, Is.Not.Null);
        Assert.That(forest.transform.childCount, Is.EqualTo(90));
        Assert.That(forest.GetComponent<BambooHarvest>(), Is.Not.Null);
        ChopableBamboo[] stalks = forest.GetComponentsInChildren<ChopableBamboo>();
        Assert.That(stalks.Length, Is.EqualTo(6));
        Assert.That(stalks.All(b => b.enabled && b.ChopsToFell == 8), Is.True);
        Assert.That(BambooHarvest.EnsureHarvestStalks(forest.transform, 6), Is.EqualTo(6));
        Assert.That(forest.GetComponentsInChildren<ChopableBamboo>().Length, Is.EqualTo(6));
    }

    [UnityTest]
    public IEnumerator SpaceInputHarvestsSixStalksAndSurvivesSceneTransitions()
    {
        // Start inside the house: this catches initialization that only runs at game startup.
        EditorSceneManager.OpenScene(SceneTransitionState.HomeScenePath);
        yield return new EnterPlayMode();
        Application.runInBackground = true;
        var previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        var previousEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        SceneTransitionState.FailLoad();
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorldSceneName);
        yield return null;
        yield return null;

        // Indoor entry now starts the same story as launching WorldScene directly.
        // Finish its introduction before exercising the normal harvesting controls.
        Assert.That(WorkshopOrder.Current, Is.Not.Null);
        Object.FindFirstObjectByType<OpeningSequence>().CompleteImmediately();
        WorkshopOrder.Current.CloseIntroduction(WorkshopOrder.Phase.Village);
        WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        yield return null;

        var keyboard = InputSystem.AddDevice<Keyboard>("BambooTestKeyboard");
        keyboard.MakeCurrent();
        var harvest = Object.FindFirstObjectByType<BambooHarvest>();
        var player = Object.FindFirstObjectByType<PlayerController>();
        Assert.That(harvest, Is.Not.Null, "Indoor-to-world entry must initialize bamboo interaction.");
        var stalks = harvest.GetComponentsInChildren<ChopableBamboo>()
            .OrderBy(b => Vector3.Distance(b.transform.position, BambooHarvest.PathAnchor)).ToArray();
        Assert.That(stalks.Length, Is.EqualTo(6));
        Assert.That(GreenBambooBag.Count, Is.Zero);

        var roof = GameObject.Find("V4_Roofs").GetComponent<Renderer>();
        var tiled = roof.sharedMaterial;
        MovePlayer(player, new Vector3(-46.51f, 1.99f, 16.29f));
        yield return null;
        yield return null;
        Assert.That(roof.sharedMaterial, Is.Not.SameAs(tiled), "站在堂屋后巷，瓦顶必须让出视线。");
        Capture("00-rear-lane.png");
        yield return null;
        MovePlayer(player, Vector3.zero);
        // Fade uses elapsed seconds. In a fast headless run 90 frames may be < .2s.
        double clearedBy = Time.realtimeSinceStartupAsDouble + CourtyardOcclusion.FadeInSeconds + 1.5;
        while (roof.sharedMaterial != tiled && Time.realtimeSinceStartupAsDouble < clearedBy)
            yield return null;
        yield return null;
        Assert.That(roof.sharedMaterial, Is.SameAs(tiled), "离开后巷，恢复共用材质。");
        Assert.That(InteractionPromptUI.IsVisible, Is.False);
        yield return PressSpace(keyboard);
        Assert.That(stalks.Sum(b => b.Chops), Is.Zero, "Space outside interaction range must do nothing.");

        ChopableBamboo first = stalks[0];
        Vector3 firstPosition = first.transform.position;
        MovePlayer(player, firstPosition - Vector3.forward * 1.5f);
        yield return null;
        yield return null;
        Assert.That(harvest.CurrentTarget, Is.SameAs(first));
        Assert.That(InteractionPromptUI.CurrentMessage, Is.EqualTo("按空格键砍伐"));
        var mark = first.transform.Find("HarvestMark").GetComponent<MeshFilter>();
        Assert.That(mark.gameObject.activeInHierarchy, Is.True);
        Assert.That(mark.sharedMesh.name, Is.EqualTo("CaneHalo"));
        var halo = mark.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.That(halo.shader.name, Is.EqualTo("GuiLian/HarvestInk"));
        Assert.IsFalse(ShaderUtil.ShaderHasError(halo.shader));
        Assert.AreEqual(1,halo.GetFloat("_Held"));
        var fade = Camera.main.GetComponent<BambooOcclusionFade>();
        Assert.That(fade, Is.Not.Null, "正常进场景必须自动具备遮挡淡化。");
        var foreground = GameObject.Find("NatureExpandedForest").transform.GetChild(0);
        Vector3 authoredPosition = foreground.position;
        var foregroundRenderer = foreground.Find("NatureVisual").GetComponent<Renderer>();
        Material authoredMaterial = foregroundRenderer.sharedMaterial;
        foreground.position = Vector3.Lerp(Camera.main.transform.position, player.transform.position + Vector3.up, .7f) - Vector3.up * 2f;
        fade.Evaluate(1f);
        Assert.That(fade.FadedRendererCount, Is.GreaterThan(0));
        Assert.That(foregroundRenderer.sharedMaterial, Is.Not.SameAs(authoredMaterial));
        var fadeBlock = new MaterialPropertyBlock();
        foregroundRenderer.GetPropertyBlock(fadeBlock);
        Assert.That(fadeBlock.GetColor("_BaseColor").a, Is.InRange(.1f,.5f), "遮挡竹子应半透明，不能完全消失。");
        Assert.That(first.transform.Find("FallingStem/NatureVisual").GetComponent<Renderer>().sharedMaterial.name,
            Does.Not.Contain("occlusion"), "被砍的竹竿不能跟着淡化。");
        int fadeMaterials = fade.OwnedMaterialCount;
        int totalMaterials = Resources.FindObjectsOfTypeAll<Material>().Length;
        for(int cycle = 0; cycle < 100; cycle++)
        {
            fade.enabled = false;
            Assert.That(foregroundRenderer.sharedMaterial, Is.SameAs(authoredMaterial));
            fade.enabled = true;
            fade.Evaluate(1f);
        }
        Assert.That(fade.OwnedMaterialCount, Is.EqualTo(fadeMaterials));
        Assert.That(Resources.FindObjectsOfTypeAll<Material>().Length, Is.EqualTo(totalMaterials), "反复遮挡不能创建新材质。");
        foreground.position = Camera.main.transform.position - Camera.main.transform.forward * 10f;
        fade.Evaluate(1f);
        Assert.That(foregroundRenderer.sharedMaterial, Is.SameAs(authoredMaterial), "移开遮挡后恢复原材质。");
        foreground.position = authoredPosition;
        fade.Evaluate(1f);
        Capture("01-approach.png");

        yield return SetKeyboardState(keyboard, new KeyboardState(Key.Space));
        Assert.That(first.Chops, Is.EqualTo(1));
        Assert.That(first.GetComponent<AudioSource>().isPlaying, Is.True, "Each press must trigger audio.");
        Assert.That(first.GetComponent<AudioSource>().clip,
            Is.SameAs(Resources.Load<AudioClip>(WorldInteractionAudio.Chop1Path)));
        yield return WaitGameSeconds(0.4f);
        Assert.That(first.Chops, Is.EqualTo(1), "Holding Space must not repeat chops.");
        yield return SetKeyboardState(keyboard, new KeyboardState());

        // Overlapping interaction ranges: keep the started stalk, then release it on leaving range.
        ChopableBamboo other = stalks[1];
        Vector3 otherPosition = other.transform.position;
        other.transform.position = firstPosition + Vector3.right * 2.6f;
        MovePlayer(player, firstPosition + Vector3.right * 1.8f);
        yield return null;
        Assert.That(harvest.CurrentTarget, Is.SameAs(first));
        yield return PressSpace(keyboard);
        Assert.That(first.Chops, Is.EqualTo(2));
        Assert.That(first.GetComponent<AudioSource>().clip,
            Is.SameAs(Resources.Load<AudioClip>(WorldInteractionAudio.Chop2Path)), "第二次有效砍击应切换音效。");
        Assert.That(other.Chops, Is.Zero);
        MovePlayer(player, firstPosition + Vector3.right * 4f);
        yield return null;
        Assert.That(harvest.CurrentTarget, Is.SameAs(other));
        other.transform.position = otherPosition;
        MovePlayer(player, firstPosition - Vector3.forward * 1.5f);
        yield return null;

        // Loading and pause must suppress both prompts and harvest input.
        SceneTransitionState.IsLoading = true;
        yield return PressSpace(keyboard);
        Assert.That(first.Chops, Is.EqualTo(2));
        Assert.That(InteractionPromptUI.IsVisible, Is.False);
        SceneTransitionState.IsLoading = false;
        Time.timeScale = 0f;
        yield return PressSpace(keyboard);
        Assert.That(first.Chops, Is.EqualTo(2));
        Time.timeScale = 1f;

        for (int count = 3; count <= 7; count++)
        {
            yield return PressSpace(keyboard);
            Assert.That(first.Chops, Is.EqualTo(count), "Every new press must count, including rapid presses.");
            Assert.That(first.CurrentStage, Is.EqualTo(ChopableBamboo.Stage.Standing));
        }
        Assert.That(InteractionPromptUI.CurrentMessage, Is.EqualTo("按空格键砍伐（7/8）"));
        Capture("02-seven-chops.png");
        yield return PressSpace(keyboard);
        Assert.That(first.Chops, Is.EqualTo(8));
        Assert.That(first.CurrentStage, Is.EqualTo(ChopableBamboo.Stage.Falling));
        Assert.That(first.TryPickup(player.transform.position), Is.False, "Cannot pick up before the fall finishes.");
        Assert.That(first.TryChop(player.transform.position), Is.False);
        yield return WaitGameSeconds(0.25f);
        Assert.That(Vector3.Dot(first.transform.Find("FallingStem").up, Vector3.forward), Is.GreaterThan(0f),
            "The stem must fall away from the player, toward its drop.");
        Capture("03-falling.png");
        yield return WaitGameSeconds(0.65f);
        Assert.That(first.CurrentStage, Is.EqualTo(ChopableBamboo.Stage.Dropped));
        Assert.That(first.transform.Find("FallingStem").gameObject.activeSelf, Is.False);
        Assert.That(first.transform.Find("BambooStump"), Is.Not.Null);
        Assert.That(GreenBambooBag.Count, Is.Zero, "Felling must not automatically grant the item.");
        Assert.That(first.TryPickup(first.InteractPoint + Vector3.right * 10f), Is.False);
        MovePlayer(player, first.InteractPoint - Vector3.forward * 0.8f);
        yield return null;
        Assert.That(InteractionPromptUI.CurrentMessage, Is.EqualTo("按空格键拾取完整青竹"));
        Capture("04-drop.png");
        // Test the unobscured pickup toast here. FeatureTutorialTests covers the first-time overlay.
        TutorialProgress.MarkCompleted(FeatureTutorialOverlay.Backpack);
        yield return PressSpace(keyboard);
        Assert.That(GreenBambooBag.Count, Is.EqualTo(1));
        Assert.That(first.CurrentStage, Is.EqualTo(ChopableBamboo.Stage.Collected));
        Assert.That(first.GetComponent<AudioSource>().clip,
            Is.SameAs(Resources.Load<AudioClip>(WorldInteractionAudio.PickupPath)), "只在拾取成功后播放拾取声。");
        Assert.That(first.GetComponent<AudioSource>().pitch, Is.EqualTo(1f));
        Assert.That(first.TryPickup(player.transform.position), Is.False, "No duplicate rewards.");
        Assert.That(InteractionPromptUI.CurrentMessage, Is.EqualTo("获得1根完整青竹"));
        Capture("05-collected.png");

        // Exercise all six actual scene instances, with their original positions/colliders.
        for (int i = 1; i < stalks.Length; i++)
        {
            ChopableBamboo bamboo = stalks[i];
            MovePlayer(player, bamboo.transform.position - Vector3.forward * 1.5f);
            yield return null;
            for (int chop = 0; chop < 8; chop++)
                yield return PressSpace(keyboard);
            Assert.That(bamboo.Chops, Is.EqualTo(8), bamboo.name);
            yield return WaitGameSeconds(0.8f);
            MovePlayer(player, bamboo.InteractPoint - Vector3.forward * 0.8f);
            yield return null;
            yield return PressSpace(keyboard);
            Assert.That(GreenBambooBag.Count, Is.EqualTo(i + 1), bamboo.name);
        }
        Assert.That(stalks.All(b => b.CurrentStage == ChopableBamboo.Stage.Collected), Is.True);
        Assert.That(harvest.GetComponentsInChildren<ChopableBamboo>().Length, Is.EqualTo(6));
        yield return WaitGameSeconds(1.4f);
        Assert.That(InteractionPromptUI.IsVisible, Is.False);

        yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorkshopSceneName);
        yield return null;
        Assert.That(Resources.FindObjectsOfTypeAll<Material>().Count(m => m.name.EndsWith(" (occlusion)")), Is.Zero,
            "离开竹林场景必须释放遮挡材质。");
        Assert.That(GreenBambooBag.Count, Is.EqualTo(6));
        Assert.That(GameObject.Find("背包图标按钮"), Is.Not.Null, "进入工坊后仍能从常驻 HUD 打开背包。");
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorldSceneName);
        yield return null;
        harvest = Object.FindFirstObjectByType<BambooHarvest>();
        Assert.That(harvest, Is.Not.Null);
        Assert.That(harvest.GetComponentsInChildren<ChopableBamboo>().Length, Is.EqualTo(6));
        Assert.That(GreenBambooBag.Count, Is.EqualTo(6));
        player = Object.FindFirstObjectByType<PlayerController>();
        MovePlayer(player, harvest.GetComponentsInChildren<ChopableBamboo>()[0].transform.position - Vector3.forward * 1.5f);
        // EditMode runner ticks are not necessarily rendered game frames. Let the
        // loaded scene finish Start/Update before checking its shared prompt.
        yield return WaitGameSeconds(0.1f);
        Assert.That(WorkshopOrder.Current.CanHarvest, Is.True);
        Assert.That(GameFlowModalState.IsModalOpen, Is.False);
        Assert.That(harvest.GetComponentsInChildren<ChopableBamboo>()
            .All(b => b.CurrentStage == ChopableBamboo.Stage.Collected), Is.True,
            "正常剧情保留当日采集记录，出入工坊不能刷出重复材料。");
        Assert.That(harvest.GetComponentsInChildren<ChopableBamboo>()
            .SelectMany(b => b.GetComponentsInChildren<Collider>(true)).All(c => !c.enabled), Is.True,
            "重新进场景后，已收集竹子不能留下不可见的碰撞柱。");
        Assert.That(harvest.CurrentTarget, Is.Null);
        Assert.That(InteractionPromptUI.IsVisible, Is.False);

        InputSystem.RemoveDevice(keyboard);
        InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInputBehavior;
        yield return new ExitPlayMode();
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
    }

    static IEnumerator PressSpace(Keyboard keyboard)
    {
        yield return SetKeyboardState(keyboard, new KeyboardState(Key.Space));
        yield return SetKeyboardState(keyboard, new KeyboardState());
    }

    static IEnumerator WaitGameSeconds(float seconds)
    {
        float end = Time.time + seconds;
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (Time.time < end)
        {
            Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline), "Game time must keep advancing.");
            yield return null;
        }
    }

    static IEnumerator SetKeyboardState(Keyboard keyboard, KeyboardState state)
    {
        // EditMode coroutines also run on editor ticks. Queue into the actual game input update,
        // otherwise an editor input update can consume the event before MonoBehaviour.Update.
        bool queued = false;
        int frame = -1;
        System.Action beforeUpdate = () =>
        {
            if (queued || InputState.currentUpdateType != InputUpdateType.Dynamic)
                return;
            InputSystem.QueueStateEvent(keyboard, state);
            queued = true;
            frame = Time.frameCount;
        };
        InputSystem.onBeforeUpdate += beforeUpdate;
        double deadline = EditorApplication.timeSinceStartup + 10;
        try
        {
            while (!queued || Time.frameCount <= frame)
            {
                Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline), "The game must advance real frames.");
                yield return null;
            }
        }
        finally
        {
            InputSystem.onBeforeUpdate -= beforeUpdate;
        }
    }

    static void MovePlayer(PlayerController player, Vector3 position)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.position = position + Vector3.up * 0.1f;
        controller.enabled = true;
        Physics.SyncTransforms();
        Camera.main.GetComponent<CameraFollow>().SnapToTarget();
    }

    static void Capture(string filename)
    {
        Directory.CreateDirectory(EvidencePath);
        ScreenCapture.CaptureScreenshot(Path.Combine(EvidencePath, filename));
    }
}
