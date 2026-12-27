using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Global settings survive scene changes without per-renderer materials or hidden scene objects.</summary>
public static class PrintStyleRuntime
{
    static PrintStyleSettings settings;
    static SoftIllustrationSettings softSettings;
    static RenderStyleSelection selection;
    static readonly int LeafFrame = Shader.PropertyToID("_HewanLeafFrame");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Shutdown()
    {
        RenderPipelineManager.beginCameraRendering -= ApplyForCamera;
        Application.quitting -= Shutdown;
        settings = null;
        softSettings = null;
        selection = null;
        Shader.SetGlobalFloat(LeafFrame, 0);
        PrintStyleSettings.ClearGlobals();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        Shutdown();
        settings = Resources.Load<PrintStyleSettings>(PrintStyleSettings.ResourceName);
        softSettings = Resources.Load<SoftIllustrationSettings>(SoftIllustrationSettings.ResourceName);
        selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        if (settings == null) return;
        ApplySelected();
        RenderPipelineManager.beginCameraRendering += ApplyForCamera;
        Application.quitting += Shutdown;
    }

    static void ApplyForCamera(ScriptableRenderContext context, Camera camera)
    {
        Shader.SetGlobalFloat(LeafFrame, VillageLighting.LeafDitherFrame(camera));
        VillageLighting.EnqueueSunHalo(camera);
        ApplySelected();
    }

    static void ApplySelected()
    {
        if (selection != null && selection.active == RenderStyleSelection.Look.SoftIllustration && softSettings != null)
            softSettings.ApplyGlobals();
        else if (settings != null) settings.ApplyGlobals();
    }
}
