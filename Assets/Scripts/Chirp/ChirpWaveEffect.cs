using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 울음소리(Chirp) 발신 시 캐릭터 중심에서 목표 반경(radius)까지 퍼져 나가는
    /// 구형 파동 이펙트, 수평 공명 링, 그리고 머리 위 문양 심볼 연출을 재생합니다.
    /// </summary>
    public class ChirpWaveEffect : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("파동 연출 설정")]
        [SerializeField, Min(0.2f)] private float baseDuration = 0.65f;
        [SerializeField] private Color waveColor = new Color(1f, 0.90f, 0.52f, 0.55f);
        [SerializeField] private Color ringColor = new Color(1f, 0.97f, 0.78f, 0.95f);
        [SerializeField] private Material sharedWaveMaterial;
        [SerializeField, Range(24, 96)] private int ringSegments = 56;

        private Transform _sphereTransform;
        private Renderer _sphereRenderer;
        private LineRenderer _ringRenderer;
        private Transform _sigilTransform;
        private Renderer _sigilRenderer;

        private Material _sphereMatInstance;
        private Material _ringMatInstance;
        private Material _sigilMatInstance;

        private float _targetRadius = 8f;
        private float _duration = 0.65f;
        private float _elapsed;
        private bool _isPlaying;

        /// <summary>
        /// 계산된 파동 반경(radius)과 강도(power)에 맞춰 구형 파동 연출을 시작합니다.
        /// </summary>
        public void Play(float radius, float power)
        {
            _targetRadius = Mathf.Max(1f, radius);
            _duration = baseDuration * Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(power));
            _elapsed = 0f;
            _isPlaying = true;

            EnsureVisuals();
            UpdateVisuals(0f);
        }

        /// <summary>
        /// 에디터 씬 생성기에서 공용 투명 파동 머티리얼을 지정합니다.
        /// </summary>
        public void SetWaveMaterial(Material mat)
        {
            sharedWaveMaterial = mat;
        }

        private void Update()
        {
            if (!_isPlaying)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            UpdateVisuals(t);

            if (t >= 1f)
            {
                _isPlaying = false;
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (_sphereMatInstance != null) Destroy(_sphereMatInstance);
            if (_ringMatInstance != null) Destroy(_ringMatInstance);
            if (_sigilMatInstance != null) Destroy(_sigilMatInstance);
        }

        private void EnsureVisuals()
        {
            if (_sphereTransform != null)
            {
                return;
            }

            // 1. 반투명 구형 파동 쉘
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "WaveSphere";
            sphere.transform.SetParent(transform, false);
            Collider col = sphere.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _sphereTransform = sphere.transform;
            _sphereRenderer = sphere.GetComponent<Renderer>();
            _sphereRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _sphereRenderer.receiveShadows = false;
            _sphereMatInstance = CreateTransparentGlowMaterial(waveColor, sharedWaveMaterial);
            _sphereRenderer.sharedMaterial = _sphereMatInstance;

            // 2. 수평 확장 공명 링 (LineRenderer)
            GameObject ringObj = new GameObject("WaveRing");
            ringObj.transform.SetParent(transform, false);
            _ringRenderer = ringObj.AddComponent<LineRenderer>();
            _ringRenderer.useWorldSpace = false;
            _ringRenderer.loop = true;
            _ringRenderer.positionCount = ringSegments;
            _ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ringRenderer.receiveShadows = false;
            _ringMatInstance = CreateTransparentGlowMaterial(ringColor, sharedWaveMaterial);
            _ringRenderer.sharedMaterial = _ringMatInstance;

            // 3. 저니 특유의 머리 위 공명 문양 심볼 (마름모 큐브)
            GameObject sigil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sigil.name = "ChirpSigil";
            sigil.transform.SetParent(transform, false);
            Collider sigilCol = sigil.GetComponent<Collider>();
            if (sigilCol != null) Destroy(sigilCol);

            sigil.transform.localPosition = Vector3.up * 1.35f;
            sigil.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            _sigilTransform = sigil.transform;
            _sigilRenderer = sigil.GetComponent<Renderer>();
            _sigilRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _sigilMatInstance = CreateTransparentGlowMaterial(new Color(1f, 0.96f, 0.72f, 1f), sharedWaveMaterial);
            _sigilRenderer.sharedMaterial = _sigilMatInstance;
        }

        private void UpdateVisuals(float t)
        {
            // Ease-out 확장 곡선
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float currentRadius = Mathf.Lerp(0.35f, _targetRadius, eased);
            float fade = 1f - Mathf.Pow(t, 1.6f);

            // 1. 구형 파동 크기 및 알파 갱신 (Unity 기본 Sphere 지름은 1이므로 반경*2)
            _sphereTransform.localScale = Vector3.one * (currentRadius * 2f);
            Color sphereCol = waveColor;
            sphereCol.a = waveColor.a * fade * 0.42f;
            ApplyColor(_sphereMatInstance, sphereCol);

            // 2. 수평 공명 링 정점 및 두께 갱신
            float width = Mathf.Lerp(0.22f, 0.03f, t);
            _ringRenderer.startWidth = width;
            _ringRenderer.endWidth = width;

            for (int i = 0; i < ringSegments; i++)
            {
                float angle = (i / (float)ringSegments) * Mathf.PI * 2f;
                Vector3 pt = new Vector3(Mathf.Cos(angle) * currentRadius, 0.08f, Mathf.Sin(angle) * currentRadius);
                _ringRenderer.SetPosition(i, pt);
            }

            Color rCol = ringColor;
            rCol.a = ringColor.a * fade;
            ApplyColor(_ringMatInstance, rCol);

            // 3. 머리 위 문양 심볼 상승 및 회전 페이드
            _sigilTransform.localPosition = Vector3.up * Mathf.Lerp(1.25f, 2.35f, eased);
            _sigilTransform.Rotate(0f, 160f * Time.deltaTime, 0f, Space.World);
            float sigilScale = Mathf.Lerp(0.34f, 0.08f, t);
            _sigilTransform.localScale = Vector3.one * sigilScale;

            Color sCol = new Color(1f, 0.95f, 0.72f, fade);
            ApplyColor(_sigilMatInstance, sCol);
        }

        private static Material CreateTransparentGlowMaterial(Color initialColor, Material template)
        {
            Material mat;
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                                ?? Shader.Find("Sprites/Default")
                                ?? Shader.Find("Standard");
                mat = new Material(shader);

                // URP Unlit Transparent 설정
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            ApplyColor(mat, initialColor);
            return mat;
        }

        private static void ApplyColor(Material mat, Color color)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty(BaseColorId))
            {
                mat.SetColor(BaseColorId, color);
            }

            if (mat.HasProperty(ColorId))
            {
                mat.SetColor(ColorId, color);
            }
        }
    }
}
