using System;
using System.Collections.Generic;
using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 플레이어의 스카프 비행 에너지(currentEnergy)와 최대 에너지(maxEnergy)를 관리합니다.
    /// 문양 수집(ExpandScarf), 비행 중 에너지 소모(ConsumeEnergy),
    /// 천 오브젝트 접촉 충전(RechargeEnergy) 및 스카프 발광(Emission) 갱신을 담당합니다.
    /// </summary>
    public class ScarfEnergy : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("스카프 에너지 설정")]
        [SerializeField, Min(1f)] private float maxEnergy = 100f;
        [SerializeField, Min(0f)] private float currentEnergy = 100f;
        [SerializeField, Min(1f)] private float defaultExpandAmount = 35f;
        [SerializeField, Min(1)] private int scarfLevel = 1;
        [SerializeField, Min(1)] private int maxScarfLevel = 8;

        [Header("발광(Emission) 시각화 설정")]
        [SerializeField] private List<Renderer> scarfRenderers = new List<Renderer>();
        [SerializeField, ColorUsage(true, true)] private Color emptyEmissionColor = new Color(0.18f, 0.03f, 0.02f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color fullEmissionColor = new Color(2.6f, 1.55f, 0.45f, 1f);
        [SerializeField, Min(0f)] private float rechargeFlashIntensity = 1.6f;
        [SerializeField, Min(0.1f)] private float rechargeFlashDecaySpeed = 3.5f;

        private MaterialPropertyBlock _propertyBlock;
        private float _rechargeFlash;

        /// <summary>현재 남은 비행 에너지</summary>
        public float CurrentEnergy => currentEnergy;

        /// <summary>스카프 길이에 비례하는 최대 비행 에너지</summary>
        public float MaxEnergy => maxEnergy;

        /// <summary>현재 스카프 확장 단계 (문양 수집 횟수에 따라 증가)</summary>
        public int ScarfLevel => scarfLevel;

        /// <summary>남은 에너지 비율 (0.0 ~ 1.0)</summary>
        public float EnergyRatio => maxEnergy > 0f ? Mathf.Clamp01(currentEnergy / maxEnergy) : 0f;

        /// <summary>비행 가능한 잔여 에너지가 남아 있는지 여부</summary>
        public bool HasEnergy => currentEnergy > 0.01f;

        /// <summary>최근 충전 직후 강조 발광 계수 (0.0 ~ 1.0)</summary>
        public float RechargeFlash => _rechargeFlash;

        /// <summary>에너지 값이 변경될 때 발행 (currentEnergy, maxEnergy)</summary>
        public event Action<float, float> OnEnergyChanged;

        /// <summary>문양 수집 등으로 스카프가 확장될 때 발행 (scarfLevel, newMaxEnergy)</summary>
        public event Action<int, float> OnScarfExpanded;

        /// <summary>천 오브젝트 등으로 에너지가 충전될 때 발행 (rechargedAmount)</summary>
        public event Action<float> OnEnergyRecharged;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            currentEnergy = Mathf.Clamp(currentEnergy, 0f, maxEnergy);
            EnableEmissionOnRenderers();
        }

        private void Start()
        {
            UpdateEmissionVisual();
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            OnScarfExpanded?.Invoke(scarfLevel, maxEnergy);
        }

        private void Update()
        {
            if (_rechargeFlash > 0f)
            {
                _rechargeFlash = Mathf.MoveTowards(_rechargeFlash, 0f, rechargeFlashDecaySpeed * Time.deltaTime);
                UpdateEmissionVisual();
            }
        }

        /// <summary>
        /// 빛의 문양(LightGlyph) 아이템을 획득했을 때 최대 비행 에너지와 스카프 길이를 확장합니다.
        /// </summary>
        /// <param name="addedMaxEnergy">추가할 최대 에너지량 (0 이하이면 기본 확장량 사용)</param>
        public void ExpandScarf(float addedMaxEnergy = -1f)
        {
            float amount = addedMaxEnergy > 0f ? addedMaxEnergy : defaultExpandAmount;

            if (scarfLevel < maxScarfLevel)
            {
                scarfLevel++;
                maxEnergy += amount;
            }

            // 문양 수집 시 확장된 최대치까지 비행 에너지를 가득 채워 즉시 활강할 수 있게 함
            currentEnergy = maxEnergy;
            _rechargeFlash = 1f;

            UpdateEmissionVisual();
            OnScarfExpanded?.Invoke(scarfLevel, maxEnergy);
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }

        /// <summary>
        /// 공중 비행 중 프레임마다 호출되어 에너지를 소모하고 0 ~ maxEnergy 범위로 클램핑합니다.
        /// </summary>
        /// <param name="amount">소모할 에너지량</param>
        /// <returns>실제로 에너지를 소모했으면 true</returns>
        public bool ConsumeEnergy(float amount)
        {
            if (amount <= 0f || currentEnergy <= 0f)
            {
                return false;
            }

            float previous = currentEnergy;
            currentEnergy = Mathf.Clamp(currentEnergy - amount, 0f, maxEnergy);

            if (!Mathf.Approximately(previous, currentEnergy))
            {
                UpdateEmissionVisual();
                OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            }

            return true;
        }

        /// <summary>
        /// 활성화된 천 오브젝트(ClothInteractable) 등으로부터 비행 에너지를 회복합니다.
        /// </summary>
        /// <param name="amount">회복할 에너지량</param>
        public void RechargeEnergy(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            float previous = currentEnergy;
            currentEnergy = Mathf.Clamp(currentEnergy + amount, 0f, maxEnergy);
            float gained = currentEnergy - previous;

            if (gained > 0.0001f)
            {
                _rechargeFlash = Mathf.Max(_rechargeFlash, Mathf.Clamp01(gained / 12f + 0.35f));
                UpdateEmissionVisual();
                OnEnergyRecharged?.Invoke(gained);
                OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            }
        }

        /// <summary>
        /// 런타임 또는 에디터 셋업 시 발광 제어 대상 렌더러를 등록합니다.
        /// </summary>
        public void RegisterScarfRenderer(Renderer targetRenderer)
        {
            if (targetRenderer == null || scarfRenderers.Contains(targetRenderer))
            {
                return;
            }

            scarfRenderers.Add(targetRenderer);
            EnableEmissionKeyword(targetRenderer);
            UpdateEmissionVisual();
        }

        /// <summary>
        /// 현재 남은 에너지 비율에 따라 스카프 렌더러들의 발광(Emission) 강도를 갱신합니다.
        /// </summary>
        public void UpdateEmissionVisual()
        {
            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            float ratio = EnergyRatio;
            Color targetEmission = Color.Lerp(emptyEmissionColor, fullEmissionColor, ratio);

            if (_rechargeFlash > 0f)
            {
                targetEmission += fullEmissionColor * (_rechargeFlash * rechargeFlashIntensity);
            }

            for (int i = 0; i < scarfRenderers.Count; i++)
            {
                Renderer r = scarfRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(EmissionColorId, targetEmission);
                r.SetPropertyBlock(_propertyBlock);
            }
        }

        private void EnableEmissionOnRenderers()
        {
            for (int i = 0; i < scarfRenderers.Count; i++)
            {
                EnableEmissionKeyword(scarfRenderers[i]);
            }
        }

        private static void EnableEmissionKeyword(Renderer targetRenderer)
        {
            if (targetRenderer == null)
            {
                return;
            }

            Material mat = targetRenderer.sharedMaterial;
            if (mat != null)
            {
                mat.EnableKeyword("_EMISSION");
            }
        }
    }
}
