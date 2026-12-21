using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
public sealed class WorldPromptPolishTests
{
 bool closed;void Close()=>closed=true;
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();}
 [UnityTest] public IEnumerator AnchoredConditionsSystemNoticeAndSharedSidePanel()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/WorkshopScene.unity");yield return new EnterPlayMode();
  var player=Object.FindFirstObjectByType<PlayerController>();var target=GameObject.CreatePrimitive(PrimitiveType.Cube);target.transform.position=player.transform.position+Vector3.forward*2;
  InteractionPromptUI.ShowAt("先采集完整青竹或到集市购买斑竹",target.transform);yield return null;yield return null;
  Assert.That(InteractionPromptUI.IsVisible,Is.True);Assert.That(InteractionPromptUI.CurrentMessage,Does.StartWith("先采集"));
  var prompt=Object.FindFirstObjectByType<InteractionPromptUI>();var label=(Text)typeof(InteractionPromptUI).GetField("label",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(prompt);
  Assert.That(label.fontSize,Is.EqualTo(22));var position=label.rectTransform.anchoredPosition;target.transform.position+=Vector3.right*2;yield return null;
  Assert.That(Vector2.Distance(position,label.rectTransform.anchoredPosition),Is.GreaterThan(1));
  InteractionPromptUI.Hide();Assert.That(InteractionPromptUI.IsVisible,Is.False);
  var root=new GameObject("局部对话",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
  var panel=new GameObject("面板",typeof(RectTransform),typeof(Image));panel.transform.SetParent(root.transform,false);((RectTransform)panel.transform).sizeDelta=Vector2.zero;
  var text=new GameObject("正文",typeof(RectTransform),typeof(Text)).GetComponent<Text>();text.transform.SetParent(panel.transform,false);text.font=GameUIFontSettings.Current.regular;
  var view=root.AddComponent<DialoguePanelV2>();view.Build(panel.GetComponent<Image>(),text);view.ResetSpeaker("舅舅");
  view.Display(new[]{"【主线任务开启：继承权争夺战】\n第一天订单"},0,false,new string[0],0,"E 继续",null);
  Assert.That(root.transform.Find("面板/头像背景显示区域").gameObject.activeSelf,Is.False);
  Assert.That(root.GetComponentInChildren<ScrollRect>().viewport.anchorMin.x,Is.LessThan(.1f));Assert.That(text.text,Is.EqualTo("第一天订单"));
  view.Display(new[]{"舅舅：你好"},0,false,new string[0],0,"E 继续",null);
  Assert.That(root.transform.Find("面板/头像背景显示区域").gameObject.activeSelf,Is.True);Assert.That(root.GetComponentInChildren<ScrollRect>().viewport.anchorMin.x,Is.GreaterThan(.15f));Assert.That(text.text,Is.EqualTo("你好"));
  var npc=new GameObject("支线验证");var type=typeof(WorkshopOrder).Assembly.GetType("VillageActivityView");
  var side=Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{npc.transform,(UnityAction)Close},null);
  var sideRoot=(GameObject)type.GetProperty("Root",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(side);sideRoot.SetActive(true);
  var card=sideRoot.transform.Find("遮罩/告示与交易").GetComponent<RectTransform>();Assert.That(card.anchorMax.x+card.anchorMin.x,Is.EqualTo(1f).Within(.001f));Assert.That(card.anchorMax.y,Is.LessThan(.5f));
  var leave=card.Find("离开").GetComponent<Button>();var rect=(RectTransform)leave.transform;Assert.That(rect.anchorMin.x,Is.GreaterThan(.7f));Assert.That(rect.anchorMin.y,Is.GreaterThan(.03f));Assert.That(rect.anchorMax.y,Is.LessThan(.20f));
  leave.onClick.Invoke();Assert.That(closed,Is.True);
  Object.Destroy(target);Object.Destroy(root);Object.Destroy(npc);yield return null;yield return new ExitPlayMode();
 }
}
