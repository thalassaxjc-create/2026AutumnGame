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
 // EnterPlayMode reloads the scripting domain. Build the captured UI references
 // only afterwards so the iterator's PressTab closure survives the reload.
 yield return ExerciseLocalViews();
 yield return new ExitPlayMode();
}
IEnumerator ExerciseLocalViews() {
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
 var samples = order.CaptureSnapshot();
 samples.BagUnread = true;
 samples.Curtains.Add(new WorkshopOrder.CurtainSnapshot { Id="dry", State=3, Weaving=WorkshopOrder.QualityGrade.B, Lacquer=WorkshopOrder.QualityGrade.A });
 samples.Curtains.Add(new WorkshopOrder.CurtainSnapshot { Id="wet", State=1, Weaving=WorkshopOrder.QualityGrade.S, Lacquer=WorkshopOrder.QualityGrade.B });
 samples.Curtains.Add(new WorkshopOrder.CurtainSnapshot { Id="woven", State=0, Weaving=WorkshopOrder.QualityGrade.SPlus });
 samples.StockIds = new[]{"dry","wet","woven"};
 var bagOrder=WorkshopOrder.RestoreSnapshot(samples,Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));
 typeof(WorkshopOrder).GetProperty("Current").SetValue(null,bagOrder);
 yield return null;yield return null;
 Assert.That(root.GetComponentsInChildren<Transform>().Any(x=>x.name=="背包新物品"),Is.True);
 hud.Open("背包");yield return null;yield return null;
 Assert.That(bagOrder.BagUnread, Is.False);
 var shown=root.GetComponentsInChildren<InventoryPaperView>().Single();
 Assert.That(shown.GetComponentsInChildren<CurtainPatternGraphic>().Length,Is.EqualTo(3));
 Assert.That(shown.GetComponentsInChildren<TMP_Text>().Where(t=>t.name=="品相").Select(t=>t.text),Is.EqualTo(new[]{"S+","A","B"}));
 Capture("backpack-grades.png");
 typeof(InventoryPaperView).GetMethod("Focus",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(shown,new object[]{1,0});
 CaptureLandscape("backpack-woven");
 typeof(WorkshopOrder).GetProperty("Current").SetValue(null,order);
 Assert.IsFalse(root.GetComponentsInChildren<Button>().Any(x=>x.name=="关闭"));
 var oldBackground=InputSystem.settings.backgroundBehavior;var oldInput=InputSystem.settings.editorInputBehaviorInPlayMode;
 InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
 var keyboard=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keyboard);keyboard.MakeCurrent();
 InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
 Assert.IsNull(Field(hud,"activePage"));
 InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;

 var mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();
 yield return Tap(keyboard, Key.B);
 Assert.AreEqual("背包",Field(hud,"activePage"));
 yield return ClickAt(mouse,new Vector2(Screen.width/2f,Screen.height/2f));
 Assert.AreEqual("背包",Field(hud,"activePage"));
 yield return Tap(keyboard, Key.B);
 Assert.IsNull(Field(hud,"activePage"));
 foreach(var panel in new[]{"背包","设置","小皮","七坨"}) {
     hud.Open(panel);yield return null;
     Assert.AreEqual(panel,Field(hud,"activePage"));
     yield return ClickAt(mouse,Vector2.one);
     Assert.IsNull(Field(hud,"activePage"),panel);
 }
 var computer=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ComputerUI/ComputerUI.prefab"));
 computer.SetActive(true);yield return null;var ui=computer.GetComponentInChildren<ComputerUI>(true);ui.gameObject.SetActive(true);yield return null;
 ui.ShowOrders();Assert.IsTrue(((GameObject)Field(ui,"orderPage")).activeSelf);ui.ShowOrders();Assert.IsFalse(((GameObject)Field(ui,"orderPage")).activeSelf);
 ui.ShowShop();Assert.IsTrue(((GameObject)Field(ui,"shopPage")).activeSelf);
 var shop=ui.GetComponentInChildren<OnlineShopPaperView>();Assert.IsNotNull(shop);shop.Select(2);Assert.AreEqual(2,shop.Category);
 CaptureLandscape("market-curtains");
 shop.Select(1);Capture("market-tools-1280x720.png",1280,720);shop.Select(0);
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
 typeof(WorkshopJournal).GetMethod("Meet",BindingFlags.Instance|BindingFlags.NonPublic)
     .Invoke(journal,new object[]{"小皮",order.DayName,SceneTransitionState.WorkshopSceneName});
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{1});
 Capture("handbook-villager-1280x720.png",1280,720);
 Assert.IsFalse(root.GetComponentsInChildren<Button>(true).Any(x=>x.name=="关闭手册"));
 var preview=order.CaptureSnapshot();
 preview.Learning.Skill=new[]{100,66,43,34,0,0,0};preview.Festival.Titles=3;
 preview.Learning.Works.Add(new WorkshopOrder.Work{Day=1,Grade=WorkshopOrder.QualityGrade.B,Edge=CurtainEdgeStyle.VermilionJade});
 preview.Learning.Works.Add(new WorkshopOrder.Work{Day=1,Grade=WorkshopOrder.QualityGrade.A});
 var bookOrder=WorkshopOrder.RestoreSnapshot(preview,Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));
 typeof(WorkshopOrder).GetProperty("Current").SetValue(null,bookOrder);
 void PressTab(string name)=>root.GetComponentsInChildren<Button>().Single(x=>x.name==name).onClick.Invoke();
 PressTab("手艺书签");yield return null;
 Assert.AreEqual(7,root.GetComponentsInChildren<TMP_Text>().Count(x=>x.name=="工艺"));
 Assert.IsFalse(root.GetComponentsInChildren<TMP_Text>().Any(x=>x.name=="称号名"||x.name=="作品名"||x.name=="记录"));
 Capture("handbook-crafts.png");
 PressTab("作品书签");yield return null;
 Assert.IsTrue(root.GetComponentsInChildren<CurtainPatternGraphic>().Any(x=>x.name=="帘样"));
 Capture("handbook-works.png");
 PressTab("上一页");yield return null;
 Assert.AreEqual("朱边青",root.GetComponentsInChildren<TMP_Text>().Single(x=>x.name=="作品名").text);
 Capture("handbook-vermilion-1680x720.png",1680,720);
 PressTab("下一页");yield return null;
 Assert.AreEqual("普通宣纸帘",root.GetComponentsInChildren<TMP_Text>().Single(x=>x.name=="作品名").text);
 PressTab("称号书签");yield return null;
 PressTab("印章落款");
 Assert.AreEqual(0,bookOrder.CaptureSnapshot().Learning.Signed);
 Capture("handbook-seals.png");
 PressTab("下一页");PressTab("上一页");PressTab("印章落款");
 Assert.AreEqual(-1,bookOrder.CaptureSnapshot().Learning.Signed);
 CaptureFreshSeal(bookOrder,view,PressTab);
 PressTab("事件书签");
 Assert.AreEqual(journal.CaptureSnapshot().Events[0].Notes,text.text);
 typeof(WorkshopOrder).GetProperty("Current").SetValue(null,order);
 InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
 Assert.IsFalse(GameFlowModalState.IsModalOpen);
 yield return Tap(keyboard,Key.N);
 Assert.IsTrue(GameFlowModalState.IsModalOpen);
 yield return ClickAt(mouse,new Vector2(Screen.width/2f,Screen.height/2f));
 Assert.IsTrue(GameFlowModalState.IsModalOpen);
 yield return Tap(keyboard,Key.N);
 Assert.IsFalse(GameFlowModalState.IsModalOpen);
 yield return Tap(keyboard,Key.N);
 Assert.IsTrue(GameFlowModalState.IsModalOpen);
 yield return ClickAt(mouse,Vector2.one);
 Assert.IsFalse(GameFlowModalState.IsModalOpen);
 hud.Open("设置");yield return null;
 var saves=GamePersistence.SaveMenuUI.Instance;
 saves.AskReturnToMenu(()=>Assert.Fail("点击背景不能确认返回主菜单"));
 yield return ClickAt(mouse,new Vector2(Screen.width/2f,Screen.height/2f));
 Assert.IsTrue(saves.ConfirmationOpen);
 yield return ClickAt(mouse,Vector2.one);
 Assert.IsFalse(saves.IsOpen);
 Assert.AreEqual("设置",Field(hud,"activePage"));
 yield return ClickAt(mouse,Vector2.one);
 Assert.IsNull(Field(hud,"activePage"));
 InputSystem.RemoveDevice(mouse);
 InputSystem.RemoveDevice(keyboard);InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldInput;
 }
 static IEnumerator Tap(Keyboard keyboard, Key key) {
     InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;
     InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
 }
 static IEnumerator ClickAt(Mouse mouse,Vector2 point) {
     InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(MouseButton.Left,true));yield return null;yield return null;
     InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;yield return null;
 }
 static void CaptureFreshSeal(WorkshopOrder book,Component view,Action<string> press) {
     var snapshot=book.CaptureSnapshot();
     snapshot.Festival.Titles |= 1 << 13;
     snapshot.Learning.Signed=0;
     snapshot.Learning.Notices.Honors.AddRange(new[]{1,13});
     snapshot.Learning.Unread |= 4;
     var order=WorkshopOrder.RestoreSnapshot(snapshot,Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));
     var current=typeof(WorkshopOrder).GetProperty("Current");
     var fields=BindingFlags.Instance|BindingFlags.NonPublic;
     var sound=(AudioSource)view.GetType().GetField("sealSound",fields).GetValue(view);
     var clip=sound.clip;
     try {
         current.SetValue(null,order);
         sound.clip=null;
         press("称号书签");
         var tick=view.GetType().GetMethod("AdvanceHonor",fields);
         tick.Invoke(view,new object[]{.21f});
         CaptureLandscape("handbook-new-seal");
         tick.Invoke(view,new object[]{.61f});
         CollectionAssert.AreEqual(new[]{1},order.CaptureSnapshot().Learning.Notices.Honors);
         Assert.AreEqual(0,order.CaptureSnapshot().Learning.Signed);
         Capture("handbook-settled-1280x720.png",1280,720);
     }
     finally { sound.clip=clip;current.SetValue(null,book); }
 }

 static void CaptureLandscape(string stem) {
     Capture(stem+"-1280x720.png",1280,720);
     Capture(stem+"-1680x720.png",1680,720);
 }

 static void Capture(string filename,int width=1920,int height=1080) {
     var roots=Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
         .Where(c=>c.isRootCanvas&&c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
     NightPaperCapture.Save(Path.Combine("Logs/BambooHarvest",filename),width,height,roots);
 }
 [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();GameFlowModalState.NotifyInteractReleased();}
}
