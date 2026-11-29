using System;
using UnityEngine;
using System.Collections.Generic;
using Game.Gameplay;

[RequireComponent(typeof(CharacterController))]
public sealed class Movement : MonoBehaviour
{
    /// <summary>Blocks controller motion and actions during rollback.</summary>
    public bool Frozen { get; internal set; }

    //Debug 
    public MovementState State { get; private set; }
    public bool IsInAir =>
        State == MovementState.Jumping ||
        State == MovementState.Falling;
    public float WallSide { get; private set; }

    public float HeightLoss =>
        _standingHeight - _characterController.height;

    public float HorizontalSpeed => _horizontalVelocity.magnitude;
    
    private CharacterController _characterController;
    
    //Main direction 
    public Vector3 Direction {get; set;}
    private float _verticalVelocity;
    private Vector3 _horizontalVelocity;

    #region  Serialized info
    [Header("Regular data")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpHeight = 5f;
    [SerializeField] private float gravity = 21f;
    [SerializeField] private int _maxJumps = 1;
    private int _jumpsUsed = 0;
    [SerializeField] private bool autoBunnyHop = true;

    public bool JumpHeld { get; set; }

    [Header("Jump assist")] 
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.15f;
    private float _coyoteTimer;
    private float _jumpBufferTimer;
    
    [Header("Ground movement")]
    [SerializeField, Min(0f)] private float groundAcceleration = 14f;
    [SerializeField, Min(0f)] private float groundFriction = 6f;
    [SerializeField, Min(0f)] private float stopSpeed = 2f;
    [Header("Water movement")]
    [SerializeField, Tooltip("Слои триггеров ускорения воды.")]
    private LayerMask _waterZoneMask;

    [SerializeField, Min(1f), Tooltip("Множитель целевой скорости внутри воды.")]
    private float _waterSpeedMultiplier = 1.8f;

    [SerializeField, Range(0f, 1f), Tooltip("Доля базовой скорости, доступная при разгоне в воздухе.")]
    private float _airSpeedMultiplier = 0.8f;

    [SerializeField, Min(0f), Tooltip("Прибавка к горизонтальной скорости при прыжке с воды, ед./с.")]
    private float _waterJumpSpeedBoost = 2f;

    private const float WaterProbeRadius = 0.05f;
    
    [Header("Air movement")]
    [SerializeField, Min(0f)] private float airAcceleration = 14f;
    [SerializeField, Min(0f)] private float airTurnSpeed = 360f;
    [SerializeField, Min(0f)] private float airFriction = 0.2f;
    
    [SerializeField, Min(0.1f)] private float maxHorizontalSpeed = 24f;

    [Header("Wall Run")] 
    [SerializeField] private LayerMask wallRunMask;
    [SerializeField] private float wallCheckDistance = 0.8f;
    [SerializeField] private float minWallRunSpeed = 3f;
    [SerializeField] private float wallRunSpeed = 7f;
    [SerializeField] private float wallRunGravity = 4f;
    [SerializeField] private float wallStickSpeed = 2f;
    private bool _isWallRunning = false;
    
    [Header("Sliding")] 
    [SerializeField, Min(0.1f)] private float slideSpeed = 9.5f;
    [SerializeField, Min(0.1f)] private float slideHeight = 0.95f;
    [SerializeField, Min(0f)] private float slideFriction = 0.7f;
    [SerializeField, Min(0.01f)] private float slideDuration = 0.8f;
    public bool SlideHeld { get; set; }

    private bool _slideRequested;
    private bool _landingSlide;
    private float _slideRemaining;

    private float _standingHeight;
    private Vector3 _standingCenter;
    private Vector3 _groundNormal = Vector3.up;

    public bool IsSliding => _slideRemaining > 0f;
    private bool IsInWaterZone()
    {
        Vector3 localFeet = _characterController.center
                            + Vector3.down * (_characterController.height * 0.5f - WaterProbeRadius);

        return Physics.CheckSphere(
            transform.TransformPoint(localFeet),
            WaterProbeRadius,
            _waterZoneMask,
            QueryTriggerInteraction.Collide);
    }
    #endregion

    #region  Runtime
    void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _standingHeight = _characterController.height;
        _standingCenter = _characterController.center;
    }

    void Update()
    {
        Move();
    }

    /// <summary>Moves the player to an authored spawn and clears transient movement state.</summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        bool controllerWasEnabled = _characterController.enabled;
        _characterController.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        SetHeight(_standingHeight);
        _characterController.enabled = controllerWasEnabled;
        Physics.SyncTransforms();

        _horizontalVelocity = Vector3.zero;
        _verticalVelocity = 0f;
        _slideRemaining = 0f;
        _landingSlide = false;
        _slideRequested = false;
        _isWallRunning = false;
        _jumpsUsed = 0;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _groundNormal = Vector3.up;
        JumpHeld = false;
        SlideHeld = false;
        WallSide = 0f;
        State = MovementState.Idle;
    }

    private void UpdateState()
    {
        if (_characterController.isGrounded && _verticalVelocity <= 0f)
        {
            State = Direction.sqrMagnitude > 0.001f ? MovementState.Walking : MovementState.Idle;
        }
        else
        {
            if (_isWallRunning)
            {
                State = MovementState.WallRun;
                return;
            }
            State = _verticalVelocity > 0f ? MovementState.Jumping : MovementState.Falling;
        }
    }
    
    public void Move()
    {
        if (Frozen) return;
        // + vertical speed means that jump() is already set in motion 
        bool grounded = _characterController.isGrounded && _verticalVelocity <= 0f;

        
        if (_slideRequested)
        {
            bool canSlide = grounded ? _horizontalVelocity.sqrMagnitude >= 4f : !_landingSlide;
            
            if(canSlide) StartSlider(grounded);
        }

        _slideRequested = false;

        if (!_landingSlide && (!grounded || !SlideHeld))
            _slideRemaining = 0f;

        if (_slideRemaining <= 0f)
        {
            _landingSlide = false;
            TryStand();
            
        }

        if (grounded)
        {
            _verticalVelocity = -2f;
            _jumpsUsed = 0;
            _coyoteTimer = coyoteTime;

            bool bufferedPress = _jumpBufferTimer > 0f;
            bool autoHop = grounded && autoBunnyHop && JumpHeld && !_landingSlide;
            bool canJumpFromGround = grounded || _coyoteTimer > 0f;

            if ((bufferedPress || autoHop) && canJumpFromGround && PerformJump(grounded))
                grounded = false;
            
            if(!grounded)
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - Time.deltaTime);
            _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - Time.deltaTime);

            //if (autoBunnyHop && JumpHeld && !_landingSlide && _maxJumps > 0 && TryStand())
            //{
            //    _slideRemaining = 0f;
            //    _landingSlide = false; 
            //    
            //    Jump();
            //    grounded = false;
            //}
        }
        
        bool wasWallRunning = _isWallRunning;
        _isWallRunning = false;
        WallSide = 0f;
        //Running on walls isnt a part of horizontal movement
        Vector3 wallAdhesion = Vector3.zero;
        
        
        //Output based on the rotation of the player, clamp doesnt allow the diagonal be faster
        Vector3 input = Vector3.ClampMagnitude(Direction, 1f);
        Vector3 worldDirection = transform.TransformDirection(input);
        
        //Separetly get the direction and desired speed
        Vector3 wishDirection = worldDirection.normalized;
        float wishSpeed = moveSpeed * input.magnitude;

        if (IsInWaterZone())
            wishSpeed *= _waterSpeedMultiplier;

        Vector3 supportNormal = _groundNormal;
        
        //We check it the character is grounded 
        if (grounded)
        {
            if (IsSliding)
            {
                _slideRemaining -= Time.deltaTime;
                
                ApplyFriction(slideFriction);
                
                //For slopes to accelerate
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down * gravity, supportNormal);

                downhill.y = 0f;
                _horizontalVelocity += downhill * Time.deltaTime;
            }
            else
            {
                //We apply both of them when we grounded
                ApplyFriction(groundFriction);
                
                float groundWishSpeed = _characterController.height < _standingHeight ? wishSpeed * 0.5f : wishSpeed;
                
                Accelerate(wishDirection, groundWishSpeed);   
            }
        }
        else
        {
            if (TryFindWall(out RaycastHit hit))
            {
                //Filtrating florr and other too rotated surfaces
                bool verticalWall = Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) < 0.2f;

                Vector3 wallDirection = Vector3.ProjectOnPlane(wishDirection, hit.normal);
                
                wallDirection.y = 0f;

                float speed = _horizontalVelocity.magnitude;
                
                //to check if we running along wall
                bool movingAlongWall = wallDirection.sqrMagnitude > 0.1f;

                if (verticalWall && movingAlongWall && speed >= minWallRunSpeed)
                {
                    _isWallRunning = true;
                    
                    if (!wasWallRunning)
                    {
                        _verticalVelocity = Mathf.Clamp(
                            _verticalVelocity, 0f, 1.2f
                        );
                    }
                    wallDirection.Normalize();
                    WallSide = -Mathf.Sign(
                        Vector3.Dot(
                            Vector3.Cross(Vector3.up, wallDirection),
                            hit.normal
                        )
                    );
                    //Keeping the speed along the wall;
                    _horizontalVelocity = wallDirection * Mathf.Max(wallRunSpeed, speed);
                    
                    //Nomral looks from the wall , - to the wall
                    wallAdhesion = -hit.normal * wallStickSpeed;
                }
            }
            
            //Apply air conditions if not running on walls
            if (!_isWallRunning)
            {
                ApplyFriction(airFriction);
                SteerInAir(wishDirection, wishSpeed * _airSpeedMultiplier);
            }
        }
        
        //Limit ONLY the horizontal speed.
        _horizontalVelocity = Vector3.ClampMagnitude(_horizontalVelocity, maxHorizontalSpeed);
        
        
        
        //we calculate the gravity on the Y 
        //_verticalVelocity -= gravity * Time.deltaTime;
        float currentGravity = _isWallRunning ? wallRunGravity : gravity;
        _verticalVelocity -= currentGravity * Time.deltaTime;
        
        
        //In the version without vertical velocity, the gravity didnt work hence so we give the calculated Y velocity
        //With gravity so the Player can ACTUALLY fall
        Vector3 velocity = _horizontalVelocity;
        velocity.y = _verticalVelocity;
        velocity += wallAdhesion;
        
        if (grounded && IsSliding)
        {
            float slopeSpeed =
                -Vector3.Dot(_horizontalVelocity, supportNormal) /
                supportNormal.y;

            velocity.y = Mathf.Min(velocity.y, slopeSpeed - 2f);
        }
        _groundNormal = Vector3.up;

        // And now we give the combined velocity to move
        CollisionFlags collisions = _characterController.Move(velocity * Time.deltaTime);

        if ((collisions & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            _verticalVelocity = 0f;

        UpdateState();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_characterController.isGrounded && _verticalVelocity <0f) _jumpsUsed = 0;
    }
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float minGroundY = Mathf.Cos(
            _characterController.slopeLimit * Mathf.Deg2Rad
        );

        if (hit.normal.y > 0.001f && hit.normal.y >= minGroundY)
        {
            _groundNormal = hit.normal;
            if (_verticalVelocity <= 0f && hit.collider.TryGetComponent(out Trampoline trampoline))
                trampoline.Bounce(this);
        }
    }

    /// <summary>Launches a descending player while preserving horizontal momentum.</summary>
    internal void TryBounce(float multiplier, float minSpeed, float maxSpeed, float horizontalMultiplier)
    {
        // A trigger and a solid contact can both report the same landing.
        if (Frozen || _verticalVelocity > 0f)
            return;

        _verticalVelocity = Mathf.Clamp(-_verticalVelocity * multiplier, minSpeed, maxSpeed);
        _horizontalVelocity = Vector3.ClampMagnitude(
            _horizontalVelocity * horizontalMultiplier, maxHorizontalSpeed);
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _jumpsUsed = _maxJumps;
        _slideRemaining = 0f;
        _landingSlide = false;
    }
    #endregion

    #region Main movement methods
    public void Jump()
    {
        if (!Frozen) _jumpBufferTimer = Mathf.Max(jumpBufferTime, Time.deltaTime);

        
    }

    private bool PerformJump(bool grounded)
    {
        if (_jumpsUsed >= _maxJumps || !TryStand()) return false;
        
        bool jumpingFromGround = _characterController.isGrounded && _verticalVelocity <= 0f;

        if (jumpingFromGround && IsInWaterZone())
        {
            // Preserve momentum when running and use input when jumping from rest.
            Vector3 boostDirection = _horizontalVelocity == Vector3.zero
                ? Vector3.ProjectOnPlane(transform.TransformDirection(Direction), Vector3.up).normalized
                : _horizontalVelocity.normalized;

            _horizontalVelocity += boostDirection * _waterJumpSpeedBoost;
        }

        _slideRemaining = 0f;
        _landingSlide = false;
        
        _verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravity);
        _jumpsUsed++;

        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        return true;
    }

    private void ApplyFriction(float friction)
    {
        float speed = _horizontalVelocity.magnitude;

        float drop = Mathf.Max(speed, stopSpeed) * friction * Time.deltaTime;

        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, drop);
    }

    private void Accelerate(Vector3 direction, float wishSpeed)
    {
        float currentSpeed = Vector3.Dot(_horizontalVelocity, direction);

        float availableSpeed = wishSpeed - currentSpeed;

        if (availableSpeed <= 0f) return;
        
        float addedSpeed = groundAcceleration * wishSpeed * Time.deltaTime;
        
        _horizontalVelocity += direction * Mathf.Min(availableSpeed, addedSpeed);
    }
    
    private void SteerInAir(Vector3 direction, float wishSpeed)
    {
        //If no input is present we keep the same
        if (wishSpeed <= 0f) return;
        
        float speed = _horizontalVelocity.magnitude;
        
        //Acceleration towards desired speed, but if speed is bigger than wished one we keep the current(which means speed)
        float nextSpeed = Mathf.MoveTowards(speed, Mathf.Max(speed, wishSpeed), airAcceleration * Time.deltaTime);

        Vector3 heading = direction;

        if (speed > 0.001f)
        {
            //Angle beetween desired and current movement
            float angle = Vector3.SignedAngle(_horizontalVelocity, direction , Vector3.up);
            
            // Maximal turn in ONE frame
            float maxTurn = airTurnSpeed * Time.deltaTime;
            
            float turn = Mathf.Clamp(angle, -maxTurn, maxTurn);

            heading = Quaternion.AngleAxis(turn, Vector3.up) * (_horizontalVelocity / speed);
        }

        _horizontalVelocity = heading * nextSpeed;
    }

    private bool TryFindWall(out RaycastHit hit)
    {
        Vector3 origin = transform.TransformPoint(_characterController.center);

        return Physics.Raycast(
            origin,
            transform.right,
            out hit,
            wallCheckDistance,
            wallRunMask,
        QueryTriggerInteraction.Ignore
            )
            ||
        Physics.Raycast(
            origin,
            -transform.right,
            out hit,
            wallCheckDistance,
            wallRunMask,
            QueryTriggerInteraction.Ignore);

    }
    #endregion
    
    #region Slider
    public void RequestSlide()
    {
        if (!Frozen) _slideRequested = true;
    }

    private void StartSlider(bool grounded)
    {
        _slideRemaining = slideDuration;
        _landingSlide = !grounded;
        
        SetHeight(Mathf.Clamp(
            slideHeight,
            _characterController.radius * 2f,
            _standingHeight));

            if (grounded)
            {
                _horizontalVelocity = 
                    _horizontalVelocity.normalized * Mathf.Max(_horizontalVelocity.magnitude,slideSpeed);
            }
    }

    private void SetHeight(float height)
    {
        _characterController.height = height;
        
        _characterController.center = _standingCenter + Vector3.up * ((height - _standingHeight) * 0.5f);
    }

    private bool TryStand()
    {
        if(_characterController.height >= _standingHeight)
            return true;
        
        float raise = _standingHeight - _characterController.height;
        
        float radius = _characterController.radius - _characterController.skinWidth;
        
        Vector3 top = transform.TransformPoint(_characterController.center) + 
                      Vector3.up * (
                          _characterController.height * 0.5f - _characterController.radius);

        if (Physics.SphereCast(top, radius, Vector3.up, out _, raise, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        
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
