using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed partial class WorkshopOrderSceneTests
{
    // No warping the actor, disabling the controller, or jumping to a scene.
    // Follow the same bends chosen by the on-screen arrow using WASD.
    [UnityTest, Timeout(300000)]
    public IEnumerator NightWalkAcrossTheBridgeToTheYardAndThroughTheWorkshopDoor()
    {
        OpenTestScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return WalkFromSpawn();
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator NightWalkAroundTheThirdDayRock()
    {
        OpenTestScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return WalkPastTheRock();
    }

    IEnumerator WalkPastTheRock()
    {
        previousBackground=InputSystem.settings.backgroundBehavior;
        previousEditorBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreInput=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keys = InputSystem.AddDevice<Keyboard>();
        var order = WorkshopOrder.Current;
        Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        while (order.Days < 3)
        {
            order.AdvanceTime(order.MinutesUntilClose);
            Assert.IsTrue(order.TryStartNextDay());
        }
        yield return LoadSceneAndWait(SceneTransitionState.WorldSceneName);
        yield return WaitForMorning(order,3);
        order.AcceptCourtyardOrder();
        order.OpenComputer();
        order.ReadOrder();
        order.CloseComputer();
        yield return Frames(6);
        var guide = Object.FindFirstObjectByType<WorkshopOrderGuide>();
        // Start this focused regression at the approach with the nearer bamboo unavailable.
        var first = guide.ForestAim;
        Assert.NotNull(first);
        first.GetComponent<ChopableBamboo>().enabled = false;
        MoveTo(new Vector3(-87.5f,1.1f,41.1f));
        yield return Frames(8);
        Assert.AreNotEqual(first,guide.ForestAim);
        Debug.Log($"[林间] 寻找 {guide.ForestAim.position}，前一根 {first.position}");
        yield return FetchBamboo(keys);
        yield return WalkTheLane(keys,null,"工坊");
        yield return CrossDoor(SceneTransitionState.WorkshopSceneName);
        InputSystem.RemoveDevice(keys);
    }

    [UnityTest,Timeout(120000)]
    public IEnumerator NightGuestsHaveTheEKeyAtTheRouteEnd()
    {
        OpenTestScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return WalkToTheWindow();
    }

    IEnumerator WalkToTheWindow()
    {
        previousBackground=InputSystem.settings.backgroundBehavior;
        previousEditorBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreInput=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keys = InputSystem.AddDevice<Keyboard>();
        var order = WorkshopOrder.Current;
        Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        for (int day=4;day<=5;day++)
        {
            while(order.Days < day)
            {
                order.AdvanceTime(order.MinutesUntilClose);
                Assert.IsTrue(order.TryStartNextDay());
            }
            yield return LoadSceneAndWait(SceneTransitionState.WorldSceneName);
            yield return WaitForMorning(order,day);
            order.AcceptCourtyardOrder();
            if (day==4)
            {
                order.OpenComputer();
                order.ReadOrder();
                order.CloseComputer();
                WorkshopOrderTests.CompleteBaseCurtain(order);
                Assert.True(order.PendingTrial);
                yield return Frames(4);
                yield return DismissGuide();
            }
            string name = day==4 ? "老周" : "艾琳";
            var customer=GameObject.Find(name);
            var walker=Object.FindFirstObjectByType<PlayerController>();
            var way=Object.FindFirstObjectByType<VillageWayfinding>();
            MoveTo(new Vector3(-51.9f,3.5f,-.1f));
            yield return Frames(8);
            yield return FollowOnFoot(way,walker,keys,customer.transform,name);
            var talk=customer.GetComponent<NpcDialogueInteraction>();
            Assert.IsTrue(talk.PlayerIsInRange,$"{name}未获得交谈焦点，位置 {walker.transform.position}");
            Assert.False(GameObject.Find("小皮").GetComponent<NpcDialogueInteraction>().PlayerIsInRange);
            yield return Press(keys,Key.E);
            yield return Frames(3);
            Assert.IsTrue(talk.IsDialogueOpen);
            // This fixture skips days one to three, so there is no delivered turtle sample.
            string prompt = day==4 ? "下帘试捞" : WorkshopOrder.SampleAt(0).Name;
            Assert.NotNull(GameObject.Find(prompt), $"{name} 对话缺少「{prompt}」");
            yield return ClickAfterLayout(GameObject.Find("离开")); yield return Frames(2);
            yield return Frames(4);
        }
        InputSystem.RemoveDevice(keys);
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator NightLeaveTheDeskAfterFramingAilinsPaper()
    {
        OpenTestScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        previousBackground=InputSystem.settings.backgroundBehavior;
        previousEditorBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreInput=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keys = InputSystem.AddDevice<Keyboard>();
        var order = WorkshopOrder.Current;
        Object.FindFirstObjectByType<OpeningSequence>()?.CompleteImmediately();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        while (order.Days < 5)
        {
            order.AdvanceTime(order.MinutesUntilClose);
            Assert.IsTrue(order.TryStartNextDay());
        }
        order.AcceptCourtyardOrder();
        Assert.IsTrue(order.StartPaperLesson(0,false));
        yield return LoadSceneAndWait(SceneTransitionState.WorkshopSceneName);
        yield return Frames(7);
        Assert.IsTrue(order.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape));
        Assert.IsTrue(order.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave));
        for (int i=0;i<3;++i) Assert.IsTrue(order.CompletePaperStep(i));
        Assert.IsTrue(order.TryFinishLesson(WorkshopOrder.PaperDestination.Journal));
        yield return CloseJournal(keys, readPaper:true);

        // Replay the actual point of contact from the all-walking pass.
        var guest = Object.FindFirstObjectByType<AilinCompanion>().GetComponent<CharacterController>();
        Vector3 obstruction = new Vector3(7.95f,.04f,2.26f);
        guest.enabled=false;
        guest.transform.position = obstruction;
        guest.enabled=true;
        MoveTo(new Vector3(8.01f,1.08f,3.04f));
        yield return Frames(3);
        yield return Steer(keys,new Vector3(8,0,2.4f),.5f);
        yield return Steer(keys,new Vector3(8,0,.35f),.55f);
        Assert.IsTrue(guest.enabled);
        Assert.Greater(Mathf.Abs(guest.transform.position.x-obstruction.x),.65f);
        yield return WalkOutOfWorkshop(keys,false);
        Assert.IsTrue(order.TaughtLesson.HasValue);
        InputSystem.RemoveDevice(keys);
    }

    IEnumerator WalkFromSpawn()
    {
        previousBackground=InputSystem.settings.backgroundBehavior;
        previousEditorBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreInput=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var order=WorkshopOrder.Current;
        var intro=Object.FindFirstObjectByType<OpeningSequence>();
        if (intro && intro.IsPlaying) yield return TapScreen(new Vector2(Screen.width*.5f, Screen.height*.5f));
        yield return Frames(4);
        Assert.AreEqual(WorkshopOrder.Phase.Village,order.CurrentPhase);
        var elder=GameObject.Find("村口大爷").GetComponent<TemporaryDialogueEntryPoint>();
        var uncle=GameObject.Find("舅舅").GetComponent<TemporaryDialogueEntryPoint>();
        var way=Object.FindFirstObjectByType<VillageWayfinding>();
        var walker=Object.FindFirstObjectByType<PlayerController>();
        var canvas=Object.FindFirstObjectByType<WorkshopOrderGuide>().GetComponent<Canvas>();
        CaptureVillageView(canvas,"way-at-spawn");
        yield return FollowOnFoot(way,walker,keyboard,elder.transform,"到村口问路");
        yield return Press(keyboard,Key.E);
        Assert.IsTrue(elder.IsOpen,"到达终点时应该能与村口大爷交谈");
        yield return ClickLine();
        yield return ClickLine();
        yield return PointerTap("剧情选项 0");
        Assert.AreEqual(WorkshopOrder.Phase.Home,order.CurrentPhase);
        yield return Frames(4);
        yield return Press(keyboard,Key.M);
        Assert.That(GameObject.Find("河湾地图"),Is.Not.Null);
        yield return CaptureFrame(canvas,"night-way-home.png");
        yield return Press(keyboard,Key.M);
        yield return Frames(4);
        yield return FollowOnFoot(way,walker,keyboard,uncle.transform,"过桥去舅舅家");
        CaptureVillageView(canvas,"way-in-yard");
        yield return Press(keyboard,Key.E);
        Assert.IsTrue(uncle.IsOpen,"到达终点时应该能与舅舅交谈");
        for(int i=0;i<6 && uncle.IsOpen;i++) yield return ClickLine();
        Assert.AreEqual(WorkshopOrder.Phase.NewOrder,order.CurrentPhase);
        yield return Frames(3);
        yield return FollowOnFoot(way,walker,keyboard,null,"工坊门口");
        double deadline=EditorApplication.timeSinceStartup+20;
        while (SceneTransitionState.IsLoading || SceneManager.GetActiveScene().name!=SceneTransitionState.WorkshopSceneName)
        {
            Assert.That(EditorApplication.timeSinceStartup,Is.LessThan(deadline),"穿过工坊门要能进屋");
            yield return null;
        }
        var computer=Object.FindFirstObjectByType<WorkshopComputer>();
        Assert.NotNull(computer);
        Assert.AreEqual(WorkshopOrder.Phase.NewOrder,order.CurrentPhase);
        yield return Frames(4);
        yield return CrossWorkshop(keyboard,computer.transform.position);
        yield return Press(keyboard,Key.E);
        Assert.NotNull(computer.Screen,"走到电脑前要能看单");
        Click(computer.Screen,"订单");
        yield return Press(keyboard,Key.Escape);
        Assert.IsTrue(order.CanHarvest);
        yield return Frames(4);
        canvas=Object.FindFirstObjectByType<WorkshopOrderGuide>().GetComponent<Canvas>();
        yield return Press(keyboard,Key.M);
        yield return CaptureFrame(canvas,"night-way-room.png");
        yield return Press(keyboard,Key.M);
        yield return Frames(2);

        CaptureVillageView(canvas,"way-outside-frame");
        // Return to the lane by way of the wide aisle and the west door.
        var gate=GameObject.Find("WorkshopExitTriggerA").transform.position;
        yield return CrossWorkshop(keyboard,new Vector3(-10,0,gate.z));
        yield return Steer(keyboard,gate,.18f);
        yield return CrossDoor(SceneTransitionState.WorldSceneName);
        way=Object.FindFirstObjectByType<VillageWayfinding>();
        walker=Object.FindFirstObjectByType<PlayerController>();
        var guide=Object.FindFirstObjectByType<WorkshopOrderGuide>();
        var bamboo=Object.FindFirstObjectByType<BambooHarvest>();
        Assert.NotNull(guide.ForestAim);
        yield return FollowOnFoot(way,walker,keyboard,guide.ForestAim,"工坊到黄圈竹",bamboo);
        CaptureVillageView(guide.GetComponent<Canvas>(),"way-in-grove");
        yield return new WaitForSecondsRealtime(.26f);
        CaptureVillageView(guide.GetComponent<Canvas>(),"way-at-stem");
        var stalk=bamboo.CurrentTarget;
        Assert.IsTrue(stalk && stalk.CanChop,"到达终点后应能砍竹");
        for(int n=0;n<stalk.ChopsToFell;n++)
        {
            yield return Press(keyboard,Key.Space);
            yield return new WaitForSecondsRealtime(.13f);
        }
        deadline=EditorApplication.timeSinceStartup+12;
        while(!stalk.CanPickup)
        {
            Assert.Less(EditorApplication.timeSinceStartup,deadline,"等青竹落地");
            yield return null;
        }
        if(!stalk.IsInRange(walker.transform.position)) yield return Steer(keyboard,stalk.InteractPoint,1.1f);
        yield return Frames(3);
        yield return Press(keyboard,Key.Space);
        Assert.AreEqual(ChopableBamboo.Stage.Collected,stalk.CurrentStage);
        yield return DismissGuide();
        yield return Frames(6);
        yield return FollowOnFoot(way,walker,keyboard,null,"带青竹回工坊");
        yield return CrossDoor(SceneTransitionState.WorkshopSceneName);
        var bench=Object.FindFirstObjectByType<BambooWorkbench>();
        yield return CrossWorkshop(keyboard,bench.transform.position);
        yield return Press(keyboard,Key.E);
        yield return Frames(3);
        Assert.IsTrue(bench.IsOpen,"黄圈采完带回工坊要能坐下篾竹");
        InputSystem.RemoveDevice(keyboard);
    }

    static IEnumerator CrossDoor(string scene)
    {
        double end=EditorApplication.timeSinceStartup+20;
        while(SceneTransitionState.IsLoading || SceneManager.GetActiveScene().name!=scene)
        {
            Assert.Less(EditorApplication.timeSinceStartup,end,"等待进门 "+scene);
            yield return null;
        }
        yield return Frames(5);
    }

    static IEnumerator CrossWorkshop(Keyboard keys,Vector3 focus)
    {
        var here=Object.FindFirstObjectByType<PlayerController>().transform.position;
        yield return Steer(keys,new Vector3(here.x,0,2.4f),.51f);
        yield return Steer(keys,new Vector3(focus.x,0,2.4f),.51f);
        yield return Steer(keys,focus,1.22f);
    }

    static IEnumerator Steer(Keyboard keys,Vector3 destination,float stop)
    {
        var actor=Object.FindFirstObjectByType<PlayerController>().transform;
        var view=Camera.main.transform;
        double end=EditorApplication.timeSinceStartup+14;
        int presses=0;
        while(actor && !SceneTransitionState.IsLoading)
        {
            var d=destination-actor.position;
            d.y=0;
            if(d.magnitude<=stop) break;
            Assert.Less(EditorApplication.timeSinceStartup,end,$"未能走到 {destination} · 停在 {actor.position} · 锁{GameFlowModalState.IsInteractionBlocked} · 教学{FeatureTutorialOverlay.IsShowing} · 手册{(bool)GameObject.Find("宣纸帘手册")} · {InteractionPromptUI.CurrentMessage}");
            Vector3 heading=view.InverseTransformDirection(d.normalized);
            var axis=KeyPair(heading.x,heading.z);
            yield return SetKeys(keys,axis);
            yield return new WaitForSecondsRealtime(.085f);
            presses++;
        }
        yield return SetKeys(keys);
        yield return Frames(3);
        Debug.Log($"[实走] 靠近 {destination} · 小步 {presses}");
    }

    static Key[] KeyPair(float x,float z)
    {
        Key h=x<0?Key.A:Key.D;
        Key v=z<0?Key.S:Key.W;
        return Mathf.Abs(x)<.38f?new[]{v}:Mathf.Abs(z)<.29f?new[]{h}:new[]{h,v};
    }

    static IEnumerator FollowOnFoot(VillageWayfinding way,PlayerController walker,Keyboard keys,Transform person,string leg,BambooHarvest harvesting=null)
    {
        var t=walker.transform;
        var journal=Object.FindFirstObjectByType<WorkshopOrderGuide>();
        Vector3 sample=t.position;
        var start=Time.unscaledTime;
        var last=start;
        var deadline=EditorApplication.timeSinceStartup+65;
        int turns=0, hiddenChanges=0, reversals=0;
        bool hadStep=false;
        float nextDecision=0;
        Vector2 lastInput=Vector2.zero;
        var recent=new Queue<string>();
        string State() => $"{leg} · {string.Join(" → ",recent)} · 输入锁 {GameFlowModalState.IsInteractionBlocked} · {InteractionPromptUI.CurrentMessage}";
        void Queue()
        {
            if(InputState.currentUpdateType!=InputUpdateType.Dynamic || !way || !t || SceneTransitionState.IsLoading) return;
            // Read the same live route used by M in short strides.
            way.ProjectRoute(WorkshopOrder.Current,journal.GuideCue,journal.Tracking);
            if (Time.unscaledTime < nextDecision && way.HasNextStep) return;
            nextDecision=Time.unscaledTime+.14f;
            Vector3 stride=way.SuggestedStep.normalized;
            int x=stride.x<-.38f?-1:stride.x>.38f?1:0;
            int z=stride.z<-.38f?-1:stride.z>.38f?1:0;
            if (!way.HasNextStep && person) x=z=0;
            Vector2 nextInput=new Vector2(x,z);
            if (lastInput!=nextInput)
            {
                if (way.HasNextStep)
                {
                    turns++;
                    if (hadStep && Vector2.Dot(lastInput,nextInput)<0)
                    {
                        reversals++;
                        Debug.Log($"[急转] {leg} · {t.position:F2} · {lastInput:F0} 到 {nextInput:F0} · 目标步 {way.SuggestedStep:F2}");
                    }
                }
                else hiddenChanges++;
            }
            hadStep = way.HasNextStep;
            lastInput=nextInput;
            Key horizontal=x<0?Key.A:Key.D;
            Key vertical=z<0?Key.S:Key.W;
            var state= x!=0 && z!=0 ? new KeyboardState(horizontal,vertical) :
                x!=0 ? new KeyboardState(horizontal) : z!=0 ? new KeyboardState(vertical) : new KeyboardState();
            InputSystem.QueueStateEvent(keys,state);
        }
        InputSystem.onBeforeUpdate+=Queue;
        try
        {
            while(t && way && !SceneTransitionState.IsLoading)
            {
                if(person && !way.HasNextStep && (harvesting ? harvesting.CurrentTarget!=null :
                    Vector3.Distance(t.position,person.position)<2.35f)) break;
                if(Time.unscaledTime-last>.4f)
                {
                    if(recent.Count==10) recent.Dequeue();
                    recent.Enqueue(t.position.ToString("F1")+"/"+lastInput.ToString("F0"));
                    last=Time.unscaledTime;
                }
                if(EditorApplication.timeSinceStartup>deadline || (recent.Count>=4 &&
                    Time.unscaledTime-start>2 && Vector3.Distance(t.position,sample)<.14f))
                {
                    var guide = Object.FindFirstObjectByType<WorkshopOrderGuide>();
                    if(guide) CaptureVillageView(guide.GetComponent<Canvas>(),"way-obstacle");
                    Assert.Fail(State());
                }
                if(Time.unscaledTime-start>2)
                {
                    start=Time.unscaledTime;
                    sample=t.position;
                }
                yield return null;
            }
            Debug.Log("[实走] "+leg+" · 换向 "+turns+" · 反向 "+reversals+" · 收箭后 "+hiddenChanges+" · "+State());
        }
        finally {InputSystem.onBeforeUpdate-=Queue;}
        yield return SetKeys(keys);
        yield return Frames(2);
    }
}
