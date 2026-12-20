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
 // Add local curtains without touching production logic or any save files.
 var curtainType=typeof(WorkshopOrder).GetNestedType("Curtain",BindingFlags.NonPublic);
 var stock=(IList)Field(order,"curtainStock");
 foreach(string state in new[]{"Woven","Lacquered","Drying","Dried","Dried"}) {
     var ctor=curtainType.GetConstructors()[0];var args=ctor.GetParameters().Select(p=>p.ParameterType.IsEnum?Enum.ToObject(p.ParameterType,0):p.ParameterType==typeof(bool)?(object)false:null).ToArray();
     var curtain=ctor.Invoke(args);var stateProperty=curtainType.GetProperty("State");stateProperty.SetValue(curtain,Enum.Parse(stateProperty.PropertyType,state));
     if(stock.Count==4) {var pattern=curtainType.GetProperty("Pattern");pattern.SetValue(curtain,Enum.ToObject(pattern.PropertyType,1));}
     stock.Add(curtain);
 }
 bag.Refresh();Assert.AreEqual(1,order.DryingCurtains);
 Assert.AreEqual(4,InventoryPaperView.Products().Count);
 Assert.IsFalse(InventoryPaperView.Products().Any(x=>x.name=="阴干中"));
 Assert.That(InventoryPaperView.Products().All(x=>x.icon!=null),Is.True);
 Assert.AreEqual(4,bag.GetComponentsInChildren<RawImage>().Count(x=>x.name=="图标"&&x.enabled&&x.texture!=null&&x.texture.name.Contains("帘")));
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
 shop.Select(-1);Assert.AreEqual(2,shop.Category);shop.Select(3);Assert.AreEqual(0,shop.Category);
 shop.Select(2);shop.GetComponentsInChildren<Button>().Single(b=>b.name=="下一分类").onClick.Invoke();Assert.AreEqual(0,shop.Category);
 Assert.AreEqual(0,shop.ProductPageCount);shop.TurnPage(1);Assert.AreEqual(0,shop.ProductPage);Assert.AreEqual(0,shop.Category);
 Assert.AreEqual(0,OnlineShopPaperView.WrapPage(3,3));Assert.AreEqual(2,OnlineShopPaperView.WrapPage(-1,3));
 Assert.IsFalse(shop.GetComponentsInChildren<Button>().Any(b=>b.name=="上一商品页"||b.name=="下一商品页"));
 Assert.That(shop.GetComponentsInChildren<PaperTriangle>().Where(t=>t.GetComponentInParent<Button>().name.Contains("分类")).All(t=>t.color==new Color32(67,91,152,255)),Is.True);
 Assert.That(shop.GetComponentsInChildren<TMP_Text>().Any(t=>t.text=="*注：48小时内发货 最快次日达～"),Is.True);
 int funds=order.Funds;Capture("paper-shop.png");ui.ShowShop();Assert.IsFalse(((GameObject)Field(ui,"shopPage")).activeSelf);Assert.AreEqual(funds,order.Funds);
 computer.SetActive(false);
 var journal=new WorkshopJournal();journal.RestoreSnapshot(new WorkshopJournal.Snapshot {Events=new System.Collections.Generic.List<WorkshopJournal.EntrySnapshot>{new WorkshopJournal.EntrySnapshot{Id="long",Title="长正文局部排版",Notes=string.Concat(Enumerable.Repeat("这是一段用于验证正文连续分页的文字。",200))}},People=new System.Collections.Generic.List<WorkshopJournal.EntrySnapshot>{new WorkshopJournal.EntrySnapshot{Id="person",Title="小皮",Notes="人物正文"}},Unphotographed=Array.Empty<string>(),Unread=Array.Empty<string>(),KnownPeople=Array.Empty<string>()});
 var type=typeof(WorkshopOrder).Assembly.GetType("WorkshopJournalView");var view=root.AddComponent(type);
 type.GetMethod("Build",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{journal});
 type.GetMethod("OpenBook",BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null).Invoke(view,null);
 yield return null;yield return null;
 var text=root.GetComponentsInChildren<TMP_Text>().Single(x=>x.name=="记录");text.ForceMeshUpdate();Assert.Greater(text.textInfo.pageCount,1);
 Assert.AreEqual(journal.CaptureSnapshot().Events[0].Notes,text.GetParsedText());
 Assert.That(text.text.StartsWith("<line-indent=2em>"),Is.True);
 Assert.Greater(text.textInfo.characterInfo[0].origin,text.textInfo.characterInfo[text.textInfo.lineInfo[1].firstCharacterIndex].origin+text.fontSize*1.8f);
 var tabImages=(RawImage[])Field(view,"tabs");
 Assert.AreEqual(3,tabImages.Length);
 Capture("paper-handbook.png");
 for(int i=0;i<3;i++){Assert.IsNotNull(tabImages[i],"Missing tab image "+i);Assert.IsNotNull(tabImages[i].transform.parent,"Missing tab parent "+i);}
 for(int i=0;i<3;i++) {
     var tabRect=(RectTransform)tabImages[i].transform.parent;
     Assert.AreEqual(.905f,tabRect.anchorMin.y,.0001f);
     Assert.AreEqual(.105f,tabRect.anchorMax.x-tabRect.anchorMin.x,.0001f);
 }
 const string closing="，。、；：？！）》」』】”’";
 for(int i=0;i<text.textInfo.lineCount;i++) {
     var line=text.textInfo.lineInfo[i];if(line.characterCount==0)continue;
     Assert.IsFalse(closing.Contains(text.textInfo.characterInfo[line.firstCharacterIndex].character));
 }
 Capture("paper-handbook.png");
 type.GetMethod("SelectCraft",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);
 Assert.AreEqual("",text.text);Assert.AreEqual("工艺书签弹出",tabImages[2].texture.name);
 Capture("paper-handbook-craft.png");
 type.GetMethod("Select",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{false});
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{1});Assert.AreEqual(2,text.pageToDisplay);
 type.GetMethod("Select",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{true});
 Assert.AreEqual("人物正文",text.GetParsedText());
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{1});Assert.AreEqual(journal.CaptureSnapshot().Events[0].Notes,text.GetParsedText());
 type.GetMethod("Turn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{-1});Assert.AreEqual("人物正文",text.GetParsedText());
 // Real person entries have no Photo bytes: resolve the existing shared portrait instead.
 type.GetMethod("Select",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{true});
 var portrait=(RawImage)Field(view,"photo");Assert.IsTrue(portrait.gameObject.activeSelf);
 Assert.AreSame(Resources.Load<Texture2D>("Hud2/小皮头像"),portrait.texture);
 var resolver=typeof(WorkshopOrder).Assembly.GetType("DialoguePanelV2").GetMethod("PortraitFor",BindingFlags.Static|BindingFlags.NonPublic);
 foreach(string person in new[]{"小皮","舅舅","村口大爷","七坨"}) {
     string asset=(string)resolver.Invoke(null,new object[]{person});Assert.IsNotNull(Resources.Load<Texture2D>("Hud2/"+asset));
 }
 Canvas.ForceUpdateCanvases();var corners=new Vector3[4];portrait.rectTransform.GetWorldCorners(corners);
 var sheet=(RectTransform)portrait.transform.parent.parent;var localRight=sheet.InverseTransformPoint(corners[2]).x;
 Assert.Less(localRight,sheet.rect.xMin+sheet.rect.width*.76f);
 Capture("paper-handbook-photo.png");
 text.text="<line-indent=2em>第一段正文，用来验证自然段首行缩进。第二行自动换行仍然靠左。\n第二段正文，同样需要首行缩进。";text.ForceMeshUpdate();
 var info=text.textInfo;int afterNewline=Array.FindIndex(info.characterInfo,0,info.characterCount,c=>c.character=='\n')+1;
 Assert.Greater(afterNewline,0);Assert.AreEqual(info.characterInfo[0].origin,info.characterInfo[afterNewline].origin,.1f);
 type.GetMethod("Select",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{true});
 const string score="第 1 张 · 普通宣纸帘    综合 D    +80 元\n编帘 D    刷漆 D    材料 ×1.00";
 journal.RestoreSnapshot(new WorkshopJournal.Snapshot {Events=new System.Collections.Generic.List<WorkshopJournal.EntrySnapshot>{new WorkshopJournal.EntrySnapshot{Id="score",Title="第一天 · 普通宣纸帘",Notes=score}},People=new System.Collections.Generic.List<WorkshopJournal.EntrySnapshot>(),Unphotographed=Array.Empty<string>(),Unread=Array.Empty<string>(),KnownPeople=Array.Empty<string>()});
 var events=(IList)typeof(WorkshopJournal).GetField("Events",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(journal);
 events[0].GetType().GetProperty("Photo").SetValue(events[0],File.ReadAllBytes("Logs/BambooHarvest/paper-shop.png"));
 type.GetMethod("Select",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{false});text.ForceMeshUpdate();
 Assert.AreEqual(score,journal.CaptureSnapshot().Events[0].Notes);Assert.AreEqual(1,text.textInfo.pageCount);
 Assert.That(text.text.Contains("\n编帘 D\n刷漆 D\n材料 ×1.00"),Is.True);Assert.That(text.text.Contains("<nobr>+80元</nobr>"),Is.True);
 Assert.AreEqual(0,text.characterSpacing);Assert.AreEqual(TextAlignmentOptions.TopLeft,text.alignment);
 Assert.AreEqual(.125f,((Button)Field(view,"previous")).GetComponent<RectTransform>().anchorMin.y,.001f);
 Capture("paper-handbook-score.png");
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
