using UnityEngine;

/// <summary>The serving gesture and posted notice belong to this particular stall, not to every tea NPC.</summary>
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class WangTeaStall : MonoBehaviour
{
    [SerializeField] Transform owner;
    [SerializeField] Transform bowl;
    [SerializeField] GameObject notice;
    readonly System.Collections.Generic.List<Renderer> guestRenderers = new();
    Transform guest;
    Animator animator;
    Transform upper, forearm, hand, otherUpper, otherForearm, otherHand, whiskers;
    SkinnedMeshRenderer skin;
    Vector3 bowlRest;

    public Transform Owner => owner;

    void Start()
    {
        RefreshNotice();
        if (!owner || !bowl) return;
        bowlRest = bowl.localPosition;
        animator = owner.GetComponentInChildren<Animator>();
        if (!animator) return;
        skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (var joint in animator.GetComponentsInChildren<Transform>())
        {
            if (joint.name == "arm.L") upper = joint;
            if (joint.name == "forearm.L") forearm = joint;
            if (joint.name == "hand.L") hand = joint;
            if (joint.name == "arm.R") otherUpper = joint;
            if (joint.name == "forearm.R") otherForearm = joint;
            if (joint.name == "hand.R") otherHand = joint;
            if (joint.name == "whiskers") whiskers = joint;
        }
    }

    void RefreshNotice()
    {
        bool posted = WorkshopOrder.Current?.TeaNoticeCompleted == true;
        if (notice && notice.activeSelf != posted) notice.SetActive(posted);
    }

    // A seated guest's point of view. Do not move the player, alter collisions, or reactivate
    // hidden equipment. Preserve renderers already suppressed by other systems.
    public void SetGuestView(Transform player)
    {
        if (guest == player) return;
        RestoreGuest();
        if (!player || !isActiveAndEnabled) return;
        guest = player;
        player.GetComponentsInChildren(true, guestRenderers);
        for (int i = guestRenderers.Count - 1; i >= 0; i--)
        {
            var r = guestRenderers[i];
            if (r.forceRenderingOff || !(r is MeshRenderer || r is SkinnedMeshRenderer))
                guestRenderers.RemoveAt(i);
            else
                r.forceRenderingOff = true;
        }
    }

    void RestoreGuest()
    {
        foreach (var r in guestRenderers)
            if (r) r.forceRenderingOff = false;
        guestRenderers.Clear();
        guest = null;
    }

    void OnDisable()
    {
        RestoreGuest();
        if (bowl && animator) bowl.localPosition = bowlRest;
    }

    // Keep the bowl above the bottom dialogue panel, including narrower game views.
    public void ConversationView(float aspect, out Vector3 position, out Quaternion rotation)
    {
        rotation = transform.rotation * Quaternion.Euler(20f, 10f, 0);
        float distance = 6.23f * Mathf.Max(1f, 1.37f / Mathf.Max(.5f, aspect));
        position = transform.TransformPoint(.20f, .416f, -1.61f) - rotation * Vector3.forward * distance;
    }

    void LateUpdate()
    {
        RefreshNotice();
        if (!animator || !animator.isActiveAndEnabled || !skin) return;
        if (!skin.isVisible)
        {
            if (bowl && bowl.localPosition != bowlRest) bowl.localPosition = bowlRest;
            return;
        }
        float t = Time.time % 7.8f;
        if (upper && forearm && hand && bowl) Serve(t);
        if (otherUpper && otherForearm && otherHand && whiskers) StrokeWhiskers(t);
    }

    static float Ease(float t, float a, float b) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

    // He considers the visitor's answer once the bowl is back on the table.
    void StrokeWhiskers(float t)
    {
        float lift = Ease(t, 4.86f, 5.68f) - Ease(t, 6.41f, 7.15f);
        if (lift <= 0) return;
        float brush = Ease(t, 5.65f, 6.4f);
        var target = whiskers.position - transform.right * (.057f + .113f * brush)
                     - transform.forward * (.096f + .05f * (1 - lift)) - Vector3.up * (.082f + .035f * brush);
        Reach(otherUpper, otherForearm, otherHand, target, -transform.right - Vector3.up * .7f, lift);
    }

    // The teacup is a prop, never a physics target. Both gestures follow live
    // joints so dialogue head turns and the base breathing clip still work.
    void Serve(float t)
    {
        float reach = Ease(t, .5f, 1.46f) - Ease(t, 3.5f, 4.26f);
        float slide = Ease(t, 1.43f, 2.08f) - Ease(t, 2.96f, 3.56f);
        Vector3 offset = new Vector3(.018f, 0, -.105f) * slide;
        bowl.localPosition = bowlRest + bowl.parent.InverseTransformVector(transform.TransformVector(offset));
        if (reach <= 0) return;
        Vector3 goal = transform.TransformPoint(new Vector3(-.034f, 1.007f, -2.061f) + offset);
        Reach(upper, forearm, hand, goal, Vector3.down - transform.forward * .24f, reach);
    }

    static void Reach(Transform upper, Transform forearm, Transform hand, Vector3 goal, Vector3 pole, float reach)
    {
        Vector3 shoulder = upper.position;
        Vector3 axis = (goal - shoulder).normalized;
        float a = Vector3.Distance(shoulder, forearm.position);
        float b = Vector3.Distance(forearm.position, hand.position);
        float d = Mathf.Clamp(Vector3.Distance(shoulder, goal), Mathf.Abs(a - b) + .001f, a + b - .001f);
        float along = (a*a - b*b + d*d)/(2f*d);
        Vector3 down = Vector3.ProjectOnPlane(pole, axis).normalized;
        Vector3 elbow = shoulder + axis*along + down*Mathf.Sqrt(Mathf.Max(0, a*a - along*along));
        Quaternion initial = upper.localRotation;
        Quaternion lower = forearm.localRotation;
        upper.rotation = Quaternion.FromToRotation(forearm.position - shoulder, elbow - shoulder) * upper.rotation;
        forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position, goal - forearm.position) * forearm.rotation;
        upper.localRotation = Quaternion.Slerp(initial, upper.localRotation, reach);
        forearm.localRotation = Quaternion.Slerp(lower, forearm.localRotation, reach);
    }
}
