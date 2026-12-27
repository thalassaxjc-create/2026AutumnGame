using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

/// <summary>Lives on the session guide, including during additive save/load and rollback.</summary>
[DisallowMultipleComponent]
public sealed class VillageAtmosphere : MonoBehaviour
{
    VillageLighting lighting;
#if UNITY_EDITOR
    [Tooltip("只预览光照，不改游戏时间、任务和存档。")]
    public bool preview;
    [Range(6, 24)] public float previewHour = 18;
#endif

    void OnEnable() => LateUpdate();

    void LateUpdate()
    {
        var order = WorkshopOrder.Current;
        if (order == null || gameObject.scene != SceneManager.GetActiveScene()) return;
        lighting ??= new VillageLighting(Camera.main);
        float hour = order.TimeOfDayHours;
#if UNITY_EDITOR
        if (preview) hour = previewHour;
#endif
        lighting.Apply(hour);
        lighting.UpdateSightline(Time.unscaledDeltaTime);
    }

    void OnDisable()
    {
        lighting?.Dispose();
        lighting = null;
    }
}

/// <summary>One active scene owns the sun, ambient palette, sky and temporary pools of lamplight.</summary>
public sealed class VillageLighting : IDisposable
{
    readonly struct Key
    {
        public readonly float hour, pitch, yaw, energy, mist;
        public readonly Color light, sky, horizon, wash;

        // Palette values are sRGB. Wash tints the printed pigments independently of local lamps.
        public Key(float time, float elevation, float azimuth, float intensity, int direct, int zenith,
            int haze, int pigment, float density)
        {
            hour = time; pitch = elevation; yaw = azimuth; energy = intensity; mist = density;
            light = Rgb(direct); sky = Rgb(zenith); horizon = Rgb(haze); wash = Rgb(pigment);
        }

        static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }

    const float MorningEnd = 7.5f;
    const float SunsetStart = 16.5f;

    static readonly Key[] Day =
    {
        // hour  elevation / azimuth   energy   sun       sky       horizon   wash     low mist
        new( 6,    19, -76,   .86f, 0xffd28d, 0x7598b6, 0xb2c6d9, 0xf4efff, .62f),
        new(MorningEnd, 33, -62, 1.12f, 0xffecab, 0x74aacc, 0xbddeeb, 0xfff9ef, .30f),
        new(12,    49, -32,  1.29f, 0xfff6c8, 0x6eacda, 0xa2c3dd, 0xfcffff, .14f),
        new(15,    44,   9,  1.28f, 0xffefb4, 0x6ca8ce, 0xa9c7db, 0xfffaf1, .19f),
        // Hold the afternoon colours while the sun continues westward.
        new(SunsetStart, 35, 38, 1.28f, 0xffefb4, 0x6ca8ce, 0xa9c7db, 0xfffaf1, .19f),
        new(17,    30,  49,  1.21f, 0xffdc9e, 0x82adb5, 0xf6e2c0, 0xffefdd, .21f),
        new(17.5f, 24,  60,  1.03f, 0xffb877, 0x918da9, 0xffc499, 0xffdbb9, .39f),
        new(18,    19,  71,   .85f, 0xff9f64, 0x645e88, 0xf5ad86, 0xffcfbd, .51f),
        new(19,    23,  97,   .58f, 0xb1c2e6, 0x394164, 0xb6898e, 0xb9bbdc, .48f),
        new(20,    34, 118,   .54f, 0xa5d2eb, 0x213452, 0x627f93, 0x90aedd, .35f),
        new(24,    52, 159,   .48f, 0x9cc9ed, 0x102442, 0x486179, 0x819ecc, .42f)
    };

    static readonly int Pigment = Shader.PropertyToID("_VillagePigment");
    static readonly int Air = Shader.PropertyToID("_VillageAir");
    static readonly int Weather = Shader.PropertyToID("_VillageWeather");
    static readonly int Zenith = Shader.PropertyToID("_VillageZenith");
    static readonly int Horizon = Shader.PropertyToID("_VillageHorizon");
    static readonly int Orb = Shader.PropertyToID("_VillageOrb");
    static VillageLighting owner;

    readonly Scene scene = SceneManager.GetActiveScene();
    readonly Light sun = RenderSettings.sun;
    readonly Camera camera;
    readonly CameraFollow follow;
    readonly UniversalAdditionalCameraData leafCamera;
    readonly AntialiasingMode previousAA;
    readonly bool previousPost;

    // Scene, reflection and offscreen views never inherit another camera's jitter.
    internal static int LeafDitherFrame(Camera view)
    {
        if (owner == null || owner.camera != view || !owner.leafCamera ||
            !owner.leafCamera.renderPostProcessing || owner.leafCamera.antialiasing != AntialiasingMode.TemporalAntiAliasing ||
            view.targetTexture || view.allowDynamicResolution || owner.leafCamera.renderType != CameraRenderType.Base ||
            owner.leafCamera.cameraStack is { Count: > 0 }) return 0;
        return 1 + (Time.frameCount & 7);
    }

    internal static bool HallObstructsView => owner?.scenery?.HallObstructsView == true;
    readonly CameraClearFlags clear;
    readonly Color background;
    readonly Material skybox = RenderSettings.skybox;
    readonly Color sky = RenderSettings.ambientSkyColor, middle = RenderSettings.ambientEquatorColor,
        ground = RenderSettings.ambientGroundColor, fog = RenderSettings.fogColor;
    readonly float reflection = RenderSettings.reflectionIntensity;
    readonly Color lightColor;
    readonly float energy, shadow;
    readonly bool temperature, outside;
    readonly Quaternion rotation;
    readonly List<Light> lamps = new();
    readonly RiverTrades trades;
    readonly HewanScenery scenery;
    readonly VillageAtmosphereSettings settings = Resources.Load<VillageAtmosphereSettings>(VillageAtmosphereSettings.ResourceName);
    Vector4 lastMultipliers;
    Color lastSunTint, lastDaylightTint;
    float lastHour = -1;
    bool disposed;

    public VillageLighting(Camera view)
    {
        camera = view;
        outside = scene.path == SceneTransitionState.WorldScenePath;
        if (sun != null)
        {
            rotation = sun.transform.rotation;
            lightColor = sun.color;
            energy = sun.intensity;
            shadow = sun.shadowStrength;
            temperature = sun.useColorTemperature;
            sun.useColorTemperature = false;
        }
        if (camera != null)
        {
            clear = camera.clearFlags;
            background = camera.backgroundColor;
            if (!outside) camera.clearFlags = CameraClearFlags.SolidColor;
        }
        scenery = new HewanScenery(scene);
        if (!outside) return;
        if (camera) follow = camera.GetComponent<CameraFollow>();
        // URP requires post processing, an unstacked base camera and a single-sample target.
        if (Application.isPlaying && camera && camera.cameraType == CameraType.Game && camera.CompareTag("MainCamera")
            && !camera.targetTexture && !camera.allowDynamicResolution
            && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp
            && (!camera.allowMSAA || urp.msaaSampleCount == 1)
            && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
            && data.renderType == CameraRenderType.Base && data.cameraStack is { Count: 0 })
        {
            leafCamera = data;
            previousAA = data.antialiasing;
            previousPost = data.renderPostProcessing;
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
        }
        if (!scenery.SceneOwned) trades = new RiverTrades(scene, scenery.Ready);
        var paintedSky = Resources.Load<Material>("Rendering/VillageSky");
        if (paintedSky != null)
        {
            RenderSettings.skybox = paintedSky;
            if (camera != null) camera.clearFlags = CameraClearFlags.Skybox;
        }

        // Resolve each active socket once, including duplicated prefab instances. Door
        // markers and the vendor's quest lamp stay with the unique scene interactions.
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            if (!t.gameObject.activeInHierarchy) continue;
            string anchor = t.name;
            switch (anchor)
            {
                // The editable exterior carries each pool of light on the lantern itself.
                case "暮灯挂点" when scenery.SceneOwned:
                    Lamp(t, t.parent ? t.parent.name : anchor, Vector3.zero);
                    break;
                case "悬灯牌楼" when !scenery.SceneOwned:
                case "门前双灯" when !scenery.SceneOwned:
                    bool gate = anchor == "悬灯牌楼";
                    for (int side = -1; side <= 1; side += 2)
                        Lamp(t, anchor, gate ? new Vector3(side * 1.35f, 2.78f, -.73f)
                            : new Vector3(side * 1.53f, 1.66f, -.42f));
                    break;
                case "王老板茶摊" when !scenery.SceneOwned:
                    Lamp(t, "王老板茶摊", new Vector3(-2.38f, 2.38f, -1.884f));
                    break;
                case "Town_Brocade" when scenery.SceneOwned:
                case "Town_Forgemaster" when scenery.SceneOwned:
                    Lamp(t.parent, anchor == "Town_Brocade" ? "杂货摊" : "铁匠铺外炉", new Vector3(-.8f, 2.25f, -1.74f));
                    break;
                case "杂货摊" when !scenery.SceneOwned:
                case "铁匠铺外炉" when !scenery.SceneOwned:
                    Lamp(t, anchor, new Vector3(-.8f, 2.25f, -1.74f));
                    break;
                case "WorkshopSouthMarker":
                case "WorkshopNorthMarker":
                    Lamp(t, anchor, new Vector3(0, 2.5f, .6f));
                    break;
            }
        }
    }

    void Lamp(Transform parent, string anchor, Vector3 position)
    {
        if (!parent) return;
        var go = new GameObject("暮灯 · " + anchor) { hideFlags = HideFlags.DontSave };
        if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var lamp = go.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, .61f, .27f);
        lamp.range = 5.8f;
        lamp.shadows = LightShadows.None;
        lamps.Add(lamp);
    }

    public void UpdateSightline(float seconds)
    {
        if (!disposed && follow && follow.Target)
            scenery.UpdateSightline(follow.transform.position, follow.Target.position, seconds);
    }

    public void Apply(float hour)
    {
        hour = Mathf.Clamp(hour, 6, 24);
        if (disposed || scene != SceneManager.GetActiveScene()) return;
        // Inspector changes must also reach a paused clock or fixed preview hour.
        Vector4 multipliers = settings ? settings.Multipliers : Vector4.one;
        Color sunTint = settings ? settings.sunTint : Color.white;
        Color daylightTint = settings ? settings.daylightTint : Color.white;
        if (owner == this && hour == lastHour && multipliers.Equals(lastMultipliers)
            && sunTint.Equals(lastSunTint) && daylightTint.Equals(lastDaylightTint)) return;
        lastMultipliers = multipliers;
        lastDaylightTint = daylightTint;
        lastSunTint = sunTint;
        lastHour = hour;
        owner = this;
        scenery.Bind();
        int i = 1;
        while (hour > Day[i].hour) ++i;
        Key a = Day[i - 1], b = Day[i];
        float t = Mathf.InverseLerp(a.hour, b.hour, hour);
        float f = Mathf.SmoothStep(0, 1, t);
        float night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 20, hour));
        float lamp = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(17.25f, 18.75f, hour));
        Color zenith = Color.Lerp(a.sky, b.sky, f);
        Color horizon = Color.Lerp(a.horizon, b.horizon, f);
        Color wash = Color.Lerp(a.wash, b.wash, f);
        Color direct = Color.Lerp(a.light, b.light, f);
        float power = Mathf.Lerp(a.energy, b.energy, f);
        Quaternion angle = Quaternion.Euler(Mathf.Lerp(a.pitch, b.pitch, t), Mathf.Lerp(a.yaw, b.yaw, t), 0);
        if (sun != null)
        {
            sun.transform.rotation = outside ? angle : rotation;
            sun.color = (outside ? direct : Color.Lerp(lightColor, direct, .38f)) * sunTint;
            float intensity = outside ? power : energy * Mathf.Lerp(.68f, 1f, Mathf.InverseLerp(.5f, 1.4f, power));
            sun.intensity = intensity * multipliers.x;
            sun.shadowStrength = shadow * (1 - .38f * night);
        }

        // Scale from the time palette, never from last frame's RenderSettings.
        Color ambient = new Color(multipliers.y, multipliers.y, multipliers.y, 1);
        // Trilight is authored in all three scenes. Keep a warm bounce in the interiors.
        if (outside)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(zenith, horizon, .46f) * ambient;
            RenderSettings.ambientEquatorColor = Color.Lerp(horizon, zenith, .21f) * .95f * ambient;
            RenderSettings.ambientGroundColor = ground * wash * Mathf.Lerp(1, .56f, night) * ambient;
            RenderSettings.fogColor = horizon;
            foreach (var light in lamps)
            {
                if (light == null) continue;
                light.enabled = lamp > .001f;
                light.intensity = 4.6f * lamp;
            }
        }
        else
        {
            // Leave the paper around the room empty, dimming it as the lanterns come on.
            if (camera != null)
                camera.backgroundColor = Color.Lerp(new Color32(239, 231, 212, 255),
                    new Color32(117, 108, 98, 255), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(17, 20, hour)));
            wash = Color.Lerp(Color.white, wash, .36f);
            RenderSettings.ambientSkyColor = sky * wash * ambient;
            RenderSettings.ambientEquatorColor = middle * wash * ambient;
            RenderSettings.ambientGroundColor = ground * ambient;
        }
        RenderSettings.reflectionIntensity = reflection * Mathf.Lerp(1, outside ? .24f : .65f, night);
        wash *= daylightTint;
        wash.a = 1f;
        Shader.SetGlobalVector(Pigment, wash.linear);
        // Share the palette timing with the sky, mist and dappled light. Keep wind and lamps on game time.
        float clearDay = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Day[0].hour, MorningEnd, hour))
            * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SunsetStart, 17.7f, hour)));
        Shader.SetGlobalVector(Weather, new Vector4(multipliers.z, multipliers.w, clearDay, 0));
        Shader.SetGlobalVector(Air, new Vector4(outside ? 1 : 0, Mathf.Lerp(a.mist, b.mist, f), hour - 6, night));
        Shader.SetGlobalVector(Zenith, zenith.linear);
        Shader.SetGlobalVector(Horizon, horizon.linear);
        Vector3 toLight = angle * Vector3.back;
        Shader.SetGlobalVector(Orb, new Vector4(toLight.x, toLight.y, toLight.z, night));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        owner = null;
        HewanScenery.Reset();
        Shader.SetGlobalVector(Pigment, Vector4.zero);
        Shader.SetGlobalVector(Air, Vector4.zero);
        Shader.SetGlobalVector(Weather, Vector4.zero);
        Shader.SetGlobalVector(Zenith, Vector4.zero);
        Shader.SetGlobalVector(Horizon, Vector4.zero);
        Shader.SetGlobalVector(Orb, Vector4.zero);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (leafCamera)
        {
            leafCamera.antialiasing = previousAA;
            leafCamera.renderPostProcessing = previousPost;
        }
        trades?.Dispose();
        scenery?.Dispose();
        foreach (var light in lamps)
        {
            if (light == null) continue;
            light.enabled = false;
            if (Application.isPlaying) UnityEngine.Object.Destroy(light.gameObject);
            else UnityEngine.Object.DestroyImmediate(light.gameObject);
        }
        if (sun != null)
        {
            sun.transform.rotation = rotation;
            sun.color = lightColor;
            sun.intensity = energy;
            sun.shadowStrength = shadow;
            sun.useColorTemperature = temperature;
        }
        if (camera != null)
        {
            camera.clearFlags = clear;
            camera.backgroundColor = background;
        }
        if (owner == this) Clear();
        if (scene != SceneManager.GetActiveScene()) return;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = middle;
        RenderSettings.ambientGroundColor = ground;
        RenderSettings.reflectionIntensity = reflection;
        if (outside)
        {
            RenderSettings.skybox = skybox;
            RenderSettings.fogColor = fog;
        }
    }
}
