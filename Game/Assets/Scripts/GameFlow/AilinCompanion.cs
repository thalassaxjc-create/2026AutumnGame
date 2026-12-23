using UnityEngine;

/// <summary>On the teaching day, Ailin walks with the player and stays on the ground.</summary>
[DisallowMultipleComponent]
public sealed class AilinCompanion : MonoBehaviour
{
    const float FollowDistance = 1.35f;
    PlayerController player;
    CharacterController body;
    NpcCharacter character;
    bool walking;

    public static void JoinPlayer()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        Vector3 position = player != null
            ? player.transform.position + player.transform.right * .9f
            : Vector3.zero;
        if (player && player.TryGetComponent<CharacterController>(out var controller) && controller.enabled)
            position.y = controller.bounds.min.y;
        Ensure(position);
    }

    public static void Ensure(Vector3 position)
    {
        if (GameObject.Find("艾琳") != null)
            return;
        var root = new GameObject("艾琳");
        // Both the imported character and the follow controller use a foot pivot.
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 198f, 0f));
        var body = root.AddComponent<CharacterController>();
        body.height = 1.7f;
        body.radius = .3f;
        body.center = new Vector3(0f, .85f, 0f);
        body.stepOffset = .3f;
        body.skinWidth = .04f;
        body.minMoveDistance = 0f;
        root.AddComponent<NpcCharacter>().Configure("艾琳");
        root.AddComponent<AilinCompanion>();
        var dialogue = root.AddComponent<WorkshopCustomerDialogue>();
        root.AddComponent<NpcDialogueInteraction>().Configure(dialogue, "按 E 交谈", 2f);
    }

    void Awake()
    {
        body = GetComponent<CharacterController>();
        character = GetComponent<NpcCharacter>();
    }

    void OnEnable() => RefreshTalk(WorkshopOrder.Current);
    void OnDisable() => SetWalking(false);

    void SetWalking(bool moving)
    {
        if (walking == moving) return;
        walking = moving;
        if (character) character.SetWalking(moving);
    }

    void LateUpdate()
    {
        WorkshopOrder order = WorkshopOrder.Current;
        RefreshTalk(order);
        if (order == null || !order.LessonPrepared || order.TaughtLesson.HasValue || SceneTransitionState.IsLoading)
        {
            SetWalking(false);
            return;
        }
        if (player == null)
            player = FindFirstObjectByType<PlayerController>();
        if (player == null || body == null)
        {
            SetWalking(false);
            return;
        }

        Vector3 follow = player.transform.position - player.transform.forward * FollowDistance;
        Vector3 offset = follow - transform.position;
        offset.y = 0f;
        Vector3 motion = offset.sqrMagnitude <= 1.1f * 1.1f
            ? Vector3.zero
            : Vector3.ClampMagnitude(offset, 8f * Time.deltaTime);
        motion.y = body.isGrounded ? -1.5f * Time.deltaTime : -8f * Time.deltaTime;
        Vector3 previous = transform.position;
        body.Move(motion);
        Vector3 facing = transform.position - previous;
        facing.y = 0f;
        SetWalking(facing.sqrMagnitude > .000001f);
        if (walking)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), 720f * Time.deltaTime);
    }

    void RefreshTalk(WorkshopOrder order)
    {
        var talk = GetComponent<NpcDialogueInteraction>();
        if (talk == null || order == null)
            return;
        bool introduce = order.CurrentLesson == WorkshopOrder.LessonBeat.None;
        bool debrief = order.CurrentLesson == WorkshopOrder.LessonBeat.Advice;
        talk.enabled = introduce || debrief;
    }

}
