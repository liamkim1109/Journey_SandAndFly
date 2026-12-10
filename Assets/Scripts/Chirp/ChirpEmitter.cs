using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JourneyReverse
{
    /// <summary>
    /// 울음소리(Chirp) 키 입력 유지 시간(chargeTime)에 따라 파동 반경(radius)과 강도(power)를 보간하고,
    /// 키를 떼는 시점에 구형 파동 이펙트 재생 및 Physics.OverlapSphere 범위 탐색을 수행하여
    /// IChirpInteractable 구현체에 공명 이벤트를 전달합니다.
    /// </summary>
    public class ChirpEmitter : MonoBehaviour
    {
        [Header("울음소리 차징 및 파동 반경 설정")]
        [SerializeField, Min(0.2f)] private float maxChargeTime = 1.25f;
        [SerializeField, Min(1f)] private float minChirpRadius = 5.5f;
        [SerializeField, Min(2f)] private float maxChirpRadius = 18.0f;
        [SerializeField, Range(0.05f, 0.5f)] private float minPowerFloor = 0.25f;
        [SerializeField, Min(0.05f)] private float chirpCooldown = 0.35f;

        [Header("탐색 레이어 및 발신 기준점")]
        [SerializeField] private LayerMask interactableLayers = ~0;
        [SerializeField] private Transform emitOrigin;

        [Header("시각 효과 및 오디오")]
        [SerializeField] private ChirpWaveEffect waveEffectPrefab;
        [SerializeField] private Transform chargeAuraVisual;
        [SerializeField] private AudioSource audioSource;

        private InputAction _chirpAction;
        private readonly HashSet<IChirpInteractable> _notifiedSet = new HashSet<IChirpInteractable>();

        private float chargeTime;
        private bool _isCharging;
        private float _cooldownTimer;
        private Vector3 _auraBaseScale = Vector3.one;

        /// <summary>현재 울음소리 키를 눌러 차징 중인지 여부</summary>
        public bool IsCharging => _isCharging;

        /// <summary>현재 차징 비율 (0.0 ~ 1.0)</summary>
        public float ChargeRatio => maxChargeTime > 0f ? Mathf.Clamp01(chargeTime / maxChargeTime) : 0f;

        /// <summary>현재 차징 상태로 발신했을 때 예상되는 파동 반경</summary>
        public float PreviewRadius => Mathf.Lerp(minChirpRadius, maxChirpRadius, ChargeRatio);

        /// <summary>파동이 실제 발신되었을 때 발행 (radius, power, hitCount)</summary>
        public event Action<float, float, int> OnChirpEmitted;

        private void Awake()
        {
            if (emitOrigin == null)
            {
                emitOrigin = transform;
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0.25f;
                }
            }

            if (chargeAuraVisual != null)
            {
                _auraBaseScale = chargeAuraVisual.localScale;
                chargeAuraVisual.gameObject.SetActive(false);
            }

            SetupInputAction();
        }

        private void OnEnable()
        {
            _chirpAction?.Enable();
        }

        private void OnDisable()
        {
            _chirpAction?.Disable();
            ResetChargingState();
        }

        private void OnDestroy()
        {
            _chirpAction?.Dispose();
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
            }

            if (_chirpAction == null)
            {
                return;
            }

            // 1. 키 누름 시작 -> 차징 개시
            if (_chirpAction.WasPressedThisFrame() && _cooldownTimer <= 0f)
            {
                _isCharging = true;
                chargeTime = 0f;
                if (chargeAuraVisual != null)
                {
                    chargeAuraVisual.gameObject.SetActive(true);
                }
            }

            // 2. 키 유지 중 -> chargeTime 누적 및 차징 오라 시각화
            if (_isCharging && _chirpAction.IsPressed())
            {
                chargeTime = Mathf.Min(maxChargeTime, chargeTime + Time.deltaTime);
                UpdateChargeAura();
            }

            // 3. 키를 떼는 시점 -> 파동 발신 및 Physics.OverlapSphere 탐색
            if (_isCharging && _chirpAction.WasReleasedThisFrame())
            {
                EmitChirpWave();
                ResetChargingState();
            }
        }

        /// <summary>
        /// 에디터 자동 캡처나 연출 스크립트에서 지정 차징 비율(0~1)로 울음소리 파동을 즉시 발신합니다.
        /// </summary>
        public void TriggerProgrammaticChirp(float normalizedCharge)
        {
            chargeTime = maxChargeTime * Mathf.Clamp01(normalizedCharge);
            _cooldownTimer = 0f;
            EmitChirpWave();
            ResetChargingState();
        }

        /// <summary>
        /// 에디터 씬 생성기에서 이펙트 프리팹과 오라 비주얼을 연결합니다.
        /// </summary>
        public void ConfigureVisuals(Transform origin, ChirpWaveEffect prefab, Transform aura)
        {
            emitOrigin = origin != null ? origin : transform;
            waveEffectPrefab = prefab;
            chargeAuraVisual = aura;
            if (chargeAuraVisual != null)
            {
                _auraBaseScale = chargeAuraVisual.localScale;
                chargeAuraVisual.gameObject.SetActive(false);
            }
        }

        private void SetupInputAction()
        {
            _chirpAction = new InputAction("Chirp", InputActionType.Button);
            _chirpAction.AddBinding("<Keyboard>/e");
            _chirpAction.AddBinding("<Keyboard>/f");
            _chirpAction.AddBinding("<Mouse>/leftButton");
            _chirpAction.AddBinding("<Gamepad>/buttonWest");
            _chirpAction.AddBinding("<Gamepad>/buttonNorth");
        }

        private void EmitChirpWave()
        {
            float normalizedCharge = maxChargeTime > 0f ? Mathf.Clamp01(chargeTime / maxChargeTime) : 0f;
            float radius = Mathf.Lerp(minChirpRadius, maxChirpRadius, normalizedCharge);
            float power = Mathf.Lerp(minPowerFloor, 1f, normalizedCharge);
            Vector3 origin = emitOrigin != null ? emitOrigin.position : transform.position;

            // 1. 시각적 구형 파동 이펙트 재생
            SpawnWaveEffect(origin, radius, power);

            // 2. 차징 강도에 비례한 공명 사운드 재생
            PlayChirpSound(power);

            // 3. Physics.OverlapSphere로 반경 내 공명 가능 오브젝트 탐색 (중복 호출 방지)
            Collider[] hitColliders = Physics.OverlapSphere(
                origin,
                radius,
                interactableLayers,
                QueryTriggerInteraction.Collide
            );

            _notifiedSet.Clear();
            for (int i = 0; i < hitColliders.Length; i++)
            {
                Collider col = hitColliders[i];
                if (col == null)
                {
                    continue;
                }

                IChirpInteractable interactable = col.GetComponentInParent<IChirpInteractable>();
                if (interactable != null && _notifiedSet.Add(interactable))
                {
                    interactable.OnChirpReceived(power);
                }
            }

            _cooldownTimer = chirpCooldown;
            OnChirpEmitted?.Invoke(radius, power, _notifiedSet.Count);
        }

        private void SpawnWaveEffect(Vector3 origin, float radius, float power)
        {
            ChirpWaveEffect instance;
            if (waveEffectPrefab != null)
            {
                instance = Instantiate(waveEffectPrefab, origin, Quaternion.identity);
            }
            else
            {
                GameObject fxObj = new GameObject("ChirpWave_Runtime");
                fxObj.transform.position = origin;
                instance = fxObj.AddComponent<ChirpWaveEffect>();
            }

            instance.Play(radius, power);
        }

        private void PlayChirpSound(float power)
        {
            if (audioSource == null)
            {
                return;
            }

            AudioClip clip = JourneyAudioSynthesizer.GetChirpClip(power);
            if (clip != null)
            {
                audioSource.pitch = Mathf.Lerp(1.12f, 0.88f, power);
                audioSource.PlayOneShot(clip, Mathf.Lerp(0.45f, 0.85f, power));
            }
        }

        private void UpdateChargeAura()
        {
            if (chargeAuraVisual == null)
            {
                return;
            }

            float ratio = ChargeRatio;
            float pulse = 1f + Mathf.Sin(Time.time * 14f) * 0.08f * ratio;
            float scale = Mathf.Lerp(0.35f, 1.45f, ratio) * pulse;
            chargeAuraVisual.localScale = _auraBaseScale * scale;
        }

        private void ResetChargingState()
        {
            _isCharging = false;
            chargeTime = 0f;
            if (chargeAuraVisual != null)
            {
                chargeAuraVisual.gameObject.SetActive(false);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = emitOrigin != null ? emitOrigin.position : transform.position;

            Gizmos.color = new Color(1f, 0.88f, 0.4f, 0.45f);
            Gizmos.DrawWireSphere(origin, minChirpRadius);

            Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.3f);
            Gizmos.DrawWireSphere(origin, maxChirpRadius);
        }
    }
}
