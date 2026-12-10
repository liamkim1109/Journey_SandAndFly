using System.Collections;
using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 사막과 유적에 배치된 '빛의 문양' 수집 아이템입니다.
    /// 플레이어가 접촉하면 ScarfEnergy.ExpandScarf를 호출해 최대 비행 에너지와 스카프 길이를 영구 확장합니다.
    /// 또한 IChirpInteractable을 구현해 근처에서 울음소리를 보내면 밝게 화답합니다.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class LightGlyph : MonoBehaviour, IChirpInteractable
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("스카프 확장 설정")]
        [SerializeField, Min(5f)] private float energyExpansionAmount = 35f;

        [Header("시각 연출 설정")]
        [SerializeField] private Transform glyphCoreVisual;
        [SerializeField] private Renderer[] glyphRenderers;
        [SerializeField] private Light glyphLight;
        [SerializeField, ColorUsage(true, true)] private Color baseEmissionColor = new Color(3.0f, 2.35f, 0.95f, 1f);
        [SerializeField] private float floatAmplitude = 0.22f;
        [SerializeField] private float floatFrequency = 2.2f;
        [SerializeField] private float rotateSpeed = 58f;

        private MaterialPropertyBlock _mpb;
        private Vector3 _coreInitialLocalPos;
        private bool _isCollected;
        private float _chirpFlare;

        /// <summary>문양이 이미 수집되었는지 여부</summary>
        public bool IsCollected => _isCollected;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();

            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            if (glyphCoreVisual == null)
            {
                glyphCoreVisual = transform;
            }

            _coreInitialLocalPos = glyphCoreVisual.localPosition;

            if (glyphRenderers == null || glyphRenderers.Length == 0)
            {
                glyphRenderers = GetComponentsInChildren<Renderer>(true);
            }

            for (int i = 0; i < glyphRenderers.Length; i++)
            {
                if (glyphRenderers[i] != null && glyphRenderers[i].sharedMaterial != null)
                {
                    glyphRenderers[i].sharedMaterial.EnableKeyword("_EMISSION");
                }
            }
        }

        private void Update()
        {
            if (_isCollected)
            {
                return;
            }

            if (glyphCoreVisual != null && glyphCoreVisual != transform)
            {
                float bob = Mathf.Sin(Time.time * floatFrequency) * floatAmplitude;
                glyphCoreVisual.localPosition = _coreInitialLocalPos + Vector3.up * bob;
                glyphCoreVisual.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
            }

            if (_chirpFlare > 0f)
            {
                _chirpFlare = Mathf.MoveTowards(_chirpFlare, 0f, Time.deltaTime * 2.2f);
            }

            float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 3.6f) + _chirpFlare * 1.4f;
            Color emission = baseEmissionColor * pulse;

            for (int i = 0; i < glyphRenderers.Length; i++)
            {
                Renderer r = glyphRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_mpb);
            }

            if (glyphLight != null)
            {
                glyphLight.intensity = 3.0f * pulse;
            }
        }

        /// <summary>
        /// 에디터 씬 생성기에서 문양 코어 비주얼과 렌더러·라이트를 연결합니다.
        /// </summary>
        public void ConfigureVisuals(Transform coreVisual, Renderer[] renderers, Light lightComponent)
        {
            glyphCoreVisual = coreVisual;
            glyphRenderers = renderers;
            glyphLight = lightComponent;
        }

        /// <summary>
        /// 근처에서 울음소리가 발신되면 문양이 반짝이며 위치를 알립니다.
        /// </summary>
        public void OnChirpReceived(float power)
        {
            if (_isCollected)
            {
                return;
            }

            _chirpFlare = Mathf.Max(_chirpFlare, 0.7f + power * 0.6f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_isCollected)
            {
                return;
            }

            ScarfEnergy scarfEnergy = other.GetComponentInParent<ScarfEnergy>();
            if (scarfEnergy == null)
            {
                return;
            }

            _isCollected = true;
            scarfEnergy.ExpandScarf(energyExpansionAmount);
            StartCoroutine(CollectDissolveRoutine());
        }

        private IEnumerator CollectDissolveRoutine()
        {
            AudioClip clip = JourneyAudioSynthesizer.GetGlyphCollectClip();
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, transform.position, 0.85f);
            }

            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
            }

            Vector3 startScale = transform.localScale;
            Vector3 startPos = transform.position;
            float duration = 0.55f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                transform.position = startPos + Vector3.up * (eased * 2.2f);
                transform.localScale = Vector3.Lerp(startScale, Vector3.zero, eased);

                if (glyphLight != null)
                {
                    glyphLight.intensity = Mathf.Lerp(7.5f, 0f, t);
                }

                yield return null;
            }

            gameObject.SetActive(false);
        }
    }
}
