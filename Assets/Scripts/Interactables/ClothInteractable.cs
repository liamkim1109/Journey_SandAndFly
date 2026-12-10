using System;
using System.Collections.Generic;
using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 울음소리 파동(IChirpInteractable)에 반응해 활성화되는 천 오브젝트입니다.
    /// 활성화되면 머티리얼 발광(Emission)과 바람 펄럭임 연출을 켜고,
    /// 트리거 영역 내 플레이어의 ScarfEnergy.RechargeEnergy를 호출해 비행 에너지를 충전하며,
    /// OnActivated 이벤트를 발행해 ResonanceGate 등의 스테이지 기믹과 연동합니다.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ClothInteractable : MonoBehaviour, IChirpInteractable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("공명 활성화 설정")]
        [SerializeField, Range(0f, 1f)] private float requiredChirpPower = 0f;
        [SerializeField] private bool startActivated = false;

        [Header("스카프 에너지 충전 설정")]
        [SerializeField, Min(1f)] private float rechargeRatePerSecond = 48f;
        [SerializeField, Min(0f)] private float burstRechargeAmount = 22f;
        [SerializeField, Min(0.1f)] private float burstRechargeCooldown = 0.8f;

        [Header("시각화 및 바람 연출")]
        [SerializeField] private List<Renderer> clothRenderers = new List<Renderer>();
        [SerializeField] private List<Transform> clothStrips = new List<Transform>();
        [SerializeField] private Light glowLight;
        [SerializeField] private Color dormantBaseColor = new Color(0.68f, 0.63f, 0.56f, 1f);
        [SerializeField] private Color activeBaseColor = new Color(0.86f, 0.22f, 0.14f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color dormantEmissionColor = new Color(0.03f, 0.025f, 0.02f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color activeEmissionColor = new Color(2.4f, 1.35f, 0.35f, 1f);
        [SerializeField] private float activeLightIntensity = 3.2f;
        [SerializeField] private float flutterSpeed = 4.2f;
        [SerializeField] private float flutterAngle = 14f;

        [Header("오디오")]
        [SerializeField] private AudioSource audioSource;

        private readonly HashSet<ScarfEnergy> _energiesInTrigger = new HashSet<ScarfEnergy>();
        private readonly Dictionary<ScarfEnergy, float> _lastBurstTime = new Dictionary<ScarfEnergy, float>();
        private readonly List<Quaternion> _initialStripRotations = new List<Quaternion>();

        private MaterialPropertyBlock _mpb;
        private bool _isActivated;
        private float _activationBlend;
        private float _pulseFlash;
        private float _randomPhase;

        /// <summary>이 천 오브젝트가 울음소리 공명으로 활성화되었는지 여부</summary>
        public bool IsActivated => _isActivated;

        /// <summary>천 오브젝트가 최초 활성화될 때 발행되는 옵저버 이벤트</summary>
        public event Action<ClothInteractable> OnActivated;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _randomPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            if (clothRenderers.Count == 0)
            {
                GetComponentsInChildren(true, clothRenderers);
            }

            for (int i = 0; i < clothRenderers.Count; i++)
            {
                if (clothRenderers[i] != null && clothRenderers[i].sharedMaterial != null)
                {
                    clothRenderers[i].sharedMaterial.EnableKeyword("_EMISSION");
                }
            }

            CacheInitialStripRotations();

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0.7f;
                }
            }
        }

        private void Start()
        {
            if (startActivated)
            {
                _isActivated = true;
                _activationBlend = 1f;
            }

            ApplyVisualState();
        }

        private void Update()
        {
            float targetBlend = _isActivated ? 1f : 0f;
            bool visualChanged = false;

            if (!Mathf.Approximately(_activationBlend, targetBlend))
            {
                _activationBlend = Mathf.MoveTowards(_activationBlend, targetBlend, Time.deltaTime * 2.8f);
                visualChanged = true;
            }

            if (_pulseFlash > 0f)
            {
                _pulseFlash = Mathf.MoveTowards(_pulseFlash, 0f, Time.deltaTime * 2.2f);
                visualChanged = true;
            }

            if (visualChanged || _isActivated)
            {
                ApplyVisualState();
            }

            AnimateClothStrips();
        }

        /// <summary>
        /// IChirpInteractable 구현: 울음소리 파동을 수신했을 때 호출됩니다.
        /// </summary>
        public void OnChirpReceived(float power)
        {
            if (!_isActivated)
            {
                if (power < requiredChirpPower)
                {
                    // 차징 강도가 부족한 경우 약한 반짝임 피드백만 제공
                    _pulseFlash = 0.35f;
                    ApplyVisualState();
                    return;
                }

                ActivateCloth();
            }
            else
            {
                // 이미 활성화된 천에 다시 울음소리를 보내면 재공명 펄스 + 영역 내 플레이어 보너스 충전
                _pulseFlash = Mathf.Max(_pulseFlash, 0.85f);
                PlayResonanceSound(isInitialAwaken: false);
                ApplyBurstRechargeToTrackedPlayers();
                ApplyVisualState();
            }
        }

        /// <summary>
        /// 에디터 씬 생성기에서 렌더러/스트립/라이트 참조를 연결합니다.
        /// </summary>
        public void ConfigureVisuals(List<Renderer> renderers, List<Transform> strips, Light lightComponent)
        {
            clothRenderers = renderers ?? new List<Renderer>();
            clothStrips = strips ?? new List<Transform>();
            glowLight = lightComponent;
            CacheInitialStripRotations();
        }

        private void ActivateCloth()
        {
            _isActivated = true;
            _pulseFlash = 1.25f;

            ApplyVisualState();
            PlayResonanceSound(isInitialAwaken: true);
            ApplyBurstRechargeToTrackedPlayers();

            // ResonanceGate 등 구독 중인 스테이지 기믹에 활성화 통지
            OnActivated?.Invoke(this);
        }

        private void OnTriggerEnter(Collider other)
        {
            ScarfEnergy scarf = other.GetComponentInParent<ScarfEnergy>();
            if (scarf == null)
            {
                return;
            }

            _energiesInTrigger.Add(scarf);

            if (_isActivated)
            {
                TryBurstRecharge(scarf);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!_isActivated)
            {
                return;
            }

            ScarfEnergy scarf = other.GetComponentInParent<ScarfEnergy>();
            if (scarf == null)
            {
                return;
            }

            _energiesInTrigger.Add(scarf);
            scarf.RechargeEnergy(rechargeRatePerSecond * Time.deltaTime);
        }

        private void OnTriggerExit(Collider other)
        {
            ScarfEnergy scarf = other.GetComponentInParent<ScarfEnergy>();
            if (scarf != null)
            {
                _energiesInTrigger.Remove(scarf);
            }
        }

        private void ApplyBurstRechargeToTrackedPlayers()
        {
            foreach (ScarfEnergy scarf in _energiesInTrigger)
            {
                if (scarf != null)
                {
                    TryBurstRecharge(scarf);
                }
            }
        }

        private void TryBurstRecharge(ScarfEnergy scarf)
        {
            if (scarf == null || burstRechargeAmount <= 0f)
            {
                return;
            }

            float now = Time.time;
            if (_lastBurstTime.TryGetValue(scarf, out float lastTime) && now - lastTime < burstRechargeCooldown)
            {
                return;
            }

            _lastBurstTime[scarf] = now;
            scarf.RechargeEnergy(burstRechargeAmount);
        }

        private void ApplyVisualState()
        {
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            float shimmer = _isActivated ? (0.9f + 0.1f * Mathf.Sin(Time.time * 3.8f + _randomPhase)) : 1f;
            Color baseCol = Color.Lerp(dormantBaseColor, activeBaseColor, _activationBlend);
            Color emission = Color.Lerp(dormantEmissionColor, activeEmissionColor * shimmer, _activationBlend);

            if (_pulseFlash > 0.001f)
            {
                emission += activeEmissionColor * (_pulseFlash * 1.15f);
            }

            for (int i = 0; i < clothRenderers.Count; i++)
            {
                Renderer r = clothRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, baseCol);
                _mpb.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_mpb);
            }

            if (glowLight != null)
            {
                glowLight.intensity = activeLightIntensity * _activationBlend + _pulseFlash * 1.6f;
                glowLight.enabled = glowLight.intensity > 0.02f;
            }
        }

        private void CacheInitialStripRotations()
        {
            _initialStripRotations.Clear();
            for (int i = 0; i < clothStrips.Count; i++)
            {
                _initialStripRotations.Add(clothStrips[i] != null ? clothStrips[i].localRotation : Quaternion.identity);
            }
        }

        private void AnimateClothStrips()
        {
            for (int i = 0; i < clothStrips.Count; i++)
            {
                Transform strip = clothStrips[i];
                if (strip == null || i >= _initialStripRotations.Count)
                {
                    continue;
                }

                float phase = Time.time * flutterSpeed + _randomPhase + i * 0.85f;
                // 비활성 시에는 축 처져 있고, 활성화되면 바람에 생동감 있게 펄럭임
                float droopPitch = Mathf.Lerp(20f, -6f, _activationBlend);
                float waveZ = Mathf.Sin(phase) * Mathf.Lerp(2.5f, flutterAngle, _activationBlend);
                float waveX = Mathf.Cos(phase * 0.75f) * Mathf.Lerp(1.5f, flutterAngle * 0.5f, _activationBlend);

                strip.localRotation = _initialStripRotations[i] * Quaternion.Euler(droopPitch + waveX, 0f, waveZ);
            }
        }

        private void PlayResonanceSound(bool isInitialAwaken)
        {
            if (audioSource == null)
            {
                return;
            }

            AudioClip clip = JourneyAudioSynthesizer.GetClothAwakenClip();
            if (clip != null)
            {
                audioSource.pitch = isInitialAwaken ? 1.0f : 1.18f;
                audioSource.PlayOneShot(clip, isInitialAwaken ? 0.75f : 0.4f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = _isActivated ? new Color(1f, 0.78f, 0.25f, 0.45f) : new Color(0.75f, 0.75f, 0.75f, 0.35f);
            if (TryGetComponent<SphereCollider>(out SphereCollider sphere))
            {
                Gizmos.DrawWireSphere(transform.TransformPoint(sphere.center), sphere.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z));
            }
            else
            {
                Gizmos.DrawWireSphere(transform.position, 2.5f);
            }
        }
    }
}
