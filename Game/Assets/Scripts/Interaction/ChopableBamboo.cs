using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一根可砍的青竹。空格连砍到指定次数后倒下，并留下可拾取的完整青竹。
/// </summary>
[DisallowMultipleComponent]
public partial class ChopableBamboo : MonoBehaviour
{
    public enum Stage
    {
        Standing,
        Falling,
        Dropped,
        Collected
    }

    [SerializeField, Min(1), Tooltip("砍断所需的空格次数。")]
    int chopsToFell = 8;

    [SerializeField, Min(0.2f), Tooltip("玩家水平距离小于该值时可以砍或拾取。")]
    float interactRadius = 3.2f;

    [SerializeField, Min(0.05f), Tooltip("竹竿倒下所用的时间。")]
    float fallDuration = 0.7f;

    [SerializeField, Tooltip("可选的砍击音效；留空时交替播放导入的两段砍竹声，资源缺失时使用合成声。")]
    AudioClip chopSound;

    [SerializeField, Tooltip("可选的断裂音效。")]
    AudioClip breakSound;

    const float CutHeight = 0.4f;

    static AudioClip chopClip;
    static AudioClip breakClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetAudioCache()
    {
        ReleaseAudioCache();
        Application.quitting -= ReleaseAudioCache;
        Application.quitting += ReleaseAudioCache;
#if UNITY_EDITOR
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseAudioCache;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseAudioCache;
        UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
    }

#if UNITY_EDITOR
    static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
    {
        if (state == UnityEditor.PlayModeStateChange.EnteredEditMode)
            ReleaseAudioCache();
    }
#endif

    static void ReleaseAudioCache()
    {
#if UNITY_EDITOR
        if (chopClip != null) DestroyImmediate(chopClip);
        if (breakClip != null) DestroyImmediate(breakClip);
#else
        if (chopClip != null) Destroy(chopClip);
        if (breakClip != null) Destroy(breakClip);
#endif
        chopClip = null;
        breakClip = null;
    }

    Stage stage = Stage.Standing;
    int chops;
    float punch;
    float fallT;
    Vector3 fallDirection = Vector3.forward;
    Quaternion fallFrom;
    Quaternion fallTo;
    Transform stalk;
    Transform visualRoot;
    Material bambooMaterial;
    AudioSource audioSource;
    ChopPop chopFeedback;
    GameObject mark;
    Renderer markRenderer;
    Material inkRing;
    const float RingLift = .175f;
    bool selected;
    string cachedPrompt;
    int promptedChops = -1;
    GameObject drop;
    Transform dropLabel;

    public Stage CurrentStage => stage;
    public int Chops => chops;
    public int ChopsToFell => chopsToFell;
    public float InteractRadius => interactRadius;
    public bool CanChop => isActiveAndEnabled && stage == Stage.Standing;
    public bool CanPickup => isActiveAndEnabled && stage == Stage.Dropped && drop != null;
    public bool IsInteractable => CanChop || CanPickup;
    public Transform InteractionAnchor => CanPickup ? drop.transform : transform;

    public Vector3 InteractPoint
    {
        get
        {
            if (stage == Stage.Dropped && drop != null)
                return drop.transform.position;
            return transform.position;
        }
    }

    public string PromptText
    {
        get
        {
            if (CanPickup)
                return "按空格键拾取完整青竹";
            if (chops <= 0)
                return "按空格键砍伐";
            if (promptedChops != chops)
            {
                promptedChops = chops;
                cachedPrompt = $"按空格键砍伐（{chops}/{chopsToFell}）";
            }
            return cachedPrompt;
        }
    }

    void Awake()
    {
        chopsToFell = Mathf.Max(1, chopsToFell);
        interactRadius = Mathf.Max(0.2f, interactRadius);
        fallDuration = Mathf.Max(0.05f, fallDuration);

        stalk = transform.Find("Stalk");
        if (stalk != null)
            bambooMaterial = stalk.GetComponent<Renderer>().sharedMaterial;

        if (Application.isPlaying && enabled)
        {
            InitializeSnapshotBinding();
            WorldInteractionAudio.Preload();
            EnsureSource();
            BuildPlayVisuals();
            if ((WorkshopOrder.Current?.HarvestedStalks.Contains(name) == true || WorkshopOrder.Current?.HarvestedStalks.Contains(PersistenceId) == true))
            {
                stage = Stage.Collected;
                visualRoot.gameObject.SetActive(false);
                mark.SetActive(false);
                DisableColliders();
            }
            RestoreBoundSnapshot();
        }
    }

    void Update()
    {
        UpdatePunch();
        UpdateFall();
    }

    void LateUpdate()
    {
        if (dropLabel == null)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        dropLabel.rotation = Quaternion.LookRotation(dropLabel.position - cam.transform.position, Vector3.up);
    }

    public bool TryChop(Vector3 playerPosition)
    {
        if (!CanChop || !IsInRange(playerPosition))
            return false;

        // Input is edge-triggered by BambooHarvest: each new press is exactly one chop.
        chops++;
        punch = 0.16f;
        Vector3 away = transform.position - playerPosition;
        away.y = 0;
        fallDirection = away.sqrMagnitude < .04f ? Vector3.forward : away.normalized;
        bool breaking = chops >= chopsToFell;
        PlayChopSound(breaking);
        if (chopFeedback == null) chopFeedback = ChopPop.CreateReusable(transform);
        chopFeedback.Strike(PopPosition(), breaking ? "喀嚓" : "咔", breaking ? .92f : .61f + .18f * chops / chopsToFell);

        if (breaking)
            BeginFall();
        RememberSnapshot();

        return true;
    }

    public bool IsInRange(Vector3 playerPosition)
    {
        Vector3 offset = playerPosition - InteractPoint;
        offset.y = 0f;
        return offset.sqrMagnitude <= interactRadius * interactRadius;
    }

    public void SetHighlighted(bool highlighted)
    {
        selected = highlighted;
        if (dropLabel != null) dropLabel.gameObject.SetActive(!highlighted);
        if (mark == null)
            return;
        float diameter = highlighted ? 1.80f : 1.39f;
        mark.transform.localScale = new Vector3(diameter, 1f, diameter);
        if (inkRing != null) inkRing.SetFloat("_Held", highlighted ? 1 : 0);
        else Tint(markRenderer,highlighted ? new Color(2.55f,1.73f,.12f) : new Color(1.85f,1.14f,.056f));
    }

    public bool TryPickup(Vector3 playerPosition)
    {
        if (!CanPickup || !IsInRange(playerPosition))
            return false;

        if (dropLabel != null)
            Destroy(dropLabel.gameObject);
        if (drop != null)
            Destroy(drop);

        dropLabel = null;
        drop = null;
        if (mark != null) mark.SetActive(false);
        stage = Stage.Collected;
        WorkshopOrder.Current?.HarvestedStalks.Add(PersistenceId);
        RememberSnapshot();
        GreenBambooBag.AddOne();
        AudioClip pickup = WorldInteractionAudio.Pickup;
        if (pickup != null)
        {
            EnsureSource();
            audioSource.Stop();
            audioSource.pitch = 1f;
            audioSource.clip = pickup;
            audioSource.Play();
        }
        if (WorkshopOrder.Current?.Days == 1) FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Backpack);
        return true;
    }

    void BeginFall()
    {
        stage = Stage.Falling;
        fallT = 0f;
        punch = 0f;
        fallFrom = visualRoot != null ? visualRoot.rotation : transform.rotation;
        // Rotate the upper stem around the cut, away from the player (positive tilt).
        Vector3 fallAxis = Vector3.Cross(Vector3.up, fallDirection);
        fallTo = Quaternion.AngleAxis(86f, fallAxis) * transform.rotation;

        if (mark != null)
            mark.SetActive(false);

        DisableColliders();
    }

    void DisableColliders()
    {
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null)
                cols[i].enabled = false;
        }
    }

    void UpdateFall()
    {
        if (stage != Stage.Falling)
            return;

        fallT += Time.deltaTime / fallDuration;
        float t = Mathf.Clamp01(fallT);
        float eased = t * t;
        if (visualRoot != null)
            visualRoot.rotation = Quaternion.Slerp(fallFrom, fallTo, eased);
        if (fallT < 1f)
            return;

        if (visualRoot != null)
            visualRoot.rotation = fallTo;
        SpawnDrop();
    }

    void UpdatePunch()
    {
        if (visualRoot == null || stage != Stage.Standing)
            return;

        if (punch <= 0f) return;
        punch = Mathf.Max(0, punch - Time.deltaTime);
        float k = Mathf.Clamp01(punch / 0.16f);
        float hit = Mathf.Sin(k * Mathf.PI);
        float fraction = chops / (float)chopsToFell;
        // The cut gradually opens away from the player, indicating where the drop will land.
        float swing = 3.6f * fraction * fraction + hit * (2.8f + 4.2f * fraction);
        visualRoot.rotation = Quaternion.AngleAxis(swing, Vector3.Cross(Vector3.up, fallDirection)) * transform.rotation;
        if (selected && mark != null)
        {
            float diameter = 1.8f + hit * .19f;
            mark.transform.localScale = new Vector3(diameter, 1, diameter);
        }
    }

    void SpawnDrop()
    {
        stage = Stage.Dropped;
        if (visualRoot != null)
            visualRoot.gameObject.SetActive(false);

        Vector3 pos = ExpectedDropPosition();

        drop = MakeCylinder(GreenBambooBag.ItemName, transform, Vector3.zero, new Vector3(0.22f, 0.85f, 0.22f));
        drop.transform.SetPositionAndRotation(
            pos,
            Quaternion.LookRotation(fallDirection, Vector3.up) * Quaternion.Euler(90f, 0f, 0f));

        Renderer renderer = drop.GetComponent<Renderer>();
        Tint(renderer, new Color(0.36f, 0.74f, 0.32f));

        for (int i = -1; i <= 1; i++)
        {
            GameObject node = MakeCylinder("DropNode", drop.transform,
                new Vector3(0f, i * 0.65f, 0f), new Vector3(1.12f, 0.025f, 1.12f));
            Tint(node.GetComponent<Renderer>(), new Color(0.66f, 0.83f, 0.39f));
        }

        dropLabel = CreateLabel(transform, "完整青竹", pos + Vector3.up * 0.85f);
        PlacePickupMark(pos);
    }

    void PlacePickupMark(Vector3 pos)
    {
        if (mark == null) return;
        mark.transform.position = pos - Vector3.up * .065f;
        mark.SetActive(true);
        SetHighlighted(selected);
    }

    void BuildPlayVisuals()
    {
        // Keep the stump/root fixed; the stem, nodes and leaves move as a single piece.
        visualRoot = new GameObject("FallingStem").transform;
        visualRoot.SetParent(transform, false);
        visualRoot.localPosition = Vector3.up * CutHeight;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child != visualRoot)
                child.SetParent(visualRoot, true);
        }
        if (stalk != null)
        {
            stalk.localPosition += Vector3.up * (CutHeight * 0.5f);
            Vector3 scale = stalk.localScale;
            scale.y = Mathf.Max(0.1f, scale.y - CutHeight * 0.5f);
            stalk.localScale = scale;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || KeepAuthoredColor(renderers[i]))
                continue;
            Tint(renderers[i], new Color(0.64f, 0.8f, 0.36f));
        }

        // One shared annulus follows the harvest root, never the falling mesh.
        mark = new GameObject("HarvestMark", typeof(MeshFilter), typeof(MeshRenderer));
        mark.transform.SetParent(transform, false);
        mark.transform.localPosition = Vector3.up * RingLift;
        mark.GetComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("Rendering/CaneHalo");
        var ring = markRenderer = mark.GetComponent<MeshRenderer>();
        var paint = Resources.Load<Shader>("Rendering/BambooInkRing");
        if (paint && paint.isSupported)
        {
            inkRing = new Material(paint) { hideFlags = HideFlags.DontSave };
            ring.sharedMaterial = inkRing;
        }
        else ring.sharedMaterial = bambooMaterial;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        SetHighlighted(false);

        GameObject stump = MakeCylinder("BambooStump", transform,
            new Vector3(0f, CutHeight * 0.5f, 0f),
            new Vector3(0.27f, CutHeight * 0.5f, 0.27f));
        Tint(stump.GetComponent<Renderer>(), new Color(0.66f, 0.76f, 0.38f));
    }

    GameObject MakeCylinder(string objectName, Transform parent, Vector3 position, Vector3 scale)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = objectName;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = position;
        cylinder.transform.localScale = scale;
        Collider collider = cylinder.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        if (bambooMaterial != null)
            cylinder.GetComponent<Renderer>().sharedMaterial = bambooMaterial;
        return cylinder;
    }

    void EnsureSource()
    {
        if (audioSource != null) return;
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 1f;
        audioSource.loop = false;
    }

    void PlayChopSound(bool breaking)
    {
        EnsureSource();
        AudioClip imported = WorldInteractionAudio.Chop(chops - 1);
        AudioClip selected = chopSound != null ? chopSound : imported;
        audioSource.Stop();
        audioSource.pitch = WorldInteractionAudio.NextChopPitch();
        audioSource.clip = selected != null ? selected : ChopClip;
        audioSource.volume = 0.9f;
        audioSource.Play();
        if (breaking && (breakSound != null || selected == null))
            audioSource.PlayOneShot(breakSound != null ? breakSound : BreakClip, 0.85f);
    }

    Vector3 PopPosition()
    {
        float y = stalk != null ? stalk.localPosition.y : 1.8f;
        return transform.position + Vector3.up * Mathf.Clamp(y, 1.2f, 3.2f);
    }

    static bool KeepAuthoredColor(Renderer renderer)
    {
        if (renderer.gameObject.name.StartsWith("Leaf"))
            return true;
        Transform current = renderer.transform;
        while (current != null)
        {
            if (current.name.StartsWith("Nature"))
                return true;
            current = current.parent;
        }
        return false;
    }

    static void Tint(Renderer renderer, Color color)
    {
        if (renderer == null || renderer.sharedMaterial == null)
            return;

        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        renderer.SetPropertyBlock(properties);
    }

    static Transform CreateLabel(Transform parent, string message, Vector3 worldPosition)
    {
        var root = new GameObject("DropLabel");
        root.transform.SetParent(parent, true);
        root.transform.position = worldPosition;

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(280f, 64f);
        rect.localScale = new Vector3(0.014f, 0.014f, 0.014f);

        var textGo = new GameObject("Text");
        textGo.transform.SetParent(root.transform, false);
        Text text = textGo.AddComponent<Text>();
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 36;
        text.color = new Color(0.86f, 0.96f, 0.62f);
        text.raycastTarget = false;
        text.text = message;
        InteractionPromptUI.EnsureChineseFont(text);

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
        return root.transform;
    }

    static AudioClip ChopClip
    {
        get
        {
            if (chopClip == null)
                chopClip = MakeNoiseClip("BambooChop", 0.07f, 240f, 1680f, 78f);
            return chopClip;
        }
    }

    static AudioClip BreakClip
    {
        get
        {
            if (breakClip == null)
                breakClip = MakeNoiseClip("BambooBreak", 0.24f, 80f, 620f, 22f);
            return breakClip;
        }
    }

    static AudioClip MakeNoiseClip(string clipName, float duration, float lowHz, float highHz, float decay)
    {
        const int rate = 44100;
        int samples = Mathf.Max(1, Mathf.RoundToInt(rate * duration));
        float[] data = new float[samples];
        var rng = new System.Random(clipName.GetHashCode());
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * decay);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            float low = Mathf.Sin(t * lowHz * Mathf.PI * 2f);
            float high = Mathf.Sin(t * highHz * Mathf.PI * 2f);
            data[i] = (noise * 0.55f + low * 0.34f + high * 0.28f) * env;
        }

        float peak = 0.001f;
        for (int i = 0; i < samples; i++)
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));

        float gain = 0.9f / peak;
        for (int i = 0; i < samples; i++)
            data[i] *= gain;

        AudioClip clip = AudioClip.Create(clipName, samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnDrawGizmos()
    {
        Color previous = Gizmos.color;
        Gizmos.color = new Color(0.95f, 0.76f, 0.2f, 0.95f);
        Vector3 basePoint = transform.position + Vector3.up * 0.35f;
        Gizmos.DrawWireSphere(basePoint, 0.42f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 3.4f);
        Gizmos.color = previous;
    }

    void OnDrawGizmosSelected()
    {
        Color previous = Gizmos.color;
        Gizmos.color = new Color(1f, 0.84f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, interactRadius);
        Gizmos.color = previous;
    }
}

/// <summary>
/// 砍击时弹出的「咔」。
/// </summary>
[DisallowMultipleComponent]
public class ChopPop : MonoBehaviour
{
    const float Life = 0.32f;

    float age;
    float punch = 1f;
    Text text;
    Color color = Color.white;
    Vector3 baseScale;
    bool reusable;

    public static void Spawn(Vector3 position, string message, float punchScale)
    {
        var pop = CreateReusable(null);
        pop.Strike(position, message, punchScale);
    }

    internal static ChopPop CreateReusable(Transform owner)
    {
        var root = new GameObject("KaPop");
        if (owner != null) root.transform.SetParent(owner, false);
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(180f, 90f);
        rect.localScale = Vector3.one * 0.03f;

        var textGo = new GameObject("Text");
        textGo.transform.SetParent(root.transform, false);
        Text label = textGo.AddComponent<Text>();
        RectTransform textRect = label.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = 72;
        label.color = Color.white;
        label.raycastTarget = false;
        InteractionPromptUI.EnsureChineseFont(label);

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(1.4f, -1.4f);

        ChopPop pop = root.AddComponent<ChopPop>();
        pop.text = label;
        pop.color = label.color;
        pop.reusable = owner != null;
        pop.baseScale = rect.localScale;
        return pop;
    }

    internal void Strike(Vector3 position, string message, float punchScale)
    {
        age = 0;
        transform.position = position;
        text.text = message;
        color = message == "喀嚓" ? new Color32(255, 222, 147, 255) : Color.white;
        text.color = color;
        punch = Mathf.Max(.5f, punchScale);
        gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / Life);
        transform.position += Vector3.up * Time.deltaTime * 1.1f;

        Camera cam = Camera.main;
        if (cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);

        float scale = reusable ? Mathf.Lerp(1.25f, .75f, t) * punch : Mathf.Lerp(1.35f * punch, 1f, t);
        transform.localScale = baseScale * scale;

        if (text != null)
        {
            color.a = 1f - Mathf.SmoothStep(0.45f, 1f, t);
            text.color = color;
        }

        if (age >= Life)
        {
            if (reusable) gameObject.SetActive(false);
            else Destroy(gameObject);
        }
    }
}
