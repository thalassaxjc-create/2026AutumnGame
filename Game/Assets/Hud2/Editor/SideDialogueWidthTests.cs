using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class SideDialogueWidthTests
{
    static readonly BindingFlags Helpers = BindingFlags.NonPublic | BindingFlags.Static;
    static object Helper(string name, params object[] args) => typeof(WorkshopPromptSeamTests).GetMethod(name, Helpers).Invoke(null, args);
    static IEnumerator Frames() { yield return null; yield return null; yield return null; }

    [UnityTest]
    public IEnumerator SharedBottomBarFitsLiAuntTeaAndToolsAndLongBody()
    {
        Helper("Prepare"); yield return new EnterPlayMode(); yield return (IEnumerator)Helper("Begin", false);
        foreach (var role in new[] { VillageMarketDialogue.Role.LiAunt, VillageMarketDialogue.Role.TeaOwner, VillageMarketDialogue.Role.Blacksmith })
        {
            var merchant = Object.FindObjectsByType<VillageMarketDialogue>(FindObjectsSortMode.None).Single(x => x.MerchantRole == role);
            Helper("Teleport", merchant.transform.position + Vector3.right * .8f); yield return Frames();
            Assert.That(merchant.GetComponent<NpcDialogueInteraction>().TryBeginInteraction(), Is.True);
            yield return Frames(); Canvas.ForceUpdateCanvases();
            var back = (RectTransform)merchant.GetComponentsInChildren<DialogueInk>().Single(x=>x.name=="支线深色背景").transform;
            var card = (RectTransform)back.parent;
            Assert.That(card.anchorMin.x, Is.EqualTo(.095f).Within(.0001)); Assert.That(card.anchorMax.x, Is.EqualTo(.905f).Within(.0001));
            Assert.That(card.anchorMin.y, Is.EqualTo(.04f)); Assert.That(card.anchorMax.y, Is.LessThan(.5f));
            var title = card.Find("标题").GetComponent<Text>();
            var body = card.GetComponentsInChildren<Text>().Single(x => x.name == "说明");
            Assert.That(title.fontSize, Is.EqualTo(35)); Assert.That(body.fontSize, Is.EqualTo(27));
            Assert.That(body.resizeTextForBestFit, Is.False); Assert.That(body.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Wrap));
            foreach (var button in card.GetComponentsInChildren<Button>()) AssertInside(card, (RectTransform)button.transform);
            yield return (IEnumerator)Helper("Capture", "side-width-" + role + ".png", (Vector2Int?)new Vector2Int(1920, 1080), back);
            if (role == VillageMarketDialogue.Role.TeaOwner)
            {
                Assert.That(card.GetComponentsInChildren<Button>().Length, Is.GreaterThanOrEqualTo(9));
                var scroll = card.GetComponentInChildren<ScrollRect>();
                Assert.That(scroll.viewport.anchorMin.y, Is.EqualTo(.65f));
                body.text = string.Join("\n", Enumerable.Repeat("长文字显示检查：正文保持原字号，在新宽度内自动换行，超出原区域时可滚动阅读。", 12));
                yield return Frames(); Canvas.ForceUpdateCanvases();
                Assert.That(body.rectTransform.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
                Assert.That(body.rectTransform.rect.width, Is.LessThan(card.rect.width));
                scroll.verticalNormalizedPosition = 0; yield return Frames();
                Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(0).Within(.01));
                yield return (IEnumerator)Helper("Capture", "side-width-long-body.png", (Vector2Int?)new Vector2Int(1280, 720), back);
            }
            Click(card.Find("离开").GetComponent<Button>()); yield return Frames();
            Assert.That(merchant.GetComponent<NpcDialogueInteraction>().IsDialogueOpen, Is.False);
            Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.True);
        }
        // Mainline customers and market traders share one centred conversation layout.
        var type = typeof(WorkshopOrder).Assembly.GetType("VillageActivityView");
        var sample = new GameObject("Non-side layout boundary test");
        var legacy = Activator.CreateInstance(type, BindingFlags.NonPublic | BindingFlags.Instance, null,
            new object[] { sample.transform, (UnityEngine.Events.UnityAction)NoAction }, null);
        var root = (GameObject)type.GetProperty("Root", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(legacy);
        var legacyCard = (RectTransform)root.transform.Find("遮罩/告示与交易");
        Assert.That(legacyCard.anchorMin.x, Is.EqualTo(.095f)); Assert.That(legacyCard.anchorMax.x, Is.EqualTo(.905f).Within(.0001));
        Object.Destroy(sample);
    }
    static void NoAction() { }
    static void AssertInside(RectTransform outer, RectTransform child)
    {
        var corners = new Vector3[4]; child.GetWorldCorners(corners);
        foreach (var point in corners)
        {
            var local = outer.InverseTransformPoint(point);
            Assert.That(local.x, Is.InRange(outer.rect.xMin - .1f, outer.rect.xMax + .1f));
        }
    }
    static void Click(Button button)
    {
        Canvas.ForceUpdateCanvases(); var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
        var pointer = new PointerEventData(EventSystem.current) { position = (corners[0] + corners[2]) / 2, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(button));
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    [UnityTearDown]
    public IEnumerator Cleanup() => new WorkshopPromptSeamTests().Cleanup();
}
