using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// NPC 名牌与外观。对话、碰撞和任务定位始终留在原角色根节点。
/// </summary>
[DisallowMultipleComponent]
public class NpcCharacter : MonoBehaviour
{
    [SerializeField] string displayName;
    Transform labelPivot;
    bool nameplateVisible = true;
    Animator visualAnimator;
    static readonly int Talking = Animator.StringToHash("Talking");
    static readonly int Walking = Animator.StringToHash("Walking");

    public string DisplayName => displayName;

    public void SetNameplateVisible(bool visible)
    {
        nameplateVisible = visible;
        if (labelPivot != null && labelPivot.gameObject.activeSelf != visible)
            labelPivot.gameObject.SetActive(visible);
    }

    public void Configure(string npcName)
    {
        displayName = npcName;
        EnsureLabel();
    }

    void Awake()
    {
        EnsureLabel();
    }

    // Start runs after the market and courtyard have assembled their visual parts.
    // Put the solid on the visible model so a visitor who leaves never blocks the road.
    void Start()
    {
        var model = TryGetComponent<VillageMarketDialogue>(out var merchant) ? merchant.BodyRoot : gameObject;
        if (model) InstallVisual(model.transform);
        if (!TryGetComponent<NpcDialogueInteraction>(out _) || TryGetComponent<VillageSignpostDialogue>(out _))
            return;
        if (!model || HasBody(gameObject) || (model != gameObject && HasBody(model))) return;

        // Use only the torso. Props, dialogue canvases and roof markers are not solid.
        var torso = model.transform.Find("衣袍") ?? model.transform.Find("短褂") ?? model.transform.Find("Body");
        if (!torso) return;
        var size = torso.localScale;
        bool horizontal = Mathf.Abs(torso.localRotation.eulerAngles.x - 90f) < 1f;
        var capsule = model.AddComponent<CapsuleCollider>();
        capsule.direction = horizontal ? 2 : 1;
        capsule.center = torso.localPosition;
        capsule.radius = Mathf.Max(size.x, size.z) * .5f;
        capsule.height = Mathf.Max(capsule.radius * 2, size.y * 2);
    }

    internal void SetTalking(bool value)
    {
        if (visualAnimator && visualAnimator.isActiveAndEnabled) visualAnimator.SetBool(Talking, value);
    }

    internal void SetWalking(bool value)
    {
        if (visualAnimator && visualAnimator.isActiveAndEnabled) visualAnimator.SetBool(Walking, value);
    }

#if UNITY_EDITOR
    // Used only on the temporary additive copy for landscape photography.
    public void PreviewCostume()
    {
        if (Application.isPlaying) return;
        var model = TryGetComponent<VillageMarketDialogue>(out var merchant) ? merchant.BodyRoot : gameObject;
        if (model) InstallVisual(model.transform);
    }
#endif

    void InstallVisual(Transform body)
    {
        // The original nodes use feet, torso or pet pivots. Heights and offsets
        // are in world units. The imported rigs are all two units tall.
        (string asset, float height, float footOffset, float yaw) = displayName switch
        {
            "村口大爷" => ("VillageGrandpa", 1.98f, -.96f, 198f),
            "舅舅" => ("Uncle", 2.18f, -1.12f, 169f),
            "李婶" => ("AuntLi", 1.89f, 0f, 160f),
            "小皮" => ("XiaoPi", 1.71f, -1.12f, 202f),
            // The visible paving stones rise slightly above the level collision mesh.
            "集市东头富商" => ("Collector", 2.04f, .13f, 196f),
            "茶客徐姐" => ("MadamXu", 1.90f, .115f, 171f),
            "北街阿旺" => ("AhWang", 1.94f, .115f, 191f),
            "补贴登记员" => ("Clerk", 1.91f, .11f, 171f),
            "黑衣小贩" => ("NightTrader", 1.90f, .125f, 166f),
            "府上管事" => ("OfficialSteward", 2.14f, .13f, 189f),
            "铁匠" => ("Blacksmith", 2.02f, .11f, 190f),
            "王老板" => ("TeaOwner", 1.90f, .125f, 170f),
            "杂货商" => ("GoodsMerchant", 1.91f, .115f, 178f),
            "老周" => ("LaoZhou", 2.01f, -1.12f, 201f),
            "艾琳" => ("Ailin", 1.78f, 0f, transform.eulerAngles.y),
            WorkshopHudV2.DogName => ("Dog", 1.30f, -.57f, 142f),
            _ => (null, 0f, 0f, 0f)
        };
        if (asset == null) return;
        // WorldScene already has the five stall models. Generated scenes and visitors
        // use the same variants and positioning without adding a second renderer.
        Transform visual = body.Find(asset);
        if (!visual || !visual.TryGetComponent<Animator>(out _))
        {
            bool street = asset is "Collector" or "MadamXu" or "AhWang" or "Clerk";
            string path = street ? $"StreetVisitors/{asset}/{asset}" : "Villagers/" + asset;
            var prefab = Resources.Load<GameObject>(street ? path + "_Bound" : path);
            var coat = street ? Resources.Load<Material>("StreetVisitors/StreetDyes") : null;
            var motion = street ? Resources.Load<RuntimeAnimatorController>(path) : null;
            if (!prefab || (street && (!coat || !motion || !prefab.GetComponentInChildren<SkinnedMeshRenderer>(true))))
            {
                Debug.LogWarning("缺少人物外观 " + asset, this);
                return;
            }
            visual = Instantiate(prefab, body, false).transform;
            if (street)
            {
                var animator = visual.GetComponent<Animator>() ?? visual.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = motion;
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                visual.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial = coat;
            }
            visual.name = asset;
        }
        visual.localScale = Vector3.one;
        visual.rotation = Quaternion.Euler(0, yaw, 0);
        Vector3 scale = visual.lossyScale;
        visual.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z) * (height * .5f);
        visual.position = body.position + Vector3.up * footOffset;
        visualAnimator = visual.GetComponent<Animator>();
        PrepareGaze(asset, visual);
        if ((footOffset > 0f || asset == "Ailin") && labelPivot)
        {
            // Merchants and Ailin use a floor pivot. Keep text clear of hats and hair
            // even in scenes where VillageNameplates does not draw the labels.
            var labelHeight = (height + footOffset + .21f) / transform.lossyScale.y;
            labelPivot.localPosition = Vector3.up * labelHeight;
            if (TryGetComponent<NpcDialogueInteraction>(out var interaction))
                interaction.ConfigureMarkerHeight(labelHeight + .55f);
        }

        // Retain the original geometry as the source for collision dimensions.
        if (body.TryGetComponent<MeshRenderer>(out var shell)) shell.enabled = false;
        foreach (Transform part in body)
        {
            if (part.name is "衣袍" or "脸" or "布帽" or "Body" or "Head")
                if (part.TryGetComponent<MeshRenderer>(out var renderer)) renderer.enabled = false;
        }
        if (displayName == WorkshopHudV2.DogName)
        {
            // The dog's tail shifts the mesh centre behind its feet.
            visual.position -= visual.forward * .13f;
            var thread = body.Find("BambooThread");
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            var head = System.Array.Find(skin.bones, bone => bone && bone.name == "head");
            if (head && thread)
            {
                thread.SetPositionAndRotation(visual.TransformPoint(0f, 1.34f, .59f), visual.rotation * Quaternion.Euler(0, 90, 0));
                thread.localScale = new Vector3(.024f, .024f, .54f);
                thread.SetParent(head, true);
            }
        }
    }

    static bool HasBody(GameObject root)
    {
        foreach (var body in root.GetComponents<Collider>())
            if (body.enabled && !body.isTrigger) return true;
        return false;
    }

    // A very small response on top of the existing five household rigs.
    // Restore the sampled head pose before Animator writes again, including on cull/pause.
    Transform visitor, face;
    SkinnedMeshRenderer portrait;
    Quaternion sampled, adjusted;
    float turn, tip, inclination, response;
    bool posed;

    void PrepareGaze(string asset, Transform visual)
    {
        (inclination, response) = asset switch
        {
            "Uncle" => (3f, 4.2f),
            "AuntLi" => (-5f, 4.8f),
            "VillageGrandpa" => (2f, 3.1f),
            "XiaoPi" => (6f, 6.5f),
            "Dog" => (-12f, 8.3f),
            _ => (0f, 0f)
        };
        if (response == 0) return;
        var player = GameObject.FindWithTag("Player");
        if (!player || player.scene != gameObject.scene) return;
        visitor = player.transform;
        portrait = visual.GetComponentInChildren<SkinnedMeshRenderer>();
        if (portrait) face = System.Array.Find(portrait.bones, bone => bone && bone.name == "head");
    }

    void ReleaseGaze()
    {
        if (posed && face && face.localRotation == adjusted) face.localRotation = sampled;
        posed = false;
    }

    void Update() => ReleaseGaze();
    void OnDisable() => ReleaseGaze();

    void Greet()
    {
        if (!face || !visitor || !portrait || !portrait.isVisible ||
            !visualAnimator || !visualAnimator.isActiveAndEnabled) return;
        Transform body = visualAnimator.transform;
        Vector3 delta = visitor.position - body.position;
        delta.y = 0;
        if (delta.sqrMagnitude > 36f && Mathf.Abs(turn) + Mathf.Abs(tip) < .03f) return;
        Vector3 direction = body.InverseTransformDirection(delta);
        float attention = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5.4f, 1.75f, delta.magnitude))
                        * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.26f, .82f, direction.z));
        float yaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -21f, 21f);
        float weight = 1f - Mathf.Exp(-response * Time.deltaTime);
        turn = Mathf.Lerp(turn, yaw * attention, weight);
        tip = Mathf.Lerp(tip, inclination * attention * attention, weight);
        sampled = face.localRotation;
        face.rotation = Quaternion.AngleAxis(turn, Vector3.up) *
                        Quaternion.AngleAxis(tip, body.forward) * face.rotation;
        adjusted = face.localRotation;
        posed = true;
    }

    void LateUpdate()
    {
        Greet();
        if (labelPivot == null)
            return;

        Camera camera = Camera.main;
        if (camera == null)
            return;

        labelPivot.rotation = Quaternion.LookRotation(labelPivot.position - camera.transform.position, Vector3.up);
    }

    void EnsureLabel()
    {
        if (string.IsNullOrEmpty(displayName))
            displayName = gameObject.name;

        Transform existing = transform.Find("Nameplate");
        GameObject plate = existing != null ? existing.gameObject : new GameObject("Nameplate", typeof(RectTransform), typeof(Canvas));

        Canvas canvas = plate.GetComponent<Canvas>();
        if (canvas == null)
            canvas = plate.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 20;

        RectTransform canvasRect = (RectTransform)canvas.transform;
        canvasRect.SetParent(transform, false);
        canvasRect.localPosition = Vector3.up * (displayName == "李婶" ? 2.04f : 1.5f);
        labelPivot = canvasRect;
        SetNameplateVisible(nameplateVisible);
        canvasRect.sizeDelta = new Vector2(300f, 64f);
        canvasRect.localScale = new Vector3(0.018f, 0.018f, 0.018f);

        Transform textTransform = plate.transform.Find("Name");
        GameObject textGo = textTransform != null ? textTransform.gameObject : new GameObject("Name", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(plate.transform, false);
        Text text = textGo.GetComponent<Text>();
        if (text == null)
            text = textGo.AddComponent<Text>();

        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 36;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = displayName;
        InteractionPromptUI.EnsureChineseFont(text);

        Outline outline = textGo.GetComponent<Outline>();
        if (outline == null)
            outline = textGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
    }
}
