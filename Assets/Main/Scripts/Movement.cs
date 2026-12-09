using UnityEngine;
using Game.Gameplay;

/// <summary>
/// Паркур-контроллер. Каждый кадр:
/// 1) CheckSurroundings — только проверки мира (земля, стена, вода);
/// 2) GetState — выбор стейта, при смене ExitState/EnterState;
/// 3) стейт читает Input и исполняет разрешённые намерения, остальные игнорирует;
/// 4) ApplyVelocity — гравитация и CharacterController.Move.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class Movement : MonoBehaviour
{
    /// <summary>Намерения игрока. Пишет InputPlayer, исполняют стейты.</summary>
    [System.NonSerialized] public MovementInput Input;

    /// <summary>Blocks controller motion and actions during rollback.</summary>
    public bool Frozen { get; internal set; }
    public event System.Action Dodged;
    public event System.Action<Vector3> DashStarted;

    public bool IsDashing => _dashRemaining > 0f;

    public MovementState State { get; private set; }
    public bool IsInAir => State is MovementState.Jumping or MovementState.Falling;
    public float WallSide { get; private set; }
    /// <summary>Нормаль стены, по которой бежим (смотрит от стены). Для камеры и эффектов.</summary>
    public Vector3 WallNormal => _wallHit.normal;
    public bool IsSliding => _sliding;
    public float HeightLoss => _standingHeight - _characterController.height;
    public float CapsuleTop => _characterController.center.y + _characterController.height * 0.5f;
    public float HorizontalSpeed => _horizontalVelocity.magnitude;
    public float DisplaySpeed => IsDashing ? Velocity.magnitude : _horizontalVelocity.magnitude;

    /// <summary>Множитель обычной гравитации (не стенрана). Меняют внешние компоненты, например ApexHang.</summary>
    public float GravityScale { get; set; } = 1f;

    /// <summary>Текущий потолок горизонтальной скорости: maxHorizontalSpeed или выше, пока гаснет перегон.</summary>
    public float SpeedCap => Mathf.Max(maxHorizontalSpeed, _overspeedCap);

    /// <summary>Текущая скорость (горизонталь + вертикаль), до гравитации этого кадра.</summary>
    public Vector3 Velocity => new(_horizontalVelocity.x, _verticalVelocity, _horizontalVelocity.z);

    #region Serialized info
    [Header("Regular data")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpHeight = 5f;
    [SerializeField] private float gravity = 21f;
    [SerializeField] private int _maxJumps = 1;
    [SerializeField] private bool autoBunnyHop = true;

    [Header("Jump assist")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.15f;

    [Header("Ground movement")]
    [SerializeField, Min(0f)] private float groundAcceleration = 14f;
    [SerializeField, Min(0f), Tooltip("За сколько секунд бег разгоняется от старта до полной скорости (moveSpeed). 0 — мгновенно, как раньше.")]
    private float groundSpeedUpTime = 0.6f;
    [SerializeField, Min(0f), Tooltip("С какой скорости бег начинается сразу, без разгона, ед./с.")]
    private float groundStartSpeed = 4f;
    [SerializeField, Min(0f)] private float groundFriction = 6f;
    [SerializeField, Min(0f)] private float stopSpeed = 2f;

    [Header("Water movement")]
    [SerializeField, Tooltip("Слои триггеров ускорения воды.")]
    private LayerMask _waterZoneMask;
    [SerializeField, Min(1f), Tooltip("Множитель целевой скорости внутри воды.")]
    private float _waterSpeedMultiplier = 1.8f;
    [SerializeField, Min(0f), Tooltip("Прибавка к горизонтальной скорости при прыжке с воды, ед./с.")]
    private float _waterJumpSpeedBoost = 2f;

    [Header("Air movement")]
    [SerializeField, Range(0f, 1f), Tooltip("Доля базовой скорости, доступная при разгоне в воздухе.")]
    private float _airSpeedMultiplier = 0.8f;
    [SerializeField, Min(0f)] private float airAcceleration = 14f;
    [SerializeField, Min(0f)] private float airTurnSpeed = 360f;
    [SerializeField, Min(0f)] private float airFriction = 0.2f;
    [SerializeField, Min(0.1f)] private float maxHorizontalSpeed = 24f;
    [SerializeField, Min(0f), Tooltip("Как быстро «перегон» сверх maxHorizontalSpeed (усиленный рикошет и т.п.) гаснет обратно к потолку, ед./с за секунду.")]
    private float overspeedDecay = 12f;

    [Header("Wall Run")]
    [SerializeField] private LayerMask wallRunMask;
    [SerializeField, Tooltip("Вход в стенран: длина лучей от центра капсулы до стены.")]
    private float wallCheckDistance = 0.8f;
    [SerializeField, Min(0f), Tooltip("Выход из стенрана: пока бежим, лучи длиннее — стена «теряется» только дальше этого. Больше входа = нет дёрганья.")]
    private float wallExitDistance = 1.3f;
    [SerializeField, Range(0f, 1f), Tooltip("Вход: насколько ввод должен быть направлен вдоль стены (0 — любой, 1 — строго вдоль).")]
    private float wallRunAlongEnter = 0.35f;
    [SerializeField, Range(0f, 1f), Tooltip("Выход: ниже этого стенран обрывается. Меньше входа — чтобы не мигало.")]
    private float wallRunAlongExit = 0.15f;
    [SerializeField, Min(0f), Tooltip("Касание стены боком капсулы считается найденной стеной столько секунд.")]
    private float wallContactMemory = 0.1f;
    [SerializeField] private float minWallRunSpeed = 3f;
    [SerializeField] private float wallRunSpeed = 7f;
    [SerializeField] private float wallRunGravity = 4f;
    [SerializeField] private float wallStickSpeed = 2f;
    [SerializeField, Range(0f, 80f), Tooltip("Насколько стена может нависать над игроком (наклон на нас), градусы от вертикали. Прилипание удерживает даже там, где гравитация сбросила бы.")]
    private float wallMaxOverhang = 45f;
    [SerializeField, Range(0f, 80f), Tooltip("Насколько стена может быть заваленной от игрока (наклон от нас), градусы от вертикали. Всё, что круче (90 - это значение) от горизонта, — стена, а не пол: Slope Limit контроллера урезается под него.")]
    private float wallMaxLean = 45f;
    [SerializeField, Range(0f, 1f), Tooltip("Где по высоте капсулы стоят верхний и нижний лучи поиска стены: 0 — все в центре, 1 — у макушки и у ног.")]
    private float wallCheckHeightSpread = 0.8f;
    [SerializeField, Min(0f), Tooltip("Сколько секунд стенран держится, если стена на миг пропала (край, щель, стык). Убирает дёрганье.")]
    private float wallLostGrace = 0.12f;
    [SerializeField, Min(0f), Tooltip("Если по факту продвигаемся вдоль стены медленнее этого (упёрлись в препятствие), стенран срывается, ед./с.")]
    private float wallStallSpeed = 2f;
    [SerializeField, Min(0f), Tooltip("Сколько секунд можно стоять на месте во время стенрана, прежде чем он сорвётся.")]
    private float wallStallTime = 0.1f;

    [Header("Wall Run Look Steering")]
    [SerializeField, Tooltip("Во время стенрана взгляд вверх плавно поднимает, вниз — опускает.")]
    private bool wallRunLookSteering = true;
    [SerializeField, Range(0f, 45f), Tooltip("Мёртвая зона наклона камеры, градусы: внутри неё стенран ведёт себя как обычно.")]
    private float wallRunLookDeadZone = 10f;
    [SerializeField, Range(5f, 89f), Tooltip("При каком наклоне камеры подъём/спуск максимальный, градусы.")]
    private float wallRunLookFullAngle = 45f;
    [SerializeField, Min(0f), Tooltip("Максимальная скорость подъёма по стене, ед./с.")]
    private float wallRunClimbSpeed = 4f;
    [SerializeField, Min(0f), Tooltip("Максимальная скорость спуска по стене, ед./с.")]
    private float wallRunDescendSpeed = 6f;
    [SerializeField, Min(0f), Tooltip("Как быстро вертикальная скорость догоняет нужную, ед./с².")]
    private float wallRunLookResponse = 14f;

    [Header("Wall Run Corners")]
    [SerializeField, Tooltip("Повороты на углах во время стенрана: во внутренний угол — всегда, за внешний — если смотрим в стену.")]
    private bool wallCornerTurn = true;
    [SerializeField, Range(10f, 80f), Tooltip("Насколько должна отличаться нормаль новой стены, чтобы это считалось углом, градусы. Плавные изгибы меньше — обычный бег.")]
    private float wallCornerMinAngle = 25f;
    [SerializeField, Range(-1f, 1f), Tooltip("Внешний угол: поворачиваем, если взгляд направлен в стену сильнее этого (скалярное взгляда и минус нормали). 0 — смотрим хоть чуть-чуть в стену — поворачиваем, от стены — спрыгиваем.")]
    private float wallCornerLook = 0f;
    [SerializeField, Min(0f), Tooltip("Сколько секунд после поворота стенран не обрывается из-за ввода, пока доворачиваем камеру.")]
    private float wallCornerGrace = 0.3f;
    [SerializeField, Min(0f), Tooltip("Насколько дальше кадра заглядываем вперёд в поисках угла, м.")]
    private float wallCornerLookAhead = 0.05f;

    [Header("Wall Jump")]
    [SerializeField, Min(0f), Tooltip("Скорость отскока от стены, ед./с.")]
    private float wallJumpSpeed = 13f;
    [SerializeField, Range(0f, 90f), Tooltip("Угол прыжка над горизонталью: 0 — строго от стены, 90 — строго вверх.")]
    private float wallJumpAngle = 50f;
    [SerializeField, Range(0f, 1f), Tooltip("Доля скорости вдоль стены, которая сохраняется после прыжка.")]
    private float wallJumpKeepMomentum = 1f;
    [SerializeField, Min(0f), Tooltip("Множитель силы в сторону от стены. Больше — дальше улетаем, чтобы перепрыгивать на стену напротив.")]
    private float wallJumpSideMultiplier = 1f;
    [SerializeField, Min(0f), Tooltip("Множитель силы вверх при прыжке от стены.")]
    private float wallJumpUpMultiplier = 1f;
    [SerializeField, Min(0f), Tooltip("Сколько секунд после прыжка нельзя снова зацепиться за стену.")]
    private float wallJumpLockTime = 0.25f;
    [SerializeField, Min(0f), Tooltip("Сколько секунд после прыжка от стены поворот в воздухе ослаблен, чтобы W не перекручивал инерцию от стены во «вперёд». Управление возвращается плавно.")]
    private float wallJumpAirControlLock = 0.4f;

    [Header("Sliding")]
    [SerializeField, Min(0.1f), Tooltip("Высота капсулы в подкате, м. Не меньше двух радиусов подката.")]
    private float slideHeight = 0.7f;
    [SerializeField, Min(0.05f), Tooltip("Радиус капсулы в подкате, м. Стоя радиус берётся из CharacterController.")]
    private float slideRadius = 0.3f;
    [SerializeField, Min(0f), Tooltip("Трение в подкате: доля скорости, теряемая за секунду. 0 — скользим вечно.")]
    private float slideGlideFriction = 0.08f;
    [SerializeField, Min(0f), Tooltip("Ниже этой скорости подкат кончается и игрок встаёт, ед./с.")]
    private float slideStopSpeed = 2.5f;
    [SerializeField, Min(0f), Tooltip("Разгон под горку: множитель гравитации вдоль склона.")]
    private float slideSlopeAcceleration = 1f;
    [SerializeField, Min(0f), Tooltip("Потолок скорости в подкате, ед./с. Может быть выше обычного максимума бега.")]
    private float slideMaxSpeed = 32f;
    [SerializeField, Min(0f), Tooltip("Минимальная скорость для подката с земли, ед./с.")]
    private float minSlideStartSpeed = 2f;
    #endregion

    #region Runtime data
    private const float WaterProbeRadius = 0.05f;

    private CharacterController _characterController;
    private float _standingHeight;
    private float _standingRadius;
    private float _standingStepOffset;
    private float _authoredSlopeLimit;
    private PlayerCamera _lookCamera;
    private Vector3 _standingCenter;
    private CapsuleCollider _bodyCollider;
    private float _bodyHeight;
    private float _bodyRadius;
    private Vector3 _bodyCenter;
    private readonly Collider[] _standOverlaps = new Collider[8];

    private Vector3 _horizontalVelocity;
    private float _verticalVelocity;

    private int _jumpsUsed;
    private float _coyoteTimer;
    private float _wallRunLockTimer;
    private float _overspeedCap;
    private float _airControlLock;
    private float _airControlLockDuration;

    private bool _sliding;

    // Результаты CheckSurroundings: стейты их только читают.
    private bool _grounded;
    private bool _inWater;
    private Vector3 _groundNormal = Vector3.up;
    private bool _canWallRun;
    private RaycastHit _wallHit;
    private float _wallLostTimer;
    private Vector3 _wallContactNormal;
    private Vector3 _wallContactPoint;
    private float _wallContactTime = float.NegativeInfinity;
    private Vector3 _wallDirection;
    private Vector3 _cornerDirection;
    private float _cornerGraceTimer;
    private float _wallStallTimer;
    private bool _wallStalled;
    private bool _floorContact;
    private bool _wallFootContact;
    private Vector3 _wishDirection;
    private float _wishSpeed;

    private Vector3 _dashDirection;
    private float _dashRemaining;
    private float _dashSpeed;
    private float _dashExitSpeed;
    private bool _dashInterrupted;

    // Прижим к стене, который WallRunState добавляет к скорости этого кадра.
    private Vector3 _wallAdhesion;
    #endregion

    #region Update
    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _standingHeight = _characterController.height;
        _standingRadius = _characterController.radius;
        _standingStepOffset = _characterController.stepOffset;
        _authoredSlopeLimit = _characterController.slopeLimit;
        ApplySlopeLimit();
        _lookCamera = GetComponentInChildren<PlayerCamera>();
        _standingCenter = _characterController.center;
        if (TryGetComponent(out _bodyCollider))
        {
            _bodyHeight = _bodyCollider.height;
            _bodyRadius = _bodyCollider.radius;
            _bodyCenter = _bodyCollider.center;
        }
        Input = new MovementInput(jumpBufferTime);
    }

    private void Update()
    {
        if (Frozen || Time.deltaTime <= 0f) return;
        if (IsDashing)
        {
            DashStep();
            Input.EndFrame(Time.deltaTime);
            return;
        }

        CheckSurroundings();

        MovementState state = GetState();
        if (state != State)
        {
            ExitState(State);
            State = state;
            EnterState(State);
        }

        _wallAdhesion = Vector3.zero;
        switch (State)
        {
            case MovementState.Idle:
            case MovementState.Walking:
                GroundState();
                break;
            case MovementState.Sliding:
                SlideState();
                break;
            case MovementState.WallRun:
                WallRunState();
                break;
            case MovementState.Jumping:
            case MovementState.Falling:
                AirState();
                break;
        }

        ApplyVelocity();
        Input.EndFrame(Time.deltaTime);
    }
    #endregion

    #region State machine
    private MovementState GetState()
    {
        if (_grounded)
        {
            if (IsSliding)
                return MovementState.Sliding;

            if (Input.Direction.sqrMagnitude > 0.001f)
                return MovementState.Walking;

            return MovementState.Idle;
        }

        if (_canWallRun)
            return MovementState.WallRun;

        if (_verticalVelocity > 0f)
            return MovementState.Jumping;

        return MovementState.Falling;
    }

    private void EnterState(MovementState state)
    {
        switch (state)
        {
            case MovementState.WallRun:
                // Входим на стену без сильного подъёма или падения.
                _verticalVelocity = Mathf.Clamp(_verticalVelocity, 0f, 1.2f);
                break;
        }
    }

    private void ExitState(MovementState state)
    {
        switch (state)
        {
            case MovementState.WallRun:
                WallSide = 0f;
                _wallStallTimer = 0f;
                break;
        }
    }

    /// <summary>Можно: прыжок, автобаннихоп, подкат (если есть скорость).</summary>
    private void GroundState()
    {
        _verticalVelocity = -2f;
        TryStand();

        if (Input.WantsJump || (autoBunnyHop && Input.JumpHeld))
        {
            if (DoJump()) return;
        }

        if (Input.WantsSlide && _horizontalVelocity.magnitude >= Mathf.Max(minSlideStartSpeed, slideStopSpeed))
        {
            Input.ConsumeSlide();
            StartSlide(fromGround: true);
            return;
        }

        Run();
    }

    /// <summary>Можно: прыжок. Подкат длится, пока зажата кнопка и есть скорость.</summary>
    private void SlideState()
    {
        _verticalVelocity = -2f;

        bool canHop = autoBunnyHop && Input.JumpHeld;
        if (Input.WantsJump || canHop)
        {
            if (DoJump()) return;
        }

        if (!Input.SlideHeld || _horizontalVelocity.magnitude < slideStopSpeed)
        {
            StopSlide();
            Run();
            return;
        }

        SlideOnGround();
    }

    /// <summary>Можно: прыжок от стены. Подкат игнорируется.</summary>
    private void WallRunState()
    {
        if (Input.WantsJump)
        {
            DoWallJump();
            return;
        }

        RunAlongWall();
    }

    /// <summary>Можно: прыжок в coyote time или дополнительный прыжок, подкат на приземление.</summary>
    private void AirState()
    {
        if (IsSliding && !Input.SlideHeld)
            StopSlide();
        else if (!IsSliding)
            TryStand();

        if (Input.WantsJump && DoJump())
            return;

        if (Input.WantsSlide && !IsSliding)
        {
            Input.ConsumeSlide();
            StartSlide(fromGround: false);
        }

        ApplyFriction(airFriction);
        SteerInAir(_wishDirection, _wishSpeed * _airSpeedMultiplier);
    }
    #endregion

    #region Checks
    /// <summary>Только проверки и таймеры, никаких действий игрока.</summary>
    private void CheckSurroundings()
    {
        // + vertical speed means that a jump is already in motion
        _grounded = _characterController.isGrounded && _verticalVelocity <= 0f && (_floorContact || !_wallFootContact);
        _inWater = IsInWaterZone();

        if (_grounded)
        {
            _jumpsUsed = 0;
            _coyoteTimer = coyoteTime;
        }
        else
        {
            _coyoteTimer = Mathf.Max(0f, _coyoteTimer - Time.deltaTime);
            // Сошли с края без прыжка: после coyote time наземный прыжок сгорает.
            if (_coyoteTimer <= 0f && _jumpsUsed == 0)
                _jumpsUsed = 1;
        }

        //Output based on the rotation of the player, clamp doesnt allow the diagonal be faster
        Vector3 input = Vector3.ClampMagnitude(Input.Direction, 1f);
        _wishDirection = transform.TransformDirection(input).normalized;
        _wishSpeed = moveSpeed * input.magnitude * (_inWater ? _waterSpeedMultiplier : 1f);

        CheckWall();
    }

    private void CheckWall()
    {
        _canWallRun = false;
        _wallRunLockTimer = Mathf.Max(0f, _wallRunLockTimer - Time.deltaTime);
        _airControlLock = Mathf.Max(0f, _airControlLock - Time.deltaTime);
        if (_grounded) _wallStalled = false;
        if (_grounded || _sliding || _wallRunLockTimer > 0f || _wallStalled)
        {
            _wallLostTimer = 0f;
            return;
        }

        bool running = State == MovementState.WallRun;
        _cornerGraceTimer = running ? Mathf.Max(0f, _cornerGraceTimer - Time.deltaTime) : 0f;
        if (running && wallCornerTurn && TryCorner())
        {
            _canWallRun = true;
            _wallLostTimer = wallLostGrace;
        }
        else if ((TryFindWall(running ? Mathf.Max(wallExitDistance, wallCheckDistance) : wallCheckDistance, out RaycastHit wall) ||
                  TryWallContact(out wall)) && (!running || AcceptWall(wall)))
        {
            _wallHit = wall;
            _canWallRun = CanRunAlong(_wallHit.normal, running, out _wallDirection);
            if (_canWallRun) _wallLostTimer = wallLostGrace;
        }
        else if (running && _wallLostTimer > 0f)
        {
            // Стена на миг пропала (бортик кончился на уровне центра, стык панелей) — бежим дальше по старой.
            _wallLostTimer -= Time.deltaTime;
            _canWallRun = CanRunAlong(_wallHit.normal, true, out _wallDirection);
        }

        if (_canWallRun) _wallDirection.Normalize();
    }

    /// <summary>Стена с такой нормалью годится для бега: вертикальная, ввод вдоль неё, хватает скорости.</summary>
    /// <param name="running">Уже бежим по стене — проверяем по порогу выхода, иначе по порогу входа.</param>
    private bool CanRunAlong(Vector3 wallNormal, bool running, out Vector3 direction)
    {
        direction = Vector3.zero;

        //Filtrating floor and other too rotated surfaces
        if (!IsRunnableWall(wallNormal))
            return false;

        Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal).normalized;
        if (running && _cornerGraceTimer > 0f)
        {
            direction = tangent * Mathf.Sign(Vector3.Dot(_cornerDirection, tangent));
            return _horizontalVelocity.magnitude >= minWallRunSpeed;
        }

        direction = tangent * Vector3.Dot(_wishDirection, tangent);

        //to check if we running along wall (|wish| = 1, so magnitude = доля ввода вдоль стены)
        float along = direction.magnitude;
        if (along < (running ? wallRunAlongExit : wallRunAlongEnter))
            return false;

        return _horizontalVelocity.magnitude >= minWallRunSpeed;
    }

    private bool AcceptWall(RaycastHit wall)
    {
        Vector3 current = _wallHit.normal;
        if (!wallCornerTurn || current == Vector3.zero || Vector3.Angle(Flat(current), Flat(wall.normal)) < wallCornerMinAngle)
            return true;

        float side = Vector3.Dot(Flat(wall.normal), _wallDirection);
        if (side < -0.3f) return TurnCorner(wall, false);
        if (side > 0.3f) return PassedEdge(wall) && LooksIntoWall() && TurnCorner(wall, true);
        return true;
    }

    private bool TryCorner()
    {
        Vector3 normal = Flat(_wallHit.normal);
        Vector3 direction = Flat(_wallDirection);
        if (normal == Vector3.zero || direction == Vector3.zero) return false;

        Vector3 center = transform.TransformPoint(_characterController.center);
        float radius = _characterController.radius;
        float ahead = radius + _horizontalVelocity.magnitude * Time.deltaTime * 2f + wallCornerLookAhead;

        if (CornerRay(center, direction, ahead + 0.2f, out RaycastHit inner) &&
            Vector3.Dot(Flat(inner.normal), direction) < -0.3f && IsCorner(inner.normal))
            return TurnCorner(inner, false);

        float toWall = Mathf.Max(0f, Vector3.Dot(center - _wallHit.point, normal));
        Vector3 probe = center + direction * ahead;
        float reach = toWall + radius + 0.15f;
        if (Physics.Raycast(probe, -normal, reach, wallRunMask, QueryTriggerInteraction.Ignore))
            return false;

        if (!CornerRay(probe - normal * reach, -direction, ahead + radius + 0.3f, out RaycastHit outer) ||
            Vector3.Dot(Flat(outer.normal), direction) <= 0.3f || !IsCorner(outer.normal) ||
            Vector3.Dot(center - outer.point, Flat(outer.normal)) < radius)
            return false;

        return LooksIntoWall() && TurnCorner(outer, true);
    }

    private bool CornerRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit) =>
        Physics.Raycast(origin, direction, out hit, distance, wallRunMask, QueryTriggerInteraction.Ignore) &&
        IsRunnableWall(hit.normal);

    private bool IsCorner(Vector3 normal) => Vector3.Angle(Flat(_wallHit.normal), Flat(normal)) >= wallCornerMinAngle;

    private bool PassedEdge(RaycastHit wall) =>
        Vector3.Dot(transform.TransformPoint(_characterController.center) - wall.point, Flat(wall.normal)) >= _characterController.radius;

    private bool LooksIntoWall() => Vector3.Dot(Flat(transform.forward), -Flat(_wallHit.normal)) > wallCornerLook;

    private bool TurnCorner(RaycastHit wall, bool outer)
    {
        Vector3 oldNormal = Flat(_wallHit.normal);
        Vector3 newNormal = Flat(wall.normal);
        Vector3 tangent = Vector3.Cross(Vector3.up, newNormal).normalized;
        Vector3 direction = tangent * (Vector3.Dot(tangent, oldNormal) >= 0f == !outer ? 1f : -1f);

        _wallHit = wall;
        _wallDirection = direction;
        _cornerDirection = direction;
        _cornerGraceTimer = wallCornerGrace;
        _horizontalVelocity = direction * Mathf.Max(wallRunSpeed, _horizontalVelocity.magnitude);
        return true;
    }

    private static Vector3 Flat(Vector3 vector)
    {
        vector.y = 0f;
        return vector.normalized;
    }

    private bool IsRunnableWall(Vector3 normal)
    {
        if (new Vector2(normal.x, normal.z).sqrMagnitude < 0.0001f) return false;
        if (_characterController && normal.y >= Mathf.Cos(_characterController.slopeLimit * Mathf.Deg2Rad)) return false;
        float tilt = Mathf.Asin(Mathf.Clamp(normal.y, -1f, 1f)) * Mathf.Rad2Deg;
        return tilt >= 0f ? tilt <= Mathf.Max(wallMaxLean, 11.5f) : -tilt <= Mathf.Max(wallMaxOverhang, 11.5f);
    }

    /// <summary>Капсула недавно упёрлась боком в вертикальную стену — тоже стена, даже если лучи промахнулись.</summary>
    private bool TryWallContact(out RaycastHit hit)
    {
        hit = default;
        if (Time.time - _wallContactTime > wallContactMemory)
            return false;

        hit.normal = _wallContactNormal;
        hit.point = _wallContactPoint;
        return true;
    }

    /// <summary>
    /// Игрок сейчас может (и хочет) побежать по этой стене. Рикошет спрашивает это перед отскоком:
    /// стенран в приоритете, когда ввод направлен вдоль стены.
    /// </summary>
    public bool CanWallRunOn(Vector3 wallNormal, int layer)
    {
        if (_grounded || _sliding || _wallRunLockTimer > 0f || _wallStalled || (wallRunMask.value & (1 << layer)) == 0)
            return false;

        return CanRunAlong(wallNormal, false, out _);
    }

    private bool IsInWaterZone()
    {
        Vector3 localFeet = _characterController.center
                            + Vector3.down * (_characterController.height * 0.5f - WaterProbeRadius);

        return Physics.CheckSphere(transform.TransformPoint(localFeet), WaterProbeRadius, _waterZoneMask,
            QueryTriggerInteraction.Collide);
    }

    // Направления поиска в локальных осях игрока: вбок и вбок-вперёд/назад, чтобы поворот камеры не терял стену.
    private static readonly Vector3[] WallProbeDirections =
    {
        new(1f, 0f, 0f), new(-1f, 0f, 0f),
        new(0.7071f, 0f, 0.7071f), new(-0.7071f, 0f, 0.7071f),
        new(0.7071f, 0f, -0.7071f), new(-0.7071f, 0f, -0.7071f),
    };

    /// <summary>
    /// Ищет вертикальную стену рядом: три высоты капсулы (ноги, центр, голова) × несколько направлений.
    /// Во время стенрана сначала луч прямо в текущую стену. Берётся ближайшее попадание.
    /// </summary>
    private bool TryFindWall(float distance, out RaycastHit hit)
    {
        hit = default;
        bool found = false;
        float best = float.MaxValue;

        Vector3 center = transform.TransformPoint(_characterController.center);
        float halfSpan = Mathf.Max(0f, _characterController.height * 0.5f - _characterController.radius) * wallCheckHeightSpread;
        Vector3 up = transform.up * halfSpan;

        for (int h = -1; h <= 1; h++)
        {
            Vector3 origin = center + up * h;

            // Сначала — в ту стену, по которой уже бежим: камера может смотреть куда угодно.
            if (State == MovementState.WallRun && _wallHit.normal != Vector3.zero)
                ProbeWall(origin, -_wallHit.normal, distance, ref hit, ref best, ref found);

            foreach (Vector3 local in WallProbeDirections)
                ProbeWall(origin, transform.TransformDirection(local), distance, ref hit, ref best, ref found);
        }

        return found;
    }

    private void ProbeWall(Vector3 origin, Vector3 direction, float distance, ref RaycastHit hit, ref float best, ref bool found)
    {
        if (!Physics.Raycast(origin, direction, out RaycastHit candidate, distance, wallRunMask,
                QueryTriggerInteraction.Ignore))
            return;

        // Только вертикальные стены: пол и потолок не считаем.
        if (!IsRunnableWall(candidate.normal) || candidate.distance >= best)
            return;

        best = candidate.distance;
        hit = candidate;
        found = true;
    }
    #endregion

    #region Actions
    /// <summary>Обычный прыжок. False — нельзя (кончились прыжки или потолок), намерение остаётся в буфере.</summary>
    private bool DoJump()
    {
        if (_jumpsUsed >= _maxJumps || !TryStand()) return false;

        if (_grounded && _inWater)
        {
            // Preserve momentum when running and use input when jumping from rest.
            Vector3 boostDirection = _horizontalVelocity == Vector3.zero
                ? Vector3.ProjectOnPlane(_wishDirection, Vector3.up).normalized
                : _horizontalVelocity.normalized;

            _horizontalVelocity += boostDirection * _waterJumpSpeedBoost;
        }

        _sliding = false;

        _verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravity);
        _jumpsUsed++;
        _coyoteTimer = 0f;
        Input.ConsumeJump();
        return true;
    }

    /// <summary>Отскок от стены: от неё и вверх под углом wallJumpAngle.</summary>
    private void DoWallJump()
    {
        Vector3 awayFromWall = Vector3.ProjectOnPlane(_wallHit.normal, Vector3.up).normalized;
        float angle = wallJumpAngle * Mathf.Deg2Rad;

        // Скорость вдоль стены сохраняем, чтобы прыжок не обрывал разгон.
        Vector3 alongWall = Vector3.ProjectOnPlane(_horizontalVelocity, awayFromWall) * wallJumpKeepMomentum;

        _horizontalVelocity = alongWall + awayFromWall * (Mathf.Cos(angle) * wallJumpSpeed * wallJumpSideMultiplier);
        _verticalVelocity = Mathf.Sin(angle) * wallJumpSpeed * wallJumpUpMultiplier;

        // Прыжок со стены заменяет наземный: дальше доступны только дополнительные прыжки.
        _jumpsUsed = Mathf.Max(_jumpsUsed, 1);
        LockWallRun(wallJumpLockTime);
        LockAirControl(wallJumpAirControlLock);
        _coyoteTimer = 0f;
        Input.ConsumeJump();
    }

    /// <summary>
    /// На время ослабляет поворот скорости в воздухе: сначала ввод почти не крутит инерцию, к концу — как обычно.
    /// Для прыжка от стены, рикошета, взрывов — чтобы полёт не гасился зажатым W.
    /// </summary>
    public void LockAirControl(float seconds)
    {
        if (seconds <= _airControlLock) return;
        _airControlLock = seconds;
        _airControlLockDuration = seconds;
    }

    /// <summary>Заменяет скорость снаружи: рикошет, дэш, взрыв. Горизонталь всё равно ограничена maxHorizontalSpeed.</summary>
    public void Dash(Vector3 direction, float distance, float speed, float exitSpeed)
    {
        if (Frozen || distance <= 0f || speed <= 0f || direction.sqrMagnitude < 0.0001f) return;
        _dashDirection = direction.normalized;
        _dashRemaining = distance;
        _dashSpeed = speed;
        _dashExitSpeed = exitSpeed;
        _dashInterrupted = false;
        SetDashVelocity(_dashDirection * speed);
        DashStarted?.Invoke(_dashDirection);
        Dodged?.Invoke();
    }

    public void ScaleDashSpeed(float multiplier)
    {
        if (IsDashing) _dashSpeed *= Mathf.Max(0f, multiplier);
    }

    public void CancelDash() => _dashRemaining = 0f;

    private void DashStep()
    {
        float step = Mathf.Min(_dashRemaining, _dashSpeed * Time.deltaTime);
        SetDashVelocity(_dashDirection * _dashSpeed);
        Vector3 before = transform.position;
        ResetContacts();
        _characterController.Move(_dashDirection * step);
        if (_dashInterrupted || !IsDashing) return;

        Vector3 delta = transform.position - before;
        float moved = delta.magnitude;
        if (Time.deltaTime > 0f) SetDashVelocity(delta / Time.deltaTime);
        _dashRemaining -= step;
        if (_dashRemaining > 0f && moved >= step * 0.25f && _dashSpeed > 0.01f) return;

        _dashRemaining = 0f;
        SetDashVelocity(_dashDirection * Mathf.Min(_dashExitSpeed, _dashSpeed));
    }

    private void SetDashVelocity(Vector3 velocity)
    {
        _horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        _verticalVelocity = velocity.y;
        _overspeedCap = Mathf.Max(_overspeedCap, _horizontalVelocity.magnitude);
    }

    public event System.Action ExplosionImpulseApplied;

    public bool AddExplosionImpulse(Vector3 impulse, float minimumUpwardSpeed = 0f, float speedLimit = float.PositiveInfinity)
    {
        if (Frozen || impulse.sqrMagnitude <= 0f) return false;
        if (IsDashing)
        {
            _dashRemaining = 0f;
            _dashInterrupted = true;
        }

        // Cancel downward momentum once. Positive velocity from earlier blasts is retained.
        _verticalVelocity = Mathf.Max(0f, _verticalVelocity);
        float cap = Mathf.Max(speedLimit, Velocity.magnitude);
        if (minimumUpwardSpeed > 0f && _characterController.isGrounded)
            impulse.y = Mathf.Max(impulse.y, minimumUpwardSpeed - _verticalVelocity);

        _horizontalVelocity += new Vector3(impulse.x, 0f, impulse.z);
        _verticalVelocity += impulse.y;
        if (Velocity.sqrMagnitude > cap * cap)
        {
            float scale = cap / Velocity.magnitude;
            _horizontalVelocity *= scale;
            _verticalVelocity *= scale;
        }
        _overspeedCap = Mathf.Max(_overspeedCap, _horizontalVelocity.magnitude);
        ExplosionImpulseApplied?.Invoke();
        return true;
    }

    public void SetVelocity(Vector3 velocity)
    {
        if (Frozen) return;
        if (IsDashing)
        {
            _dashRemaining = 0f;
            _dashInterrupted = true;
        }
        _horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        _verticalVelocity = velocity.y;
    }

    /// <summary>
    /// Как SetVelocity, но горизонталь может пробить maxHorizontalSpeed: потолок временно поднимается
    /// до этой скорости и плавно гаснет обратно (overspeedDecay). Для усиленных рикошетов, взрывов и т.п.
    /// </summary>
    public void SetVelocityOverspeed(Vector3 velocity)
    {
        if (Frozen) return;
        SetVelocity(velocity);
        _overspeedCap = Mathf.Max(_overspeedCap, _horizontalVelocity.magnitude);
    }

    /// <summary>На время запрещает зацепляться за стену (после отскока, рикошета).</summary>
    public void LockWallRun(float seconds)
    {
        _wallRunLockTimer = Mathf.Max(_wallRunLockTimer, seconds);
        _canWallRun = false;
    }

    private void StartSlide(bool fromGround)
    {
        _sliding = true;
        SetHeight(slideHeight);
        Dodged?.Invoke();
    }

    private void StopSlide()
    {
        _sliding = false;
        TryStand();
    }

    /// <summary>Launches a descending player while preserving horizontal momentum.</summary>
    internal bool TryBounce(float multiplier, float minSpeed, float maxSpeed, float horizontalMultiplier)
    {
        // A trigger and a solid contact can both report the same landing.
        if (Frozen || _verticalVelocity > 0f)
            return false;

        _verticalVelocity = Mathf.Clamp(-_verticalVelocity * multiplier, minSpeed, maxSpeed);
        _horizontalVelocity = Vector3.ClampMagnitude(_horizontalVelocity * horizontalMultiplier, SpeedCap);
        _coyoteTimer = 0f;
        _jumpsUsed = _maxJumps;
        _wallRunLockTimer = 0f;
        _sliding = false;
        Input.ConsumeJump();
        return true;
    }

    /// <summary>Moves the player to an authored spawn and clears transient movement state.</summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        bool controllerWasEnabled = _characterController.enabled;
        _characterController.enabled = false;
        _dashRemaining = 0f;
        transform.SetPositionAndRotation(position, rotation);
        SetHeight(_standingHeight);
        _characterController.enabled = controllerWasEnabled;
        Physics.SyncTransforms();

        _horizontalVelocity = Vector3.zero;
        _verticalVelocity = 0f;
        _overspeedCap = 0f;
        _airControlLock = 0f;
        _sliding = false;
        _canWallRun = false;
        _wallAdhesion = Vector3.zero;
        _jumpsUsed = 0;
        _coyoteTimer = 0f;
        _wallRunLockTimer = 0f;
        _wallStallTimer = 0f;
        _wallStalled = false;
        _groundNormal = Vector3.up;
        Input.Clear();
        WallSide = 0f;
        State = MovementState.Idle;
    }
    #endregion

    #region Motion
    private void Run()
    {
        float current = _horizontalVelocity.magnitude;
        ApplyFriction(groundFriction);

        // Пригнувшись (под потолком после подката) бежим вдвое медленнее.
        float speed = _characterController.height < _standingHeight ? _wishSpeed * 0.5f : _wishSpeed;
        float target = speed;
        if (groundSpeedUpTime > 0f)
            target = Mathf.Min(speed, Mathf.Max(current, groundStartSpeed) + moveSpeed / groundSpeedUpTime * Time.deltaTime);
        Accelerate(_wishDirection, target, speed);
    }

    private void SlideOnGround()
    {
        _horizontalVelocity *= Mathf.Max(0f, 1f - slideGlideFriction * Time.deltaTime);

        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down * gravity, _groundNormal);
        downhill.y = 0f;
        _horizontalVelocity += downhill * (slideSlopeAcceleration * Time.deltaTime);

        float speed = _horizontalVelocity.magnitude;
        if (speed > slideMaxSpeed) _horizontalVelocity *= slideMaxSpeed / speed;
        _overspeedCap = Mathf.Max(_overspeedCap, Mathf.Min(_horizontalVelocity.magnitude, slideMaxSpeed));
    }

    private void RunAlongWall()
    {
        WallSide = -Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, _wallDirection), _wallHit.normal));
        SteerWallRunByLook();

        //Keeping the speed along the wall
        _horizontalVelocity = _wallDirection * Mathf.Max(wallRunSpeed, _horizontalVelocity.magnitude);

        //Normal looks from the wall, minus — to the wall
        _wallAdhesion = -_wallHit.normal * wallStickSpeed;
    }

    private void SteerWallRunByLook()
    {
        if (!wallRunLookSteering || !_lookCamera) return;
        float up = -_lookCamera.Pitch;
        float amount = Mathf.InverseLerp(wallRunLookDeadZone, Mathf.Max(wallRunLookDeadZone + 1f, wallRunLookFullAngle), Mathf.Abs(up));
        if (amount <= 0f) return;

        amount = amount * amount * (3f - 2f * amount);
        float target = up > 0f ? wallRunClimbSpeed * amount : -wallRunDescendSpeed * amount;
        float steered = Mathf.MoveTowards(_verticalVelocity, target, wallRunLookResponse * Time.deltaTime) + wallRunGravity * Time.deltaTime;
        _verticalVelocity = Mathf.Lerp(_verticalVelocity, steered, amount);
    }

    private void ApplySlopeLimit()
    {
        if (!_characterController) return;
        float wallFloor = 90f - Mathf.Max(wallMaxLean, 11.5f) - 0.5f;
        _characterController.slopeLimit = Mathf.Clamp(Mathf.Min(_authoredSlopeLimit, wallFloor), 1f, 89f);
    }

    private void OnValidate()
    {
        if (Application.isPlaying && _characterController && _authoredSlopeLimit > 0f) ApplySlopeLimit();
    }

    private void ApplyVelocity()
    {
        //Limit ONLY the horizontal speed.
        // Перегон: потолок не выше текущей скорости (затормозил — потерял запас) и плавно опускается к обычному.
        if (_overspeedCap > maxHorizontalSpeed && State != MovementState.Sliding)
        {
            _overspeedCap = Mathf.Min(_overspeedCap, _horizontalVelocity.magnitude);
            _overspeedCap = Mathf.MoveTowards(_overspeedCap, maxHorizontalSpeed, overspeedDecay * Time.deltaTime);
        }
        _horizontalVelocity = Vector3.ClampMagnitude(_horizontalVelocity, SpeedCap);

        float currentGravity = State == MovementState.WallRun ? wallRunGravity : gravity * GravityScale;
        _verticalVelocity -= currentGravity * Time.deltaTime;

        Vector3 velocity = _horizontalVelocity;
        velocity.y = _verticalVelocity;
        if (State == MovementState.WallRun && _wallHit.normal != Vector3.zero)
            velocity -= _wallHit.normal * (Vector3.Dot(velocity, _wallHit.normal) + wallStickSpeed);
        else
            velocity += _wallAdhesion;

        // Прижимаем к склону во время подката, но не гасим прыжок из подката.
        if (State == MovementState.Sliding && _verticalVelocity <= 0f)
        {
            float slopeSpeed = -Vector3.Dot(_horizontalVelocity, _groundNormal) / _groundNormal.y;
            velocity.y = Mathf.Min(velocity.y, slopeSpeed - 2f);
        }
        _groundNormal = Vector3.up;

        Vector3 positionBefore = transform.position;
        ResetContacts();
        CollisionFlags collisions = _characterController.Move(velocity * Time.deltaTime);
        if (State == MovementState.WallRun) CheckWallStall(transform.position - positionBefore);

        if ((collisions & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            _verticalVelocity = 0f;
    }

    private void CheckWallStall(Vector3 moved)
    {
        if (Time.deltaTime <= 0f) return;
        Vector3 actual = new Vector3(moved.x, 0f, moved.z) / Time.deltaTime;
        if (Vector3.Dot(actual, _wallDirection) >= wallStallSpeed)
        {
            _wallStallTimer = 0f;
            return;
        }

        _wallStallTimer += Time.deltaTime;
        if (_wallStallTimer < wallStallTime) return;

        _wallStallTimer = 0f;
        _horizontalVelocity = actual;
        _wallStalled = true;
        _canWallRun = false;
    }

    private void ResetContacts()
    {
        _floorContact = false;
        _wallFootContact = false;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float minGroundY = Mathf.Cos(_characterController.slopeLimit * Mathf.Deg2Rad);

        if (hit.normal.y > 0.001f && hit.normal.y >= minGroundY) _floorContact = true;
        else if (hit.normal.y > 0.001f && IsRunnableWall(hit.normal) && (wallRunMask.value & (1 << hit.gameObject.layer)) != 0)
            _wallFootContact = true;

        // Боковое касание вертикальной стены (не ступенька) — запоминаем для стенрана.
        if (IsRunnableWall(hit.normal) && (wallRunMask.value & (1 << hit.gameObject.layer)) != 0 &&
            hit.point.y > _characterController.bounds.min.y + _characterController.stepOffset)
        {
            _wallContactNormal = hit.normal;
            _wallContactPoint = hit.point;
            _wallContactTime = Time.time;
        }

        if (hit.normal.y > 0.001f && hit.normal.y >= minGroundY)
        {
            _groundNormal = hit.normal;
            if (_verticalVelocity <= 0f && hit.collider.TryGetComponent(out Trampoline trampoline))
                trampoline.Bounce(this);
        }
    }

    private void ApplyFriction(float friction)
    {
        float speed = _horizontalVelocity.magnitude;
        float drop = Mathf.Max(speed, stopSpeed) * friction * Time.deltaTime;
        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, drop);
    }

    private void Accelerate(Vector3 direction, float wishSpeed, float accelerationBase = -1f)
    {
        float currentSpeed = Vector3.Dot(_horizontalVelocity, direction);
        float availableSpeed = wishSpeed - currentSpeed;
        if (availableSpeed <= 0f) return;

        float addedSpeed = groundAcceleration * (accelerationBase >= 0f ? accelerationBase : wishSpeed) * Time.deltaTime;
        _horizontalVelocity += direction * Mathf.Min(availableSpeed, addedSpeed);
    }

    /// <summary>0 сразу после LockAirControl → 1, когда блокировка закончилась. Квадрат — управление возвращается к концу.</summary>
    private float AirControlFactor()
    {
        if (_airControlLock <= 0f || _airControlLockDuration <= 0f) return 1f;
        float t = 1f - _airControlLock / _airControlLockDuration;
        return t * t;
    }

    private void SteerInAir(Vector3 direction, float wishSpeed)
    {
        //If no input is present we keep the same
        if (wishSpeed <= 0f) return;

        float speed = _horizontalVelocity.magnitude;

        //Acceleration towards desired speed, but if speed is bigger than wished one we keep the current
        float nextSpeed = Mathf.MoveTowards(speed, Mathf.Max(speed, wishSpeed), airAcceleration * Time.deltaTime);

        Vector3 heading = direction;

        if (speed > 0.001f)
        {
            //Angle between desired and current movement
            float angle = Vector3.SignedAngle(_horizontalVelocity, direction, Vector3.up);

            // Maximal turn in ONE frame (ослаблен сразу после прыжка от стены/рикошета)
            float maxTurn = airTurnSpeed * AirControlFactor() * Time.deltaTime;
            float turn = Mathf.Clamp(angle, -maxTurn, maxTurn);

            heading = Quaternion.AngleAxis(turn, Vector3.up) * (_horizontalVelocity / speed);
        }

        _horizontalVelocity = heading * nextSpeed;
    }
    #endregion

    #region Height
    private void SetHeight(float height)
    {
        height = Mathf.Min(height, _standingHeight);
        float radius = height < _standingHeight ? Mathf.Min(_standingRadius, slideRadius) : _standingRadius;
        height = Mathf.Max(height, radius * 2f);
        float drop = height - _standingHeight;

        _characterController.stepOffset = drop < 0f ? Mathf.Min(_standingStepOffset, height * 0.4f) : _standingStepOffset;
        _characterController.radius = radius;
        _characterController.height = height;
        _characterController.center = _standingCenter + Vector3.up * (drop * 0.5f);

        if (!_bodyCollider) return;
        float scale = _standingHeight > 0f ? height / _standingHeight : 1f;
        _bodyCollider.height = Mathf.Max(_bodyHeight * scale, radius * 2f);
        _bodyCollider.radius = drop < 0f ? Mathf.Min(_bodyRadius, radius) : _bodyRadius;
        _bodyCollider.center = _bodyCenter + Vector3.up * ((_bodyCollider.height - _bodyHeight) * 0.5f);
    }

    /// <summary>Встаёт в полный рост, если над головой свободно.</summary>
    private bool TryStand()
    {
        if (_characterController.height >= _standingHeight)
            return true;

        float radius = Mathf.Max(0.01f, _standingRadius - _characterController.skinWidth);
        float lift = Mathf.Clamp(_characterController.stepOffset, _characterController.skinWidth, 0.25f);
        Vector3 feet = transform.TransformPoint(_standingCenter) - transform.up * (_standingHeight * 0.5f);
        Vector3 bottom = feet + transform.up * (radius + lift);
        Vector3 top = feet + transform.up * Mathf.Max(radius + lift, _standingHeight - radius);

        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _standOverlaps, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!_standOverlaps[i].transform.IsChildOf(transform))
                return false;

        SetHeight(_standingHeight);
        return true;
    }
    #endregion
}

public enum MovementState
{
    Idle,
    Walking,
    Jumping,
    Falling,
    Sliding,
    WallRun
}
