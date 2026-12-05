using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GuidancePolishTests
{
    [Test]
    public void GeneratedMapGuidanceUsesExistingSystemsAndAssets()
    {
        Scene scene=EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath,OpenSceneMode.Single);
        Assert.That(GuidancePolishSetup.Validate(scene),Does.Contain("5 个路牌").And.Contain("30 株边界林木"));
        Transform root=GameObject.Find(GuidancePolishSetup.GuidanceRootName).transform;
        var signs=root.GetComponentsInChildren<VillageSignpostDialogue>(true);
        Assert.That(signs.Select(sign=>sign.name).Distinct().Count(),Is.EqualTo(5));
        foreach(var sign in signs)
        {
            var interaction=sign.GetComponent<NpcDialogueInteraction>();
            Assert.That(sign.DirectionInformation,Is.Not.Empty);
            Assert.That(interaction.DialogueEntryPointComponent,Is.SameAs(sign));
            Assert.That(new SerializedObject(interaction).FindProperty("ordinaryInteractionMarker").boolValue,Is.True);
            Assert.That(sign.GetComponent<NpcCharacter>(),Is.Not.Null);
        }
        Assert.That(signs.Single(sign=>sign.name=="村口路牌").DirectionInformation,Does.Contain("西南").And.Contain("舅舅家"));
        var forest=root.Find(GuidancePolishSetup.BoundaryRootName);
        Assert.That(forest.GetComponentsInChildren<MeshFilter>(true)
            .All(f=>PrefabUtility.IsPartOfPrefabInstance(f) && f.sharedMesh!=null),Is.True);
        var banks=root.parent.Find(GuidancePolishSetup.BankPath).GetComponentsInChildren<BoxCollider>();
        Assert.That(banks.Length,Is.GreaterThan(4));
        Assert.That(banks.All(c=>c.enabled && !c.isTrigger),Is.True);
    }

    [Test]
    public void GeneratedNameplateHonoursVisibilityBeforeAndAfterCreation()
    {
        var actor=new GameObject("货商",typeof(NpcCharacter));
        try
        {
            var npc=actor.GetComponent<NpcCharacter>();
            npc.SendMessage("SetNameplateVisible",false);
            npc.Configure("货商");
            Transform plate=actor.transform.Find("Nameplate");
            Assert.That(plate.gameObject.activeSelf,Is.False);
            npc.SendMessage("SetNameplateVisible",true);
            Assert.That(plate.gameObject.activeSelf,Is.True);
            npc.SendMessage("SetNameplateVisible",false);
            Assert.That(plate.gameObject.activeSelf,Is.False);
            Assert.That(actor.GetComponentsInChildren<Canvas>(true).Length,Is.EqualTo(1));
        }
        finally { Object.DestroyImmediate(actor); }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    public void CollectorVisitsOnTheNextPlayableDayEvenAfterReload(int postedDay)
    {
        var settings=ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        try
        {
            var order=new WorkshopOrder(settings);
            order.CompleteOpening();
            order.CloseIntroduction(WorkshopOrder.Phase.Village);
            void Tomorrow()
            {
                order.AdvanceTime(order.MinutesUntilClose);
                Assert.That(order.TryStartNextDay(),Is.True);
            }
            for(int day=1;day<postedDay;day++) Tomorrow();
            Assert.That(order.CollectorVisiting,Is.False);
            Assert.That(order.AcceptTeaNotice(),Is.True);
            Assert.That(order.CollectorComingTomorrow,Is.False);
            Assert.That(order.TryFinishTeaNotice(),Is.True);
            Assert.That(order.TryFinishTeaNotice(),Is.False);
            var snapshot=order.CaptureSnapshot();
            order=WorkshopOrder.RestoreSnapshot(snapshot,settings);
            Assert.That(order.CollectorVisiting,Is.False);
            Assert.That(order.CollectorComingTomorrow,Is.EqualTo(postedDay<WorkshopOrder.LastStoryDay));
            if(postedDay>=WorkshopOrder.LastStoryDay) return;
            // Older saves include the dated journal entry even when they lack a visit date.
            snapshot.collectorVisitDay=0;
            order=WorkshopOrder.RestoreSnapshot(snapshot,settings);
            Tomorrow();
            Assert.That(order.CollectorVisiting,Is.True);
            order=WorkshopOrder.RestoreSnapshot(order.CaptureSnapshot(),settings);
            Assert.That(order.CollectorAvailable,Is.True);
            if(order.Days<WorkshopOrder.LastStoryDay)
            {
                Tomorrow();
                Assert.That(order.CollectorVisiting,Is.False);
                Assert.That(order.CollectorComingTomorrow,Is.False);
            }
        }
        finally { Object.DestroyImmediate(settings); }
    }
}
