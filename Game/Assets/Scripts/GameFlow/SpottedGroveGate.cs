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
        if (entered && !IsInside(position) && p.x > 6.45f)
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
        if (hinge != null) hinge.localRotation = Quaternion.Euler(0, angle, 0);
    }
}
