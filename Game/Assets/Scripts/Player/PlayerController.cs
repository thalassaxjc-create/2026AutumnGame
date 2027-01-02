using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 摄像机相对移动和主角动画。位移由 CharacterController 统一处理。
/// </summary>
[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public partial class PlayerController : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("水平移动速度，单位：米/秒。")]
    float moveSpeed = 7f;

    [SerializeField, Min(1f), Tooltip("按住加速键时的水平速度倍率。")]
    float sprintMultiplier = 1.5f;

    [SerializeField, Min(0f), Tooltip("转向速度，单位：度/秒。")]
    float turnSpeed = 540f;

    [SerializeField, Tooltip("用于计算水平移动方向的摄像机。留空时使用 Main Camera。")]
    Camera gameplayCamera;

    CharacterController characterController;
    Animator visualAnimator;
    InputAction moveAction;
    InputAction sprintAction;
    float verticalVelocity;
    bool warnedMissingCamera;

    enum Gait { Idle, Run, Sprint }
    static readonly int GaitParameter = Animator.StringToHash("Gait");
    static readonly int IdleState = Animator.StringToHash("Base Layer.Standing Idle");

    public Camera GameplayCamera => gameplayCamera;
    internal Vector3 WalkIntent { get; private set; }

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
        InitializeFootsteps();
        visualAnimator = GetComponentInChildren<Animator>();
        ResolveCamera();
    }

    void OnEnable()
    {
        CacheInputActions();
    }

    void OnDisable()
    {
        WalkIntent = Vector3.zero;
        stride = groundGrace = 0;
        wasSprinting = false;
        if (steps) steps.Stop();
        if (visualAnimator == null || !visualAnimator.isActiveAndEnabled ||
            !visualAnimator.isInitialized || visualAnimator.runtimeAnimatorController == null) return;
        visualAnimator.SetInteger(GaitParameter, (int)Gait.Idle);
        visualAnimator.Play(IdleState, 0, 0f);
    }

    void Update()
    {
        WalkIntent = Vector3.zero;
        if (characterController == null)
            return;

        CacheInputActions();
        ResolveCamera();

        if (SceneTransitionState.IsLoading)
        {
            if (visualAnimator != null && visualAnimator.runtimeAnimatorController != null)
                visualAnimator.SetInteger(GaitParameter, (int)Gait.Idle);
            return;
        }

        Vector3 move = CameraRelativeDirection(ReadMoveInput());
        WalkIntent = move;
        bool sprinting = sprintAction?.IsPressed() ?? (Keyboard.current?.shiftKey.isPressed == true);
        if (move.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(move, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime);
        }

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += Physics.gravity.y * Time.deltaTime;

        Vector3 velocity = move * (moveSpeed * (sprinting ? sprintMultiplier : 1f));
        velocity.y = verticalVelocity;
        Vector3 before = transform.position;
        characterController.Move(velocity * Time.deltaTime);
        Vector3 travelled = transform.position - before;
        travelled.y = 0;
        if (StepDue(move.sqrMagnitude > .0001f ? travelled.magnitude : 0,
            characterController.isGrounded, sprinting, Time.deltaTime))
            PlayStep(sprinting);

        if (visualAnimator != null && visualAnimator.runtimeAnimatorController != null)
        {
            Gait gait = Gait.Idle;
            if (Vector3.Dot(characterController.velocity, move) > 0.01f)
                gait = sprinting ? Gait.Sprint : Gait.Run;
            visualAnimator.SetInteger(GaitParameter, (int)gait);
        }
    }

    void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        sprintMultiplier = Mathf.Max(1f, sprintMultiplier);
        turnSpeed = Mathf.Max(0f, turnSpeed);
    }

    void CacheInputActions()
    {
        if (moveAction != null && sprintAction != null) return;
        var actions = InputSystem.actions;
        if (actions == null) return;
        moveAction = actions.FindAction("Player/Move", false);
        sprintAction = actions.FindAction("Player/Sprint", false);
        moveAction?.Enable();
        sprintAction?.Enable();
    }

    void ResolveCamera()
    {
        if (gameplayCamera != null)
            return;

        gameplayCamera = Camera.main;
    }

    Vector2 ReadMoveInput()
    {
        if (moveAction != null)
            return Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        float x = 0f;
        float y = 0f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            x += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            y -= 1f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            y += 1f;

        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
    }

    Vector3 CameraRelativeDirection(Vector2 input)
    {
        if (input.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        Transform cameraTransform = gameplayCamera != null ? gameplayCamera.transform : null;
        if (cameraTransform == null)
        {
            if (!warnedMissingCamera)
            {
                Debug.LogWarning("PlayerController 未找到摄像机，移动改用世界坐标。", this);
                warnedMissingCamera = true;
            }

            return Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f);
        }

        Vector3 forward = cameraTransform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        else
            forward.Normalize();

        Vector3 right = cameraTransform.right;
        right.y = 0f;
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.right;
        else
            right.Normalize();

        return Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
    }
}
