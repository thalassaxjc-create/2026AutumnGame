using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
public sealed class Hud2Tests
{
    static void SetOrder(WorkshopOrder value)=>typeof(WorkshopOrder).GetProperty("Current").SetValue(null,value);
    [UnityTearDown] public IEnumerator Cleanup(){if(Application.isPlaying)yield return new ExitPlayMode();}
    [UnityTest] public IEnumerator HudUsesRealDataAndRestoresModalResources()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorkshopScene.unity");yield return new EnterPlayMode();
        var order=new WorkshopOrder(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));SetOrder(order);
        var root=new GameObject("HUD regression",typeof(RectTransform));WorkshopStoryUIProxy(root);
        var overlay=root.AddComponent<WorkshopDayOverlay>();overlay.Build(order);
        var hud=root.AddComponent<WorkshopHudV2>();hud.Build(overlay);yield return null;
        var icons = root.GetComponentsInChildren<Button>(true).Where(x=>x.name.EndsWith("图标按钮")).Select(x=>x.name);
        Assert.That(icons, Is.EquivalentTo(new[]{"设置","时间控制","背包","手册","小皮","七坨","保存","读取","主菜单"}
            .Select(title=>title+"图标按钮")));
        foreach(var image in root.GetComponentsInChildren<RawImage>(true).Where(x=>x.name.EndsWith("图标")))Assert.That(image.texture,Is.Not.Null,image.name);
        var player=Object.FindFirstObjectByType<PlayerController>();bool wasEnabled=player.enabled;
        Directory.CreateDirectory("Logs/BambooHarvest/Hud2");Render("hud",root.GetComponent<Canvas>());yield return null;yield return null;
        int fonts=Resources.FindObjectsOfTypeAll<Font>().Length;
        for(int i=0;i<3;i++){
            hud.Open(i==0?"背包":i==1?"小皮":"七坨");
            Assert.That(GameFlowModalState.IsModalOpen,Is.True);Assert.That(player.enabled,Is.False);
            yield return null;yield return null;
            Render($"modal-{i}",root.GetComponent<Canvas>());yield return null;yield return null;
            hud.Close();yield return null;
            Assert.That(player.enabled,Is.EqualTo(wasEnabled));Assert.That(GameFlowModalState.IsModalOpen,Is.False);
        }
        Assert.That(Resources.FindObjectsOfTypeAll<Font>().Length,Is.EqualTo(fonts));
        var npc=new GameObject("测试人物");npc.transform.position=player.transform.position;
        npc.AddComponent<NpcCharacter>().Configure("村口大爷");
        var entry=npc.AddComponent<TemporaryDialogueEntryPoint>();
        entry.ConfigureStory(WorkshopOrder.Phase.Village,new[]{"村口大爷：第一句。","村口大爷：第二句。","主角：第三句。"},new[]{"选择一","选择二"});
        var source=npc.AddComponent<NpcDialogueInteraction>();source.Configure(entry,"测试",4);
        Assert.That(source.TryBeginInteraction(),Is.True);yield return null;
        var advance=typeof(TemporaryDialogueEntryPoint).GetMethod("AdvanceDialogue",BindingFlags.Instance|BindingFlags.NonPublic);
        advance.Invoke(entry,null);yield return null;
        var text=npc.GetComponentsInChildren<Text>(true).Single(x=>x.name=="Message");
        Assert.That(text.text,Does.Contain("第一句").And.Contain("第二句"));
        Render("dialogue",npc.GetComponentsInChildren<Canvas>(true).Where(c=>c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray());yield return null;yield return null;
        advance.Invoke(entry,null);yield return null;Assert.That(text.text,Is.EqualTo("：第三句。"));
        advance.Invoke(entry,null);yield return null;Assert.That(entry.IsAwaitingChoice,Is.True);
        var choice=npc.GetComponentsInChildren<Button>(true).Single(x=>x.name=="剧情选项 1");
        choice.onClick.Invoke();Assert.That(entry.IsOpen,Is.False);Assert.That(source.IsDialogueOpen,Is.False);
        Assert.That(player.enabled,Is.EqualTo(wasEnabled));
        Object.Destroy(npc);GreenBambooBag.AddOne();
        typeof(WorkshopHudV2).GetMethod("ReturnToMenu",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);
        yield return null;
        Assert.That(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,Is.EqualTo("MainMenu"));
        Assert.That(WorkshopOrder.Current,Is.Null);Assert.That(GreenBambooBag.Count,Is.Zero);
        Assert.That(BambooCraftSession.Current.Stage,Is.EqualTo(BambooCraftProgress.Step.PlaceBamboo));
        yield return new ExitPlayMode();
    }
    static void Render(string name,params Canvas[] canvases)
    {
        var camera=new GameObject("HUD snapshot camera").AddComponent<Camera>();
        var rt=new RenderTexture(1920,1080,24);var previous=RenderTexture.active;Texture2D image=null;
        try{
            rt.Create();camera.targetTexture=rt;
            foreach(var canvas in canvases){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;}
            Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
            image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();
            File.WriteAllBytes($"Logs/BambooHarvest/Hud2/{name}.png",image.EncodeToPNG());
        }finally{
            foreach(var canvas in canvases){canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;}
            camera.targetTexture=null;RenderTexture.active=previous;
            if(image!=null)Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);
        }
    }
    static void WorkshopStoryUIProxy(GameObject root){var c=root.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;var s=root.AddComponent<CanvasScaler>();s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=new Vector2(1920,1080);root.AddComponent<GraphicRaycaster>();}
}
