using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Global settings survive scene changes without per-renderer materials or hidden scene objects.</summary>
public static class PrintStyleRuntime
{
    static PrintStyleSettings settings;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Shutdown()
    {
        RenderPipelineManager.beginCameraRendering -= ApplyForCamera;
        Application.quitting -= Shutdown;
        settings = null;
        PrintStyleSettings.ClearGlobals();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        Shutdown();
        settings = Resources.Load<PrintStyleSettings>(PrintStyleSettings.ResourceName);
        if (settings == null) return;
        settings.ApplyGlobals();
        RenderPipelineManager.beginCameraRendering += ApplyForCamera;
        Application.quitting += Shutdown;
    }

    static void ApplyForCamera(ScriptableRenderContext context, Camera camera)
    {
        if (settings != null) settings.ApplyGlobals();
    }
}
