using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 白盒 NPC。只站在原地，头顶显示名字，不参与玩家输入。
/// </summary>
[DisallowMultipleComponent]
public class NpcCharacter : MonoBehaviour
{
    [SerializeField] string displayName;
    Transform labelPivot;
    bool nameplateVisible = true;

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
        if (!TryGetComponent<NpcDialogueInteraction>(out _) || TryGetComponent<VillageSignpostDialogue>(out _))
            return;
        var model = TryGetComponent<VillageMarketDialogue>(out var merchant) ? merchant.BodyRoot : gameObject;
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
        canvasRect.localPosition = new Vector3(0f, 1.5f, 0f);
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
