using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed partial class WorkshopOrderSceneTests
{
    // Inject a complete pointer gesture. No calls to Button.onClick or to the dialogue methods.
    internal static IEnumerator PointerTap(string target, Vector2? local = null)
    {
        var go = GameObject.Find(target);
        Assert.IsNotNull(go, target);
        var rect = go.GetComponent<RectTransform>();
        Canvas.ForceUpdateCanvases();
        if (go.TryGetComponent<Button>(out var button))
        {
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            var point = RaycastButton(go, hits);
            var limit = Time.realtimeSinceStartup + 3;
            while ((!button.IsInteractable() || !ButtonIsFrontmost(go, hits)) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
                point = RaycastButton(go, hits);
            }
            Assert.IsTrue(button.IsInteractable(), target + " 尚不可点击");
            AssertClickTarget(go, point, hits);
        }
        var xy = rect.rect;
        var screen = RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(
            local.HasValue ? Rect.NormalizedToPoint(xy,local.Value) : xy.center));
        yield return TapScreen(screen);
    }

    internal static IEnumerator TapScreen(Vector2 screen)
    {
        Mouse pointer = Mouse.current;
        bool own = pointer == null || pointer.native;
        if (own) pointer = InputSystem.AddDevice<Mouse>();
        try
        {
            if (own) yield return Frames(2);
            yield return SetMouse(pointer,screen,false);
            yield return MouseClick(pointer,screen,MouseButton.Left);
            yield return Frames(2);
        }
        finally
        {
            if (own && pointer.added) InputSystem.RemoveDevice(pointer);
        }
    }

    internal static IEnumerator ClickLine()
    {
        if (GameObject.Find("剧情选项 0"))
            yield return PointerTap("剧情选项 0");
        else
            yield return PointerTap("推进提示");
    }

    internal static IEnumerator AcknowledgeResult()
    {
        yield return new WaitForSecondsRealtime(.95f);
        yield return TapScreen(new Vector2(Screen.width*.5f,Screen.height*.35f));
    }

    // Inspect the ground beneath the live labels, independent of the current window aspect.
    static void CheckVillageStones()
    {
        var surface = GameObject.Find("河湾地图").transform.Find("图面/实景").GetComponent<RawImage>();
        var texture = (RenderTexture)surface.texture;
        var previous = RenderTexture.active;
        var sample = new Texture2D(24, 24, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = texture;
            int warm = 0;
            // Workshop forecourt, central lane, southern steps on the 1600 x 900 reference.
            foreach (Vector2 p in new[] { new Vector2(448,536), new Vector2(957,376), new Vector2(731,634) })
            {
                float v = .5f + (.5f - p.y/900) * (96f/129f);
                float u = .5f + (p.x/1600 - .5f) * (96f/129f) * (16f/9f) / 1.6f;
                sample.ReadPixels(new Rect(Mathf.Round(u*texture.width)-12, Mathf.Round(v*texture.height)-12,24,24), 0,0,false);
                Color avg = Color.clear;
                foreach (Color pixel in sample.GetPixels()) avg += pixel;
                avg /= 24 * 24;
                if (avg.r > avg.g && avg.g > avg.b && avg.r > .45f) warm++;
            }
            Assert.GreaterOrEqual(warm, 2, "河湾村的石路和院落应保持明亮暖色");
        }
        finally
        {
            RenderTexture.active = previous;
            Object.Destroy(sample);
        }
    }

    [UnityTest, Timeout(140000)]
    public IEnumerator MapAndDialogueUseTheirActualScreenTargets()
    {
        OpenTestScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        previousBackground = InputSystem.settings.backgroundBehavior;
        previousEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreInput = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keys = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();
            yield return Frames(6);
            var player = Object.FindFirstObjectByType<PlayerController>();
            var map = GameObject.Find("地图图标");
            Assert.IsNotNull(map);
            Assert.IsNotNull(map.GetComponent<CanvasRenderer>());
            var canvas = Object.FindFirstObjectByType<WorkshopOrderGuide>().GetComponent<Canvas>();
            Assert.That(GameObject.Find("任务提示").GetComponent<Text>().text, Does.Contain("按 E"));
            CaptureVillageView(canvas,"click-village");
            for (int i=0; i<3; ++i)
            {
                yield return PointerTap("地图图标");
                Assert.IsNotNull(GameObject.Find("河湾地图"),"点地图图标应进入实时地图");
                if (i==0)
            {
                CheckVillageStones();
                yield return CaptureFrame(GameObject.Find("河湾地图").GetComponentInParent<Canvas>(), "click-map.png");
            }
                yield return PointerTap("关闭地图");
                Assert.IsNull(GameObject.Find("河湾地图"));
                Assert.IsTrue(player.enabled);
            }
            yield return Press(keys,Key.M);
            Assert.IsNotNull(GameObject.Find("河湾地图"));
            yield return Press(keys,Key.M);
            Assert.IsNull(GameObject.Find("河湾地图"));
            Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<RouteSheet>().Length);
            yield return PointerTap("背包图标按钮");
            Assert.IsTrue(GameFlowModalState.IsModalOpen);
            yield return Press(keys,Key.B);
            Assert.IsFalse(GameFlowModalState.IsModalOpen);
            var elder = GameObject.Find("村口大爷").GetComponent<TemporaryDialogueEntryPoint>();
            MoveNear(elder.transform);
            yield return Frames(5);
            var npc = elder.GetComponent<NpcDialogueInteraction>();
            Assert.IsTrue(npc.PlayerIsInRange);
            Assert.That(npc.PromptText, Does.Contain("E"));
            CaptureVillageView(canvas,"approach-elder");
            yield return TapScreen(Camera.main.WorldToScreenPoint(elder.transform.position+Vector3.up*.7f));
            Assert.IsFalse(elder.IsOpen,"点人物不能发起交谈");
            yield return Press(keys, Key.E);
            Assert.IsTrue(elder.IsOpen);
            Assert.IsFalse(player.enabled);
            yield return Press(keys, Key.E);
            yield return Press(keys, Key.Enter);
            yield return TapScreen(new Vector2(Screen.width*.5f,Screen.height*.65f));
            Assert.AreEqual(0,elder.MessageIndex,"对话外点击和键盘都不能跳过第一句");
            yield return PointerTap("台词滚动区域");
            Assert.AreEqual(1,elder.MessageIndex);
            yield return PointerTap("推进提示");
            Assert.IsTrue(elder.IsAwaitingChoice);
            yield return TapScreen(new Vector2(Screen.width*.5f,Screen.height*.65f));
            yield return Press(keys,Key.DownArrow);
            yield return Press(keys,Key.Enter);
            Assert.IsTrue(elder.IsAwaitingChoice);
            Assert.AreEqual(0,elder.SelectedChoice);
            CaptureVillageView(GameObject.Find("剧情选项 1").GetComponentInParent<Canvas>(),"choose-reply");
            yield return PointerTap("剧情选项 1");
            Assert.AreEqual(1,elder.SelectedChoice);
            Assert.IsFalse(elder.IsOpen);
            Assert.IsTrue(player.enabled);
            Assert.AreEqual(WorkshopOrder.Phase.Home,WorkshopOrder.Current.CurrentPhase);
            foreach (var scene in new[]{SceneTransitionState.HomeSceneName, SceneTransitionState.WorkshopSceneName,
                                        SceneTransitionState.WorldSceneName})
            {
                yield return LoadSceneAndWait(scene);
                yield return Frames(4);
                yield return PointerTap("地图图标");
                Assert.IsNotNull(GameObject.Find("河湾地图"),scene);
                yield return PointerTap("关闭地图");
                Assert.IsFalse(GameFlowModalState.IsModalOpen);
                Assert.IsTrue(Object.FindFirstObjectByType<PlayerController>().enabled);
            }
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keys);
        }
    }
}
