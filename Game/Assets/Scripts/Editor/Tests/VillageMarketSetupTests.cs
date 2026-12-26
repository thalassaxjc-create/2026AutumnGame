using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Role = VillageMarketDialogue.Role;

public sealed class VillageMarketSetupTests
{
    [Test]
    public void SavedRiversideMenusAreRepeatableWithoutChangingScenesOrInteractions()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        string[] paths = { SceneTransitionState.WorldScenePath, SceneTransitionState.WorkshopScenePath };
        var files = paths.ToDictionary(path => path, File.ReadAllBytes);
        try
        {
            var world = EditorSceneManager.OpenScene(paths[0], OpenSceneMode.Single);
            var workshop = EditorSceneManager.OpenScene(paths[1], OpenSceneMode.Additive);
            var before = Snapshot(world, workshop);
            Assert.That(Components<VillageMarketDialogue>(world).Length, Is.EqualTo(7));
            Assert.That(Components<VillageMarketDialogue>(workshop).Length, Is.EqualTo(1));
            for (int i = 0; i < 2; i++)
            {
                Assert.DoesNotThrow(VillageMarketSetup.Configure);
                Assert.DoesNotThrow(VillageMarketSetup.ConfigureOfficial);
            }
            Assert.That(world.isDirty, Is.False);
            Assert.That(workshop.isDirty, Is.False);
            Assert.That(Components<Transform>(world).Any(t => t.name == "VillageBuildings"), Is.False);
            Assert.That(Snapshot(world, workshop), Is.EquivalentTo(before),
                "保留所有对象、组件、层级、坐标、模型和序列化交互引用。");
            foreach (string path in paths)
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(files[path]), path);
        }
        finally
        {
            RestoreScenes(setup);
        }
    }

    [Test]
    public void RiversideReusesRenamedAndInactiveActorsByRole()
    {
        WithEmptyScene(scene =>
        {
            Transform root = Riverside(scene);
            foreach (var actor in Components<VillageMarketDialogue>(scene))
            {
                actor.name = "已改名的角色";
                actor.gameObject.SetActive(false);
            }
            root.localPosition = new Vector3(17, 3, -9);
            root.localRotation = Quaternion.Euler(0, 37, 0);
            var before = Snapshot(scene);
            Assert.That(VillageMarketSetup.PlaceInVillage(scene), Is.False);
            Assert.That(VillageMarketSetup.PlaceOfficial(scene), Is.False);
            Assert.That(Snapshot(scene), Is.EquivalentTo(before));
        });
    }

    [TestCase(Role.TeaOwner, 0)]
    [TestCase(Role.Collector, 2)]
    [TestCase(Role.OfficialSteward, 0)]
    [TestCase(Role.OfficialSteward, 2)]
    public void MissingOrDuplicateRiversideRolesReportTheProblemWithoutCreatingObjects(Role role, int count)
    {
        WithEmptyScene(scene =>
        {
            Transform root = Riverside(scene);
            var existing = Components<VillageMarketDialogue>(scene).Single(m => m.MerchantRole == role);
            Object.DestroyImmediate(existing.gameObject);
            for (int i = 0; i < count; i++) Actor(root, role);
            var before = Snapshot(scene);
            var error = Assert.Throws<InvalidOperationException>(() =>
            {
                if (role == Role.OfficialSteward) VillageMarketSetup.PlaceOfficial(scene);
                else VillageMarketSetup.PlaceInVillage(scene);
            });
            Assert.That(error.Message, Does.Contain("河湾布局").And.Contain(role.ToString())
                .And.Contain($"实际找到 {count} 个"));
            Assert.That(Snapshot(scene), Is.EquivalentTo(before));
        });
    }

    [Test]
    public void ActorsInAnotherLoadedSceneCannotHideMissingRiversideRoles()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            // Unity permits only one unsaved untitled scene. Use the saved world as the
            // other scene, without changing any of its actors or serialized properties.
            var other = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath, OpenSceneMode.Single);
            Assert.That(Components<VillageMarketDialogue>(other).Count(m => m.MerchantRole == Role.TeaOwner), Is.EqualTo(1));
            WithEmptyScene(scene =>
            {
                Riverside(scene);
                var tea = Components<VillageMarketDialogue>(scene).Single(m => m.MerchantRole == Role.TeaOwner);
                Object.DestroyImmediate(tea.gameObject);
                var before = Snapshot(scene, other);
                var error = Assert.Throws<InvalidOperationException>(() => VillageMarketSetup.PlaceInVillage(scene));
                Assert.That(error.Message, Does.Contain(nameof(Role.TeaOwner)).And.Contain("实际找到 0 个"));
                Assert.That(Snapshot(scene, other), Is.EquivalentTo(before));
            });
        }
        finally
        {
            RestoreScenes(setup);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RiversideRequiresItsExistingSpottedGroveAndComponent(bool missingObject)
    {
        WithEmptyScene(scene =>
        {
            Riverside(scene);
            var grove = Components<VillageSpottedGrove>(scene).Single();
            if (missingObject) Object.DestroyImmediate(grove.gameObject);
            else Object.DestroyImmediate(grove);
            var before = Snapshot(scene);
            var error = Assert.Throws<InvalidOperationException>(() => VillageMarketSetup.PlaceInVillage(scene));
            Assert.That(error.Message, Does.Contain(missingObject ? "LiSpottedBambooGrove" : "VillageSpottedGrove"));
            Assert.That(Snapshot(scene), Is.EquivalentTo(before));
        });
    }

    [Test]
    public void ExistingWhiteboxMarketStillMigratesItsGroveAndReusesOfficial()
    {
        WithEmptyScene(scene =>
        {
            var houses = Item(null, "VillageBuildings");
            Item(houses, "VillageMarket");
            var forest = Item(null, "BambooForest");
            var grove = Item(forest, "LiSpottedBambooGrove");
            Item(Item(null, "晒谷人家"), "府上管事");
            Vector3 position = grove.position;
            Assert.That(VillageMarketSetup.PlaceInVillage(scene), Is.True);
            Assert.That(grove.parent, Is.Null);
            Assert.That(grove.position, Is.EqualTo(position));
            var before = Snapshot(scene);
            Assert.That(VillageMarketSetup.PlaceInVillage(scene), Is.False);
            Assert.That(VillageMarketSetup.PlaceOfficial(scene), Is.False);
            Assert.That(Snapshot(scene), Is.EquivalentTo(before));
        });
    }

    static void WithEmptyScene(Action<Scene> test)
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try { test(scene); }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    static void RestoreScenes(SceneSetup[] setup)
    {
        if (Array.Exists(setup, s => s.isLoaded && !string.IsNullOrEmpty(s.path)))
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        else
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    static Transform Riverside(Scene scene)
    {
        var root = Item(null, GuiLian.Riverside.RiversideLayout.RootName);
        Assert.That(root.gameObject.scene, Is.EqualTo(scene));
        foreach (Role role in Enum.GetValues(typeof(Role)))
            if (role != Role.XiaoPiBucket) Actor(root, role);
        Item(root, "LiSpottedBambooGrove").gameObject.AddComponent<VillageSpottedGrove>();
        return root;
    }

    static void Actor(Transform parent, Role role) =>
        Item(parent, role.ToString()).gameObject.AddComponent<VillageMarketDialogue>().Configure(role, null);

    static Transform Item(Transform parent, string name)
    {
        var result = new GameObject(name).transform;
        result.SetParent(parent, false);
        return result;
    }

    static T[] Components<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

    static Dictionary<int, string> Snapshot(params Scene[] scenes) =>
        scenes.SelectMany(Components<Transform>)
            .SelectMany(t => new Object[] { t.gameObject }.Concat(t.GetComponents<Component>()))
            .ToDictionary(item => item.GetInstanceID(), item => EditorJsonUtility.ToJson(item));
}
