using UnityEngine;

/// <summary>Physical locked gate. Remains open for the current visit, closes only after a safe exit.</summary>
public sealed class SpottedGroveGate : MonoBehaviour
{
    [SerializeField] Transform hinge;
    [SerializeField] GameObject padlock;
    [SerializeField] Collider barrier;
    [SerializeField] Transform grove;
    bool entered;
    float angle;
    Quaternion closedRotation = Quaternion.identity;
    // Keep the physical opening, its sign and the tiled arch in HewanScenery together.
    static readonly Vector3 Threshold = new Vector3(6.7f, 0, -2.6f);
    static readonly Vector3 Across = new Vector3(2.5f,0,4.4f).normalized;
    const float Span = 2.93f;

    void Awake()
    {
        if (!grove || !hinge || !barrier || !grove.GetComponent<VillageSpottedGrove>()) return;
        var sign = grove.Find("李婶的斑竹地招牌");
        if (sign) sign.localPosition = Threshold + Vector3.up*4.08f;
        var entry = grove.Find("斑竹地入口");
        if (entry) entry.localPosition = Threshold + Vector3.up*.08f;
        closedRotation = Quaternion.LookRotation(Across);
        hinge.localPosition = Threshold - Across*(Span*.5f);
        hinge.localRotation = closedRotation;
        hinge.localScale = new Vector3(1,1,Span/2.4f);
        barrier.transform.localPosition = Threshold + Vector3.up*.75f;
        barrier.transform.localRotation = closedRotation;
        if (barrier is BoxCollider box) box.size = new Vector3(.2f,1.5f,Span);
        var rail = transform.Find("横栏");
        for (int side = -1; side <= 1; side += 2)
        {
            var post = Threshold + Across*(side*Span*.5f);
            var corner = new Vector3(5.7f,0,-2.6f+side*1.2f);
            var support = new GameObject("瓦门立柱").transform;
            support.SetParent(transform,false);
            support.localPosition = post;
            var column = support.gameObject.AddComponent<CapsuleCollider>();
            column.center = Vector3.up*1.25f;
            column.height = 2.5f;
            column.radius = .12f;
            // Extend the existing rails to the jamb. No invisible wall across the lane.
            if (!rail || (corner-post).sqrMagnitude < .04f) continue;
            for (int i=0;i<2;i++)
            {
                var link = Instantiate(rail, transform, false);
                link.localPosition = (post+corner)*.5f + Vector3.up*(.32f+i*.40f);
                link.localRotation = Quaternion.LookRotation(corner-post);
                link.localScale = new Vector3(.07f,.08f,(corner-post).magnitude);
                if (!link.TryGetComponent<Collider>(out _)) link.gameObject.AddComponent<BoxCollider>();
            }
        }
    }
    public bool IsOpen { get; private set; }
    public bool HasEntered => entered;
    public void Configure(Transform pivot, GameObject visibleLock, Collider closedBarrier, Transform area)
    { hinge = pivot; padlock = visibleLock; barrier = closedBarrier; grove = area; }
    public bool IsInside(Vector3 world)
    {
        Vector3 p = grove.InverseTransformPoint(world);
        return p.x > -5.7f && p.x < 5.7f && p.z > -4.9f && p.z < 6f;
    }
    public void Open()
    {
        IsOpen = true;
        entered = false;
        if (barrier != null) barrier.enabled = false;
        if (padlock != null) padlock.SetActive(false);
    }
    public bool TickVisit(Vector3 position)
    {
        if (!IsOpen) return false;
        if (IsInside(position)) entered = true;
        Vector3 p = grove.InverseTransformPoint(position);
        // Leave enough clearance for the character's capsule before closing.
        var outward = closedRotation * Vector3.right;
        if (entered && !IsInside(position) && Vector3.Dot(p - Threshold, outward) > .72f)
        { Close(); return true; }
        return false;
    }
    public void Close()
    {
        IsOpen = false;
        entered = false;
        if (barrier != null) barrier.enabled = true;
        if (padlock != null) padlock.SetActive(true);
    }
    void Update()
    {
        angle = Mathf.MoveTowards(angle, IsOpen ? -100f : 0f, Time.deltaTime * 220f);
        if (hinge != null) hinge.localRotation = closedRotation * Quaternion.Euler(0, angle, 0);
    }
}
