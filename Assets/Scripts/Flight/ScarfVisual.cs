using System.Collections.Generic;
using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// ScarfEnergy의 최대 길이(ScarfLevel)와 잔여 에너지 비율(EnergyRatio)에 맞춰
    /// 캐릭터 뒤로 나부끼는 다중 세그먼트 스카프를 실시간으로 시각화합니다.
    /// 문양을 수집할수록 스카프가 길어지며, 비행 에너지를 소모하면 끝단부터 발광이 꺼집니다.
    /// </summary>
    public class ScarfVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("연동 컴포넌트")]
        [SerializeField] private ScarfEnergy scarfEnergy;
        [SerializeField] private JourneyFlightController flightController;
        [SerializeField] private Transform scarfAnchor;

        [Header("스카프 세그먼트 설정")]
        [SerializeField] private Material segmentMaterial;
        [SerializeField, Min(3)] private int baseSegmentCount = 5;
        [SerializeField, Min(1)] private int segmentsPerLevel = 3;
        [SerializeField, Min(8)] private int maxSegments = 26;
        [SerializeField, Min(0.05f)] private float segmentSpacing = 0.24f;
        [SerializeField, Min(0.05f)] private float segmentWidth = 0.28f;
        [SerializeField, Min(0.01f)] private float segmentThickness = 0.035f;
        [SerializeField, Min(1f)] private float followStiffness = 22f;

        [Header("바람 및 흔들림 연출")]
        [SerializeField] private float windWaveFrequency = 4.2f;
        [SerializeField] private float windWaveAmplitude = 0.11f;
        [SerializeField] private float idleDriftBack = 0.22f;
        [SerializeField] private float flightLiftDrift = 0.14f;

        [Header("에너지 비율별 색상 / 발광")]
        [SerializeField] private Color inactiveClothColor = new Color(0.45f, 0.11f, 0.10f, 1f);
        [SerializeField] private Color activeClothColor = new Color(0.84f, 0.21f, 0.15f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color inactiveEmission = new Color(0.08f, 0.015f, 0.01f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color activeGoldEmission = new Color(2.8f, 1.85f, 0.55f, 1f);

        private readonly List<Transform> _segmentTransforms = new List<Transform>();
        private readonly List<Renderer> _segmentRenderers = new List<Renderer>();
        private readonly List<Vector3> _segmentPositions = new List<Vector3>();

        private MaterialPropertyBlock _mpb;
        private Transform _container;
        private int _activeSegmentCount;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();

            if (scarfEnergy == null)
            {
                scarfEnergy = GetComponentInParent<ScarfEnergy>();
            }

            if (flightController == null)
            {
                flightController = GetComponentInParent<JourneyFlightController>();
            }

            if (scarfAnchor == null)
            {
                scarfAnchor = transform;
            }
        }

        private void OnEnable()
        {
            if (scarfEnergy != null)
            {
                scarfEnergy.OnScarfExpanded += HandleScarfExpanded;
                scarfEnergy.OnEnergyChanged += HandleEnergyChanged;
            }
        }

        private void OnDisable()
        {
            if (scarfEnergy != null)
            {
                scarfEnergy.OnScarfExpanded -= HandleScarfExpanded;
                scarfEnergy.OnEnergyChanged -= HandleEnergyChanged;
            }
        }

        private void Start()
        {
            BuildSegmentPool();
            int initialLevel = scarfEnergy != null ? scarfEnergy.ScarfLevel : 1;
            ApplyScarfLength(initialLevel);
            UpdateSegmentGlow();
        }

        private void LateUpdate()
        {
            if (_activeSegmentCount <= 0 || scarfAnchor == null)
            {
                return;
            }

            UpdateChainSimulation(Time.deltaTime);
            UpdateSegmentGlow();
        }

        private void OnDestroy()
        {
            if (_container != null)
            {
                Destroy(_container.gameObject);
            }
        }

        /// <summary>
        /// 에디터 씬 생성기에서 스카프 머티리얼을 지정할 때 사용합니다.
        /// </summary>
        public void ConfigureReferences(ScarfEnergy energy, JourneyFlightController controller, Transform anchor, Material mat)
        {
            scarfEnergy = energy;
            flightController = controller;
            scarfAnchor = anchor;
            segmentMaterial = mat;
        }

        private void HandleScarfExpanded(int level, float newMaxEnergy)
        {
            ApplyScarfLength(level);
            UpdateSegmentGlow();
        }

        private void HandleEnergyChanged(float current, float max)
        {
            UpdateSegmentGlow();
        }

        private void BuildSegmentPool()
        {
            if (_segmentTransforms.Count > 0)
            {
                return;
            }

            GameObject containerGo = new GameObject("ScarfSegments_Runtime");
            _container = containerGo.transform;

            Material matToUse = segmentMaterial;
            if (matToUse == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                matToUse = new Material(urpLit) { name = "ScarfSegment_RuntimeMat" };
                matToUse.SetColor(BaseColorId, activeClothColor);
                matToUse.EnableKeyword("_EMISSION");
            }

            Vector3 startPos = scarfAnchor != null ? scarfAnchor.position : transform.position;
            Vector3 backDir = -(scarfAnchor != null ? scarfAnchor.forward : transform.forward);

            for (int i = 0; i < maxSegments; i++)
            {
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"ScarfSeg_{i:00}";
                seg.transform.SetParent(_container, false);

                Collider col = seg.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                // 끝단으로 갈수록 살짝 좁아지는 우아한 리본 비율
                float taper = Mathf.Lerp(1f, 0.72f, (float)i / Mathf.Max(1, maxSegments - 1));
                seg.transform.localScale = new Vector3(
                    segmentWidth * taper,
                    segmentThickness,
                    segmentSpacing * 1.18f
                );

                Renderer rend = seg.GetComponent<Renderer>();
                rend.sharedMaterial = matToUse;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                Vector3 pos = startPos + backDir * ((i + 1) * segmentSpacing);
                seg.transform.position = pos;
                seg.SetActive(false);

                _segmentTransforms.Add(seg.transform);
                _segmentRenderers.Add(rend);
                _segmentPositions.Add(pos);
            }
        }

        private void ApplyScarfLength(int level)
        {
            int targetCount = Mathf.Clamp(baseSegmentCount + (level - 1) * segmentsPerLevel, baseSegmentCount, maxSegments);

            for (int i = 0; i < _segmentTransforms.Count; i++)
            {
                bool shouldBeActive = i < targetCount;
                GameObject segGo = _segmentTransforms[i].gameObject;

                if (shouldBeActive && !segGo.activeSelf)
                {
                    // 새로 확장된 세그먼트를 바로 앞 세그먼트 끝에서 자연스럽게 이어붙임
                    Vector3 anchorPos = i > 0 ? _segmentPositions[i - 1] : scarfAnchor.position;
                    Vector3 spawnPos = anchorPos - scarfAnchor.forward * segmentSpacing;
                    _segmentPositions[i] = spawnPos;
                    _segmentTransforms[i].position = spawnPos;
                }

                segGo.SetActive(shouldBeActive);
            }

            _activeSegmentCount = targetCount;
        }

        private void UpdateChainSimulation(float dt)
        {
            Vector3 rootPos = scarfAnchor.position;
            Vector3 characterBack = -scarfAnchor.forward;
            Vector3 characterRight = scarfAnchor.right;
            bool isFlying = flightController != null && flightController.IsFlying;
            float moveSpeed = flightController != null ? flightController.HorizontalSpeed : 0f;

            float waveBoost = isFlying ? 1.85f : Mathf.Lerp(0.8f, 1.5f, Mathf.Clamp01(moveSpeed / 8f));
            float lerpFactor = 1f - Mathf.Exp(-followStiffness * dt);

            for (int i = 0; i < _activeSegmentCount; i++)
            {
                Vector3 leader = i == 0 ? rootPos : _segmentPositions[i - 1];
                Vector3 current = _segmentPositions[i];

                // 바람 파동 + 비행 시 상승 유동
                float phase = Time.time * windWaveFrequency - i * 0.55f;
                float sideWave = Mathf.Sin(phase) * windWaveAmplitude * waveBoost;
                float verticalWave = Mathf.Cos(phase * 0.85f) * (windWaveAmplitude * 0.5f) * waveBoost;
                float verticalDrift = isFlying ? flightLiftDrift : -0.10f;

                Vector3 drift = (characterBack * idleDriftBack
                                 + characterRight * sideWave
                                 + Vector3.up * (verticalDrift + verticalWave)) * dt * 4.5f;

                Vector3 desired = current + drift;
                Vector3 fromLeader = desired - leader;
                float dist = fromLeader.magnitude;

                if (dist > 0.0001f)
                {
                    desired = leader + (fromLeader / dist) * segmentSpacing;
                }
                else
                {
                    desired = leader + characterBack * segmentSpacing;
                }

                Vector3 nextPos = Vector3.Lerp(current, desired, lerpFactor);
                // 거리 제약 보정으로 스카프가 과도하게 늘어나거나 겹치지 않도록 유지
                Vector3 constrainedDir = nextPos - leader;
                if (constrainedDir.sqrMagnitude > 0.00001f)
                {
                    nextPos = leader + constrainedDir.normalized * segmentSpacing;
                }

                _segmentPositions[i] = nextPos;
                Transform segT = _segmentTransforms[i];
                segT.position = (leader + nextPos) * 0.5f;

                Vector3 lookDir = nextPos - leader;
                if (lookDir.sqrMagnitude > 0.0001f)
                {
                    segT.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                }
            }
        }

        private void UpdateSegmentGlow()
        {
            if (_activeSegmentCount <= 0 || scarfEnergy == null)
            {
                return;
            }

            float ratio = scarfEnergy.EnergyRatio;
            float litThreshold = ratio * _activeSegmentCount;
            float flash = scarfEnergy.RechargeFlash;

            for (int i = 0; i < _activeSegmentCount; i++)
            {
                // 어깨(0번)에서 끝단(N-1번) 방향으로 잔여 에너지 비율만큼 밝게 발광
                float segmentLit = Mathf.Clamp01(litThreshold - i);
                Color baseCol = Color.Lerp(inactiveClothColor, activeClothColor, segmentLit);
                Color emission = Color.Lerp(inactiveEmission, activeGoldEmission, segmentLit);

                // 끝부분에 문양 포인트 느낌의 약한 펄스 추가
                if (segmentLit > 0.05f)
                {
                    float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 4.5f - i * 0.6f);
                    emission *= pulse;
                }

                if (flash > 0.01f)
                {
                    emission += activeGoldEmission * (flash * 0.9f);
                }

                Renderer rend = _segmentRenderers[i];
                rend.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, baseCol);
                _mpb.SetColor(EmissionColorId, emission);
                rend.SetPropertyBlock(_mpb);
            }
        }
    }
}
