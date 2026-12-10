using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JourneyReverse
{
    /// <summary>
    /// 스카프 에너지, 울음소리 차징 게이지, 공명 관문 진행도를 깔끔하게 표시하는
    /// 미니멀 데모 HUD입니다. H 키로 화면의 모든 UI를 숨겨 저니 특유의 무UI 몰입 화면도 확인할 수 있습니다.
    /// </summary>
    public class JourneyHUD : MonoBehaviour
    {
        [Header("연동 대상 (미지정 시 자동 탐색)")]
        [SerializeField] private ScarfEnergy scarfEnergy;
        [SerializeField] private JourneyFlightController flightController;
        [SerializeField] private ChirpEmitter chirpEmitter;
        [SerializeField] private List<ResonanceGate> trackedGates = new List<ResonanceGate>();

        [Header("표시 설정")]
        [SerializeField] private bool showHud = true;

        private InputAction _toggleHudAction;
        private InputAction _screenshotAction;
        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private Font _uiFont;

        private string _toastMessage;
        private float _toastTimer;

        private void Awake()
        {
            _toggleHudAction = new InputAction("ToggleHUD", InputActionType.Button);
            _toggleHudAction.AddBinding("<Keyboard>/h");

            _screenshotAction = new InputAction("ManualScreenshot", InputActionType.Button);
            _screenshotAction.AddBinding("<Keyboard>/f12");
        }

        private void OnEnable()
        {
            _toggleHudAction?.Enable();
            _screenshotAction?.Enable();
        }

        private void OnDisable()
        {
            _toggleHudAction?.Disable();
            _screenshotAction?.Disable();
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            _toggleHudAction?.Dispose();
            _screenshotAction?.Dispose();
            if (_whiteTex != null)
            {
                Destroy(_whiteTex);
            }
        }

        private void Start()
        {
            AutoResolveReferences();
            SubscribeEvents();
        }

        private void Update()
        {
            if (_toggleHudAction != null && _toggleHudAction.WasPressedThisFrame())
            {
                showHud = !showHud;
            }

            if (_screenshotAction != null && _screenshotAction.WasPressedThisFrame())
            {
                CaptureManualScreenshot();
            }

            if (_toastTimer > 0f)
            {
                _toastTimer = Mathf.Max(0f, _toastTimer - Time.deltaTime);
            }
        }

        private void CaptureManualScreenshot()
        {
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Docs", "FeatureCaptures"));
            System.IO.Directory.CreateDirectory(dir);
            string fileName = $"ManualShot_{System.DateTime.Now:HHmmss}.png";
            string fullPath = System.IO.Path.Combine(dir, fileName);
            ScreenCapture.CaptureScreenshot(fullPath, 2);
            ShowToast($"스크린샷 저장됨: Docs/FeatureCaptures/{fileName}");
            Debug.Log($"[Journey] 수동 스크린샷 저장: {fullPath}");
        }

        private void AutoResolveReferences()
        {
            if (scarfEnergy == null) scarfEnergy = FindFirstObjectByType<ScarfEnergy>();
            if (flightController == null) flightController = FindFirstObjectByType<JourneyFlightController>();
            if (chirpEmitter == null) chirpEmitter = FindFirstObjectByType<ChirpEmitter>();

            if (trackedGates.Count == 0)
            {
                ResonanceGate[] gates = FindObjectsByType<ResonanceGate>(FindObjectsSortMode.None);
                trackedGates.AddRange(gates);
            }
        }

        private void SubscribeEvents()
        {
            if (scarfEnergy != null)
            {
                scarfEnergy.OnScarfExpanded += HandleScarfExpanded;
            }

            for (int i = 0; i < trackedGates.Count; i++)
            {
                if (trackedGates[i] != null)
                {
                    trackedGates[i].OnGateOpened += HandleGateOpened;
                }
            }
        }

        private void UnsubscribeEvents()
        {
            if (scarfEnergy != null)
            {
                scarfEnergy.OnScarfExpanded -= HandleScarfExpanded;
            }

            for (int i = 0; i < trackedGates.Count; i++)
            {
                if (trackedGates[i] != null)
                {
                    trackedGates[i].OnGateOpened -= HandleGateOpened;
                }
            }
        }

        private void HandleScarfExpanded(int level, float newMax)
        {
            if (level > 1)
            {
                ShowToast($"빛의 문양 획득! 스카프 확장 Lv.{level} (최대 에너지 {newMax:0})");
            }
        }

        private void HandleGateOpened(ResonanceGate gate)
        {
            if (gate != null)
            {
                ShowToast($"공명 완료! [{gate.GateName}] 개방됨");
            }
        }

        private void ShowToast(string message)
        {
            _toastMessage = message;
            _toastTimer = 3.2f;
        }

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_uiFont == null)
            {
                _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Segoe UI", "Arial" }, 15);
                if (_uiFont == null)
                {
                    _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
            }

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    font = _uiFont,
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(1f, 0.94f, 0.78f, 1f) }
                };
            }

            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    font = _uiFont,
                    fontSize = 14,
                    normal = { textColor = new Color(0.97f, 0.94f, 0.88f, 0.96f) }
                };
            }

            if (_smallStyle == null)
            {
                _smallStyle = new GUIStyle(GUI.skin.label)
                {
                    font = _uiFont,
                    fontSize = 12,
                    normal = { textColor = new Color(0.92f, 0.86f, 0.76f, 0.88f) }
                };
            }
        }

        private void OnGUI()
        {
            if (!showHud)
            {
                return;
            }

            EnsureStyles();

            DrawStatusCard();
            DrawChirpChargeIndicator();
            DrawToastBanner();
            DrawControlsHint();
        }

        private void DrawStatusCard()
        {
            float panelWidth = 310f;
            float gateRows = trackedGates.Count;
            float panelHeight = 108f + gateRows * 24f;
            Rect cardRect = new Rect(20f, 20f, panelWidth, panelHeight);

            DrawRect(cardRect, new Color(0.11f, 0.06f, 0.04f, 0.68f));
            DrawBorder(cardRect, new Color(0.95f, 0.72f, 0.35f, 0.45f), 1.5f);

            float y = cardRect.y + 12f;
            float x = cardRect.x + 14f;
            float innerW = panelWidth - 28f;

            string flightTag = (flightController != null && flightController.IsFlying) ? "  [비행 중]" : "";
            int level = scarfEnergy != null ? scarfEnergy.ScarfLevel : 1;
            GUI.Label(new Rect(x, y, innerW, 24f), $"스카프 비행 에너지  Lv.{level}{flightTag}", _titleStyle);
            y += 28f;

            // 스카프 에너지 바
            float ratio = scarfEnergy != null ? scarfEnergy.EnergyRatio : 0f;
            float cur = scarfEnergy != null ? scarfEnergy.CurrentEnergy : 0f;
            float max = scarfEnergy != null ? scarfEnergy.MaxEnergy : 100f;

            Rect barBg = new Rect(x, y, innerW, 18f);
            DrawRect(barBg, new Color(0.24f, 0.14f, 0.10f, 0.88f));
            Rect barFill = new Rect(x + 2f, y + 2f, (innerW - 4f) * ratio, 14f);
            Color fillCol = Color.Lerp(new Color(0.75f, 0.24f, 0.14f, 1f), new Color(1f, 0.82f, 0.35f, 1f), ratio);
            DrawRect(barFill, fillCol);
            y += 22f;

            GUI.Label(new Rect(x, y, innerW, 20f), $"에너지: {cur:0} / {max:0}  ({ratio * 100f:0}%)", _smallStyle);
            y += 26f;

            // 공명 관문 진행도
            for (int i = 0; i < trackedGates.Count; i++)
            {
                ResonanceGate gate = trackedGates[i];
                if (gate == null)
                {
                    continue;
                }

                string statusText = gate.IsOpened
                    ? $"{gate.GateName}: 개방 완료!"
                    : $"{gate.GateName}: 천 공명 {gate.ActivatedCount} / {gate.RequiredCount}";

                Color prevColor = _bodyStyle.normal.textColor;
                _bodyStyle.normal.textColor = gate.IsOpened
                    ? new Color(1f, 0.88f, 0.42f, 1f)
                    : new Color(0.94f, 0.90f, 0.84f, 0.95f);
                GUI.Label(new Rect(x, y, innerW, 22f), statusText, _bodyStyle);
                _bodyStyle.normal.textColor = prevColor;
                y += 24f;
            }
        }

        private void DrawChirpChargeIndicator()
        {
            if (chirpEmitter == null || !chirpEmitter.IsCharging)
            {
                return;
            }

            float w = 240f;
            float h = 50f;
            Rect rect = new Rect((Screen.width - w) * 0.5f, Screen.height - 130f, w, h);

            DrawRect(rect, new Color(0.11f, 0.06f, 0.04f, 0.72f));
            DrawBorder(rect, new Color(1f, 0.85f, 0.45f, 0.65f), 1.5f);

            float ratio = chirpEmitter.ChargeRatio;
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 6f, w - 24f, 20f),
                $"울음소리 차징 중...  반경 {chirpEmitter.PreviewRadius:0.0}m",
                _smallStyle
            );

            Rect barBg = new Rect(rect.x + 12f, rect.y + 29f, w - 24f, 11f);
            DrawRect(barBg, new Color(0.24f, 0.16f, 0.10f, 0.9f));
            DrawRect(new Rect(barBg.x + 1f, barBg.y + 1f, (barBg.width - 2f) * ratio, barBg.height - 2f), new Color(1f, 0.92f, 0.55f, 1f));
        }

        private void DrawToastBanner()
        {
            if (_toastTimer <= 0f || string.IsNullOrEmpty(_toastMessage))
            {
                return;
            }

            float alpha = Mathf.Clamp01(_toastTimer);
            float w = 420f;
            float h = 38f;
            Rect rect = new Rect((Screen.width - w) * 0.5f, 26f, w, h);

            DrawRect(rect, new Color(0.14f, 0.08f, 0.04f, 0.78f * alpha));
            DrawBorder(rect, new Color(1f, 0.82f, 0.36f, 0.7f * alpha), 1.5f);

            GUIStyle centered = new GUIStyle(_titleStyle) { alignment = TextAnchor.MiddleCenter };
            centered.normal.textColor = new Color(1f, 0.95f, 0.78f, alpha);
            GUI.Label(rect, _toastMessage, centered);
        }

        private void DrawControlsHint()
        {
            float w = 680f;
            float h = 32f;
            Rect rect = new Rect(20f, Screen.height - h - 18f, Mathf.Min(w, Screen.width - 40f), h);

            DrawRect(rect, new Color(0.10f, 0.06f, 0.04f, 0.62f));
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 22f),
                "WASD 이동  |  Space(유지) 점프·비행  |  E / 좌클릭 울음소리  |  우클릭·Tab 시점  |  R 리셋  |  H HUD  |  F12 캡처",
                _smallStyle
            );
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        private void DrawBorder(Rect rect, Color color, float thickness)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }
    }
}
