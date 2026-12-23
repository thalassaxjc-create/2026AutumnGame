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
            var prefab = Resources.Load<GameObject>("Villagers/" + asset);
            if (!prefab)
            {
                Debug.LogWarning("缺少人物外观 " + asset, this);
                return;
            }
            visual = Instantiate(prefab, body, false).transform;
            visual.name = asset;
        }
        visual.localScale = Vector3.one;
        visual.rotation = Quaternion.Euler(0, yaw, 0);
        Vector3 scale = visual.lossyScale;
        visual.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z) * (height * .5f);
        visual.position = body.position + Vector3.up * footOffset;
        visualAnimator = visual.GetComponent<Animator>();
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

    void LateUpdate()
    {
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
