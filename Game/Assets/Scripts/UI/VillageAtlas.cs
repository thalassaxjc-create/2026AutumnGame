using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// One daylight view outdoors, local light indoors. Keep the paper and
// the moving ink in the same projection, including elevated lanes and bridges.
internal sealed class VillageAtlas : System.IDisposable
{
    internal const float LensRatio = 1.6f;
    static readonly int Weather = Shader.PropertyToID("_VillageWeather");
    readonly RawImage paper;
    readonly List<Canvas> canvases = new();
    readonly List<Renderer> actors = new();
    Camera lens;
    RenderTexture painting;
    int light = -1;
    float width, height;
    bool indoor;

    internal VillageAtlas(RawImage paper) => this.paper = paper;

    internal void Expose(VillageWayfinding streets, PlayerController player, bool house)
    {
        if (!lens)
        {
            var go = new GameObject("地图俯视镜头",typeof(Camera)){hideFlags=HideFlags.DontSave};
            lens = go.GetComponent<Camera>();
            lens.enabled = false;
            lens.orthographic = true;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color32(234,225,202,255);
            lens.useOcclusionCulling = false;
            lens.allowHDR = lens.allowMSAA = false;
            lens.nearClipPlane = streets ? 42 : 75;
            lens.farClipPlane = streets ? 181 : 144;
            lens.cullingMask = ~(1<<5);
            painting = new RenderTexture(2048,1280,24,RenderTextureFormat.ARGB32)
            {
                name="河湾地图底图", hideFlags=HideFlags.DontSave,
                useMipMap=true, autoGenerateMips=true,
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            lens.targetTexture = painting;
            paper.texture = painting;
            Vector3 center = streets ? streets.transform.TransformPoint(new Vector3(-7,1,-2)) :
                house ? new Vector3(0,0,-1.5f) : Vector3.zero;
            indoor = !streets;
            width = streets ? 129 : house ? 30 : 35;
            height = streets ? 96 : house ? 34 : 24;
            var tilt=Quaternion.Euler(streets ? 55 : 62,0,0);
            lens.transform.SetPositionAndRotation(center - tilt*Vector3.forward*109f,tilt);
            lens.aspect=LensRatio;
            lens.orthographicSize=Mathf.Max(height*.5f,width*.5f);
        }
        int period=indoor ? (WorkshopOrder.Current?.Hour ?? 12)/3 : 0;
        if (painting.IsCreated() && light==period) return;
        if (!painting.IsCreated()) painting.Create();

        var weather = Shader.GetGlobalVector(Weather);
        bool fog=RenderSettings.fog;
        var prior=RenderTexture.active;
        float restoreHour=-1f;
        var lighting=streets ? VillageLighting.AtlasLighting(out restoreHour) : null;
        try
        {
            lighting?.AtlasView(true,restoreHour);
            var palette=Shader.GetGlobalVector(Weather);
            palette.x=.035f;
            Shader.SetGlobalVector(Weather,palette);
            RenderSettings.fog = false;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isActiveAndEnabled && c.renderMode==RenderMode.WorldSpace)
                {
                    canvases.Add(c);
                    c.enabled=false;
                }
            if (player)
                foreach (var r in player.GetComponentsInChildren<Renderer>())
                    if (!r.forceRenderingOff)
                    {
                        actors.Add(r);
                        r.forceRenderingOff=true;
                    }
            lens.Render();
            // A map opened during scene initialization must be allowed to refresh.
            light=indoor || lighting!=null ? period : -1;
        }
        finally
        {
            lighting?.AtlasView(false,restoreHour);
            RenderTexture.active=prior;
            Shader.SetGlobalVector(Weather,weather);
            RenderSettings.fog=fog;
            foreach (var c in canvases) if(c) c.enabled=true;
            foreach (var r in actors) if(r) r.forceRenderingOff=false;
            canvases.Clear();
            actors.Clear();
        }
    }

    internal Vector2 World(Vector3 point) => lens.WorldToViewportPoint(point);
    internal Vector2 Frame(float ratio)
    {
        var vertical = Mathf.Max(height,width/ratio)/(lens.orthographicSize*2);
        // Indoors the clamped paper margin can extend beyond the texture to fit the whole room.
        if (!indoor) vertical = Mathf.Min(vertical,Mathf.Min(1f,LensRatio/ratio));
        return new Vector2(vertical*ratio/LensRatio,vertical);
    }

    public void Dispose()
    {
        if (paper) paper.texture=null;
        if (lens)
        {
            lens.targetTexture=null;
            Object.Destroy(lens.gameObject);
        }
        if (painting)
        {
            painting.Release();
            Object.Destroy(painting);
        }
    }
}
