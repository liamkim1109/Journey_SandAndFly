using UnityEngine;
using UnityEngine.InputSystem;

namespace JourneyReverse
{
    /// <summary>
    /// 저니 스타일의 부드러운 3인칭 추적·회전 카메라 컨트롤러입니다.
    /// 우클릭 드래그 또는 Tab 키(커서 잠금 토글)로 자유롭게 시점을 회전할 수 있으며,
    /// 비행 중에는 시야각(FOV)이 자연스럽게 확장됩니다.
    /// </summary>
    public class JourneyCameraController : MonoBehaviour
    {
        [Header("추적 대상")]
        [SerializeField] private Transform target;
        [SerializeField] private JourneyFlightController flightController;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.55f, 0f);

        [Header("거리 및 회전 설정")]
        [SerializeField, Min(2f)] private float distance = 8.2f;
        [SerializeField, Min(0.5f)] private float minPitch = -15f;
        [SerializeField, Range(10f, 75f)] private float maxPitch = 58f;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float gamepadSensitivity = 120f;
        [SerializeField, Min(1f)] private float followSmoothSpeed = 9.5f;
        [SerializeField, Min(1f)] private float rotationSmoothSpeed = 12f;

        [Header("비행 시야각 및 충돌 보정")]
        [SerializeField] private float baseFov = 58f;
        [SerializeField] private float flightFov = 66f;
        [SerializeField] private float fovSmoothSpeed = 4.5f;
        [SerializeField] private float collisionRadius = 0.32f;
        [SerializeField] private LayerMask collisionMask = ~0;

        private UnityEngine.Camera _camera;
        private InputAction _lookAction;
        private InputAction _rightClickAction;
        private InputAction _toggleLockAction;
        private InputAction _unlockAction;

        private float _targetYaw;
        private float _targetPitch = 16f;
        private float _currentYaw;
        private float _currentPitch = 16f;
        private Vector3 _smoothedPivot;
        private bool _cursorLockedMode;

        /// <summary>자동 스크린샷 촬영 시 카메라 자동 추적을 잠시 중단합니다.</summary>
        public bool ExternalCameraOverride { get; set; }

        private void Awake()
        {
            _camera = GetComponent<UnityEngine.Camera>();
            SetupInputActions();
        }

        private void OnEnable()
        {
            _lookAction?.Enable();
            _rightClickAction?.Enable();
            _toggleLockAction?.Enable();
            _unlockAction?.Enable();
        }

        private void OnDisable()
        {
            _lookAction?.Disable();
            _rightClickAction?.Disable();
            _toggleLockAction?.Disable();
            _unlockAction?.Disable();
            SetCursorLock(false);
        }

        private void OnDestroy()
        {
            _lookAction?.Dispose();
            _rightClickAction?.Dispose();
            _toggleLockAction?.Dispose();
            _unlockAction?.Dispose();
        }

        private void Start()
        {
            if (target == null)
            {
                JourneyFlightController found = FindFirstObjectByType<JourneyFlightController>();
                if (found != null)
                {
                    target = found.transform;
                    flightController = found;
                }
            }
            else if (flightController == null)
            {
                flightController = target.GetComponent<JourneyFlightController>();
            }

            if (target != null)
            {
                _targetYaw = target.eulerAngles.y;
                _currentYaw = _targetYaw;
                _smoothedPivot = target.position + targetOffset;
            }
        }

        private void LateUpdate()
        {
            if (ExternalCameraOverride || target == null)
            {
                return;
            }

            HandleCursorLockToggle();
            HandleOrbitInput();
            UpdateCameraTransform();
            UpdateDynamicFov();
        }

        /// <summary>
        /// 에디터 씬 생성기에서 추적 대상과 비행 컨트롤러를 연결합니다.
        /// </summary>
        public void SetTarget(Transform targetTransform, JourneyFlightController controller)
        {
            target = targetTransform;
            flightController = controller;
        }

        private void SetupInputActions()
        {
            _lookAction = new InputAction("Look", InputActionType.Value);
            _lookAction.AddBinding("<Mouse>/delta");
            _lookAction.AddBinding("<Gamepad>/rightStick");

            _rightClickAction = new InputAction("RightClickOrbit", InputActionType.Button);
            _rightClickAction.AddBinding("<Mouse>/rightButton");

            _toggleLockAction = new InputAction("ToggleCursorLock", InputActionType.Button);
            _toggleLockAction.AddBinding("<Keyboard>/tab");

            _unlockAction = new InputAction("UnlockCursor", InputActionType.Button);
            _unlockAction.AddBinding("<Keyboard>/escape");
        }

        private void HandleCursorLockToggle()
        {
            if (_toggleLockAction != null && _toggleLockAction.WasPressedThisFrame())
            {
                SetCursorLock(!_cursorLockedMode);
            }

            if (_cursorLockedMode && _unlockAction != null && _unlockAction.WasPressedThisFrame())
            {
                SetCursorLock(false);
            }
        }

        private void SetCursorLock(bool locked)
        {
            _cursorLockedMode = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleOrbitInput()
        {
            bool mouseOrbitActive = _cursorLockedMode || (_rightClickAction != null && _rightClickAction.IsPressed());

            if (mouseOrbitActive && Mouse.current != null)
            {
                Vector2 mouseDelta = Mouse.current.delta.ReadValue();
                _targetYaw += mouseDelta.x * mouseSensitivity;
                _targetPitch = Mathf.Clamp(_targetPitch - mouseDelta.y * mouseSensitivity, minPitch, maxPitch);
            }

            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.rightStick.ReadValue();
                if (stick.sqrMagnitude > 0.02f)
                {
                    _targetYaw += stick.x * gamepadSensitivity * Time.deltaTime;
                    _targetPitch = Mathf.Clamp(_targetPitch - stick.y * gamepadSensitivity * Time.deltaTime, minPitch, maxPitch);
                }
            }
        }

        private void UpdateCameraTransform()
        {
            float dt = Time.deltaTime;
            float rotLerp = 1f - Mathf.Exp(-rotationSmoothSpeed * dt);
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, rotLerp);
            _currentPitch = Mathf.Lerp(_currentPitch, _targetPitch, rotLerp);

            Vector3 desiredPivot = target.position + targetOffset;
            _smoothedPivot = Vector3.Lerp(_smoothedPivot, desiredPivot, 1f - Mathf.Exp(-followSmoothSpeed * dt));

            Quaternion orbitRot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            Vector3 backDir = orbitRot * Vector3.back;
            float resolvedDistance = distance;

            if (Physics.SphereCast(
                    _smoothedPivot,
                    collisionRadius,
                    backDir,
                    out RaycastHit hit,
                    distance,
                    collisionMask,
                    QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target) && hit.transform != target)
                {
                    resolvedDistance = Mathf.Max(1.8f, hit.distance - 0.15f);
                }
            }

            transform.position = _smoothedPivot + backDir * resolvedDistance;
            transform.LookAt(_smoothedPivot);
        }

        private void UpdateDynamicFov()
        {
            if (_camera == null)
            {
                return;
            }

            bool isFlying = flightController != null && flightController.IsFlying;
            float targetFov = isFlying ? flightFov : baseFov;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, Time.deltaTime * fovSmoothSpeed);
        }
    }
}
