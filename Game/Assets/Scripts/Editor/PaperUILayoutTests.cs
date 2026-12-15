using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;
public sealed class PaperUILayoutTests {
 static object Field(object o,string n)=>o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
 [UnityTest] public IEnumerator LocalViewsAndComputerToggle() {
 EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);yield return new EnterPlayMode();
 var order=new WorkshopOrder(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));
 typeof(WorkshopOrder).GetProperty("Current").SetValue(null,order);
 GreenBambooBag.RestoreSnapshot(3);
 var root=new GameObject("局部UI验证",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
 var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
 var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);
 var area=PaperUI.Region(root.transform,"背包区域",new Rect(.23f,.06f,.54f,.88f));var bag=area.gameObject.AddComponent<InventoryPaperView>();bag.Build();
 yield return null;yield return null;
 Assert.AreEqual(16,bag.GetComponentsInChildren<TMP_Text>().Count(x=>x.name=="物品"));
 Assert.That(InventoryPaperView.Materials().All(x=>x.count>0),Is.True);Assert.That(InventoryPaperView.Materials().Any(x=>x.name=="完整青竹"&&x.count==3),Is.True);
 foreach(var name in new[]{"RoughPieces","FinePieces","DefectivePieces","BambooRods","DefectiveRods","BambooThreads","DefectiveThreads"})typeof(WorkshopInventory).GetProperty(name).SetValue(null,1);
 typeof(WorkshopOrder).GetProperty("Brightener").SetValue(order,1);
 bag.Refresh();Assert.AreEqual(9,InventoryPaperView.Materials().Count);bag.Turn(0);Assert.AreEqual(1,bag.MaterialPage);Assert.AreEqual(0,bag.ProductPage);
 Assert.AreEqual(1,bag.GetComponentsInChildren<TMP_Text>().Count(x=>x.name=="物品"&&!string.IsNullOrEmpty(x.text)));
 bag.Turn(0);Assert.AreEqual(0,bag.MaterialPage);
 Assert.That(bag.GetComponentsInChildren<TMP_Text>().All(x=>x.font==GameUIFontSettings.Current.boldTMP),Is.True);
 Capture("paper-backpack.png");area.gameObject.SetActive(false);
 order.CompleteOpening();order.CloseIntroduction(WorkshopOrder.Phase.Village);order.CloseIntroduction(WorkshopOrder.Phase.Home);order.ReadOrder();order.CloseComputer();
 var overlay=root.AddComponent<WorkshopDayOverlay>();overlay.Build(order);var hud=root.AddComponent<WorkshopHudV2>();hud.Build(overlay);
 hud.Open("背包");yield return null;yield return null;
 Assert.IsFalse(root.GetComponentsInChildren<Button>().Any(x=>x.name=="关闭"));
 var oldBackground=InputSystem.settings.backgroundBehavior;var oldInput=InputSystem.settings.editorInputBehaviorInPlayMode;
 InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
 var keyboard=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keyboard);keyboard.MakeCurrent();
 InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
 Assert.IsNull(Field(hud,"activePage"));
 InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;

 var computer=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ComputerUI/ComputerUI.prefab"));
 computer.SetActive(true);yield return null;var ui=computer.GetComponentInChildren<ComputerUI>(true);ui.gameObject.SetActive(true);yield return null;
 ui.ShowOrders();Assert.IsTrue(((GameObject)Field(ui,"orderPage")).activeSelf);ui.ShowOrders();Assert.IsFalse(((GameObject)Field(ui,"orderPage")).activeSelf);
 ui.ShowShop();Assert.IsTrue(((GameObject)Field(ui,"shopPage")).activeSelf);
 var shop=ui.GetComponentInChildren<OnlineShopPaperView>();Assert.IsNotNull(shop);shop.Select(2);Assert.AreEqual(2,shop.Category);shop.Select(0);
 int funds=order.Funds;Capture("paper-shop.png");ui.ShowShop();Assert.IsFalse(((GameObject)Field(ui,"shopPage")).activeSelf);Assert.AreEqual(funds,order.Funds);
 computer.SetActive(false);
 var journal=new WorkshopJournal();journal.RestoreSnapshot(new WorkshopJournal.Snapshot {Events=new System.Collections.Generic.List<WorkshopJournal.EntrySnapshot>{new WorkshopJournal.EntrySnapshot{Id="long",Title="长正文局部排版",Notes=string.Concat(Enumerable.Repeat("这是一段用于验证正文连续分页的文字。",200))}},People=new System.Collections.Generic.List<WorkshopJournal.EntrySnapshot>{new WorkshopJournal.EntrySnapshot{Id="person",Title="人物局部测试",Notes="人物正文"}},Unphotographed=Array.Empty<string>(),Unread=Array.Empty<string>(),KnownPeople=Array.Empty<string>()});
 var type=typeof(WorkshopOrder).Assembly.GetType("WorkshopJournalView");var view=root.AddComponent(type);
 type.GetMethod("Build",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{journal});
 type.GetMethod("OpenBook",BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null).Invoke(view,null);
 yield return null;yield return null;
 var text=root.GetComponentsInChildren<TMP_Text>().Single(x=>x.name=="记录");text.ForceMeshUpdate();Assert.Greater(text.textInfo.pageCount,1);
 Assert.AreEqual(journal.CaptureSnapshot().Events[0].Notes,text.text);
 Capture("paper-handbook.png");
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{1});Assert.AreEqual(2,text.pageToDisplay);
 type.GetMethod("Select",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{true});
 Assert.AreEqual("人物正文",text.text);
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{1});Assert.AreEqual(journal.CaptureSnapshot().Events[0].Notes,text.text);
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{-1});Assert.AreEqual("人物正文",text.text);
 Assert.IsFalse(root.GetComponentsInChildren<Button>(true).Any(x=>x.name=="关闭手册"));
 InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
 Assert.IsFalse(GameFlowModalState.IsModalOpen);
 InputSystem.RemoveDevice(keyboard);InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldInput;
 yield return new ExitPlayMode();
 }
 static void Capture(string filename) {
 var go=new GameObject("截图相机");var camera=go.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.gray;
 var canvases=Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c=>c.isRootCanvas&&c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
 var rt=new RenderTexture(1920,1080,24);Texture2D image=null;var previous=RenderTexture.active;
 try{rt.Create();camera.targetTexture=rt;foreach(var c in canvases){c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=camera;c.planeDistance=1;}
 Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes("Logs/BambooHarvest/"+filename,image.EncodeToPNG());}
 finally{foreach(var c in canvases){c.renderMode=RenderMode.ScreenSpaceOverlay;c.worldCamera=null;}RenderTexture.active=previous;camera.targetTexture=null;if(image!=null)Object.Destroy(image);rt.Release();Object.Destroy(rt);Object.Destroy(go);}
 }
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();GameFlowModalState.NotifyInteractReleased();}
}
