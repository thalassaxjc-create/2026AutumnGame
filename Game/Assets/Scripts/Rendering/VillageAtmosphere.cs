using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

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

    static readonly Key[] Day =
    {
        // hour  elevation / azimuth   energy   sun       sky       horizon   wash     low mist
        new( 6,    19, -76,   .87f, 0xffbd83, 0x869acc, 0xffdfc9, 0xf2e4fa, .88f),
        new( 8,    33, -62,  1.16f, 0xffdfaf, 0x459ff1, 0xb6e6ff, 0xfff4ec, .17f),
        new(12,    49, -32,  1.40f, 0xfff0dd, 0x2186ec, 0x98dcff, 0xffffff, .03f),
        new(15,    44,   9,  1.31f, 0xffe7bc, 0x308ff1, 0xa6e2ff, 0xfff9ed, .05f),
        new(16,    37,  29,  1.24f, 0xffd999, 0x479deb, 0xc0e5ff, 0xffefdd, .10f),
        new(17,    27,  49,  1.06f, 0xffb15f, 0x8785ba, 0xffc593, 0xffdab7, .36f),
        new(18,    19,  71,   .86f, 0xff9554, 0x685f9e, 0xffa681, 0xffc9bb, .50f),
        new(19,    23,  97,   .58f, 0xb0bbff, 0x393975, 0x996f99, 0xb1afe9, .52f),
        new(20,    34, 118,   .55f, 0x9cc9ff, 0x192855, 0x566b99, 0x839fe1, .38f),
        new(24,    52, 159,   .49f, 0x8ebcff, 0x0e183d, 0x415780, 0x718fce, .48f)
    };

    static readonly int Pigment = Shader.PropertyToID("_VillagePigment");
    static readonly int Air = Shader.PropertyToID("_VillageAir");
    static readonly int Zenith = Shader.PropertyToID("_VillageZenith");
    static readonly int Horizon = Shader.PropertyToID("_VillageHorizon");
    static readonly int Orb = Shader.PropertyToID("_VillageOrb");
    static VillageLighting owner;

    readonly Scene scene = SceneManager.GetActiveScene();
    readonly Light sun = RenderSettings.sun;
    readonly Camera camera;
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
        if (!outside) return;
        var paintedSky = Resources.Load<Material>("Rendering/VillageSky");
        if (paintedSky != null)
        {
            RenderSettings.skybox = paintedSky;
            if (camera != null) camera.clearFlags = CameraClearFlags.Skybox;
        }

        // Offsets in the local frames of the existing Riverside models. Never activate the vendor's quest lamp.
        foreach (int side in new[] { -1, 1 })
        {
            Lamp("悬灯牌楼", new Vector3(side * 1.35f, 2.78f, -.73f));
            Lamp("门前双灯", new Vector3(side * 1.53f, 1.66f, -.42f));
        }
        Lamp("王老板茶摊", new Vector3(-.8f, 2.25f, -1.74f));
        Lamp("杂货摊", new Vector3(-.8f, 2.25f, -1.74f));
        Lamp("铁匠铺外炉", new Vector3(-.8f, 2.25f, -1.74f));
        Lamp("WorkshopSouthMarker", new Vector3(0, 2.5f, .6f));
        Lamp("WorkshopNorthMarker", new Vector3(0, 2.5f, .6f));
    }

    void Lamp(string anchor, Vector3 position)
    {
        var parent = GameObject.Find(anchor);
        if (parent == null || parent.scene != scene) return;
        var go = new GameObject("暮灯 · " + anchor) { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = position;
        var lamp = go.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, .61f, .27f);
        lamp.range = 5.8f;
        lamp.shadows = LightShadows.None;
        lamps.Add(lamp);
    }

    public void Apply(float hour)
    {
        hour = Mathf.Clamp(hour, 6, 24);
        if (disposed || hour == lastHour || scene != SceneManager.GetActiveScene()) return;
        lastHour = hour;
        owner = this;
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
            sun.color = outside ? direct : Color.Lerp(lightColor, direct, .38f);
            sun.intensity = outside ? power : energy * Mathf.Lerp(.68f, 1f, Mathf.InverseLerp(.5f, 1.4f, power));
            sun.shadowStrength = shadow * (1 - .38f * night);
        }

        // Trilight is authored in all three scenes. Keep a warm bounce in the interiors.
        if (outside)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(zenith, horizon, .46f);
            RenderSettings.ambientEquatorColor = Color.Lerp(horizon, zenith, .21f) * .95f;
            RenderSettings.ambientGroundColor = ground * wash * Mathf.Lerp(1, .56f, night);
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
            // The cutaway rooms expose a large area beyond the floor at the top of the frame.
            if (camera != null) camera.backgroundColor = Color.Lerp(zenith, horizon, .45f) * .52f;
            wash = Color.Lerp(Color.white, wash, .36f);
            RenderSettings.ambientSkyColor = sky * wash;
            RenderSettings.ambientEquatorColor = middle * wash;
            RenderSettings.ambientGroundColor = ground;
        }
        RenderSettings.reflectionIntensity = reflection * Mathf.Lerp(1, outside ? .24f : .65f, night);
        Shader.SetGlobalVector(Pigment, wash.linear);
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
        Shader.SetGlobalVector(Pigment, Vector4.zero);
        Shader.SetGlobalVector(Air, Vector4.zero);
        Shader.SetGlobalVector(Zenith, Vector4.zero);
        Shader.SetGlobalVector(Horizon, Vector4.zero);
        Shader.SetGlobalVector(Orb, Vector4.zero);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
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
