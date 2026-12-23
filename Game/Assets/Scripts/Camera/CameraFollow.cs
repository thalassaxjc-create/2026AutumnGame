using UnityEngine;

/// <summary>
/// 固定斜俯视跟随。镜头锁死不转、不晃，角色大致在画面中下，世界跟着平移。
/// 略微仰起并朝前看，避免正俯视。
/// </summary>
[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public class CameraFollow : MonoBehaviour
{
    [SerializeField, Tooltip("跟随目标，通常是玩家。")]
    Transform target;

    [SerializeField, Min(0.5f), Tooltip("摄像机在水平面上落在目标后方的距离。")]
    float horizontalDistance = 22f;

    [SerializeField, Min(0.5f), Tooltip("摄像机相对目标的高度。")]
    float height = 19.7f;

    [SerializeField, Min(0.01f), Tooltip("保留字段。跟随已锁死，不再用它拖尾。")]
    float smoothTime = 0.01f;

    [SerializeField, Tooltip("注视点相对目标原点的高度。")]
    float lookAtHeight = 1.2f;

    [SerializeField, Min(0f), Tooltip("注视点沿世界前方再偏出的距离，让画面多看前方。")]
    float lookAhead = 4.4f;

    [SerializeField, Range(20f, 70f), Tooltip("透视视野。")]
    float fieldOfView = 44f;

    [SerializeField, Min(4f), Tooltip("已不再使用正交。")]
    float orthographicSize = 13f;

    [SerializeField, Tooltip("北街茶摊。只在这间铺子附近收近镜头。")]
    WangTeaStall teaStall;

    bool warnedMissingTarget;
    Camera lens;
    Transform dialogueFocus;
    bool returningFromDialogue;

    public void SetDialogueFocus(Transform focus)
    {
        if (teaStall)
            teaStall.SetGuestView(focus && focus == teaStall.Owner ? target : null);
        dialogueFocus = focus;
        returningFromDialogue = true;
    }

    void OnDisable()
    {
        if (teaStall) teaStall.SetGuestView(null);
    }

    public Transform Target => target;

    public void ApplyGameplayView(Transform followTarget)
    {
        target = followTarget;
        horizontalDistance = 22f;
        height = 19.7f;
        smoothTime = 0.01f;
        lookAtHeight = 1.2f;
        lookAhead = 4.4f;
        fieldOfView = 44f;
        ApplyLens();
        SnapToTarget();
    }

    public void ApplyStardewView(Transform followTarget)
    {
        ApplyGameplayView(followTarget);
    }

    void Awake()
    {
        ApplyLens();
        SnapToTarget();
    }

    void LateUpdate()
    {
        if (target == null)
        {
            if (!warnedMissingTarget)
            {
                Debug.LogWarning("CameraFollow 没有跟随目标。", this);
                warnedMissingTarget = true;
            }

            return;
        }

        bool inDialogue = dialogueFocus != null;
        Vector3 focus = inDialogue ? dialogueFocus.position : target.position;
        Vector3 desired = LockedPosition(focus);
        Quaternion rotation = LockedRotation(focus);
        if (inDialogue && teaStall && teaStall.Owner == dialogueFocus)
            teaStall.ConversationView(lens.aspect, out desired, out rotation);
        else if (inDialogue)
        {
            float distance = Vector3.Distance(desired, focus);
            // Dialogue now spans the bottom edge. Keep the speaker centred above it.
            desired -= rotation * Vector3.up * (distance * .15f);
        }

        if (inDialogue || returningFromDialogue)
        {
            float blend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, desired, blend),
                Quaternion.Slerp(transform.rotation, rotation, blend));
            returningFromDialogue = inDialogue || (transform.position - desired).sqrMagnitude >= .000025f;
        }
        else
        {
            transform.SetPositionAndRotation(desired, rotation);
        }
    }

    public void SnapToTarget()
    {
        if (target == null)
            return;

        ApplyLens();
        transform.SetPositionAndRotation(LockedPosition(target.position), LockedRotation(target.position));
    }

    void OnValidate()
    {
        horizontalDistance = Mathf.Max(0.5f, horizontalDistance);
        height = Mathf.Max(0.5f, height);
        smoothTime = Mathf.Max(0.01f, smoothTime);
        lookAtHeight = Mathf.Clamp(lookAtHeight, -1f, 4f);
        lookAhead = Mathf.Max(0f, lookAhead);
        fieldOfView = Mathf.Clamp(fieldOfView, 20f, 70f);
        ApplyLens();
    }

    Vector3 LockedPosition(Vector3 focus)
    {
        Vector3 wide = focus + new Vector3(0f, height, -horizontalDistance);
        if (!teaStall || !teaStall.isActiveAndEnabled || !teaStall.Owner) return wide;

        Vector3 delta = focus - teaStall.Owner.position;
        float proximity = Mathf.InverseLerp(10.5f, 3.2f, new Vector2(delta.x, delta.z).magnitude);
        proximity = Mathf.SmoothStep(0, 1, proximity);
        // Dolly along the existing line of sight so that walking directions stay fixed.
        return Vector3.Lerp(wide, focus + new Vector3(0f, 10.1f, -11.25f), proximity);
    }

    Quaternion LockedRotation(Vector3 focus)
    {
        Vector3 lookAt = focus + new Vector3(0f, lookAtHeight, lookAhead);
        Vector3 towardFocus = lookAt - (focus + new Vector3(0f, height, -horizontalDistance));
        if (towardFocus.sqrMagnitude < 0.0001f)
            towardFocus = Vector3.forward;
        return Quaternion.LookRotation(towardFocus, Vector3.up);
    }

    void ApplyLens()
    {
        if (lens == null)
            lens = GetComponent<Camera>();
        if (lens == null)
            return;

        lens.orthographic = false;
        lens.fieldOfView = fieldOfView;
        lens.nearClipPlane = 0.2f;
        lens.farClipPlane = 600f;
    }
}
