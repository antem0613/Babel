using Babel.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC プレイヤーのキャラクター操作（ローカルのみ）。入力は PlayerInput の Unity Events
/// もしくは <see cref="PCInputRouter"/> から OnMove / OnJump で受け取る。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PCPlayerController : MonoBehaviour
{
    /// <summary>このクライアントで操作している PC キャラクター（PC ロールでなければ null）。</summary>
    public static PCPlayerController Local { get; private set; }

    [SerializeField] float speed = 3;

    [SerializeField] float jumpSpeed = 7;

    [SerializeField] float gravity = 15;

    [SerializeField] float fallSpeed = 10;

    [SerializeField] float initFallSpeed = 2;

    [Tooltip("空中ジャンプの回数（2 段ジャンプなら 1）")]
    [SerializeField, Range(0, 3)] int airJumps = 1;

    [Tooltip("接地判定が一瞬切れても地上ジャンプとみなす猶予（秒）。CharacterController.isGrounded は歩行中にちらつく")]
    [SerializeField] float coyoteTime = 0.12f;

    [SerializeField] Camera targetCamera;

    [SerializeField] PCPlayerPOV playerPOV;

    CharacterController characterController;

    Vector2 inputMove;
    float verticalVelocity;
    bool isGroundedPrev;
    int airJumpsUsed;
    float lastGroundedTime = -1f;
    bool jumpedSinceGrounded;

    /// <summary>false の間は移動・ジャンプ入力を無視する（重力は効く）。エモート中やメニュー表示中に使う。</summary>
    [HideInInspector]
    public bool canMove = true;

    public Camera TargetCamera => targetCamera;
    public PCPlayerPOV POV => playerPOV;
    public CharacterController CharacterController => characterController;
    public bool IsGrounded => characterController != null && characterController.isGrounded;

    /// <summary>最後に接地していたときの高さ。落下復帰の判定に使う。</summary>
    public float LastGroundedY { get; private set; }

    public void OnMove(InputAction.CallbackContext context)
    {
        inputMove = context.ReadValue<Vector2>();
    }

    /// <summary>入力を直接設定する（テスト用フック等）。</summary>
    public void SetMoveInput(Vector2 move)
    {
        inputMove = move;
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (context.performed) Jump();
    }

    /// <summary>地上ジャンプ 1 回＋空中ジャンプ 1 回。足場から歩いて落ちた場合は空中ジャンプ 1 回だけ。</summary>
    public void Jump()
    {
        if (!canMove) return;

        bool groundedForJump = characterController.isGrounded
            || (!jumpedSinceGrounded && Time.time - lastGroundedTime <= coyoteTime);

        if (!groundedForJump)
        {
            // 以前は「歩いて落ちた」ときに空中ジャンプが無限にできた
            if (airJumpsUsed >= airJumps) return;
            airJumpsUsed++;
        }

        jumpedSinceGrounded = true;
        verticalVelocity = jumpSpeed;
    }

    /// <summary>
    /// チェックポイント復帰などで瞬間移動させる。CharacterController を一時的に無効にしないと位置が戻される。
    /// </summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        characterController.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        characterController.enabled = true;
        verticalVelocity = 0f;
        airJumpsUsed = 0;
        LastGroundedY = position.y;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        isGroundedPrev = false;
        LastGroundedY = transform.position.y;

        if (targetCamera == null)
            targetCamera = GetComponentInChildren<Camera>();
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (playerPOV == null)
            playerPOV = GetComponent<PCPlayerPOV>();
    }

    private void OnEnable()
    {
        Local = this;
    }

    private void OnDisable()
    {
        if (Local == this) Local = null;
    }

    private void Update()
    {
        var isGrounded = characterController.isGrounded;

        if (isGrounded)
        {
            LastGroundedY = transform.position.y;
            lastGroundedTime = Time.time;
            if (!isGroundedPrev && verticalVelocity <= 0f)
            {
                airJumpsUsed = 0;
                jumpedSinceGrounded = false;
                verticalVelocity = -initFallSpeed;
            }
        }
        else
        {
            verticalVelocity -= gravity * Time.deltaTime;

            if (verticalVelocity < -fallSpeed)
                verticalVelocity = -fallSpeed;
        }

        isGroundedPrev = isGrounded;

        var input = canMove ? inputMove : Vector2.zero;
        var moveVelocity = transform.forward * input.y * speed + transform.right * input.x * speed + transform.up * verticalVelocity;

        var moveDelta = moveVelocity * Time.deltaTime;

        // 動く床に乗っていれば床の移動量も足す
        moveDelta += GetPlatformDelta();

        characterController.Move(moveDelta);
    }

    Vector3 GetPlatformDelta()
    {
        if (!characterController.isGrounded) return Vector3.zero;
        var origin = transform.position + characterController.center;
        float distance = characterController.height * 0.5f + 0.3f;
        if (Physics.SphereCast(origin, characterController.radius * 0.8f, Vector3.down, out var hit, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            var platform = hit.collider.GetComponentInParent<MovingPlatform>();
            if (platform != null) return platform.FrameDelta;
        }
        return Vector3.zero;
    }

    public void SetPOVActive(bool active)
    {
        if (playerPOV != null)
        {
            playerPOV.enabled = active;
        }
    }

    private void OnDestroy()
    {
        if (Local == this) Local = null;
    }
}
