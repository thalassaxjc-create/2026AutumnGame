using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Fades foreground bamboo without changing colliders or harvest state.</summary>
[DefaultExecutionOrder(500)]
[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public sealed class BambooOcclusionFade : MonoBehaviour
{
    [SerializeField, Range(.08f,.65f)] float obscuredAlpha = .22f;
    [SerializeField, Min(.1f)] float fadeSpeed = 5f;
    sealed class Entry
    {
        public Renderer renderer;
        public Transform bamboo;
        public bool canopy;
        public Material[] originals, transparent;
        public Color color;
        public float alpha = 1f;
        public MaterialPropertyBlock originalBlock;
        public bool swapped;
    }
    readonly List<Entry> entries = new();
    readonly Dictionary<Material,Material> variants = new();
    MaterialPropertyBlock block;
    readonly Vector3[] focusPoints = new Vector3[7];
    Camera lens;
    PlayerController player;
    BambooHarvest harvest;
    ChopableBamboo tracked;
    bool initialized;
    public int FadedRendererCount { get; private set; }
    public int OwnedMaterialCount => variants.Count;

    void Start() => Initialize();
    void Initialize()
    {
        if(initialized) return;
        initialized=true;
        block=new MaterialPropertyBlock();
        lens=GetComponent<Camera>();
        player=FindFirstObjectByType<PlayerController>();
        harvest=FindFirstObjectByType<BambooHarvest>();
        foreach(var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Transform visual=renderer.transform;
            // Only imported bamboo visuals; never fade ground, player, fences or UI.
            while(visual!=null && visual.name!="NatureVisual" && !visual.name.StartsWith("NatureSpotted")) visual=visual.parent;
            if(visual==null) continue;
            var originals=renderer.sharedMaterials;
            if(originals.Length!=1 || originals[0]==null || !originals[0].HasProperty("_BaseColor"))continue;
            var original=originals[0];
            if(!variants.TryGetValue(original,out var transparent))
            {
                transparent=new Material(original){name=original.name+" (occlusion)",hideFlags=HideFlags.HideAndDontSave};
                transparent.SetFloat("_Surface",1);
                transparent.SetFloat("_Blend",0);
                transparent.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                transparent.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                transparent.SetFloat("_ZWrite",0);
                transparent.SetFloat("_BlendModePreserveSpecular",0);
                transparent.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                transparent.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                transparent.DisableKeyword("_ALPHAMODULATE_ON");
                transparent.SetOverrideTag("RenderType","Transparent");
                transparent.renderQueue=3000;
                variants.Add(original,transparent);
            }
            var saved=new MaterialPropertyBlock(); renderer.GetPropertyBlock(saved);
            entries.Add(new Entry{renderer=renderer,bamboo=visual.parent,canopy=renderer.transform!=visual,
                originals=originals,transparent=new[]{transparent},color=original.GetColor("_BaseColor"),originalBlock=saved});
        }
    }
    void LateUpdate() => Evaluate(Time.unscaledDeltaTime);
    public void Evaluate(float deltaTime)
    {
        Initialize();
        if(player==null || lens==null) {Restore();return;}
        if(harvest!=null && harvest.CurrentTarget!=null)tracked=harvest.CurrentTarget;
        if(tracked!=null && tracked.CurrentStage==ChopableBamboo.Stage.Collected)tracked=null;
        Vector3 p=player.transform.position;
        focusPoints[0]=p+Vector3.up*.45f;
        focusPoints[1]=p+Vector3.up*1.1f;
        focusPoints[2]=p+Vector3.up*1.8f;
        int count=3;
        if(tracked!=null && (tracked.IsInteractable || tracked.CurrentStage==ChopableBamboo.Stage.Falling))
        {
            Vector3 t=tracked.InteractPoint;
            focusPoints[count++]=t+Vector3.up*.5f;
            focusPoints[count++]=t+Vector3.up*1.8f;
            focusPoints[count++]=t+Vector3.up*3f;
            focusPoints[count++]=t+Vector3.up*4f;
        }
        FadedRendererCount=0;
        foreach(var entry in entries)
        {
            var renderer=entry.renderer;
            if(renderer==null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)continue;
            bool occludes=false;
            // Keep the active trunk solid. Its leaves can still fade if they cover the player/cut.
            bool selectedTrunk=!entry.canopy && tracked!=null && renderer.transform.IsChildOf(tracked.transform);
            if(!selectedTrunk)
            {
                Bounds bounds=renderer.bounds;
                bounds.Expand(.65f);
                for(int i=0;i<count;i++)
                {
                    Vector3 offset=focusPoints[i]-lens.transform.position;
                    float length=offset.magnitude;
                    if(length<.1f)continue;
                    if(bounds.IntersectRay(new Ray(lens.transform.position,offset/length),out float distance) && distance<length-.15f)
                    {occludes=true;break;}
                }
            }
            entry.alpha=Mathf.MoveTowards(entry.alpha,occludes?obscuredAlpha:1f,Mathf.Max(0,deltaTime)*fadeSpeed);
            if(entry.alpha<.999f)
            {
                if(!entry.swapped){renderer.sharedMaterials=entry.transparent;entry.swapped=true;}
                renderer.GetPropertyBlock(block);
                Color color=entry.color;color.a*=entry.alpha;
                block.SetColor("_BaseColor",color);block.SetColor("_Color",color);
                renderer.SetPropertyBlock(block);
                FadedRendererCount++;
            }
            else if(entry.swapped)Restore(entry);
        }
    }
    static void Restore(Entry entry)
    {
        if(entry.renderer!=null && entry.swapped)
        {entry.renderer.sharedMaterials=entry.originals;entry.renderer.SetPropertyBlock(entry.originalBlock);}
        entry.swapped=false;entry.alpha=1f;
    }
    void Restore(){foreach(var entry in entries)Restore(entry);FadedRendererCount=0;}
    void OnDisable()=>Restore();
    void OnDestroy()
    {
        Restore();
        foreach(var material in variants.Values)
            if(material!=null)Destroy(material);
        variants.Clear();entries.Clear();
    }
}
