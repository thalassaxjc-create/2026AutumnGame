using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.SceneManagement;

public sealed class VillageAtmosphereTests
{
    [Test]
    public void FractionalSunTimeRespectsSpeedPauseModalTimeCostsAndDayBoundary()
    {
        var settings = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        try
        {
            var order = new WorkshopOrder(settings);
            order.Tick(5, true);
            Assert.That(order.TimeOfDayHours, Is.EqualTo(6));
            order.CompleteOpening();
            order.CloseIntroduction(WorkshopOrder.Phase.Village);
            order.SetClockSpeed(WorkshopOrder.ClockSpeed.Quadruple);
            order.Tick(.25f, true);
            Assert.That(order.TimeOfDayHours, Is.EqualTo(6 + .5f / 60).Within(.00001));
            float before = order.TimeOfDayHours;
            order.Tick(30, false);
            order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
            order.Tick(30, true);
            Assert.That(order.TimeOfDayHours, Is.EqualTo(before));
            order.AdvanceTime(12 * 60);
            Assert.That(order.TimeOfDayHours, Is.EqualTo(before + 12).Within(.00001));
            order.AdvanceTime(360);
            Assert.That(order.TimeOfDayHours, Is.EqualTo(24));
            Assert.That(order.TryStartNextDay(), Is.True);
            Assert.That(order.TimeOfDayHours, Is.EqualTo(6));
        }
        finally { Object.DestroyImmediate(settings); }
    }

    [Test]
    public void VillageLightsFollowTheSunAndReleaseAllSceneState()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
            var sun = RenderSettings.sun;
            var rotation = sun.transform.rotation;
            var sky = RenderSettings.skybox;
            var fog = RenderSettings.fogColor;
            var camera = Camera.main;
            var flags = camera.clearFlags;
            int lamps = Count<Light>();
            using (var rig = new VillageLighting(camera))
            {
                rig.Apply(6);
                Assert.That(Shader.GetGlobalVector("_VillageWeather").z, Is.Zero);
                Assert.That(Shader.GetGlobalVector("_VillageAir").y, Is.EqualTo(.62f).Within(.0001f));
                rig.Apply(7.5f);
                Assert.That(Shader.GetGlobalVector("_VillageWeather").z, Is.EqualTo(1));
                Assert.That(Shader.GetGlobalVector("_VillageAir").y, Is.EqualTo(.30f).Within(.0001f));
                rig.Apply(15);
                var afternoon = Shader.GetGlobalVector("_VillageHorizon");
                var afternoonSun = sun.transform.rotation;
                rig.Apply(16.5f);
                Assert.That(Shader.GetGlobalVector("_VillageHorizon"), Is.EqualTo(afternoon));
                Assert.That(Shader.GetGlobalVector("_VillageWeather").z, Is.EqualTo(1));
                Assert.That(Quaternion.Angle(afternoonSun, sun.transform.rotation), Is.GreaterThan(10));
                rig.Apply(17);
                Assert.That(Shader.GetGlobalVector("_VillageHorizon").x, Is.GreaterThan(afternoon.x));
                Assert.That(Shader.GetGlobalVector("_VillageWeather").z, Is.InRange(.01f, .99f));
                Assert.That(Shader.GetGlobalVector("_VillageAir").z, Is.EqualTo(11));
                rig.Apply(12);
                Assert.That(RenderSettings.skybox, Is.EqualTo(Resources.Load<Material>("Rendering/VillageSky")));
                Assert.That(ShaderUtil.ShaderHasError(RenderSettings.skybox.shader), Is.False);
                var noon = sun.transform.rotation;
                float peak = sun.intensity;
                int materials = Count<Material>(), lights = Count<Light>(), textures = Count<Texture>();
                Assert.That(lights, Is.EqualTo(lamps + 9));
                for (int i = 0; i < 10000; ++i)
                    rig.Apply(6 + i * .0018f);
                rig.Apply(22);
                Assert.That(Quaternion.Angle(noon, sun.transform.rotation), Is.GreaterThan(45));
                Assert.That(sun.intensity, Is.LessThan(peak * .5f));
                Assert.That(Shader.GetGlobalVector("_VillageAir").w, Is.EqualTo(1));
                Assert.That(Count<Material>(), Is.EqualTo(materials));
                Assert.That(Count<Light>(), Is.EqualTo(lights));
                Assert.That(Count<Texture>(), Is.EqualTo(textures));
            }
            Assert.That(Count<Light>(), Is.EqualTo(lamps));
            Assert.That(camera.clearFlags, Is.EqualTo(flags));
            Assert.That(RenderSettings.skybox, Is.EqualTo(sky));
            Assert.That(RenderSettings.fogColor, Is.EqualTo(fog));
            Assert.That(Quaternion.Angle(sun.transform.rotation, rotation), Is.LessThan(.1f));
            Assert.That(Shader.GetGlobalVector("_VillageAir"), Is.EqualTo(Vector4.zero));
            EditorSceneManager.OpenScene(SceneTransitionState.WorkshopScenePath);
            using var indoor = new VillageLighting(Camera.main);
            indoor.Apply(22);
            Assert.That(Shader.GetGlobalVector("_VillageAir").x, Is.Zero);
            Assert.That(RenderSettings.sun.intensity, Is.GreaterThan(.5f));
        }
        finally
        {
            if (System.Array.Exists(setup, s => s.isLoaded && s.isActive && !string.IsNullOrEmpty(s.path)))
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    [Test]
    public void SceneryKeepsCollisionAndRestoresExistingMeshesInAllThreeScenes()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (var (path, area, feature) in new[]
            {
                (SceneTransitionState.WorldScenePath, "Town", "Town_Forgemaster"),
                (SceneTransitionState.HomeScenePath, "Home", "Home_Embers"),
                (SceneTransitionState.WorkshopScenePath, "Workshop", "Workshop_EastLight")
            })
            {
                EditorSceneManager.OpenScene(path);
                var solids = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
                var exterior = area == "Town";
                var saved = GameObject.Find("河湾 · " + area);
                var old = System.Array.Find(Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None),
                    m => m.sharedMesh && m.sharedMesh.name.StartsWith("OrchardTree", System.StringComparison.Ordinal)
                        && (exterior || m.GetComponent<MeshRenderer>().enabled));
                if (exterior)
                {
                    Assert.IsNotNull(saved);
                    Assert.IsNotNull(saved.GetComponent<HewanVillageLayout>());
                    var links = System.Array.FindAll(Object.FindObjectsByType<ScaleConstraint>(FindObjectsSortMode.None),
                        link => link.name.StartsWith("联动 · ", System.StringComparison.Ordinal));
                    Assert.IsNotEmpty(links);
                    foreach (var link in links)
                    {
                        Assert.AreEqual(Vector3.one, link.scaleOffset, link.name);
                        Assert.AreEqual(1, link.sourceCount, link.name);
                        Assert.IsNotNull(link.GetSource(0).sourceTransform, link.name);
                    }
                    foreach (string section in new[] { "01 建筑", "02 装饰", "03 植被" })
                        Assert.IsNotNull(saved.transform.Find(section), section);
                    Assert.IsNotNull(old);
                    Assert.IsFalse(old.GetComponent<MeshRenderer>().enabled);
                }
                using (var lighting = new VillageLighting(Camera.main))
                {
                    lighting.Apply(12);
                    var set = GameObject.Find("河湾 · " + area);
                    Assert.IsNotNull(set, path);
                    var parts = set.GetComponentsInChildren<MeshRenderer>();
                    var landmark = System.Array.Find(parts, m => m.name == feature);
                    Assert.IsNotNull(landmark, feature);
                    if (exterior)
                    {
                        Assert.AreSame(saved, set);
                        Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(landmark));
                        var buildings = set.transform.Find("01 建筑");
                        Assert.IsNotEmpty(buildings.GetComponentsInChildren<Collider>(true));
                        Assert.IsEmpty(buildings.GetComponentsInChildren<DoorTransition>(true));
                        Assert.IsEmpty(buildings.GetComponentsInChildren<NpcCharacter>(true));
                        Assert.IsFalse(System.Array.Exists(buildings.GetComponentsInChildren<Collider>(true), c => c.isTrigger));
                        Assert.IsTrue(System.Array.Exists(parts, m => m.name.EndsWith("_Leaves")));
                    }
                    else
                    {
                        Assert.IsEmpty(set.GetComponentsInChildren<Collider>(true));
                        Assert.AreEqual(CameraClearFlags.SolidColor, Camera.main.clearFlags);
                        Assert.IsFalse(System.Array.Exists(parts, m => m.name.EndsWith("_Leaves") ||
                            m.name.EndsWith("_Yard") || m.name.EndsWith("_Lane") || m.name.EndsWith("_Roofscape")));
                    }
                    foreach (var part in parts)
                    {
                        if (!exterior) StringAssert.StartsWith(area + "_", part.name);
                        if (exterior && !part.enabled) continue;
                        Assert.IsNotNull(part.sharedMaterial, part.name);
                        Assert.IsFalse(ShaderUtil.ShaderHasError(part.sharedMaterial.shader), part.name);
                    }
                    if (old) Assert.IsFalse(old.GetComponent<MeshRenderer>().enabled);
                    CollectionAssert.AreEquivalent(solids, Object.FindObjectsByType<Collider>(FindObjectsSortMode.None));
                }
                if (old) Assert.AreEqual(!exterior, old.GetComponent<MeshRenderer>().enabled);
                if (exterior) Assert.AreSame(saved, GameObject.Find("河湾 · Town"));
                else Assert.IsTrue(GameObject.Find("河湾 · " + area) == null);
                CollectionAssert.AreEquivalent(solids, Object.FindObjectsByType<Collider>(FindObjectsSortMode.None));
                Assert.Zero(Shader.GetGlobalFloat("_HuiRoom"));
            }
        }
        finally
        {
            if (System.Array.Exists(setup, s => s.isLoaded && s.isActive && !string.IsNullOrEmpty(s.path)))
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    static int Count<T>() where T : Object => Resources.FindObjectsOfTypeAll<T>().Length;
}
