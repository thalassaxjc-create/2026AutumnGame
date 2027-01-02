using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

// Only the optional, long regression uses this driver. Never relocate the
// player or request a transition from a test in that run. The shorter default
// fixtures still verify arbitrary entry points and persistence after reloads.
public sealed partial class WorkshopOrderSceneTests
{
    static bool WalkingTrip => Environment.GetEnvironmentVariable("GUILIAN_STRIDE") == "1";

    static bool WalkFromTitle => WalkingTrip && FullCraftRun;

    static IEnumerator StartFromGameMenu(Keyboard keys)
    {
        var menu=GamePersistence.SaveMenuUI.Instance;
        menu.StoreOverride=new GamePersistence.SaveFileStore(
            Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"),
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GuiLian-Night-"+Guid.NewGuid().ToString("N")));
        yield return Frames(5);
        Assert.IsNull(WorkshopOrder.Current);
        yield return Press(keys, Key.LeftArrow);
        Assert.AreEqual("开始游戏",GameObject.Find("菜单选中印").transform.parent.name);
        yield return Press(keys, Key.Enter);
        double start=EditorApplication.timeSinceStartup;
        double limit=start+140;
        bool sawIntro=false, sawTitle=false;
        while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!=SceneTransitionState.WorldSceneName ||
            WorkshopOrder.Current==null || GamePersistence.SaveMenuUI.Instance.IsBusy)
        {
            var intro=Object.FindFirstObjectByType<IntroCGPlayer>();
            if (intro)
            {
                sawIntro |= intro.IsPlaying;
                sawTitle |= intro.ShowingTitle;
                Assert.IsFalse(intro.WasSkipped, "让开场自然结束");
            }
            Assert.Less(EditorApplication.timeSinceStartup,limit,"等待片头和入村");
            yield return null;
        }
        Assert.IsTrue(sawIntro && sawTitle);
        Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length,Is.EqualTo(1));
        NoteJourney(WorkshopOrder.Current,$"开始游戏 · 片头和题名已播完 · 进村共 {EditorApplication.timeSinceStartup - start:F1} 秒");
        yield return Frames(5);
    }

    static IEnumerator WalkTheLane(Keyboard keys, Transform destination, string title, BambooHarvest bamboo=null)
    {
        yield return Frames(6);
        var way = Object.FindFirstObjectByType<VillageWayfinding>();
        var walker = Object.FindFirstObjectByType<PlayerController>();
        Assert.NotNull(walker, title);
        Assert.NotNull(way, title);
        NoteJourney(WorkshopOrder.Current, "沿路去" + title);
        yield return FollowOnFoot(way, walker, keys, destination, title, bamboo);
    }

    static IEnumerator VisitRoom(Keyboard keys)
    {
        if (WalkingTrip)
        {
            yield return WalkTheLane(keys, null, "工坊");
            yield return CrossDoor(SceneTransitionState.WorkshopSceneName);
        }
        else yield return LoadSceneAndWait(SceneTransitionState.WorkshopSceneName);
    }

    static IEnumerator LeaveRoom(Keyboard keys, bool north = false)
    {
        if (!WalkingTrip)
        {
            yield return LoadSceneAndWait(SceneTransitionState.WorldSceneName);
            yield break;
        }
        yield return WalkOutOfWorkshop(keys,north);
    }

    static IEnumerator WalkOutOfWorkshop(Keyboard keys, bool north)
    {
        yield return Frames(4);
        var exit = GameObject.Find(north ? "WorkshopExitTriggerA" : "WorkshopExitTriggerB").transform.position;
        NoteJourney(WorkshopOrder.Current, north ? "从竹林侧门出" : "从南街正门出");
        if (north) yield return CrossWorkshop(keys, new Vector3(-10, 0, exit.z));
        else
        {
            // Keep the table and rack on the inside of the turn.
            var here = Object.FindFirstObjectByType<PlayerController>().transform.position;
            if (here.z > 0 || here.x < 2)
            {
                yield return Steer(keys,new Vector3(here.x,0,2.4f),.5f);
                yield return Steer(keys,new Vector3(8,0,2.4f),.5f);
            }
            else yield return Steer(keys,new Vector3(8,0,here.z),.5f);
            yield return Steer(keys,new Vector3(8,0,-6f),.55f);
        }
        yield return Steer(keys, exit,.18f);
        yield return CrossDoor(SceneTransitionState.WorldSceneName);
    }

    static IEnumerator Approach(Keyboard keys, Transform target, bool street = false)
    {
        if (!WalkingTrip) { MoveNear(target); yield break; }
        if (street)
        {
            yield return WalkTheLane(keys,target,target.name);
            var talk = target.GetComponent<NpcDialogueInteraction>();
            if (talk && target.name is "老周" or "艾琳" or "舅舅")
                Assert.IsTrue(talk.PlayerIsInRange, $"到达 {target.name} 时，E 应已指向这位街坊");
        }
        else
        {
            yield return Frames(4);
            NoteJourney(WorkshopOrder.Current, "走到 " + target.name);
            var guest = target.GetComponent<AilinCompanion>();
            if (guest)
            {
                var talk=guest.GetComponent<NpcDialogueInteraction>();
                if (!talk.PlayerIsInRange) yield return Steer(keys,target.position,1.22f);
                yield return Frames(4);
                Assert.IsTrue(talk.PlayerIsInRange,"艾琳跟到工坊后应能直接交谈");
            }
            else yield return CrossWorkshop(keys, target.position);
        }
        yield return Frames(3);
        Debug.Log($"[实走] {target.name} {target.position} · {InteractionPromptUI.CurrentMessage}");
    }

    static IEnumerator FetchBamboo(Keyboard keys)
    {
        yield return Frames(5);
        var guide = Object.FindFirstObjectByType<WorkshopOrderGuide>();
        var harvest = Object.FindFirstObjectByType<BambooHarvest>();
        var walker = Object.FindFirstObjectByType<PlayerController>();
        Assert.NotNull(guide.ForestAim,"侧门出去后要有黄圈竹");
        yield return WalkTheLane(keys,guide.ForestAim,"找黄圈竹",harvest);
        if (walker.transform.position.x < -92)
            CaptureVillageView(guide.GetComponent<Canvas>(), "way-grove-arrival");
        var stalk = harvest.CurrentTarget;
        Assert.IsTrue(stalk && stalk.CanChop,"到达终点后要能砍竹");
        for (int n=0;n<stalk.ChopsToFell;n++)
        {
            yield return Press(keys, Key.Space);
            yield return new WaitForSecondsRealtime(.14f);
        }
        double deadline=EditorApplication.timeSinceStartup+12;
        while (!stalk.CanPickup)
        {
            Assert.Less(EditorApplication.timeSinceStartup, deadline, "等青竹落地");
            yield return null;
        }
        if (!stalk.IsInRange(walker.transform.position)) yield return Steer(keys,stalk.InteractPoint,1.1f);
        yield return Frames(3);
        yield return Press(keys,Key.Space);
        Assert.AreEqual(ChopableBamboo.Stage.Collected,stalk.CurrentStage);
        yield return DismissGuide();
    }
}
