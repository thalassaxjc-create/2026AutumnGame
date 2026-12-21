using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
public sealed class HudLayoutFixTests
{
 int recordedChoice;
 void RecordChoice(int value)=>recordedChoice=value;
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();}
 [UnityTest] public IEnumerator LongDialogueAndEightChoicesStayInsideBottomBar()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/WorkshopScene.unity");yield return new EnterPlayMode();
  var root=new GameObject("长对话布局验证",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
  var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
  var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
  var panel=new GameObject("对话容器",typeof(RectTransform),typeof(Image));panel.transform.SetParent(root.transform,false);((RectTransform)panel.transform).sizeDelta=Vector2.zero;
  var label=new GameObject("台词",typeof(RectTransform),typeof(Text));label.transform.SetParent(panel.transform,false);
  var text=label.GetComponent<Text>();text.font=GameUIFontSettings.Current.regular;text.color=Color.white;
  var view=root.AddComponent<DialoguePanelV2>();view.Build(panel.GetComponent<Image>(),text);view.ResetSpeaker("舅舅");
  view.Display(new[]{"舅舅："+new string('帘',2000)},0,false,new string[0],0,"E / Enter 继续    Esc 跳过",null);
  yield return null;Canvas.ForceUpdateCanvases();
  var scroll=root.GetComponentInChildren<ScrollRect>();Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
  var bg=panel.transform.Find("对话背景").GetComponent<RectTransform>();
  // The footer is hidden during a conversation. Keep every control inside the ink strip.
  var canvasRect=(RectTransform)root.transform;
  float Bottom(RectTransform rect) => canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).y - canvasRect.rect.yMin;
  Assert.That(Bottom(bg)/canvasRect.rect.height,Is.InRange(.03f,.06f));
  Assert.That(bg.GetComponent<DialogueInk>().raycastTarget,Is.False);
  Assert.That(Bottom(scroll.viewport),Is.GreaterThan(Bottom(bg)));
  Assert.That(Bottom((RectTransform)panel.transform.Find("推进提示")),Is.GreaterThan(Bottom(bg)));
  Render(canvas,new Vector2Int(1920,1080),"-long-dialogue");
  recordedChoice=-1;view.Display(new[]{"舅舅：请选择。"},0,true,Enumerable.Range(1,8).Select(n=>"选项 "+n).ToArray(),0,"",RecordChoice);
  yield return null;Assert.That(root.GetComponentsInChildren<Button>().Length,Is.EqualTo(8));
  foreach(var b in root.GetComponentsInChildren<Button>()){
   var rect=(RectTransform)b.transform;
   Assert.That(rect.anchorMin.y,Is.GreaterThan(.17f));
   Assert.That(rect.anchorMax.x,Is.LessThan(1));
   Assert.That(Bottom(rect),Is.GreaterThan(Bottom(bg)));
   Assert.That(rect.rect.height,Is.GreaterThan(25));
  }
  Render(canvas,new Vector2Int(1920,1080),"-eight-choices");
  root.GetComponentsInChildren<Button>().Single(b=>b.name=="剧情选项 7").onClick.Invoke();Assert.That(recordedChoice,Is.EqualTo(7));
  Object.Destroy(root);yield return null;yield return new ExitPlayMode();
 }
 [UnityTest] public IEnumerator LiveGuideLayoutAndClockPopup()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/WorldScene.unity");yield return new EnterPlayMode();
  var order=WorkshopOrder.Current;Assert.That(order,Is.Not.Null);Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();order.CompleteOpening();
  // Let the existing opening controller release its modal before interacting.
  for(int i=0;i<240 && GameFlowModalState.IsModalOpen;i++)yield return null;
  order.CloseIntroduction(WorkshopOrder.Phase.Village);order.CloseIntroduction(WorkshopOrder.Phase.Home);
  yield return null;yield return null;
  var guide=Object.FindFirstObjectByType<WorkshopOrderGuide>();var overlay=guide.GetComponent<WorkshopDayOverlay>();
  Assert.That(Object.FindObjectsByType<WorkshopHudV2>(FindObjectsSortMode.None).Length,Is.EqualTo(1));
  var labels=guide.GetComponentsInChildren<TMP_Text>(true);
  Assert.That(labels.Single(t=>t.name=="天数").text,Is.EqualTo($"天数 {order.Days:00}"));
  Assert.That(labels.Single(t=>t.name=="时间").font,Is.EqualTo(GameUIFontSettings.Current.boldTMP));
  var task=guide.GetComponentsInChildren<Text>(true).Single(t=>t.name=="任务提示");Assert.That(task.rectTransform.anchorMin,Is.EqualTo(new Vector2(0,1)));Assert.That(task.alignment,Is.EqualTo(TextAnchor.MiddleLeft));
  var clock=guide.transform.Find("时间倍率").gameObject;var next=guide.transform.Find("进入下一天").gameObject;
  Assert.That(clock.activeSelf,Is.False);Assert.That(next.activeSelf,Is.False);
  var button=guide.GetComponentsInChildren<Button>(true).Single(b=>b.name=="时间控制图标按钮");Click(button);yield return null;
  Assert.That(clock.activeSelf,Is.True);Assert.That(next.activeSelf,Is.EqualTo(order.CanCloseDay&&!order.TaughtLesson.HasValue));
  Assert.That(((RectTransform)next.transform).anchoredPosition.y,Is.EqualTo(((RectTransform)clock.transform).anchoredPosition.y));
  Click(clock.GetComponentsInChildren<Button>().Single(b=>b.name=="时间 · 2×"));Assert.That(order.Speed,Is.EqualTo(WorkshopOrder.ClockSpeed.Double));
  Click(guide.transform.Find("时间面板外部关闭").GetComponent<Button>(),new Vector2(Screen.width*.5f,Screen.height*.5f));Assert.That(overlay.ClockExpanded,Is.False);
  Assert.That(Mathf.Abs(((RectTransform)clock.transform).anchoredPosition.y-26+((RectTransform)guide.transform).rect.height*.0635f),Is.LessThan(.1f));
  foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1600,1200)})Render(guide.GetComponent<Canvas>(),size);
  var hud=guide.GetComponent<WorkshopHudV2>();hud.Open("设置");yield return null;
  var modal=guide.transform.Find("随身界面");
  Assert.That(modal.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="内容").text,Is.Empty);
  var save=modal.GetComponentsInChildren<Button>().Single(b=>b.name=="保存图标按钮");
  Assert.That(((RectTransform)save.transform).anchorMax.x-((RectTransform)save.transform).anchorMin.x,Is.EqualTo(.135f).Within(.0001f));
  Render(guide.GetComponent<Canvas>(),new Vector2Int(1920,1080),"-settings");
  string slot=Path.Combine(Path.GetTempPath(),"GuiLian-Hud-"+System.Guid.NewGuid().ToString("N"));
  try
  {
   var store=new GamePersistence.SaveFileStore(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"),slot);
   GamePersistence.SaveManager.Instance.ConfigureStore(store);
   Click(save);
   var feedback=GamePersistence.SaveMenuUI.Instance.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="保存反馈");
   Assert.That(feedback.text,Is.EqualTo("保存成功"));
   Assert.That(Directory.GetFiles(Path.Combine(slot,"manual"),"*.sav").Length,Is.EqualTo(1));
   Assert.That(GameFlowModalState.IsModalOpen,Is.True);
  }
  finally { if(Directory.Exists(slot))Directory.Delete(slot,true); }
  hud.Close();yield return null;
  Click(button);yield return null;Click(button);Assert.That(clock.activeSelf,Is.False);
  if(order.CanCloseDay&&!order.TaughtLesson.HasValue){Click(button);yield return null;Click(next.GetComponent<Button>());for(int i=0;i<240&&order.Days==1;i++)yield return null;Assert.That(order.Days,Is.EqualTo(2));}
  yield return new ExitPlayMode();
 }
 static void Click(Button button,Vector2? point=null){Canvas.ForceUpdateCanvases();var r=(RectTransform)button.transform;var p=new PointerEventData(EventSystem.current){position=point??RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.center))};var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(p,hits);Assert.That(hits.Count,Is.GreaterThan(0),button.name);Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(button),button.name);ExecuteEvents.Execute(button.gameObject,p,ExecuteEvents.pointerClickHandler);}
 static void Render(Canvas canvas,Vector2Int size,string suffix=""){Directory.CreateDirectory("Logs/BambooHarvest/HudLayoutFix");var camera=new GameObject("HUD verification").AddComponent<Camera>();var rt=new RenderTexture(size.x,size.y,24);var previous=RenderTexture.active;Texture2D image=null;try{rt.Create();camera.targetTexture=rt;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();File.WriteAllBytes($"Logs/BambooHarvest/HudLayoutFix/{size.x}x{size.y}{suffix}.png",image.EncodeToPNG());}finally{canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;camera.targetTexture=null;RenderTexture.active=previous;if(image!=null)Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);}}
}
