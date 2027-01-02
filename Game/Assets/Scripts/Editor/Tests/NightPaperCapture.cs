using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// Off-screen captures only. Match the actual CanvasScaler instead of stretching a
// window-sized canvas. No screen-size change, focus change or editor camera move.
internal static class NightPaperCapture
{
    static float ScaleFor(Canvas canvas, int width, int height)
    {
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (!scaler || !scaler.enabled || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            return canvas.scaleFactor;
        float x = width / scaler.referenceResolution.x;
        float y = height / scaler.referenceResolution.y;
        if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand) return Mathf.Min(x, y);
        if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink) return Mathf.Max(x, y);
        return x * Mathf.Pow(y / x, scaler.matchWidthOrHeight);
    }

    internal static void Save(string path, int width, int height, Canvas[] roots, Camera source = null)
    {
        var before = roots.Select(c => (canvas:c, c.renderMode, c.worldCamera, c.planeDistance, c.scaleFactor)).ToArray();
        var go = new GameObject("横屏截图相机", typeof(Camera));
        var camera = go.GetComponent<Camera>();
        if (source != null)
        {
            // A camera at the world origin sees the riverbank at point-blank range
            // and can even hide the HUD. Keep the player's own lens and viewpoint.
            camera.CopyFrom(source);
            camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            camera.cullingMask |= 1 << 5; // Include UI if the gameplay camera relies on an overlay canvas.
        }
        else
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.gray;
        }
        camera.enabled = false;
        var rt = new RenderTexture(width, height, 24);
        Texture2D image = null;
        var previous = RenderTexture.active;
        try
        {
            rt.Create();
            camera.targetTexture = rt;
            camera.aspect = (float)width / height;
            foreach (var saved in before)
            {
                var c = saved.canvas;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = camera;
                c.planeDistance = Mathf.Max(1, camera.nearClipPlane + .25f);
                c.scaleFactor = ScaleFor(c, width, height);
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            foreach (var saved in before)
            {
                var c = saved.canvas;
                c.renderMode = saved.renderMode;
                c.worldCamera = saved.worldCamera;
                c.planeDistance = saved.planeDistance;
                c.scaleFactor = saved.scaleFactor;
            }
            RenderTexture.active = previous;
            camera.targetTexture = null;
            if (image != null) Object.Destroy(image);
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(go);
            Canvas.ForceUpdateCanvases();
        }
    }
}
