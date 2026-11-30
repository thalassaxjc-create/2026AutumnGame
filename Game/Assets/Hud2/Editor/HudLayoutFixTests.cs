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
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();}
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
  foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1600,1200)})Render(guide.GetComponent<Canvas>(),size);
  Click(button);yield return null;Click(button);Assert.That(clock.activeSelf,Is.False);
  if(order.CanCloseDay&&!order.TaughtLesson.HasValue){Click(button);yield return null;Click(next.GetComponent<Button>());for(int i=0;i<240&&order.Days==1;i++)yield return null;Assert.That(order.Days,Is.EqualTo(2));}
  yield return new ExitPlayMode();
 }
 static void Click(Button button,Vector2? point=null){Canvas.ForceUpdateCanvases();var r=(RectTransform)button.transform;var p=new PointerEventData(EventSystem.current){position=point??RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.center))};var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(p,hits);Assert.That(hits.Count,Is.GreaterThan(0),button.name);Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(button),button.name);ExecuteEvents.Execute(button.gameObject,p,ExecuteEvents.pointerClickHandler);}
 static void Render(Canvas canvas,Vector2Int size){Directory.CreateDirectory("Logs/BambooHarvest/HudLayoutFix");var camera=new GameObject("HUD verification").AddComponent<Camera>();var rt=new RenderTexture(size.x,size.y,24);var previous=RenderTexture.active;Texture2D image=null;try{rt.Create();camera.targetTexture=rt;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();File.WriteAllBytes($"Logs/BambooHarvest/HudLayoutFix/{size.x}x{size.y}.png",image.EncodeToPNG());}finally{canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;camera.targetTexture=null;RenderTexture.active=previous;if(image!=null)Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);}}
}
