using Babel.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC プレイヤーのキャラクター操作（ローカルのみ）。入力は PlayerInput の Unity Events
/// もしくは <see cref="PCInputRouter"/> から OnMove / OnJump / SetRun で受け取る。
/// アスレチックの道（はしご・ロープ・ジップライン・大砲・ジャンプ台・トランポリン・ベルト・風・動く床）もここで扱う。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PCPlayerController : MonoBehaviour
{
    /// <summary>このクライアントで操作している PC キャラクター（PC ロールでなければ null）。</summary>
    public static PCPlayerController Local { get; private set; }

    [SerializeField] float speed = 3;

    [Tooltip("Shift（ゲームパッドは左スティック押し込み）を押している間の速さ")]
    [SerializeField] float runSpeed = 5.5f;

    [SerializeField] float jumpSpeed = 7;

    [SerializeField] float gravity = 15;

    [SerializeField] float fallSpeed = 10;

    [SerializeField] float initFallSpeed = 2;

    [Tooltip("接地判定が一瞬切れても地上ジャンプとみなす猶予（秒）。CharacterController.isGrounded は歩行中にちらつく")]
    [SerializeField] float coyoteTime = 0.12f;

    [SerializeField] Camera targetCamera;

    [SerializeField] PCPlayerPOV playerPOV;

    [Header("Crouch")]
    [Tooltip("しゃがんだときの当たり判定の高さ（立っているときに対する割合）")]
    [SerializeField, Range(0.3f, 0.9f)] float crouchHeightRatio = 0.5f;
    [Tooltip("しゃがんでいる間の歩く速さ（ふつうの歩きに対する倍率）")]
    [SerializeField, Range(0.1f, 1f)] float crouchSpeedMultiplier = 0.8f;
    [Tooltip("しゃがむ・立つときの目線の動く速さ（m/s）")]
    [SerializeField] float crouchEyeSpeed = 4f;

    [Header("Athletic")]
    [Tooltip("手の高さ（足元から, m）。空中でここがロープやジップラインに近づくとつかまる")]
    [SerializeField] float handHeight = 1.9f;

    CharacterController characterController;

    Vector2 inputMove;
    bool runInput;
    bool crouchInput;
    bool crouching;
    float standHeight;
    Vector3 standCenter;
    float standNeckY;
    float verticalVelocity;
    bool isGroundedPrev;
    float lastGroundedTime = -1f;
    bool jumpedSinceGrounded;
    float airPeakY;
    Vector3 slideVelocity;
    /// <summary>発射・ロープから離したときなどの空中の勢い（水平）。着地するか壁に当たると消える。</summary>
    Vector3 airMomentum;
    /// <summary>大砲で飛んでいる間 true。着地するまで移動もジャンプも効かない。</summary>
    bool flightLocked;
    /// <summary>飛ばされた直後は、何かに触れても勢いを消さない（天井などに触れたまま弾き出されるとき）。</summary>
    float momentumGraceUntil;
    Vector3 frameStart;

    // ケーブル（ジップライン）
    PCCable cable;
    float cableT;
    float cableSpeed;
    float grabCooldownUntil;

    // 振り子のロープ
    PCSwingRope swing;
    float swingAngle;
    float swingVelocity;

    // 大砲
    Cannon cannon;
    float cannonFireAt;

    /// <summary>false の間は移動・ジャンプ入力を無視する（重力は効く）。エモート中やメニュー表示中に使う。</summary>
    [HideInInspector]
    public bool canMove = true;

    /// <summary>テスト用。true の間は走る。</summary>
    [HideInInspector]
    public bool debugForceRun;

    /// <summary>テスト用。true の間はしゃがむ。</summary>
    [HideInInspector]
    public bool debugForceCrouch;

    public Camera TargetCamera => targetCamera;
    public PCPlayerPOV POV => playerPOV;
    public CharacterController CharacterController => characterController;
    public bool IsGrounded => characterController != null && characterController.isGrounded;
    public bool IsRunning => (runInput || debugForceRun) && !crouching;
    /// <summary>しゃがんでいる間 true（Ctrl を離しても、頭の上がふさがっていれば立てない）。</summary>
    public bool IsCrouching => crouching;
    public float WalkSpeed => speed;
    public float RunSpeed => runSpeed;

    /// <summary>最後に接地していたときの高さ。落下復帰の判定に使う。</summary>
    public float LastGroundedY { get; private set; }

    /// <summary>ジップラインにつかまっている間 true。</summary>
    public bool IsOnCable => cable != null;
    public PCCable CurrentCable => cable;
    /// <summary>振り子のロープにつかまっている間 true。</summary>
    public bool IsSwinging => swing != null;
    /// <summary>振り子の角度（度、ロープの前向きが正）。</summary>
    public float SwingAngle => swingAngle * Mathf.Rad2Deg;
    /// <summary>大砲に入っている間 true。</summary>
    public bool IsInCannon => cannon != null;
    /// <summary>大砲で撃ち出されて飛んでいる間 true（着地するまで軌道を変えられない）。</summary>
    public bool IsFlightLocked => flightLocked;
    /// <summary>はしごを登っている間 true。</summary>
    public bool IsClimbing { get; private set; }

    public void OnMove(InputAction.CallbackContext context)
    {
        inputMove = context.ReadValue<Vector2>();
    }

    /// <summary>入力を直接設定する（テスト用フック等）。</summary>
    public void SetMoveInput(Vector2 move)
    {
        inputMove = move;
    }

    /// <summary>走る入力（押している間 true）。</summary>
    public void SetRun(bool run)
    {
        runInput = run;
    }

    /// <summary>しゃがむ入力（押している間 true）。</summary>
    public void SetCrouch(bool crouch)
    {
        crouchInput = crouch;
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (context.performed) Jump();
    }

    /// <summary>地面にいるときだけ跳べる（足場から歩いて落ちた直後の短い猶予を含む）。空中ではジャンプできない。</summary>
    public void Jump()
    {
        if (!canMove || cannon != null || flightLocked) return;

        // つかまっているときは、手を離して跳ぶ
        if (cable != null) { ReleaseCable(jump: true); return; }
        if (swing != null) { ReleaseSwing(); return; }

        bool groundedForJump = characterController.isGrounded
            || (!jumpedSinceGrounded && Time.time - lastGroundedTime <= coyoteTime);

        // 空中ではジャンプできない（2 段ジャンプは廃止）
        if (!groundedForJump) return;

        jumpedSinceGrounded = true;
        verticalVelocity = jumpSpeed;
    }

    /// <summary>
    /// 勢いをつけて飛ばす（大砲・ロープ・ジップライン）。水平の勢いは着地するまで続く。
    /// </summary>
    public void Launch(Vector3 velocity, bool lockControl = false)
    {
        flightLocked = lockControl;
        momentumGraceUntil = Time.time + 0.15f;
        verticalVelocity = velocity.y;
        airMomentum = new Vector3(velocity.x, 0f, velocity.z);
        jumpedSinceGrounded = true;
        airPeakY = transform.position.y;
    }

    /// <summary>
    /// チェックポイント復帰などで瞬間移動させる。CharacterController を一時的に無効にしないと位置が戻される。
    /// </summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        SetPositionDirect(position);
        transform.rotation = rotation;
        cable = null;
        swing = null;
        cannon = null;
        flightLocked = false;
        slideVelocity = Vector3.zero;
        airMomentum = Vector3.zero;
        verticalVelocity = 0f;
        LastGroundedY = position.y;
        airPeakY = position.y;
    }

    void SetPositionDirect(Vector3 position)
    {
        characterController.enabled = false;
        transform.position = position;
        characterController.enabled = true;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        standHeight = characterController.height;
        standCenter = characterController.center;
        isGroundedPrev = false;
        LastGroundedY = transform.position.y;
        airPeakY = transform.position.y;

        if (targetCamera == null)
            targetCamera = GetComponentInChildren<Camera>();
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (playerPOV == null)
            playerPOV = GetComponent<PCPlayerPOV>();
        if (playerPOV != null && playerPOV.neck != null) standNeckY = playerPOV.neck.localPosition.y;
    }

    // ---- しゃがみ: 当たり判定の高さを縮め（足元はそのまま）、目線を下げ、歩きを遅くする ----

    void UpdateCrouch()
    {
        bool want = (crouchInput || debugForceCrouch) && canMove;
        if (want && !crouching) SetCrouching(true);
        else if (!want && crouching && CanStandUp()) SetCrouching(false);

        // 目線をなめらかに上下させる
        if (playerPOV != null && playerPOV.neck != null)
        {
            var p = playerPOV.neck.localPosition;
            float target = crouching ? standNeckY * crouchHeightRatio : standNeckY;
            p.y = Mathf.MoveTowards(p.y, target, crouchEyeSpeed * Time.deltaTime);
            playerPOV.neck.localPosition = p;
        }
    }

    void SetCrouching(bool crouch)
    {
        crouching = crouch;
        float height = crouch ? standHeight * crouchHeightRatio : standHeight;
        characterController.height = height;
        // 足元の高さを変えずに縮める
        characterController.center = new Vector3(standCenter.x, standCenter.y - (standHeight - height) * 0.5f, standCenter.z);
    }

    /// <summary>立ち上がれるか（頭の上に立った高さぶんの空きがあるか）。</summary>
    bool CanStandUp()
    {
        float r = characterController.radius * 0.95f;
        var bottom = transform.position + Vector3.up * (r + characterController.skinWidth + 0.05f);
        var top = transform.position + Vector3.up * (standHeight - r);
        int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, s_StandHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (s_StandHits[i] != null && s_StandHits[i] != characterController) return false;
        return true;
    }

    static readonly Collider[] s_StandHits = new Collider[8];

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
        frameStart = transform.position;
        UpdateCrouch();
        if (cannon != null) UpdateCannon();
        else if (cable != null) UpdateCable();
        else if (swing != null) UpdateSwing();
        else UpdateMove();
    }

    /// <summary>このフレームに実際に動いた速さ（ロープにつかまった瞬間の勢いに使う）。</summary>
    Vector3 LastVelocity => Time.deltaTime > 0f ? (transform.position - frameStart) / Time.deltaTime : Vector3.zero;

    void UpdateMove()
    {
        var isGrounded = characterController.isGrounded;
        var body = transform.position + characterController.center;
        var input = canMove ? inputMove : Vector2.zero;

        // はしご: 範囲内で前へ進む入力をしている間は重力なしで登る。先端まで登ったら、はしごの上に乗る
        // 大砲で飛んでいる間は入力が効かない（軌道は撃ち出したときに決まる）。落ちてきて着地したら解除
        if (flightLocked && isGrounded && verticalVelocity <= 0f) flightLocked = false;
        if (flightLocked) input = Vector2.zero;
        var ladder = PCLadder.Find(body);
        bool wasClimbing = IsClimbing;
        // 単独のはしごは、面に向かって進むときだけ登る（先端から外へ歩いて降りるときに、また登り始めない）
        bool free = ladder != null && ladder.freeStanding;
        bool atTop = free && ladder.ReachedTop(transform.position);
        IsClimbing = ladder != null && input.y > 0.1f && !atTop &&
            (!free || ladder.IsMovingToward(transform.position, transform.forward * input.y + transform.right * input.x));
        if (wasClimbing && atTop)
        {
            // 登り切った: まわりに足場が無くても、はしごの先端の上に立たせる
            SetPositionDirect(ladder.TopPoint(transform.position));
            verticalVelocity = -initFallSpeed;
            airMomentum = Vector3.zero;
            airPeakY = transform.position.y;
        }

        bool landed = false;
        float fallHeight = 0f;
        if (IsClimbing)
        {
            verticalVelocity = ladder.climbSpeed;
            jumpedSinceGrounded = false;
            airMomentum = Vector3.zero;
            airPeakY = transform.position.y;
        }
        else if (isGrounded)
        {
            LastGroundedY = transform.position.y;
            lastGroundedTime = Time.time;
            if (!isGroundedPrev && verticalVelocity <= 0f)
            {
                landed = true;
                fallHeight = Mathf.Max(0f, airPeakY - transform.position.y);
                jumpedSinceGrounded = false;
                verticalVelocity = -initFallSpeed;
                if (Time.time >= momentumGraceUntil) airMomentum = Vector3.zero;
                flightLocked = false;
            }
            airPeakY = transform.position.y;
            // 地面の上で押し出された勢いは、飛ばされた直後を過ぎたらすぐ止まる
            if (Time.time >= momentumGraceUntil) airMomentum = Vector3.MoveTowards(airMomentum, Vector3.zero, 20f * Time.deltaTime);
        }
        else
        {
            verticalVelocity -= gravity * Time.deltaTime;

            if (verticalVelocity < -fallSpeed)
                verticalVelocity = -fallSpeed;
            airPeakY = Mathf.Max(airPeakY, transform.position.y);
        }

        isGroundedPrev = isGrounded;

        // 足元の床（動く床・床の性質）
        PCSurface surface = null;
        PlatformMotion motion = null;
        MovingPlatform legacyPlatform = null;
        if (isGrounded && TryGetGround(out var ground))
        {
            surface = ground.collider.GetComponentInParent<PCSurface>();
            motion = ground.collider.GetComponentInParent<PlatformMotion>();
            if (motion == null) legacyPlatform = ground.collider.GetComponentInParent<MovingPlatform>();
        }

        // ジャンプ台・トランポリン: 乗ったら跳ね上げる
        if (surface != null && surface.IsBouncy && verticalVelocity <= 0f)
        {
            verticalVelocity = surface.BounceSpeed(landed ? fallHeight : 0f, gravity);
            jumpedSinceGrounded = true;
            airPeakY = transform.position.y;
        }

        float moveSpeed = crouching ? speed * crouchSpeedMultiplier : IsRunning ? runSpeed : speed;
        var wish = transform.forward * input.y * moveSpeed + transform.right * input.x * moveSpeed;
        // すべる床の上では速さがゆっくりしか変わらない（それ以外は入力どおり）
        slideVelocity = surface != null && surface.slippery
            ? Vector3.MoveTowards(slideVelocity, wish, surface.slipAcceleration * Time.deltaTime)
            : wish;

        var moveDelta = (slideVelocity + airMomentum + transform.up * verticalVelocity) * Time.deltaTime;

        // ベルトコンベアと風
        if (surface != null) moveDelta += surface.BeltVelocity * Time.deltaTime;
        moveDelta += PCForceZone.TotalAt(body, crouching) * Time.deltaTime;

        // 動く・回る・傾く床に乗っていれば一緒に運ぶ
        if (motion != null)
        {
            moveDelta += motion.DeltaAt(transform.position);
            float yaw = motion.YawDelta;
            if (Mathf.Abs(yaw) > 0.001f) transform.Rotate(0f, yaw, 0f, Space.World);
        }
        else if (legacyPlatform != null)
        {
            moveDelta += legacyPlatform.FrameDelta;
        }

        var flags = characterController.Move(moveDelta);
        // 天井に頭をぶつけたら上昇は止まる（低い天井の下では高く・遠くへ跳べない）
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
        // 壁に当たったら飛ばされた勢いは消える
        if ((flags & CollisionFlags.Sides) != 0 && Time.time >= momentumGraceUntil) airMomentum = Vector3.zero;
    }

    /// <summary>手の位置（ワールド）。ロープやジップラインに届くかの判定に使う。</summary>
    public Vector3 HandPosition => transform.position + Vector3.up * handHeight;

    /// <summary>今つかまっているロープ（無ければ null）。</summary>
    public PCSwingRope CurrentSwing => swing;

    /// <summary>「使う」でロープにつかまる。つかまっているロープなら手を離す。</summary>
    public bool UseSwing(PCSwingRope rope)
    {
        if (rope == null || cannon != null || flightLocked || !canMove) return false;
        if (swing == rope) { ReleaseSwing(); return true; }
        if (Time.time < grabCooldownUntil) return false;
        cable = null;
        AttachSwing(rope, HandPosition);
        return true;
    }

    /// <summary>「使う」でジップラインにつかまる。つかまっているジップラインなら手を離す。</summary>
    public bool UseCable(PCCable target)
    {
        if (target == null || cannon != null || flightLocked || !canMove) return false;
        if (cable == target) { ReleaseCable(jump: false); return true; }
        if (Time.time < grabCooldownUntil) return false;
        swing = null;
        AttachCable(target, target.Closest(HandPosition, out _));
        return true;
    }

    /// <summary>足元の地面を調べる（立っている道の判定に使う）。</summary>
    public bool TryGetGround(out RaycastHit hit)
    {
        var origin = transform.position + characterController.center;
        float distance = characterController.height * 0.5f + 0.3f;
        return Physics.SphereCast(origin, characterController.radius * 0.8f, Vector3.down, out hit, distance, ~0, QueryTriggerInteraction.Ignore);
    }

    void ResetAirState()
    {
        flightLocked = false;
        verticalVelocity = 0f;
        airMomentum = Vector3.zero;
        jumpedSinceGrounded = false;
        IsClimbing = false;
    }

    // ---- ジップライン: 低い方へ加速しながら滑り、端で勢いのまま放り出される ----

    void AttachCable(PCCable target, float t)
    {
        cable = target;
        cableT = t;
        // つかまったときの勢い（ケーブルの向きの成分）から始める
        var dir = (target.WorldEnd - target.WorldStart).normalized * target.ZipDirection;
        cableSpeed = Mathf.Max(target.startSpeed, Vector3.Dot(LastVelocity, dir));
        ResetAirState();
    }

    /// <summary>ジップラインから手を離す。jump なら上へ跳ぶ（滑っていた勢いは残る）。</summary>
    public void ReleaseCable(bool jump)
    {
        if (cable == null) return;
        var dir = (cable.WorldEnd - cable.WorldStart).normalized * cable.ZipDirection;
        var velocity = dir * cableSpeed + (jump ? Vector3.up * jumpSpeed : Vector3.zero);
        cable = null;
        grabCooldownUntil = Time.time + 0.4f;
        Launch(velocity);
    }

    void UpdateCable()
    {
        if (cable == null || !cable.isActiveAndEnabled) { ReleaseCable(false); return; }
        float length = Mathf.Max(cable.Length, 0.01f);
        cableSpeed = Mathf.Min(cable.speed, cableSpeed + cable.acceleration * Time.deltaTime);
        cableT += cable.ZipDirection * cableSpeed * Time.deltaTime / length;
        float margin = Mathf.Clamp01(cable.releaseBeforeEnd / length);
        bool atEnd = cable.ZipDirection > 0 ? cableT >= 1f - margin : cableT <= margin;
        cableT = Mathf.Clamp(cableT, margin, 1f - margin);
        var target = cable.PointAt(cableT) - Vector3.up * handHeight;
        characterController.Move(target - transform.position);
        if (atEnd) ReleaseCable(false);
    }

    // ---- 振り子のロープ: 前後の入力でこいで振れ幅を大きくし、ジャンプで勢いよく飛び出す ----

    void AttachSwing(PCSwingRope rope, Vector3 hand)
    {
        swing = rope;
        var local = hand - rope.WorldPivot;
        swingAngle = Mathf.Atan2(Vector3.Dot(local, rope.SwingDirection), Mathf.Max(0.01f, -local.y));
        // 飛び込んだ勢いを振り子の速さにする
        swingVelocity = Vector3.Dot(LastVelocity, rope.SwingDirection) * Mathf.Cos(swingAngle) / rope.length;
        ResetAirState();
    }

    void ReleaseSwing()
    {
        if (swing == null) return;
        var rope = swing;
        var tangent = rope.SwingDirection * Mathf.Cos(swingAngle) + Vector3.up * Mathf.Sin(swingAngle);
        var velocity = tangent * (swingVelocity * rope.length) + Vector3.up * rope.releaseBoost;
        swing = null;
        grabCooldownUntil = Time.time + 0.5f;
        Launch(velocity);
    }

    void UpdateSwing()
    {
        if (swing == null || !swing.isActiveAndEnabled) { swing = null; return; }
        var input = canMove ? inputMove : Vector2.zero;
        var wish = transform.forward * input.y + transform.right * input.x;
        float pump = Vector3.Dot(wish, swing.SwingDirection);
        float dt = Time.deltaTime;
        float accel = -(gravity / swing.length) * Mathf.Sin(swingAngle) + pump * swing.pumpAcceleration - swing.damping * swingVelocity;
        swingVelocity += accel * dt;
        swingAngle += swingVelocity * dt;
        float max = swing.maxAngle * Mathf.Deg2Rad;
        if (Mathf.Abs(swingAngle) > max)
        {
            swingAngle = Mathf.Sign(swingAngle) * max;
            swingVelocity = 0f;
        }
        var target = swing.HandAt(swingAngle) - Vector3.up * handHeight;
        var flags = characterController.Move(target - transform.position);
        // 振っている途中で何かにぶつかったら手を離す
        if ((flags & (CollisionFlags.Sides | CollisionFlags.Below)) != 0 && Vector3.Distance(transform.position, target) > 0.3f)
        {
            swing = null;
            grabCooldownUntil = Time.time + 0.5f;
        }
    }

    // ---- 大砲: 砲身に入って少し待つと、砲口から放物線を描いて飛び出す ----

    /// <summary>大砲に入る（<see cref="Cannon"/> の「使う」から呼ばれる）。</summary>
    public void EnterCannon(Cannon target)
    {
        if (target == null || cannon != null) return;
        cable = null;
        swing = null;
        cannon = target;
        cannonFireAt = Time.time + target.delay;
        ResetAirState();
    }

    void UpdateCannon()
    {
        if (cannon == null || !cannon.isActiveAndEnabled) { cannon = null; return; }
        // 砲身の中で待つ（当たり判定は砲身の外側だけなので、中に置いても押し出されない）
        SetPositionDirect(cannon.LoadPoint - Vector3.up * characterController.center.y);
        if (Time.time < cannonFireAt) return;
        var c = cannon;
        cannon = null;
        SetPositionDirect(c.MuzzlePoint - Vector3.up * characterController.center.y);
        Launch(c.LaunchVelocity, lockControl: true);
        grabCooldownUntil = Time.time + 0.3f;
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
