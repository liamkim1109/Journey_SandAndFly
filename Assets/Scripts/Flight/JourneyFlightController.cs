using UnityEngine;
using UnityEngine.InputSystem;

namespace JourneyReverse
{
    /// <summary>
    /// CharacterController 기반으로 플레이어의 지상 이동·점프 및
    /// ScarfEnergy와 연동된 공중 상승·활강 비행을 제어합니다.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(ScarfEnergy))]
    public class JourneyFlightController : MonoBehaviour
    {
        [Header("지상 이동 설정")]
        [SerializeField, Min(1f)] private float walkSpeed = 7.5f;
        [SerializeField, Min(1f)] private float slopeSlideBonusSpeed = 4.0f;
        [SerializeField, Min(1f)] private float groundAcceleration = 14f;
        [SerializeField, Min(1f)] private float rotationSmoothSpeed = 11f;

        [Header("점프 및 공중 비행 설정")]
        [SerializeField, Min(1f)] private float jumpForce = 7.8f;
        [SerializeField, Min(1f)] private float flightAscentAcceleration = 18.5f;
        [SerializeField, Min(1f)] private float maxAscentSpeed = 7.2f;
        [SerializeField, Min(1f)] private float glideMoveSpeed = 10.5f;
        [SerializeField, Min(0.5f)] private float airAcceleration = 6.5f;
        [SerializeField, Min(1f)] private float flightEnergyCostPerSecond = 26f;
        [SerializeField, Min(0f)] private float flightStartMinVerticalBoost = 2.6f;

        [Header("중력 및 착지 보정")]
        [SerializeField] private float gravity = -19.5f;
        [SerializeField] private float flightFallGravityScale = 0.35f;
        [SerializeField] private float maxFallSpeed = -18f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.14f;
        [SerializeField, Min(0f)] private float groundSnapVelocity = -2.2f;

        [Header("참조 (미지정 시 자동 탐색)")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform visualRoot = null;
        [SerializeField] private ScarfEnergy scarfEnergy;

        [Header("리셋 위치 (R 키)")]
        [SerializeField] private bool allowResetShortcut = true;

        private CharacterController _controller;
        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _resetAction;

        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _coyoteTimer;
        private float _airborneTimer;
        private bool _isJumpHeld;
        private bool _jumpPressedThisFrame;
        private bool _isFlying;
        private bool _captureOverrideActive;
        private Vector3 _captureOverrideVelocity;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private Vector3 _groundNormal = Vector3.up;

        /// <summary>현재 스카프 에너지를 소모하며 비행/활강 중인지 여부</summary>
        public bool IsFlying => _isFlying;

        /// <summary>현재 지면에 닿아 있는지 여부</summary>
        public bool IsGrounded => _controller != null && _controller.isGrounded;

        /// <summary>현재 월드 이동 속도 벡터</summary>
        public Vector3 CurrentVelocity => _horizontalVelocity + Vector3.up * _verticalVelocity;

        /// <summary>현재 수평 이동 속력</summary>
        public float HorizontalSpeed => _horizontalVelocity.magnitude;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (scarfEnergy == null)
            {
                scarfEnergy = GetComponent<ScarfEnergy>();
            }

            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;

            SetupInputActions();
        }

        private void OnEnable()
        {
            _moveAction?.Enable();
            _jumpAction?.Enable();
            _resetAction?.Enable();
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _jumpAction?.Disable();
            _resetAction?.Disable();
        }

        private void OnDestroy()
        {
            _moveAction?.Dispose();
            _jumpAction?.Dispose();
            _resetAction?.Dispose();
        }

        private void Start()
        {
            if (cameraTransform == null && UnityEngine.Camera.main != null)
            {
                cameraTransform = UnityEngine.Camera.main.transform;
            }
        }

        private void Update()
        {
            if (_captureOverrideActive)
            {
                _horizontalVelocity = new Vector3(_captureOverrideVelocity.x, 0f, _captureOverrideVelocity.z);
                _verticalVelocity = _captureOverrideVelocity.y;
                if (_horizontalVelocity.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(_horizontalVelocity.normalized, Vector3.up);
                }
                _controller.Move(_captureOverrideVelocity * Time.deltaTime);
                UpdateVisualTilt();
                return;
            }

            HandleResetInput();
            ReadInput();
            UpdateGroundState();
            UpdateMovementAndFlight();
            ApplyCharacterMotion();
            UpdateVisualTilt();
        }

        /// <summary>
        /// 자동 스크린샷 촬영 시 비행 자세와 이동을 일시 제어합니다.
        /// </summary>
        public void SetCaptureMotionOverride(bool enabled, bool flyingState, Vector3 velocity)
        {
            _captureOverrideActive = enabled;
            _isFlying = enabled && flyingState;
            _captureOverrideVelocity = velocity;
        }

        /// <summary>
        /// 스폰 위치를 갱신합니다. (에디터 씬 생성기나 체크포인트에서 호출 가능)
        /// </summary>
        public void SetSpawnPoint(Vector3 position, Quaternion rotation)
        {
            _spawnPosition = position;
            _spawnRotation = rotation;
        }

        private void SetupInputActions()
        {
            _moveAction = new InputAction("Move", InputActionType.Value);
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            _moveAction.AddBinding("<Gamepad>/leftStick");

            _jumpAction = new InputAction("Jump", InputActionType.Button);
            _jumpAction.AddBinding("<Keyboard>/space");
            _jumpAction.AddBinding("<Gamepad>/buttonSouth");

            _resetAction = new InputAction("Reset", InputActionType.Button);
            _resetAction.AddBinding("<Keyboard>/r");
        }

        private void HandleResetInput()
        {
            if (allowResetShortcut && _resetAction != null && _resetAction.WasPressedThisFrame())
            {
                TeleportToSpawn();
            }
        }

        private void TeleportToSpawn()
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            _controller.enabled = true;

            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _isFlying = false;
            scarfEnergy.RechargeEnergy(scarfEnergy.MaxEnergy);
        }

        private void ReadInput()
        {
            _isJumpHeld = _jumpAction != null && _jumpAction.IsPressed();
            _jumpPressedThisFrame = _jumpAction != null && _jumpAction.WasPressedThisFrame();
        }

        private void UpdateGroundState()
        {
            if (_controller.isGrounded)
            {
                _coyoteTimer = coyoteTime;
                _airborneTimer = 0f;
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = groundSnapVelocity;
                }
            }
            else
            {
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - Time.deltaTime);
                _airborneTimer += Time.deltaTime;
            }
        }

        private void UpdateMovementAndFlight()
        {
            float dt = Time.deltaTime;
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector3 moveDirection = ComputeCameraRelativeDirection(moveInput);

            // 1. 지상 점프 처리 (코요테 타임 포함)
            if (_jumpPressedThisFrame && _coyoteTimer > 0f)
            {
                _verticalVelocity = jumpForce;
                _coyoteTimer = 0f;
                _airborneTimer = 0.01f;
            }

            // 2. 공중에서 점프 키 유지 + ScarfEnergy 잔여 에너지 존재 시 상승 및 활강 비행
            bool canFlyNow = !_controller.isGrounded
                             && _isJumpHeld
                             && _airborneTimer > 0.08f
                             && scarfEnergy != null
                             && scarfEnergy.HasEnergy;

            if (canFlyNow)
            {
                float energyNeeded = flightEnergyCostPerSecond * dt;
                if (scarfEnergy.ConsumeEnergy(energyNeeded))
                {
                    if (!_isFlying && _verticalVelocity < flightStartMinVerticalBoost)
                    {
                        _verticalVelocity = Mathf.Lerp(_verticalVelocity, flightStartMinVerticalBoost, 0.55f);
                    }

                    _isFlying = true;
                    _verticalVelocity = Mathf.MoveTowards(
                        _verticalVelocity,
                        maxAscentSpeed,
                        flightAscentAcceleration * dt
                    );
                }
                else
                {
                    _isFlying = false;
                }
            }
            else
            {
                _isFlying = false;
            }

            // 3. 비행 종료 또는 에너지 소진 시 자연스러운 중력 하강
            if (!_controller.isGrounded && !_isFlying)
            {
                float gravityMultiplier = (_isJumpHeld && _verticalVelocity < 0f && scarfEnergy.HasEnergy)
                    ? flightFallGravityScale
                    : 1f;
                _verticalVelocity = Mathf.Max(maxFallSpeed, _verticalVelocity + gravity * gravityMultiplier * dt);
            }

            // 4. 수평 이동 및 전방 활강 속도 적용 (모래 경사면 하강 시 약간의 슬라이딩 가속)
            float targetSpeed = _isFlying ? glideMoveSpeed : walkSpeed;
            if (_controller.isGrounded && moveDirection.sqrMagnitude > 0.01f)
            {
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, _groundNormal).normalized;
                float downhillAlignment = Mathf.Max(0f, Vector3.Dot(moveDirection, downhill));
                float slopeSteepness = 1f - Mathf.Clamp01(Vector3.Dot(_groundNormal, Vector3.up));
                targetSpeed += slopeSlideBonusSpeed * downhillAlignment * Mathf.Clamp01(slopeSteepness * 4f);
            }

            Vector3 targetHorizontal = moveDirection * targetSpeed;
            float accel = _controller.isGrounded ? groundAcceleration : airAcceleration;
            _horizontalVelocity = Vector3.Lerp(_horizontalVelocity, targetHorizontal, 1f - Mathf.Exp(-accel * dt));

            // 5. 이동 방향으로 부드럽게 캐릭터 회전
            if (moveDirection.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDirection, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRot,
                    1f - Mathf.Exp(-rotationSmoothSpeed * dt)
                );
            }
        }

        private void ApplyCharacterMotion()
        {
            Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);

            // 안전장치: 협곡 아래로 너무 멀리 추락하면 자동 복귀
            if (transform.position.y < -35f)
            {
                TeleportToSpawn();
            }
        }

        private Vector3 ComputeCameraRelativeDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            Vector3 forward;
            Vector3 right;
            if (cameraTransform != null)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }
            else
            {
                forward = Vector3.forward;
                right = Vector3.right;
            }

            Vector3 dir = forward * input.y + right * input.x;
            return dir.sqrMagnitude > 1f ? dir.normalized : dir;
        }

        private void UpdateVisualTilt()
        {
            if (visualRoot == null)
            {
                return;
            }

            float speedFactor = Mathf.Clamp01(HorizontalSpeed / glideMoveSpeed);
            float targetPitch = _isFlying ? (18f * speedFactor + 6f) : (7f * speedFactor);
            float targetBob = _isFlying
                ? Mathf.Sin(Time.time * 5.2f) * 0.08f
                : (_controller.isGrounded && speedFactor > 0.1f ? Mathf.Abs(Mathf.Sin(Time.time * 9.5f)) * 0.06f : 0f);

            Quaternion desiredLocalRot = Quaternion.Euler(targetPitch, 0f, 0f);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, desiredLocalRot, Time.deltaTime * 8f);

            Vector3 localPos = visualRoot.localPosition;
            localPos.y = Mathf.Lerp(localPos.y, targetBob, Time.deltaTime * 10f);
            visualRoot.localPosition = localPos;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.35f)
            {
                _groundNormal = hit.normal;
            }
        }
    }
}
