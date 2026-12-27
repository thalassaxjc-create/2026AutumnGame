using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            bool post = data.renderPostProcessing;
            int volumes = Count<Volume>(), profiles = Count<VolumeProfile>(), blooms = Count<Bloom>();
            int grades = Count<ColorAdjustments>(), balances = Count<WhiteBalance>();
            var settings = Resources.Load<VillageAtmosphereSettings>(VillageAtmosphereSettings.ResourceName);
            float glow = settings.sunGlow;
            bool useGrade = settings.daylightGrading;
            float sunBoost = settings.outdoorSunBoost, shadeDepth = settings.outdoorShadeDepth;
            float rose = settings.outdoorRose;
            var leafLight = new Vector4(settings.leafTransmission, settings.leafCoolShade, settings.leafBounce, 0);
            var haloShader = Resources.Load<Shader>("Rendering/VillageSunHalo");
            Assert.IsNotNull(haloShader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(haloShader));
            int HaloMaterials() => System.Array.FindAll(Resources.FindObjectsOfTypeAll<Material>(),
                m => m.shader == haloShader).Length;
            int haloMaterials = HaloMaterials();
            int lamps = Count<Light>();
            using (var rig = new VillageLighting(camera))
            {
                rig.Apply(6);
                Assert.That(Shader.GetGlobalVector("_VillageWeather").z, Is.Zero);
                Assert.That(Shader.GetGlobalVector("_VillageSunContrast"), Is.EqualTo(Vector4.zero));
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
                var volume = camera.GetComponentInChildren<Volume>();
                Assert.That(volume.sharedProfile.TryGet<Bloom>(out var bloom), Is.True);
                Assert.That(bloom.IsActive(), Is.EqualTo(glow > 0));
                Assert.That(bloom.intensity.value, Is.EqualTo(glow));
                Assert.That(bloom.threshold.value, Is.EqualTo(settings.bloomThreshold));
                Assert.That(bloom.scatter.value, Is.EqualTo(settings.bloomScatter));
                Assert.That(bloom.clamp.value, Is.EqualTo(settings.bloomClamp));
                Assert.That(bloom.tint.value, Is.EqualTo(settings.bloomTint));
                Assert.That(volume.sharedProfile.TryGet<ColorAdjustments>(out var grade), Is.True);
                Assert.That(volume.sharedProfile.TryGet<WhiteBalance>(out var balance), Is.True);
                Assert.That(grade.active, Is.EqualTo(useGrade));
                Assert.That(balance.active, Is.EqualTo(useGrade));
                Assert.That(data.renderPostProcessing, Is.True);
                Assert.That(Shader.GetGlobalVector("_VillageWeather").w, Is.Zero);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    Assert.That(HaloMaterials(), Is.EqualTo(haloMaterials + 1));
                Assert.That(Shader.GetGlobalVector("_VillageSunContrast").z, Is.EqualTo(sunBoost * rose).Within(.001f));
                Assert.That(Shader.GetGlobalVector("_VillageLeafLight"), Is.EqualTo(leafLight));
                rig.Apply(17.1f);
                Assert.That(Vector4.Distance(Shader.GetGlobalVector("_VillageLeafLight"), .5f * leafLight), Is.LessThan(.001f));
                Assert.That(volume.weight, Is.EqualTo(.5f).Within(.001f));
                Assert.That(Shader.GetGlobalVector("_VillageSunContrast").y, Is.EqualTo(.5f * shadeDepth).Within(.001f));
                Assert.That(Shader.GetGlobalVector("_VillageSunContrast").z, Is.EqualTo(.5f * sunBoost * rose).Within(.001f));
                Assert.That(bloom.intensity.value, Is.EqualTo(glow), "Only the outdoor volume weight fades at sunset.");
                rig.Apply(12);
                try
                {
                    settings.leafBounce = 0;
                    rig.Apply(12);
                    Assert.That(Shader.GetGlobalVector("_VillageLeafLight"), Is.EqualTo(new Vector4(leafLight.x, leafLight.y, 0, 0)));
                    settings.leafTransmission = settings.leafCoolShade = 0;
                    rig.Apply(12);
                    Assert.That(Shader.GetGlobalVector("_VillageLeafLight"), Is.EqualTo(Vector4.zero));
                    settings.outdoorRose = 0;
                    rig.Apply(12);
                    Assert.That(Shader.GetGlobalVector("_VillageSunContrast").z, Is.Zero);
                    settings.outdoorSunBoost = settings.outdoorShadeDepth = 0f;
                    rig.Apply(12);
                    float baseIntensity = sun.intensity;
                    float baseSky = RenderSettings.ambientSkyColor.r;
                    Assert.That(Shader.GetGlobalVector("_VillageSunContrast"), Is.EqualTo(Vector4.zero));
                    settings.outdoorSunBoost = .8f;
                    settings.outdoorShadeDepth = .22f;
                    rig.Apply(12);
                    Assert.That(sun.intensity, Is.EqualTo(baseIntensity * 1.8f).Within(.001f));
                    Assert.That(RenderSettings.ambientSkyColor.r, Is.EqualTo(baseSky * .78f).Within(.001f));
                    Assert.That(Shader.GetGlobalVector("_VillageSunContrast").x, Is.EqualTo(.8f / 1.8f).Within(.001f));
                    settings.sunGlow = 0;
                    settings.daylightGrading = false;
                    rig.Apply(12);
                    Assert.That(bloom.IsActive(), Is.False);
                    Assert.That(volume.weight, Is.EqualTo(1), "Override the pipeline's default daytime Bloom even at zero.");
                    settings.sunGlow = .22f;
                    rig.Apply(12);
                    Assert.That(bloom.intensity.value, Is.EqualTo(.22f));
                    Assert.That(grade.active || balance.active, Is.False);
                    settings.daylightGrading = true;
                    rig.Apply(12);
                    Assert.That(grade.active && balance.active, Is.True);
                    Assert.That(grade.contrast.value, Is.EqualTo(6));
                    Assert.That(grade.saturation.value, Is.EqualTo(5));
                    Assert.That(balance.temperature.value, Is.EqualTo(4));
                }
                finally
                {
                    settings.outdoorSunBoost = sunBoost;
                    settings.outdoorShadeDepth = shadeDepth;
                    settings.outdoorRose = rose;
                    settings.leafTransmission = leafLight.x;
                    settings.leafCoolShade = leafLight.y;
                    settings.leafBounce = leafLight.z;
                    settings.sunGlow = glow;
                    settings.daylightGrading = useGrade;
                    rig.Apply(12);
                }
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
                Assert.That(Shader.GetGlobalVector("_VillageSunContrast"), Is.EqualTo(Vector4.zero));
                Assert.That(Shader.GetGlobalVector("_VillageWeather").w, Is.Zero);
                Assert.That(volume.weight, Is.Zero);
                Assert.That(Count<Volume>(), Is.EqualTo(volumes + 1));
                Assert.That(Count<VolumeProfile>(), Is.EqualTo(profiles + 1));
                Assert.That(Count<Bloom>(), Is.EqualTo(blooms + 1));
                Assert.That(Count<ColorAdjustments>(), Is.EqualTo(grades + 1));
                Assert.That(Count<WhiteBalance>(), Is.EqualTo(balances + 1));
                Assert.That(Count<Material>(), Is.EqualTo(materials));
                Assert.That(Count<Light>(), Is.EqualTo(lights));
                Assert.That(Count<Texture>(), Is.EqualTo(textures));
            }
            Assert.That(Count<Light>(), Is.EqualTo(lamps));
            Assert.That(HaloMaterials(), Is.EqualTo(haloMaterials));
            Assert.That(Count<Volume>(), Is.EqualTo(volumes));
            Assert.That(Count<VolumeProfile>(), Is.EqualTo(profiles));
            Assert.That(Count<Bloom>(), Is.EqualTo(blooms));
            Assert.That(Count<ColorAdjustments>(), Is.EqualTo(grades));
            Assert.That(Count<WhiteBalance>(), Is.EqualTo(balances));
            Assert.That(data.renderPostProcessing, Is.EqualTo(post));
            Assert.That(camera.clearFlags, Is.EqualTo(flags));
            Assert.That(RenderSettings.skybox, Is.EqualTo(sky));
            Assert.That(RenderSettings.fogColor, Is.EqualTo(fog));
            Assert.That(Quaternion.Angle(sun.transform.rotation, rotation), Is.LessThan(.1f));
            Assert.That(Shader.GetGlobalVector("_VillageAir"), Is.EqualTo(Vector4.zero));
            Assert.That(Shader.GetGlobalVector("_VillageWeather"), Is.EqualTo(Vector4.zero));
            Assert.That(Shader.GetGlobalVector("_VillageSunContrast"), Is.EqualTo(Vector4.zero));
            Assert.That(Shader.GetGlobalVector("_VillageLeafLight"), Is.EqualTo(Vector4.zero));
            EditorSceneManager.OpenScene(SceneTransitionState.WorkshopScenePath);
            using var indoor = new VillageLighting(Camera.main);
            indoor.Apply(12);
            Assert.That(Shader.GetGlobalVector("_VillageLeafLight"), Is.EqualTo(Vector4.zero));
            Assert.That(HaloMaterials(), Is.EqualTo(haloMaterials));
            Assert.That(Shader.GetGlobalVector("_VillageSunContrast"), Is.EqualTo(Vector4.zero));
            Assert.That(Shader.GetGlobalVector("_VillageWeather").w, Is.Zero);
            var window = Camera.main.GetComponentInChildren<Volume>().sharedProfile;
            Assert.That(window.TryGet<Bloom>(out var indoorBloom), Is.True);
            Assert.That(indoorBloom.intensity.value, Is.EqualTo(settings.indoorGlow));
            Assert.That(indoorBloom.threshold.value, Is.EqualTo(settings.indoorBloomThreshold));
            Assert.That(indoorBloom.scatter.value, Is.EqualTo(settings.indoorBloomScatter));
            Assert.That(window.TryGet<ColorAdjustments>(out var indoorGrade), Is.True);
            Assert.That(indoorGrade.active, Is.EqualTo(settings.indoorDaylightGrading));
            indoor.Apply(17.1f);
            Assert.That(indoorBloom.intensity.value, Is.EqualTo(settings.indoorGlow * .5f).Within(.001f));
            Assert.That(window.TryGet<Tonemapping>(out var tone), Is.True);
            Assert.That(tone.mode.value, Is.EqualTo(TonemappingMode.None));
            indoor.Apply(22);
            Assert.That(Camera.main.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing, Is.False);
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
