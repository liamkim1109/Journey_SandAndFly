using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 스테이지에 배치된 여러 ClothInteractable의 OnActivated 이벤트를 옵저버 패턴으로 구독하여,
    /// 지정된 개수의 천 오브젝트가 모두 공명 활성화되면 다리를 펼치거나 문을 여는 기믹을 실행합니다.
    /// </summary>
    public class ResonanceGate : MonoBehaviour
    {
        public enum GateBehaviorType
        {
            UnfurlClothBridge,
            OpenSanctuaryDoor
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("기믹 식별 및 연동 천 오브젝트")]
        [SerializeField] private string gateName = "공명 관문";
        [SerializeField] private GateBehaviorType gateType = GateBehaviorType.UnfurlClothBridge;
        [SerializeField] private List<ClothInteractable> linkedCloths = new List<ClothInteractable>();
        [SerializeField, Min(0)] private int requiredActivationCount;

        [Header("진행도 룬 표시기 (선택)")]
        [SerializeField] private List<Renderer> progressRuneRenderers = new List<Renderer>();
        [SerializeField] private Color runeOffColor = new Color(0.28f, 0.24f, 0.22f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color runeOffEmission = Color.black;
        [SerializeField] private Color runeOnColor = new Color(1f, 0.85f, 0.45f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color runeOnEmission = new Color(2.6f, 1.85f, 0.55f, 1f);

        [Header("다리 펼침 연출 (UnfurlClothBridge)")]
        [SerializeField] private List<Transform> bridgeSegments = new List<Transform>();
        [SerializeField, Min(0.05f)] private float segmentStaggerDelay = 0.14f;
        [SerializeField, Min(0.15f)] private float segmentUnfurlDuration = 0.65f;
        [SerializeField] private float bridgeRiseOffset = 2.4f;

        [Header("신전 문 개방 연출 (OpenSanctuaryDoor)")]
        [SerializeField] private Transform leftDoor;
        [SerializeField] private Transform rightDoor;
        [SerializeField] private Vector3 leftDoorOpenOffset = new Vector3(-3.8f, 0f, 0f);
        [SerializeField] private Vector3 rightDoorOpenOffset = new Vector3(3.8f, 0f, 0f);
        [SerializeField, Min(0.3f)] private float doorOpenDuration = 2.2f;
        [SerializeField] private GameObject completionBeacon;

        [Header("오디오")]
        [SerializeField] private AudioSource audioSource;

        private readonly HashSet<ClothInteractable> _activatedCloths = new HashSet<ClothInteractable>();
        private readonly List<Vector3> _bridgeTargetPositions = new List<Vector3>();
        private readonly List<Vector3> _bridgeTargetScales = new List<Vector3>();

        private Vector3 _leftDoorClosedPos;
        private Vector3 _rightDoorClosedPos;
        private MaterialPropertyBlock _mpb;
        private bool _isOpened;
        private bool _initializedGeometry;

        /// <summary>HUD 및 디버깅용 기믹 이름</summary>
        public string GateName => gateName;

        /// <summary>현재 활성화된 연동 천 개수</summary>
        public int ActivatedCount => _activatedCloths.Count;

        /// <summary>개방에 필요한 총 천 개수</summary>
        public int RequiredCount => requiredActivationCount > 0 ? requiredActivationCount : linkedCloths.Count;

        /// <summary>기믹이 이미 개방되었는지 여부</summary>
        public bool IsOpened => _isOpened;

        /// <summary>진행도가 변경될 때 발행 (activatedCount, requiredCount)</summary>
        public event Action<int, int> OnProgressChanged;

        /// <summary>조건이 충족되어 다리 또는 문이 개방될 때 발행</summary>
        public event Action<ResonanceGate> OnGateOpened;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0.45f;
                }
            }

            CacheInitialGeometry();
        }

        private void OnEnable()
        {
            // 옵저버 패턴: 각 ClothInteractable의 OnActivated 이벤트 구독
            for (int i = 0; i < linkedCloths.Count; i++)
            {
                ClothInteractable cloth = linkedCloths[i];
                if (cloth != null)
                {
                    cloth.OnActivated += HandleClothActivated;
                }
            }
        }

        private void OnDisable()
        {
            // 메모리 누수 및 잘못된 콜백 방지를 위해 구독 해제
            for (int i = 0; i < linkedCloths.Count; i++)
            {
                ClothInteractable cloth = linkedCloths[i];
                if (cloth != null)
                {
                    cloth.OnActivated -= HandleClothActivated;
                }
            }
        }

        private void Start()
        {
            PrepareClosedState();

            // 씬 시작 시 이미 활성화 상태인 천이 있다면 진행도에 반영
            for (int i = 0; i < linkedCloths.Count; i++)
            {
                ClothInteractable cloth = linkedCloths[i];
                if (cloth != null && cloth.IsActivated)
                {
                    _activatedCloths.Add(cloth);
                }
            }

            UpdateProgressRunes();
            OnProgressChanged?.Invoke(ActivatedCount, RequiredCount);

            if (!_isOpened && RequiredCount > 0 && ActivatedCount >= RequiredCount)
            {
                TriggerGateOpen();
            }
        }

        /// <summary>
        /// 에디터 씬 생성기에서 다리형 ResonanceGate를 구성합니다.
        /// </summary>
        public void ConfigureAsBridge(
            string displayName,
            List<ClothInteractable> cloths,
            List<Transform> segments,
            List<Renderer> runes)
        {
            gateName = displayName;
            gateType = GateBehaviorType.UnfurlClothBridge;
            linkedCloths = cloths ?? new List<ClothInteractable>();
            requiredActivationCount = linkedCloths.Count;
            bridgeSegments = segments ?? new List<Transform>();
            progressRuneRenderers = runes ?? new List<Renderer>();
        }

        /// <summary>
        /// 에디터 씬 생성기에서 문 개방형 ResonanceGate를 구성합니다.
        /// </summary>
        public void ConfigureAsDoor(
            string displayName,
            List<ClothInteractable> cloths,
            Transform left,
            Transform right,
            Vector3 leftOffset,
            Vector3 rightOffset,
            List<Renderer> runes,
            GameObject beacon = null)
        {
            gateName = displayName;
            gateType = GateBehaviorType.OpenSanctuaryDoor;
            linkedCloths = cloths ?? new List<ClothInteractable>();
            requiredActivationCount = linkedCloths.Count;
            leftDoor = left;
            rightDoor = right;
            leftDoorOpenOffset = leftOffset;
            rightDoorOpenOffset = rightOffset;
            progressRuneRenderers = runes ?? new List<Renderer>();
            completionBeacon = beacon;
        }

        private void HandleClothActivated(ClothInteractable cloth)
        {
            if (cloth == null || !_activatedCloths.Add(cloth))
            {
                return;
            }

            UpdateProgressRunes();
            OnProgressChanged?.Invoke(ActivatedCount, RequiredCount);

            if (!_isOpened && RequiredCount > 0 && ActivatedCount >= RequiredCount)
            {
                TriggerGateOpen();
            }
        }

        private void TriggerGateOpen()
        {
            if (_isOpened)
            {
                return;
            }

            _isOpened = true;
            PlayGateOpenSound();

            if (gateType == GateBehaviorType.UnfurlClothBridge)
            {
                StartCoroutine(UnfurlBridgeRoutine());
            }
            else
            {
                StartCoroutine(OpenDoorRoutine());
            }

            OnGateOpened?.Invoke(this);
        }

        private void CacheInitialGeometry()
        {
            if (_initializedGeometry)
            {
                return;
            }

            _initializedGeometry = true;

            _bridgeTargetPositions.Clear();
            _bridgeTargetScales.Clear();
            for (int i = 0; i < bridgeSegments.Count; i++)
            {
                Transform seg = bridgeSegments[i];
                _bridgeTargetPositions.Add(seg != null ? seg.localPosition : Vector3.zero);
                _bridgeTargetScales.Add(seg != null ? seg.localScale : Vector3.one);
            }

            if (leftDoor != null)
            {
                _leftDoorClosedPos = leftDoor.localPosition;
            }

            if (rightDoor != null)
            {
                _rightDoorClosedPos = rightDoor.localPosition;
            }
        }

        private void PrepareClosedState()
        {
            if (gateType == GateBehaviorType.UnfurlClothBridge)
            {
                for (int i = 0; i < bridgeSegments.Count; i++)
                {
                    Transform seg = bridgeSegments[i];
                    if (seg == null)
                    {
                        continue;
                    }

                    seg.localPosition = _bridgeTargetPositions[i] - Vector3.up * bridgeRiseOffset;
                    Vector3 collapsedScale = _bridgeTargetScales[i];
                    collapsedScale.z *= 0.05f;
                    collapsedScale.y *= 0.2f;
                    seg.localScale = collapsedScale;

                    if (seg.TryGetComponent<Collider>(out Collider col))
                    {
                        col.enabled = false;
                    }

                    seg.gameObject.SetActive(false);
                }
            }

            if (completionBeacon != null)
            {
                completionBeacon.SetActive(false);
            }
        }

        private IEnumerator UnfurlBridgeRoutine()
        {
            for (int i = 0; i < bridgeSegments.Count; i++)
            {
                Transform seg = bridgeSegments[i];
                if (seg != null)
                {
                    StartCoroutine(AnimateSingleBridgeSegment(seg, _bridgeTargetPositions[i], _bridgeTargetScales[i]));
                }

                yield return new WaitForSeconds(segmentStaggerDelay);
            }
        }

        private IEnumerator AnimateSingleBridgeSegment(Transform seg, Vector3 targetPos, Vector3 targetScale)
        {
            seg.gameObject.SetActive(true);
            Vector3 startPos = targetPos - Vector3.up * bridgeRiseOffset;
            Vector3 startScale = new Vector3(targetScale.x, targetScale.y * 0.2f, targetScale.z * 0.05f);

            Renderer rend = seg.GetComponentInChildren<Renderer>();
            if (rend != null && rend.sharedMaterial != null)
            {
                rend.sharedMaterial.EnableKeyword("_EMISSION");
            }

            if (seg.TryGetComponent<Collider>(out Collider col))
            {
                col.enabled = true;
            }

            float elapsed = 0f;
            while (elapsed < segmentUnfurlDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / segmentUnfurlDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                seg.localPosition = Vector3.Lerp(startPos, targetPos, eased);
                seg.localScale = Vector3.Lerp(startScale, targetScale, eased);

                if (rend != null)
                {
                    float flash = Mathf.Sin(t * Mathf.PI);
                    rend.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionColorId, runeOnEmission * (0.75f + flash * 1.1f));
                    rend.SetPropertyBlock(_mpb);
                }

                yield return null;
            }

            seg.localPosition = targetPos;
            seg.localScale = targetScale;

            if (rend != null)
            {
                rend.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, runeOnEmission * 0.55f);
                rend.SetPropertyBlock(_mpb);
            }
        }

        private IEnumerator OpenDoorRoutine()
        {
            Vector3 leftTarget = _leftDoorClosedPos + leftDoorOpenOffset;
            Vector3 rightTarget = _rightDoorClosedPos + rightDoorOpenOffset;

            if (completionBeacon != null)
            {
                completionBeacon.SetActive(true);
            }

            float elapsed = 0f;
            while (elapsed < doorOpenDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / doorOpenDuration);
                float eased = t * t * (3f - 2f * t); // SmoothStep

                if (leftDoor != null)
                {
                    leftDoor.localPosition = Vector3.Lerp(_leftDoorClosedPos, leftTarget, eased);
                }

                if (rightDoor != null)
                {
                    rightDoor.localPosition = Vector3.Lerp(_rightDoorClosedPos, rightTarget, eased);
                }

                yield return null;
            }

            if (leftDoor != null) leftDoor.localPosition = leftTarget;
            if (rightDoor != null) rightDoor.localPosition = rightTarget;
        }

        private void UpdateProgressRunes()
        {
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            for (int i = 0; i < progressRuneRenderers.Count; i++)
            {
                Renderer r = progressRuneRenderers[i];
                if (r == null)
                {
                    continue;
                }

                if (r.sharedMaterial != null)
                {
                    r.sharedMaterial.EnableKeyword("_EMISSION");
                }

                bool lit = i < ActivatedCount;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, lit ? runeOnColor : runeOffColor);
                _mpb.SetColor(EmissionColorId, lit ? runeOnEmission : runeOffEmission);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void PlayGateOpenSound()
        {
            if (audioSource == null)
            {
                return;
            }

            AudioClip clip = JourneyAudioSynthesizer.GetGateOpenClip();
            if (clip != null)
            {
                audioSource.PlayOneShot(clip, 0.85f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = _isOpened ? new Color(0.4f, 1f, 0.5f, 0.7f) : new Color(1f, 0.85f, 0.35f, 0.6f);
            for (int i = 0; i < linkedCloths.Count; i++)
            {
                if (linkedCloths[i] != null)
                {
                    Gizmos.DrawLine(transform.position + Vector3.up, linkedCloths[i].transform.position + Vector3.up);
                }
            }
        }
    }
}
