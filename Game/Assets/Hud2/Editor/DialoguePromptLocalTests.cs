using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
public sealed class DialoguePromptLocalTests
{
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();}
 [UnityTest] public IEnumerator NearbyPromptAndForegroundFooter()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/WorkshopScene.unity");yield return new EnterPlayMode();
  var player=Object.FindFirstObjectByType<PlayerController>();Assert.That(player,Is.Not.Null);
  var order=new WorkshopOrder(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));order.CompleteOpening();
  typeof(WorkshopOrder).GetProperty("Current").SetValue(null,order);
  if(EventSystem.current==null)new GameObject("局部验证事件",typeof(EventSystem),typeof(InputSystemUIInputModule));
  var root=new GameObject("局部HUD验证",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
  root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;root.GetComponent<Canvas>().sortingOrder=85;
  var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);
  var overlay=root.AddComponent<WorkshopDayOverlay>();overlay.Build(order);root.AddComponent<WorkshopHudV2>().Build(overlay);
  var npc=new GameObject("局部验证NPC");npc.AddComponent<NpcCharacter>().Configure("验证NPC");
  var entry=npc.AddComponent<TemporaryDialogueEntryPoint>();entry.ConfigureStory(WorkshopOrder.Phase.Village,"验证NPC：仅检查对话与提示。");
  var source=npc.AddComponent<NpcDialogueInteraction>();source.Configure(entry,"按 E · 局部验证",3);
  npc.transform.position=player.transform.position+Vector3.right*10;
  yield return null;yield return null;
  var marker=npc.transform.Find("DialogueMarker").GetComponentInChildren<Text>(true);
  Assert.That(marker.text,Is.Not.EqualTo(source.PromptText));
  npc.transform.position=player.transform.position+Vector3.right;yield return null;yield return null;
  Assert.That(source.PlayerIsInRange,Is.True);Assert.That(marker.gameObject.activeInHierarchy,Is.True);Assert.That(marker.text,Is.EqualTo(source.PromptText));
  Assert.That(source.TryBeginInteraction(),Is.True);yield return null;yield return null;
  Assert.That(marker.gameObject.activeInHierarchy,Is.False);
  var background=npc.GetComponentsInChildren<Image>().Single(i=>i.name=="对话背景");
  Assert.That(background.raycastTarget,Is.False);
  var dialogueCanvas=background.GetComponentInParent<Canvas>();
  var footer=root.GetComponentsInChildren<Canvas>(true).Single(c=>c.name=="右下HUD布局");
  Assert.That(footer.overrideSorting,Is.True);Assert.That(footer.sortingOrder,Is.GreaterThan(dialogueCanvas.sortingOrder));
  var parentCanvas=dialogueCanvas.GetComponent<RectTransform>();
  Assert.That(background.rectTransform.offsetMin.y,Is.LessThan(0));
  var bag=footer.GetComponentsInChildren<Button>().Single(b=>b.name=="背包图标按钮");Canvas.ForceUpdateCanvases();
  var rect=(RectTransform)bag.transform;var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
  var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
  Assert.That(hits.Count,Is.GreaterThan(0));Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(bag));
  entry.CloseDialogue();GameFlowModalState.NotifyInteractReleased();yield return null;yield return null;
  Assert.That(source.IsDialogueOpen,Is.False);Assert.That(marker.text,Is.EqualTo(source.PromptText));Assert.That(marker.gameObject.activeInHierarchy,Is.True);
  npc.transform.position=player.transform.position+Vector3.right*10;yield return null;yield return null;
  Assert.That(marker.text,Is.Not.EqualTo(source.PromptText));
  Object.Destroy(npc);Object.Destroy(root);yield return null;yield return new ExitPlayMode();
 }
}
