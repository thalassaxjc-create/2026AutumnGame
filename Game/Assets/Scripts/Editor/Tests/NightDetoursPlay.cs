using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;
using Visit = WorkshopJourney.Errand;

public sealed partial class WorkshopOrderSceneTests
{
    static bool Detours => Environment.GetEnvironmentVariable("GUILIAN_DETOURS") == "1";
    static bool ShareTrip => FullCraftRun && Environment.GetEnvironmentVariable("GUILIAN_SHARE") == "1";
    static bool LearningTrip => Detours && FullCraftRun && !ShareTrip;

    static IEnumerator ShareSecondSheet(WorkshopOrder order, Keyboard keyboard)
    {
        int before = order.Funds;
        int rival = order.XiaoPiFunds;
        Assert.IsTrue(order.CanExchangeBlank);
        yield return Frames(3);
        yield return Press(keyboard, Key.P);
        yield return Frames(3);
        var swap = GameObject.Find("找小皮换帘");
        Assert.NotNull(swap);
        yield return ClickAfterLayout(GameObject.Find("关闭")); yield return Frames(2);
        Assert.AreEqual(before, order.Funds, "默认回到工位，不花钱");
        yield return Frames(3);
        yield return Press(keyboard, Key.P);
        yield return Frames(3);
        yield return CaptureFrame(swap.GetComponentInParent<Canvas>(), $"night-help-{order.Days}.png");
        yield return PointerTap("找小皮换帘");
        yield return Frames(3);
        Assert.AreEqual(0, GreenBambooBag.Count);
        Assert.AreEqual(before - WorkshopOrder.BlankPrice, order.Funds);
        Assert.AreEqual(rival + WorkshopOrder.BlankPrice, order.XiaoPiFunds);
        Assert.AreEqual(1, order.WovenCurtains);
        Assert.IsTrue(order.TookBlank);
        Assert.AreEqual(WorkshopJourney.Stop.Brush, WorkshopJourney.Resolve(order).Place);
        Assert.IsFalse(order.TryExchangeBlank());
        NoteJourney(order, $"小皮递来 B 级帘坯 · 工钱 {WorkshopOrder.BlankPrice} 元 · 对手账 {order.XiaoPiFunds} 元");
    }
    static int StreetMoney(int day) => day switch { 1=>30, 2=>30, 3=>25, 4=>20, _=>0 };

    // Enter each errand through its world prompt while our own sheet is on the rack.
    // No direct rewards, forced quest state or shortcut to the next morning.
    static IEnumerator OutWhileDrying(WorkshopOrder order, Keyboard keyboard)
    {
        var visit=order.Days switch
        {
            1=>Visit.Notice, 2 when order.DeliveredCount==0=>Visit.Review,
            2=>Visit.Collector, 3=>Visit.Scuffle, _=>Visit.Register
        };
        string title=WorkshopJourney.Invitation(order,visit);
        int payment = order.Days==2 ? 15 : StreetMoney(order.Days);
        int cash=order.Funds;
        int stock=order.PlainCurtains;
        yield return Frames(4);
        Assert.AreEqual(visit,WorkshopJourney.Suggest(order,WorkshopJourney.Resolve(order).Place), title);
        yield return Press(keyboard, Key.G);
        Assert.AreEqual(visit,order.CurrentOuting(),title);
        NoteJourney(order, "顺路出门 · "+title);
        yield return LeaveRoom(keyboard);
        yield return Frames(6);

        Transform destination=visit switch
        {
            Visit.Notice=>MarketNpc(VillageMarketDialogue.Role.TeaOwner).transform,
            Visit.Collector=>MarketNpc(VillageMarketDialogue.Role.Collector).transform,
            Visit.Review=>GameObject.Find("茶客徐姐").transform,
            Visit.Scuffle=>GameObject.Find("北街阿旺").transform,
            _=>GameObject.Find("补贴登记员").transform
        };
        var way=Object.FindFirstObjectByType<VillageWayfinding>();
        var walker=Object.FindFirstObjectByType<PlayerController>();
        Assert.AreEqual(visit,order.CurrentOuting(),title);
        yield return FollowOnFoot(way,walker,keyboard,destination,title);
        CaptureVillageView(Object.FindFirstObjectByType<WorkshopOrderGuide>().GetComponent<Canvas>(), "errand-"+visit);
        yield return Press(keyboard,Key.E);
        yield return Frames(3);

        IEnumerator Choose(params string[] options)
        {
            foreach (string name in options)
            {
                var button=GameObject.Find(name);
                Assert.NotNull(button, title+" · "+name+" · "+InteractionPromptUI.CurrentMessage);
                yield return ClickAfterLayout(button);
            }
        }
        switch (visit)
        {
            case Visit.Notice:
                yield return Choose("请乡亲们", "留意", "以鉴宝为由", "骗走旧物的人", "贴告示");
                Assert.IsTrue(order.TeaNoticeCompleted && order.HasCollectorTip);
                break;
            case Visit.Collector:
                yield return Choose("帮忙辨样  +15 元", "丙");
                Assert.False(order.CanReadSwatches);
                break;
            case Visit.Review:
                yield return Choose("服务态度很好","交货速度很快","比旁边的大学生靠谱","坚持改最后一句",
                    "建议大学生向它学习","删掉最后一句再发");
                Assert.True(order.JobDone(WorkshopOrder.StreetJob.Review));
                break;
            case Visit.Scuffle:
                yield return Choose("上前理论", "过招前 · 王老板支招");
                Assert.That(GameObject.Find("气势").GetComponent<UnityEngine.UI.Text>().text,Does.Contain("★☆☆"));
                double timeout = EditorApplication.timeSinceStartup + 45;
                while (GameObject.Find("北街过招"))
                {
                    Assert.Less(EditorApplication.timeSinceStartup,timeout);
                    yield return Press(keyboard, GameObject.Find("落点") ? Key.K : Key.J);
                    yield return new WaitForSecondsRealtime(.1f);
                }
                Assert.True(order.JobDone(WorkshopOrder.StreetJob.Scuffle));
                break;
            default:
                yield return Choose("写论文","暂时还没想好","毕业设计_最终版_真的最终版_修改8.pdf");
                Assert.True(order.JobDone(WorkshopOrder.StreetJob.Scholarship));
                break;
        }
        Assert.AreEqual(cash+payment,order.Funds,title);
        Assert.AreEqual(stock,order.PlainCurtains);
        yield return ClickAfterLayout(GameObject.Find("离开") ?? GameObject.Find("收好") ?? GameObject.Find("收好回执") ?? GameObject.Find("收好补贴"));
        yield return Frames(3);
        if (GameObject.Find("宣纸帘手册")) yield return CloseJournal(keyboard);
        yield return Frames(3);
        Assert.AreEqual(Visit.None,order.CurrentOuting());
        Assert.True(order.IsDrying || order.CanCollectDried);
        NoteJourney(order,"办妥 "+visit+" +"+payment+" 元 · 回去收原来的帘");
        if (order.IsDrying)
        {
            yield return Press(keyboard,Key.T);
            yield return Frames(2);
            yield return Press(keyboard,Key.F);
            yield return Frames(3);
        }
        Assert.True(order.CanCollectDried);
        yield return FollowOnFoot(way,walker,keyboard,null,"等到帘干 · 从"+visit+"回工坊");
        yield return CrossDoor(SceneTransitionState.WorkshopSceneName);
        var rack=Object.FindFirstObjectByType<DryingStationTrigger>();
        yield return CrossWorkshop(keyboard,rack.transform.position);
        yield return Frames(3);
        Assert.AreEqual(cash+payment,order.Funds,"回工坊不应重复领钱");
    }
}
