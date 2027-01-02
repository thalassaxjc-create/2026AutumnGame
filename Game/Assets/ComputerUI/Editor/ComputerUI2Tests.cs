using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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

public sealed class ComputerUI2Tests
{
    const string Prefab = "Assets/ComputerUI/ComputerUI.prefab";
    InputSettings.BackgroundBehavior background;
    InputSettings.EditorInputBehaviorInPlayMode editorInput;
    bool restoreInput;

    [UnityTearDown]
    public IEnumerator CleanupPlay()
    {
        if (restoreInput)
        {
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
        }
        if (Application.isPlaying)
            yield return new ExitPlayMode();
    }

    [Test]
    public void FooterMetricsAndImportedFontsArePreserved()
    {
        var settings = GameUIFontSettings.Current;
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings.regular, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Font>("Assets/ComputerUI/Fonts/ChillHuoSong_F_Regular.otf")));
        Assert.That(settings.bold, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Font>("Assets/ComputerUI/Fonts/ChillHuoSong_F_Bold.otf")));
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            // Keep these checks self-contained: Logs are local verification output, not project assets.
            AssertFooter(root, "资金", 72, new Vector2(3052.01f, -48.92f), new Vector2(375, 144));
            AssertFooter(root, "时间", 114, new Vector2(3457.58f, -10.68f), new Vector2(380, 228));
            AssertFooter(root, "天数", 72, new Vector2(3457.58f, -151.08f), new Vector2(380, 144));
            Assert.That(root.GetComponentsInChildren<Button>(true).Count(button => button.name is "订单" or "商店"), Is.EqualTo(2));
            Assert.That(root.GetComponentsInChildren<Transform>(true).Any(child => child.name.Contains("手册") || child.name.Contains("头像")), Is.False);
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                Assert.That(label.text, Does.Not.Contain("古籍").And.Not.Contain("常先生").And.Not.Contain("图书馆"));
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void AssertFooter(GameObject root, string name, float size, Vector2 position, Vector2 dimensions)
    {
        var label = Label(root, name);
        Assert.That(label.fontSize, Is.EqualTo(size));
        Assert.That(label.color, Is.EqualTo(Color.white));
        Assert.That((int)label.alignment, Is.EqualTo(2049));
        Assert.That(label.characterSpacing, Is.Zero);
        Assert.That(label.lineSpacing, Is.Zero);
        Assert.That(Vector2.Distance(label.rectTransform.anchoredPosition, position), Is.LessThan(.01f));
        Assert.That(Vector2.Distance(label.rectTransform.sizeDelta, dimensions), Is.LessThan(.01f));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void DailyTemplateUsesOrderDataAndRenders(int day)
    {
        var settings = Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
        var order = new WorkshopOrder(settings);
        order.CompleteOpening();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.CloseIntroduction(WorkshopOrder.Phase.Home);
        for (int index = 1; index < day; index++)
        {
            Assert.That(order.CloseDay(), Is.True);
            Assert.That(order.TryStartNextDay(), Is.True);
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        try
        {
            var screen = root.GetComponent<ComputerUI>();
            var view = root.GetComponent<ComputerOrderView>();
            screen.ShowOrders();
            view.Refresh(order);
            Assert.That(Label(root, "当日订单名称").text, Does.Contain(order.OrderName)
                .And.Contain(day == 1 ? "两张" : "各一张"));
            Assert.That(Label(root, "订单基础要求").text, Does.Contain(order.BasePrice.ToString()));
            Assert.That(Label(root, "进度数值").text, Does.EndWith("0%"));
            Assert.That(Find(root, "订单样稿").activeSelf, Is.True);
            Assert.That(Find(root, "第二张样稿").activeSelf, Is.True);
            Assert.That(Find(root, "无样稿状态").activeSelf, Is.False);
            for (int i = 0; i < 2; ++i)
            {
                string caption = Label(root, $"样稿 {i + 1} 进度").text;
                Assert.That(caption, Does.Contain(day == 1 ? i == 0 ? "第一张素帘" : "第二张素帘" : order.RequestedSheet(i).Name));
                Assert.That(caption, Does.Contain("待制作"));
            }
            Assert.That(root.GetComponentsInChildren<TMP_Text>().Count(label => label.name == "工序文字"),
                Is.EqualTo(day == 1 ? 6 : 7));
            foreach (var label in root.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing, Is.False, label.name);
                Assert.That(label.font, Is.Not.Null);
            }
            Render(root, $"day-{day}");
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void SubmitKeepsExistingRewardAndRefreshesAfterInventoryChanges()
    {
        var previous = WorkshopOrder.Current;
        var settings = Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
        var order = new WorkshopOrder(settings);
        SetOrder(order);
        WorkshopInventory.StartFirstDay();
        GameObject root = null;
        try
        {
            order.CompleteOpening();
            order.CloseIntroduction(WorkshopOrder.Phase.Village);
            order.CloseIntroduction(WorkshopOrder.Phase.Home);
            order.ReadOrder();
            order.CloseComputer();
            WorkshopOrderTests.CompleteBaseCurtain(order);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            var view = root.GetComponent<ComputerOrderView>();
            root.GetComponent<ComputerUI>().ShowOrders();
            view.Refresh(order);
            Assert.That(Find(root, "提交订单").activeInHierarchy, Is.True);
            Assert.That(Label(root, "进度数值").text, Does.Contain(Mathf.RoundToInt(order.Progress * 100f).ToString()));
            int before = order.Funds;
            view.Submit();
            Assert.That(order.DeliveredCount, Is.EqualTo(1));
            Assert.That(order.Funds, Is.EqualTo(before + order.LastDelivery.Value.Reward));
            Assert.That(Label(root, "资金").text, Is.EqualTo(order.Funds.ToString()));
            Assert.That(Find(root, "订单结算").activeSelf, Is.True);
            Assert.That(Label(root, "结算明细").text, Does.Contain(order.LastDelivery.Value.Reward.ToString()));
            view.Submit();
            Assert.That(order.DeliveredCount, Is.EqualTo(1));
            Assert.That(order.Funds, Is.EqualTo(before + order.LastDelivery.Value.Reward));
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
            SetOrder(previous);
            WorkshopInventory.StartFirstDay();
        }
    }

    [Test]
    public void LegacyUiUsesSharedFontAndChineseCharactersAreAvailable()
    {
        var label = new GameObject("字体回归", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        try
        {
            label.fontSize = 34;
            label.fontStyle = FontStyle.Normal;
            InteractionPromptUI.EnsureChineseFont(label);
            Assert.That(label.font, Is.EqualTo(GameUIFontSettings.Current.regular));
            label.fontStyle = FontStyle.Bold;
            InteractionPromptUI.EnsureChineseFont(label);
            Assert.That(label.font, Is.EqualTo(GameUIFontSettings.Current.bold));
            Assert.That(label.fontSize, Is.EqualTo(34));
            const string characters = "宣纸帘龟纹朱边编织劈竹剐青剑门抽丝订单交付资金天数暂无样稿";
            foreach (char character in characters)
                Assert.That(label.font.HasCharacter(character), Is.True, character.ToString());
        }
        finally { Object.DestroyImmediate(label.gameObject); }
    }

    [UnityTest]
    public IEnumerator ComputerSwitchesPagesAndExitRestoresPlayer()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorkshopScenePath);
        yield return new EnterPlayMode();
        background = InputSystem.settings.backgroundBehavior;
        editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreInput = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var order = new WorkshopOrder(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));
        order.CompleteOpening();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.CloseIntroduction(WorkshopOrder.Phase.Home);
        SetOrder(order);
        var computer = Object.FindFirstObjectByType<WorkshopComputer>();
        var player = Object.FindFirstObjectByType<PlayerController>();
        var character = player.GetComponent<CharacterController>();
        character.enabled = false;
        player.transform.position = computer.transform.position + new Vector3(-1.3f, .15f, 0);
        character.enabled = true;
        Physics.SyncTransforms();
        yield return Frames(2);
        yield return Press(keyboard, Key.E);
        Assert.That(computer.Screen, Is.Not.Null);
        Assert.That(player.enabled, Is.False);
        Click(Find(computer.Screen.gameObject, "商店").GetComponent<Button>());
        yield return Frames(2);
        Assert.That(Find(computer.Screen.gameObject, "商店内容").activeInHierarchy, Is.True);
        Assert.That(Find(computer.Screen.gameObject, "订单内容").activeInHierarchy, Is.False);
        Click(Find(computer.Screen.gameObject, "订单").GetComponent<Button>());
        yield return Frames(2);
        Assert.That(Find(computer.Screen.gameObject, "订单内容").activeInHierarchy, Is.True);
        Assert.That(Label(computer.Screen.gameObject, "当日订单名称").text, Does.Contain(order.OrderName));
        Assert.That(Label(computer.Screen.gameObject, "进度数值").text, Does.EndWith("0%"));
        Click(Find(computer.Screen.gameObject, "离开按钮").GetComponent<Button>());
        yield return Frames(2);
        Assert.That(computer.Screen.gameObject.activeSelf, Is.False);
        Assert.That(player.enabled, Is.True);
        Assert.That(GameFlowModalState.IsModalOpen, Is.False);
        Assert.That(order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Production));
        WorkshopOrderTests.CompleteBaseCurtain(order);
        int beforeFunds = order.Funds;
        yield return Press(keyboard, Key.E);
        Click(Find(computer.Screen.gameObject, "订单").GetComponent<Button>());
        yield return Frames(2);
        Click(Find(computer.Screen.gameObject, "提交订单").GetComponent<Button>());
        yield return Frames(2);
        Assert.That(order.DeliveredCount, Is.EqualTo(1));
        Assert.That(order.Funds, Is.EqualTo(beforeFunds + order.LastDelivery.Value.Reward));
        Assert.That(Label(computer.Screen.gameObject, "资金").text, Is.EqualTo(order.Funds.ToString()));
        Assert.That(Find(computer.Screen.gameObject, "订单结算").activeInHierarchy, Is.True);
        computer.Screen.GetComponent<ComputerOrderView>().Submit();
        Assert.That(order.DeliveredCount, Is.EqualTo(1));
        Click(Find(computer.Screen.gameObject, "确认").GetComponent<Button>());
        yield return Frames(2);
        Assert.That(player.enabled, Is.True);
        int fontCount = Resources.FindObjectsOfTypeAll<Font>().Length;
        for (int repeat = 0; repeat < 3; repeat++)
        {
            yield return Press(keyboard, Key.E);
            Click(Find(computer.Screen.gameObject, "订单").GetComponent<Button>());
            yield return Frames(2);
            yield return Press(keyboard, Key.E);
            Assert.IsFalse(computer.Screen.gameObject.activeSelf);
            Assert.IsTrue(player.enabled);
            yield return Frames(2);
            Assert.That(Resources.FindObjectsOfTypeAll<Font>().Length, Is.EqualTo(fontCount));
        }
        InputSystem.RemoveDevice(keyboard);
        yield return new ExitPlayMode();
    }

    static void Render(GameObject root, string suffix)
    {
        Directory.CreateDirectory("Logs/BambooHarvest/ComputerUI2");
        var canvas = root.GetComponent<Canvas>();
        var camera = new GameObject("UI2 verification camera").AddComponent<Camera>();
        var target = new RenderTexture(1920,1080,24);
        var previous = RenderTexture.active;
        Texture2D image = null;
        try
        {
            target.Create();
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(1920,1080,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1920,1080),0,0);
            image.Apply();
            File.WriteAllBytes($"Logs/BambooHarvest/ComputerUI2/{suffix}.png",image.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            camera.targetTexture = null;
            RenderTexture.active = previous;
            if (image != null) Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(camera.gameObject);
        }
    }

    static void Click(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer,hits);
        Assert.That(hits.Count,Is.GreaterThan(0),button.name);
        Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(button),button.name);
        ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
    }

    static void SetOrder(WorkshopOrder value) => typeof(WorkshopOrder).GetProperty("Current").SetValue(null,value);
    static GameObject Find(GameObject root,string name) =>
        root.GetComponentsInChildren<Transform>(true).Single(child=>child.name==name).gameObject;
    static TMP_Text Label(GameObject root,string name) => Find(root,name).GetComponent<TMP_Text>();

    static IEnumerator Press(Keyboard keyboard,Key key)
    {
        yield return InputFrame(()=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(key)));
        yield return InputFrame(()=>InputSystem.QueueStateEvent(keyboard,new KeyboardState()));
    }

    static IEnumerator InputFrame(Action queue)
    {
        int frame=-1;
        Action before=()=>
        {
            if(frame>=0 || InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
            queue();frame=Time.frameCount;
        };
        InputSystem.onBeforeUpdate+=before;
        var deadline=EditorApplication.timeSinceStartup+15;
        try
        {
            while(frame<0 || Time.frameCount<=frame)
            {
                Assert.That(EditorApplication.timeSinceStartup,Is.LessThan(deadline));
                yield return null;
            }
        }
        finally{InputSystem.onBeforeUpdate-=before;}
    }

    static IEnumerator Frames(int count)
    {
        int target=Time.frameCount+count;
        while(Time.frameCount<target)yield return null;
    }
}
