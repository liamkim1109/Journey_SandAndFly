using System.Collections;
using System.IO;
using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 보고서의 '제작할 기능 1~3' 항목에 첨부할 실제 Unity 3D 플레이 화면 스크린샷 3종을
    /// 자동으로 연출·촬영하여 Docs/FeatureCaptures 폴더에 저장합니다.
    /// </summary>
    public class JourneyAutoCaptureRunner : MonoBehaviour
    {
        private bool _exitPlayModeOnFinish = true;
        private JourneyFlightController _flight;
        private ScarfEnergy _scarfEnergy;
        private ChirpEmitter _chirp;
        private JourneyCameraController _camController;
        private UnityEngine.Camera _mainCam;

        public void BeginCaptureSequence(bool exitPlayModeWhenDone)
        {
            _exitPlayModeOnFinish = exitPlayModeWhenDone;
            StartCoroutine(CaptureSequenceRoutine());
        }

        private void OnDestroy()
        {
            RestoreOverrides();
        }

        private IEnumerator CaptureSequenceRoutine()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "FeatureCaptures"));
            Directory.CreateDirectory(outDir);

            _flight = FindFirstObjectByType<JourneyFlightController>();
            _scarfEnergy = FindFirstObjectByType<ScarfEnergy>();
            _chirp = FindFirstObjectByType<ChirpEmitter>();
            _camController = FindFirstObjectByType<JourneyCameraController>();
            _mainCam = UnityEngine.Camera.main;

            if (_flight == null || _scarfEnergy == null || _chirp == null || _mainCam == null)
            {
                Debug.LogError("[Journey] JourneyDemo 씬에 필수 플레이어/카메라 오브젝트가 없습니다. 먼저 Journey > Build Journey Demo Scene을 실행해 주세요.");
                FinishAndCleanup(outDir);
                yield break;
            }

            if (_camController != null)
            {
                _camController.ExternalCameraOverride = true;
            }

            // 씬 초기화 안정화 대기
            yield return new WaitForSeconds(0.25f);

            // =========================================================================
            // SHOT 1: 제작할 기능 1 — 스카프 확장 및 공중 비행/활강 이동
            // =========================================================================
            string shot1Path = Path.Combine(outDir, "제작할기능_1_스카프비행.png");
            yield return StartCoroutine(StageAndCaptureFlightShot(shot1Path));

            // =========================================================================
            // SHOT 2: 제작할 기능 2 — 울음소리 파동 차징 및 범위 탐색
            // =========================================================================
            string shot2Path = Path.Combine(outDir, "제작할기능_2_울음소리파동.png");
            yield return StartCoroutine(StageAndCaptureChirpShot(shot2Path));

            // =========================================================================
            // SHOT 3: 제작할 기능 3 — 천 오브젝트 공명 충전 및 협곡 천 다리 개방
            // =========================================================================
            string shot3Path = Path.Combine(outDir, "제작할기능_3_천공명_다리개방.png");
            yield return StartCoroutine(StageAndCaptureResonanceBridgeShot(shot3Path));

            Debug.Log("[Journey] 제작할 기능 1~3 실제 플레이 화면 자동 캡처 완료!\n"
                      + $" - {shot1Path}\n"
                      + $" - {shot2Path}\n"
                      + $" - {shot3Path}");

            FinishAndCleanup(shot3Path);
        }

        private IEnumerator StageAndCaptureFlightShot(string outputPath)
        {
            // 문양 2회 수집 상태로 스카프 길이·최대 에너지 확장 (Lv.3)
            _scarfEnergy.ExpandScarf();
            _scarfEnergy.ExpandScarf();

            TeleportPlayer(new Vector3(-1.2f, 2.8f, -2.5f), Quaternion.Euler(0f, 12f, 0f));
            _flight.SetCaptureMotionOverride(true, true, new Vector3(1.1f, 2.1f, 6.8f));

            // 0.65초 동안 실제 활강 및 에너지 소모 시뮬레이션으로 스카프 궤적과 발광 비율 연출
            float duration = 0.65f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                _scarfEnergy.ConsumeEnergy(72f * dt);

                Vector3 p = _flight.transform.position;
                _mainCam.fieldOfView = 65f;
                _mainCam.transform.position = p + new Vector3(-3.6f, 1.35f, -5.4f);
                _mainCam.transform.LookAt(p + new Vector3(0.4f, 1.05f, 1.6f));
                yield return null;
            }

            // 촬영 직전 프레임 고정 및 캡처
            yield return StartCoroutine(CaptureFrame(outputPath));
            _flight.SetCaptureMotionOverride(false, false, Vector3.zero);
        }

        private IEnumerator StageAndCaptureChirpShot(string outputPath)
        {
            // 좌측 유적 천 배너(BridgeCloth_01) 근처 광장에 플레이어 배치
            Vector3 playerPos = new Vector3(-4.2f, 0.1f, 9.2f);
            TeleportPlayer(playerPos, Quaternion.Euler(0f, -72f, 0f));
            _flight.SetCaptureMotionOverride(true, false, Vector3.zero);

            // 파동 구형 이펙트·수평 링·머리 위 심볼·반응하는 천 배너가 한눈에 들어오는 광각 구도
            _mainCam.fieldOfView = 60f;
            _mainCam.transform.position = new Vector3(4.8f, 9.8f, -4.5f);
            _mainCam.transform.LookAt(new Vector3(-4.8f, 1.8f, 9.5f));

            yield return new WaitForSeconds(0.15f);

            // 실제 ChirpEmitter.EmitChirpWave() + Physics.OverlapSphere 실행
            _chirp.TriggerProgrammaticChirp(0.68f);

            // 구형 파동과 링이 천 오브젝트(약 5.2m)를 감싸며 화면 안에 꽉 차게 퍼지는 최적 타이밍 대기
            yield return new WaitForSeconds(0.17f);

            yield return StartCoroutine(CaptureFrame(outputPath));
            _flight.SetCaptureMotionOverride(false, false, Vector3.zero);
        }

        private IEnumerator StageAndCaptureResonanceBridgeShot(string outputPath)
        {
            // Zone1 협곡 천 다리 연동 천 오브젝트 3개 모두 공명 활성화 -> 옵저버 패턴으로 다리 펼침 발동
            GameObject zone1 = GameObject.Find("Zone1_CanyonBridgeGate");
            if (zone1 != null)
            {
                ClothInteractable[] zoneCloths = zone1.GetComponentsInChildren<ClothInteractable>(true);
                for (int i = 0; i < zoneCloths.Length; i++)
                {
                    if (zoneCloths[i] != null && !zoneCloths[i].IsActivated)
                    {
                        zoneCloths[i].OnChirpReceived(1.0f);
                    }
                }
            }
            else
            {
                // 씬 이름이 바뀐 경우 폴백으로 전체 천 활성화
                ClothInteractable[] allCloths = FindObjectsByType<ClothInteractable>(FindObjectsSortMode.None);
                for (int i = 0; i < allCloths.Length; i++)
                {
                    if (allCloths[i] != null && !allCloths[i].IsActivated)
                    {
                        allCloths[i].OnChirpReceived(1.0f);
                    }
                }
            }

            // 절벽 입구에서 펼쳐지는 천 다리를 바라보는 여행자 배치 및 에너지 완전 충전 연출
            TeleportPlayer(new Vector3(-2.1f, 0.1f, 21.2f), Quaternion.Euler(0f, 14f, 0f));
            _flight.SetCaptureMotionOverride(true, false, Vector3.zero);
            _scarfEnergy.RechargeEnergy(_scarfEnergy.MaxEnergy);

            // 천 다리 7단 세그먼트가 순차적으로 모두 펼쳐질 때까지 대기
            _mainCam.fieldOfView = 62f;
            _mainCam.transform.position = new Vector3(6.8f, 6.8f, 15.2f);
            _mainCam.transform.LookAt(new Vector3(-0.4f, 1.3f, 33.0f));

            yield return new WaitForSeconds(1.85f);

            yield return StartCoroutine(CaptureFrame(outputPath));
            _flight.SetCaptureMotionOverride(false, false, Vector3.zero);
        }

        private IEnumerator CaptureFrame(string fullPath)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(fullPath, 2);

            // 비동기 PNG 파일 기록 완료 대기
            float timeout = 2.0f;
            float waited = 0f;
            while (waited < timeout)
            {
                yield return new WaitForSeconds(0.15f);
                waited += 0.15f;
                if (File.Exists(fullPath) && new FileInfo(fullPath).Length > 1024)
                {
                    break;
                }
            }

            yield return new WaitForSeconds(0.2f);
        }

        private void TeleportPlayer(Vector3 position, Quaternion rotation)
        {
            CharacterController cc = _flight.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            _flight.transform.SetPositionAndRotation(position, rotation);
            if (cc != null) cc.enabled = true;
        }

        private void RestoreOverrides()
        {
            if (_flight != null)
            {
                _flight.SetCaptureMotionOverride(false, false, Vector3.zero);
            }

            if (_camController != null)
            {
                _camController.ExternalCameraOverride = false;
            }
        }

        private void FinishAndCleanup(string revealPath)
        {
            RestoreOverrides();

#if UNITY_EDITOR
            if (_exitPlayModeOnFinish)
            {
                UnityEditor.EditorApplication.isPlaying = false;
            }

            if (!string.IsNullOrEmpty(revealPath))
            {
                UnityEditor.EditorUtility.RevealInFinder(revealPath);
            }
#endif
            Destroy(gameObject);
        }
    }
}
