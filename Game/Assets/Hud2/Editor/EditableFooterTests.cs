using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
public sealed class EditableFooterTests
{
 [Test] public void PrefabOpensInEditMode()
 {
  var stage=PrefabStageUtility.OpenPrefab(WorkshopFooterSetup.Path);
  try{
   var view=stage.prefabContentsRoot.GetComponent<WorkshopFooterView>();Assert.That(view,Is.Not.Null);
   Assert.That(((RectTransform)view.backpack.transform).offsetMin.x,Is.EqualTo(20));
   Assert.That(stage.prefabContentsRoot.transform.localScale,Is.EqualTo(Vector3.one));
   Assert.That(view.transform.Find("右下HUD布局").GetComponent<Canvas>().isRootCanvas,Is.False,"Prefab preview should inherit the UI editing canvas.");
  }finally{StageUtility.GoToMainStage();}
 }
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();}
 [UnityTest] public IEnumerator SerializedLayoutIsUsedAndNotOverwritten()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/WorkshopScene.unity");yield return new EnterPlayMode();
  var order=new WorkshopOrder(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));order.CompleteOpening();typeof(WorkshopOrder).GetProperty("Current").SetValue(null,order);
  var root=new GameObject("局部HUD验证",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
  var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
  var overlay=root.AddComponent<WorkshopDayOverlay>();overlay.Build(order);var hud=root.AddComponent<WorkshopHudV2>();hud.Build(overlay);
  yield return null;yield return null;Canvas.ForceUpdateCanvases();
  var view=root.GetComponentInChildren<WorkshopFooterView>();Assert.That(view,Is.Not.Null);Assert.That(root.GetComponentsInChildren<WorkshopFooterView>(true).Length,Is.EqualTo(1));
  var rect=(RectTransform)view.backpack.transform;Assert.That(rect.offsetMin,Is.EqualTo(new Vector2(20,0)));Assert.That(rect.offsetMax,Is.EqualTo(Vector2.zero));Assert.That(rect.localScale,Is.EqualTo(Vector3.one));
  Assert.That(rect.rect.width,Is.GreaterThan(80).And.LessThan(120));
  var footer=(RectTransform)view.transform.Find("右下HUD布局");var corners=new Vector3[4];footer.GetWorldCorners(corners);
  var owner=(RectTransform)root.transform;var relative=owner.InverseTransformPoint(corners[2]);Assert.That(relative.x,Is.EqualTo(owner.rect.xMax).Within(1));
  var offset=rect.offsetMin;rect.offsetMin=offset+Vector2.right*7;yield return null;yield return null;Assert.That(rect.offsetMin.x,Is.EqualTo(27).Within(.01));
  Assert.That(view.clock.font,Is.EqualTo(GameUIFontSettings.Current.boldTMP));Assert.That(view.funds.text,Is.EqualTo(order.Funds.ToString()));
  Assert.That(order.DayName,Is.EqualTo("第一天"));
  Assert.That(view.day.text,Is.EqualTo(order.DayName));
  view.backpack.onClick.Invoke();yield return null;Assert.That(GameFlowModalState.IsModalOpen,Is.True);hud.Close();yield return null;
  view.xiaoPi.onClick.Invoke();yield return null;Assert.That(GameFlowModalState.IsModalOpen,Is.True);hud.Close();yield return null;
  Assert.That(footer.GetComponent<Canvas>().sortingOrder,Is.EqualTo(321));
  Object.Destroy(root);yield return null;yield return new ExitPlayMode();
 }
}
