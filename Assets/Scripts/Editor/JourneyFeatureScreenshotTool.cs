using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JourneyReverse.Editor
{
    /// <summary>
    /// Unity 상단 메뉴(Journey > Capture Feature Screenshots (Auto 1~3)) 클릭 한 번으로
    /// JourneyDemo 씬에 진입해 '제작할 기능 1~3'의 실제 3D 플레이 화면 스크린샷 3종을
    /// Docs/FeatureCaptures 폴더에 자동 저장합니다.
    /// </summary>
    [InitializeOnLoad]
    public static class JourneyFeatureScreenshotTool
    {
        private const string CaptureSessionKey = "JourneyReverse_AutoCapturePending";
        private const string DemoScenePath = "Assets/Scenes/JourneyDemo.unity";

        static JourneyFeatureScreenshotTool()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("Journey/Capture Feature Screenshots (Auto 1~3)", priority = 10)]
        public static void CaptureAllFeatureScreenshots()
        {
            if (EditorApplication.isPlaying)
            {
                SpawnCaptureRunner(exitPlayModeWhenDone: false);
                return;
            }

            // JourneyDemo 씬이 열려 있지 않다면 먼저 로드(없으면 자동 생성)
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != DemoScenePath)
            {
                if (!File.Exists(DemoScenePath))
                {
                    JourneyDemoSceneBuilder.BuildDemoScene();
                }
                else
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        return;
                    }

                    EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                }
            }

            // 도메인 리로드 이후에도 자동 캡처 요청을 유지하기 위해 SessionState 사용
            SessionState.SetBool(CaptureSessionKey, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Journey/Open Feature Captures Folder", priority = 11)]
        public static void OpenFeatureCapturesFolder()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "FeatureCaptures"));
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(CaptureSessionKey, false))
            {
                SessionState.SetBool(CaptureSessionKey, false);
                SpawnCaptureRunner(exitPlayModeWhenDone: true);
            }
        }

        private static void SpawnCaptureRunner(bool exitPlayModeWhenDone)
        {
            JourneyAutoCaptureRunner existing = Object.FindFirstObjectByType<JourneyAutoCaptureRunner>();
            if (existing != null)
            {
                return;
            }

            GameObject runnerObj = new GameObject("JourneyAutoCaptureRunner");
            JourneyAutoCaptureRunner runner = runnerObj.AddComponent<JourneyAutoCaptureRunner>();
            runner.BeginCaptureSequence(exitPlayModeWhenDone);
        }
    }
}
