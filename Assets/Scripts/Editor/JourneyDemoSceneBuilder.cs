using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace JourneyReverse.Editor
{
    /// <summary>
    /// 저니(Journey) 역구현 프로토타입의 머티리얼, 프리팹, 사막 유적 데모 씬을
    /// 유니티 메뉴(Journey > Build Journey Demo Scene) 한 번으로 자동 생성합니다.
    /// </summary>
    public static class JourneyDemoSceneBuilder
    {
        private const string MaterialsDir = "Assets/Materials/Journey";
        private const string PrefabsDir = "Assets/Prefabs/Journey";
        private const string SettingsDir = "Assets/Settings";
        private const string DemoScenePath = "Assets/Scenes/JourneyDemo.unity";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private struct MaterialPalette
        {
            public Material DesertSand;
            public Material SandstoneRuin;
            public Material SandstoneDark;
            public Material TravelerCloak;
            public Material TravelerTrim;
            public Material TravelerDark;
            public Material TravelerEye;
            public Material ScarfSegment;
            public Material ClothBanner;
            public Material BridgeCloth;
            public Material LightGlyph;
            public Material ChirpWave;
            public Material GateRune;
            public Material MountainBeacon;
        }

        [MenuItem("Journey/Build Journey Demo Scene", priority = 1)]
        public static void BuildDemoScene()
        {
            EnsureDirectories();
            MaterialPalette palette = CreateMaterials();

            // 공용 프리팹 생성
            ChirpWaveEffect wavePrefab = CreateChirpWavePrefab(palette);
            GameObject lightGlyphPrefab = CreateLightGlyphPrefab(palette);
            GameObject clothBannerPrefab = CreateClothBannerPrefab(palette);

            // 새 씬 생성 및 저니 사막 분위기 설정
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureAtmosphereAndLighting();
            CreatePostProcessingVolume();

            // 1. 사막 지형, 유적, 협곡, 원경 설산 랜드마크 배치
            GameObject envRoot = new GameObject("--- Environment ---");
            BuildDesertLevelGeometry(envRoot.transform, palette);

            // 2. 플레이어 (붉은 망토 여행자) 배치 및 프리팹 저장
            GameObject player = CreateTravelerPlayer(palette, wavePrefab);
            player.transform.position = new Vector3(0f, 1.05f, -6f);
            player.transform.rotation = Quaternion.identity;

            string playerPrefabPath = $"{PrefabsDir}/TravelerPlayer.prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(player, playerPrefabPath, InteractionMode.AutomatedAction);

            JourneyFlightController flightController = player.GetComponent<JourneyFlightController>();

            // 3. 3인칭 비행 카메라 구성
            GameObject camObj = new GameObject("Main Camera") { tag = "MainCamera" };
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.91f, 0.69f, 0.45f, 1f);
            cam.farClipPlane = 450f;
            cam.fieldOfView = 58f;
            camObj.AddComponent<AudioListener>();

            UniversalAdditionalCameraData urpCamData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;

            JourneyCameraController camController = camObj.AddComponent<JourneyCameraController>();
            camController.SetTarget(player.transform, flightController);
            camObj.transform.position = new Vector3(0f, 4.2f, -14f);
            camObj.transform.LookAt(player.transform.position + Vector3.up * 1.5f);

            // 4. 빛의 문양 (스카프 확장 아이템) 배치
            GameObject glyphRoot = new GameObject("--- Light Glyphs (Scarf Expand) ---");
            SpawnPrefabInstance(lightGlyphPrefab, glyphRoot.transform, "LightGlyph_01_Courtyard", new Vector3(0f, 1.35f, 3.5f));
            SpawnPrefabInstance(lightGlyphPrefab, glyphRoot.transform, "LightGlyph_02_RuinPillar", new Vector3(6.8f, 4.8f, 52f));
            SpawnPrefabInstance(lightGlyphPrefab, glyphRoot.transform, "LightGlyph_03_SanctuaryReward", new Vector3(0f, 2.5f, 86f));

            // 5. 공명 기믹 구역 1: 협곡 천 다리 (천 3개 공명 -> 다리 펼침)
            GameObject puzzleRoot = new GameObject("--- Resonance Puzzles ---");
            ResonanceGate canyonBridgeGate = BuildCanyonBridgeZone(puzzleRoot.transform, clothBannerPrefab, palette);

            // 6. 공명 기믹 구역 2: 성소 신전 문 (높은 유적 천 2개 공명 -> 신전 문 개방)
            ResonanceGate sanctuaryDoorGate = BuildSanctuaryDoorZone(puzzleRoot.transform, clothBannerPrefab, palette);

            // 7. 보조 에너지 충전용 자유 천 오브젝트 (비행 연습 및 공중 충전용)
            GameObject helperCloth1 = SpawnPrefabInstance(clothBannerPrefab, puzzleRoot.transform, "ClothBanner_FreeRecharge_Start", new Vector3(4.2f, 0f, 4.5f));
            helperCloth1.transform.rotation = Quaternion.Euler(0f, -25f, 0f);
            GameObject helperCloth2 = SpawnPrefabInstance(clothBannerPrefab, puzzleRoot.transform, "ClothBanner_FreeRecharge_Plateau", new Vector3(0f, 1.0f, 57.5f));
            helperCloth2.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // 8. 미니멀 데모 HUD 오브젝트
            GameObject hudObj = new GameObject("JourneyHUD");
            hudObj.AddComponent<JourneyHUD>();

            // 참조 변경 마킹 후 씬 저장 및 빌드 세팅 등록
            EditorUtility.SetDirty(canyonBridgeGate);
            EditorUtility.SetDirty(sanctuaryDoorGate);
            EditorUtility.SetDirty(camController);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, DemoScenePath);
            AddSceneToBuildSettings(DemoScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = player;
            Debug.Log("[Journey] 데모 씬 생성 완료! Play 버튼을 눌러 사막 비행과 울음소리 공명을 테스트해 보세요: " + DemoScenePath);
        }

        [MenuItem("Journey/Open Journey Demo Scene", priority = 2)]
        public static void OpenDemoScene()
        {
            if (File.Exists(DemoScenePath))
            {
                EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            }
            else
            {
                BuildDemoScene();
            }
        }

        private static void EnsureDirectories()
        {
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Journey");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "Journey");
            EnsureFolder("Assets", "Scenes");
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static MaterialPalette CreateMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

            MaterialPalette p = new MaterialPalette
            {
                DesertSand = CreateOrUpdateLitMat("Mat_DesertSand", urpLit, new Color(0.89f, 0.67f, 0.40f, 1f), 0.16f, 0f, false, Color.black),
                SandstoneRuin = CreateOrUpdateLitMat("Mat_SandstoneRuin", urpLit, new Color(0.73f, 0.50f, 0.32f, 1f), 0.12f, 0f, false, Color.black),
                SandstoneDark = CreateOrUpdateLitMat("Mat_SandstoneDark", urpLit, new Color(0.45f, 0.30f, 0.22f, 1f), 0.10f, 0f, false, Color.black),
                TravelerCloak = CreateOrUpdateLitMat("Mat_TravelerCloak", urpLit, new Color(0.78f, 0.15f, 0.11f, 1f), 0.18f, 0f, false, Color.black),
                TravelerTrim = CreateOrUpdateLitMat("Mat_TravelerTrim", urpLit, new Color(0.95f, 0.78f, 0.32f, 1f), 0.45f, 0.2f, true, new Color(1.1f, 0.75f, 0.20f, 1f)),
                TravelerDark = CreateOrUpdateLitMat("Mat_TravelerDark", urpLit, new Color(0.08f, 0.06f, 0.07f, 1f), 0.1f, 0f, false, Color.black),
                TravelerEye = CreateOrUpdateLitMat("Mat_TravelerEye", urpLit, Color.white, 0.5f, 0f, true, new Color(3.2f, 3.0f, 2.4f, 1f)),
                ScarfSegment = CreateOrUpdateLitMat("Mat_ScarfSegment", urpLit, new Color(0.84f, 0.21f, 0.14f, 1f), 0.22f, 0f, true, new Color(2.4f, 1.5f, 0.45f, 1f)),
                ClothBanner = CreateOrUpdateLitMat("Mat_ClothBanner", urpLit, new Color(0.68f, 0.63f, 0.56f, 1f), 0.15f, 0f, true, new Color(0.03f, 0.025f, 0.02f, 1f)),
                BridgeCloth = CreateOrUpdateLitMat("Mat_BridgeCloth", urpLit, new Color(0.84f, 0.24f, 0.14f, 1f), 0.25f, 0f, true, new Color(1.6f, 0.95f, 0.32f, 1f)),
                LightGlyph = CreateOrUpdateLitMat("Mat_LightGlyph", urpLit, new Color(1f, 0.94f, 0.72f, 1f), 0.6f, 0.1f, true, new Color(3.2f, 2.45f, 0.95f, 1f)),
                GateRune = CreateOrUpdateLitMat("Mat_GateRune", urpLit, new Color(0.28f, 0.24f, 0.22f, 1f), 0.2f, 0f, true, Color.black),
                MountainBeacon = CreateOrUpdateLitMat("Mat_MountainBeacon", urpLit, new Color(1f, 0.96f, 0.82f, 1f), 0.2f, 0f, true, new Color(3.6f, 2.85f, 1.35f, 1f)),
                ChirpWave = CreateOrUpdateTransparentMat("Mat_ChirpWave", urpUnlit, new Color(1f, 0.92f, 0.58f, 0.52f))
            };

            return p;
        }

        private static Material CreateOrUpdateLitMat(
            string matName,
            Shader shader,
            Color baseColor,
            float smoothness,
            float metallic,
            bool enableEmission,
            Color emissionColor)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor(BaseColorId, baseColor);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, metallic);

            if (enableEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emissionColor);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTransparentMat(string matName, Shader shader, Color color)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor(BaseColorId, color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static ChirpWaveEffect CreateChirpWavePrefab(MaterialPalette palette)
        {
            GameObject temp = new GameObject("ChirpWaveEffect");
            ChirpWaveEffect fx = temp.AddComponent<ChirpWaveEffect>();
            fx.SetWaveMaterial(palette.ChirpWave);

            string path = $"{PrefabsDir}/ChirpWaveEffect.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab.GetComponent<ChirpWaveEffect>();
        }

        private static GameObject CreateLightGlyphPrefab(MaterialPalette palette)
        {
            GameObject root = new GameObject("LightGlyph");
            SphereCollider trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.65f;

            // 회전하는 빛의 문양 코어
            GameObject core = new GameObject("GlyphCore");
            core.transform.SetParent(root.transform, false);

            GameObject diamondA = CreatePrimitiveChild(core.transform, "DiamondOuter", PrimitiveType.Cube, Vector3.zero, new Vector3(45f, 45f, 0f), new Vector3(0.75f, 0.75f, 0.75f), palette.LightGlyph, false);
            GameObject diamondB = CreatePrimitiveChild(core.transform, "DiamondInner", PrimitiveType.Cube, Vector3.zero, new Vector3(0f, 45f, 45f), new Vector3(0.42f, 1.35f, 0.42f), palette.LightGlyph, false);
            GameObject beam = CreatePrimitiveChild(root.transform, "LightBeam", PrimitiveType.Cylinder, new Vector3(0f, 4.5f, 0f), Vector3.zero, new Vector3(0.14f, 4.8f, 0.14f), palette.ChirpWave, false);
            beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject lightObj = new GameObject("GlyphLight");
            lightObj.transform.SetParent(root.transform, false);
            Light ptLight = lightObj.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1f, 0.85f, 0.45f, 1f);
            ptLight.range = 10f;
            ptLight.intensity = 3.2f;

            LightGlyph glyph = root.AddComponent<LightGlyph>();
            glyph.ConfigureVisuals(
                core.transform,
                new[] { diamondA.GetComponent<Renderer>(), diamondB.GetComponent<Renderer>() },
                ptLight
            );

            string path = $"{PrefabsDir}/LightGlyph.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateClothBannerPrefab(MaterialPalette palette)
        {
            GameObject root = new GameObject("ClothBanner");
            SphereCollider trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.6f, 0f);
            trigger.radius = 3.3f;

            // 석재 받침대 및 기둥
            CreatePrimitiveChild(root.transform, "PedestalBase", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(1.5f, 0.5f, 1.5f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root.transform, "BannerPole", PrimitiveType.Cylinder, new Vector3(0f, 2.25f, 0f), Vector3.zero, new Vector3(0.16f, 2.0f, 0.16f), palette.SandstoneDark, true);
            CreatePrimitiveChild(root.transform, "Crossbar", PrimitiveType.Cube, new Vector3(0f, 4.1f, 0f), Vector3.zero, new Vector3(1.85f, 0.15f, 0.18f), palette.SandstoneDark, false);

            // 바람에 펄럭이는 3가닥 천 리본
            List<Renderer> clothRenderers = new List<Renderer>();
            List<Transform> clothStrips = new List<Transform>();
            float[] xOffsets = { -0.58f, 0f, 0.58f };
            float[] stripLengths = { 2.55f, 3.05f, 2.45f };

            for (int i = 0; i < xOffsets.Length; i++)
            {
                GameObject pivot = new GameObject($"ClothStripPivot_{i}");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localPosition = new Vector3(xOffsets[i], 4.02f, 0.12f);

                GameObject strip = CreatePrimitiveChild(
                    pivot.transform,
                    $"ClothStripMesh_{i}",
                    PrimitiveType.Cube,
                    new Vector3(0f, -stripLengths[i] * 0.5f, 0f),
                    Vector3.zero,
                    new Vector3(0.42f, stripLengths[i], 0.05f),
                    palette.ClothBanner,
                    false
                );

                clothRenderers.Add(strip.GetComponent<Renderer>());
                clothStrips.Add(pivot.transform);
            }

            GameObject lightObj = new GameObject("ClothGlowLight");
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 2.6f, 0.35f);
            Light ptLight = lightObj.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1f, 0.68f, 0.28f, 1f);
            ptLight.range = 10f;
            ptLight.intensity = 0f;
            ptLight.enabled = false;

            ClothInteractable cloth = root.AddComponent<ClothInteractable>();
            cloth.ConfigureVisuals(clothRenderers, clothStrips, ptLight);

            string path = $"{PrefabsDir}/ClothBanner.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateTravelerPlayer(MaterialPalette palette, ChirpWaveEffect wavePrefab)
        {
            GameObject player = new GameObject("TravelerPlayer") { tag = "Player" };

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1.0f, 0f);
            cc.height = 2.0f;
            cc.radius = 0.42f;
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;

            // 비주얼 루트 (비행/주행 시 기울기 연출용)
            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(player.transform, false);

            // 다리 (어두운 실루엣)
            CreatePrimitiveChild(visualRoot.transform, "LegLeft", PrimitiveType.Capsule, new Vector3(-0.14f, 0.42f, 0f), Vector3.zero, new Vector3(0.16f, 0.42f, 0.16f), palette.TravelerDark, false);
            CreatePrimitiveChild(visualRoot.transform, "LegRight", PrimitiveType.Capsule, new Vector3(0.14f, 0.42f, 0f), Vector3.zero, new Vector3(0.16f, 0.42f, 0.16f), palette.TravelerDark, false);

            // 붉은 망토 본체 & 황금 자수 테두리
            CreatePrimitiveChild(visualRoot.transform, "CloakLower", PrimitiveType.Cylinder, new Vector3(0f, 0.88f, 0f), Vector3.zero, new Vector3(0.76f, 0.46f, 0.76f), palette.TravelerCloak, false);
            CreatePrimitiveChild(visualRoot.transform, "CloakUpper", PrimitiveType.Capsule, new Vector3(0f, 1.24f, 0f), Vector3.zero, new Vector3(0.66f, 0.56f, 0.62f), palette.TravelerCloak, false);
            CreatePrimitiveChild(visualRoot.transform, "CloakGoldHem", PrimitiveType.Cylinder, new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.80f, 0.045f, 0.80f), palette.TravelerTrim, false);

            // 두건 및 빛나는 눈
            CreatePrimitiveChild(visualRoot.transform, "HeadDark", PrimitiveType.Sphere, new Vector3(0f, 1.66f, 0.02f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), palette.TravelerDark, false);
            CreatePrimitiveChild(visualRoot.transform, "HoodShell", PrimitiveType.Capsule, new Vector3(0f, 1.72f, -0.04f), new Vector3(-12f, 0f, 0f), new Vector3(0.46f, 0.34f, 0.48f), palette.TravelerCloak, false);
            CreatePrimitiveChild(visualRoot.transform, "EyeLeft", PrimitiveType.Sphere, new Vector3(-0.07f, 1.67f, 0.18f), Vector3.zero, new Vector3(0.055f, 0.055f, 0.055f), palette.TravelerEye, false);
            CreatePrimitiveChild(visualRoot.transform, "EyeRight", PrimitiveType.Sphere, new Vector3(0.07f, 1.67f, 0.18f), Vector3.zero, new Vector3(0.055f, 0.055f, 0.055f), palette.TravelerEye, false);

            // 목 둘레 스카프 칼라 (ScarfEnergy 직접 발광 연동)
            GameObject scarfCollar = CreatePrimitiveChild(visualRoot.transform, "ScarfCollar", PrimitiveType.Cylinder, new Vector3(0f, 1.44f, 0f), Vector3.zero, new Vector3(0.56f, 0.09f, 0.56f), palette.ScarfSegment, false);

            // 스카프 앵커 (뒤로 흩날리는 다중 세그먼트 스카프 시작점)
            GameObject scarfAnchor = new GameObject("ScarfAnchor");
            scarfAnchor.transform.SetParent(visualRoot.transform, false);
            scarfAnchor.transform.localPosition = new Vector3(0f, 1.42f, -0.26f);

            // 울음소리 차징 시 커지는 빛 오라
            GameObject chargeAura = CreatePrimitiveChild(visualRoot.transform, "ChirpChargeAura", PrimitiveType.Sphere, new Vector3(0f, 1.25f, 0f), Vector3.zero, new Vector3(1.1f, 1.1f, 1.1f), palette.ChirpWave, false);
            chargeAura.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 핵심 시스템 컴포넌트 부착 및 연결
            ScarfEnergy scarfEnergy = player.AddComponent<ScarfEnergy>();
            scarfEnergy.RegisterScarfRenderer(scarfCollar.GetComponent<Renderer>());

            JourneyFlightController flightController = player.AddComponent<JourneyFlightController>();
            SerializedObject flightSo = new SerializedObject(flightController);
            flightSo.FindProperty("visualRoot").objectReferenceValue = visualRoot.transform;
            flightSo.FindProperty("scarfEnergy").objectReferenceValue = scarfEnergy;
            flightSo.ApplyModifiedPropertiesWithoutUndo();

            ScarfVisual scarfVisual = player.AddComponent<ScarfVisual>();
            scarfVisual.ConfigureReferences(scarfEnergy, flightController, scarfAnchor.transform, palette.ScarfSegment);

            ChirpEmitter chirpEmitter = player.AddComponent<ChirpEmitter>();
            chirpEmitter.ConfigureVisuals(scarfCollar.transform, wavePrefab, chargeAura.transform);

            return player;
        }

        private static void ConfigureAtmosphereAndLighting()
        {
            // 사막 석양 태양광
            GameObject sunObj = new GameObject("Directional Light (Desert Sun)");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.87f, 0.66f, 1f);
            sun.intensity = 1.85f;
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(27f, -28f, 0f);

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.95f, 0.74f, 0.48f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.84f, 0.56f, 0.34f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.25f, 0.16f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.91f, 0.69f, 0.45f, 1f);
            RenderSettings.fogDensity = 0.0052f;
        }

        private static void CreatePostProcessingVolume()
        {
            string profilePath = $"{SettingsDir}/JourneyVolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.active = true;
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.62f);
            bloom.scatter.Override(0.68f);

            if (!profile.TryGet(out Tonemapping tone))
            {
                tone = profile.Add<Tonemapping>(true);
            }
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.active = true;
            vignette.intensity.Override(0.18f);

            EditorUtility.SetDirty(profile);

            GameObject volObj = new GameObject("Global Volume (Journey Bloom)");
            Volume vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void BuildDesertLevelGeometry(Transform root, MaterialPalette palette)
        {
            // 1. 시작 광장 지반 (z = -18 ~ 24)
            CreatePrimitiveChild(root, "Ground_StartCourtyard", PrimitiveType.Cube, new Vector3(0f, -1f, 3f), Vector3.zero, new Vector3(44f, 2f, 42f), palette.DesertSand, true);

            // 완만한 모래 언덕 (슬라이딩과 입체감 연출)
            CreatePrimitiveChild(root, "Dune_LeftSlope", PrimitiveType.Cube, new Vector3(-16f, 0.6f, 6f), new Vector3(0f, 8f, -11f), new Vector3(14f, 2.2f, 34f), palette.DesertSand, true);
            CreatePrimitiveChild(root, "Dune_RightSlope", PrimitiveType.Cube, new Vector3(16.5f, 0.8f, 8f), new Vector3(0f, -7f, 12f), new Vector3(14f, 2.4f, 36f), palette.DesertSand, true);
            CreatePrimitiveChild(root, "Dune_BackRidge", PrimitiveType.Cube, new Vector3(0f, 1.8f, -17f), new Vector3(16f, 0f, 0f), new Vector3(46f, 2.5f, 12f), palette.DesertSand, true);

            // 시작 구역 고대 유적 기둥 & 비행용 단차 플랫폼
            CreatePrimitiveChild(root, "GlyphPedestal_Start", PrimitiveType.Cube, new Vector3(0f, 0.25f, 3.5f), Vector3.zero, new Vector3(2.8f, 0.5f, 2.8f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "RuinPlatform_ElevatedBanner", PrimitiveType.Cube, new Vector3(-5.2f, 1.9f, 18.5f), Vector3.zero, new Vector3(6.2f, 3.8f, 5.8f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "RuinRamp_ElevatedBanner", PrimitiveType.Cube, new Vector3(-11.35f, 1.65f, 18.5f), new Vector3(0f, 0f, 29f), new Vector3(7.4f, 0.7f, 4.4f), palette.SandstoneRuin, true);

            // 장식용 고대 석주 아치
            BuildRuinArch(root, "CourtyardArch_Right", new Vector3(9.5f, 0f, 11f), 0f, palette);
            BuildRuinPillar(root, "Pillar_L1", new Vector3(-12.5f, 0f, -1f), 6.5f, palette);
            BuildRuinPillar(root, "Pillar_R1", new Vector3(12.5f, 0f, -2f), 5.2f, palette);
            BuildRuinPillar(root, "Pillar_CliffL", new Vector3(-7.5f, 0f, 23.2f), 7.8f, palette);
            BuildRuinPillar(root, "Pillar_CliffR", new Vector3(7.5f, 0f, 23.2f), 7.8f, palette);

            // 2. 협곡 바닥 (깊은 모래 계곡)
            CreatePrimitiveChild(root, "CanyonFloor_Deep", PrimitiveType.Cube, new Vector3(0f, -12f, 34f), Vector3.zero, new Vector3(90f, 2f, 28f), palette.SandstoneDark, true);

            // 3. 두 번째 고원: 성소 앞마당 (z = 44 ~ 94, 상단 y = 1.0)
            CreatePrimitiveChild(root, "Ground_SanctuaryPlateau", PrimitiveType.Cube, new Vector3(0f, -0.5f, 69f), Vector3.zero, new Vector3(48f, 3f, 50f), palette.DesertSand, true);

            // 성소 고원의 2단 유적 발판 (스카프 비행과 공중 충전 체험용)
            CreatePrimitiveChild(root, "PlateauPillar_Glyph", PrimitiveType.Cube, new Vector3(6.8f, 2.0f, 52f), Vector3.zero, new Vector3(3.4f, 4.0f, 3.4f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "ShrinePlatform_Left", PrimitiveType.Cube, new Vector3(-10.5f, 1.6f, 62f), Vector3.zero, new Vector3(6.5f, 3.2f, 6.5f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "ShrineRamp_Left", PrimitiveType.Cube, new Vector3(-10.5f, 1.85f, 55.8f), new Vector3(-20f, 0f, 0f), new Vector3(4.2f, 0.7f, 6.6f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "ShrineMonolith_RightHigh", PrimitiveType.Cube, new Vector3(10.5f, 3.1f, 66f), Vector3.zero, new Vector3(6.5f, 6.2f, 6.5f), palette.SandstoneRuin, true);

            // 성소 좌우 외벽
            CreatePrimitiveChild(root, "SanctuaryWall_Left", PrimitiveType.Cube, new Vector3(-12.5f, 5.5f, 78f), Vector3.zero, new Vector3(16f, 11f, 3.2f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "SanctuaryWall_Right", PrimitiveType.Cube, new Vector3(12.5f, 5.5f, 78f), Vector3.zero, new Vector3(16f, 11f, 3.2f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(root, "SanctuaryLintel_Top", PrimitiveType.Cube, new Vector3(0f, 10.2f, 78f), Vector3.zero, new Vector3(12f, 2.4f, 3.8f), palette.SandstoneDark, true);

            // 4. 저니 상징: 원경의 갈라진 성산(Mountain)과 수직 빛기둥 랜드마크
            GameObject mountainRoot = new GameObject("DistantMountainLandmark");
            mountainRoot.transform.SetParent(root, false);
            mountainRoot.transform.position = new Vector3(0f, -6f, 185f);

            CreatePrimitiveChild(mountainRoot.transform, "PeakLeft", PrimitiveType.Cube, new Vector3(-22f, 26f, 0f), new Vector3(0f, 12f, -24f), new Vector3(42f, 72f, 34f), palette.SandstoneDark, false);
            CreatePrimitiveChild(mountainRoot.transform, "PeakRight", PrimitiveType.Cube, new Vector3(22f, 26f, 0f), new Vector3(0f, -12f, 24f), new Vector3(42f, 72f, 34f), palette.SandstoneDark, false);
            GameObject skyBeam = CreatePrimitiveChild(mountainRoot.transform, "SummitSkyBeacon", PrimitiveType.Cylinder, new Vector3(0f, 65f, 2f), Vector3.zero, new Vector3(2.8f, 80f, 2.8f), palette.MountainBeacon, false);
            skyBeam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static ResonanceGate BuildCanyonBridgeZone(Transform parent, GameObject clothBannerPrefab, MaterialPalette palette)
        {
            GameObject zone = new GameObject("Zone1_CanyonBridgeGate");
            zone.transform.SetParent(parent, false);
            zone.transform.position = new Vector3(0f, 0f, 24f);

            // 연동 천 오브젝트 3개 배치
            List<ClothInteractable> linkedCloths = new List<ClothInteractable>
            {
                SpawnClothBanner(clothBannerPrefab, zone.transform, "BridgeCloth_01_LeftAlcove", new Vector3(-9.2f, 0f, 10.5f), 32f),
                SpawnClothBanner(clothBannerPrefab, zone.transform, "BridgeCloth_02_RightArch", new Vector3(9.5f, 0f, 11.0f), -35f),
                SpawnClothBanner(clothBannerPrefab, zone.transform, "BridgeCloth_03_ElevatedRuin", new Vector3(-5.2f, 3.8f, 18.5f), 15f)
            };

            // 절벽 입구의 공명 진행도 룬 스톤 3개
            List<Renderer> runes = new List<Renderer>();
            float[] runeX = { -2.4f, 0f, 2.4f };
            for (int i = 0; i < runeX.Length; i++)
            {
                CreatePrimitiveChild(zone.transform, $"BridgeRunePillar_{i + 1}", PrimitiveType.Cube, new Vector3(runeX[i], 0.9f, -1.2f), Vector3.zero, new Vector3(0.75f, 1.8f, 0.75f), palette.SandstoneDark, true);
                GameObject runeGem = CreatePrimitiveChild(zone.transform, $"BridgeRuneGem_{i + 1}", PrimitiveType.Cube, new Vector3(runeX[i], 2.25f, -1.2f), new Vector3(45f, 45f, 0f), new Vector3(0.45f, 0.45f, 0.45f), palette.GateRune, false);
                runes.Add(runeGem.GetComponent<Renderer>());
            }

            // 협곡(z = 24 ~ 44, y = 0.0 -> 1.0)을 완만하게 가로지르는 7단 천 다리 세그먼트
            List<Transform> bridgeSegments = new List<Transform>();
            const int segmentCount = 7;
            for (int i = 0; i < segmentCount; i++)
            {
                float progress = i / (float)(segmentCount - 1);
                float localZ = Mathf.Lerp(1.5f, 18.6f, progress);
                float localY = Mathf.Lerp(0.02f, 0.92f, progress);
                GameObject seg = CreatePrimitiveChild(
                    zone.transform,
                    $"BridgeClothSegment_{i + 1:00}",
                    PrimitiveType.Cube,
                    new Vector3(0f, localY, localZ),
                    new Vector3(-2.8f, 0f, 0f),
                    new Vector3(4.8f, 0.28f, 2.95f),
                    palette.BridgeCloth,
                    true
                );
                bridgeSegments.Add(seg.transform);
            }

            ResonanceGate gate = zone.AddComponent<ResonanceGate>();
            gate.ConfigureAsBridge("협곡 천 다리", linkedCloths, bridgeSegments, runes);
            return gate;
        }

        private static ResonanceGate BuildSanctuaryDoorZone(Transform parent, GameObject clothBannerPrefab, MaterialPalette palette)
        {
            GameObject zone = new GameObject("Zone2_SanctuaryDoorGate");
            zone.transform.SetParent(parent, false);
            zone.transform.position = new Vector3(0f, 1.0f, 78f);

            // 연동 천 오브젝트 2개 (좌측 유적 단상 + 우측 높은 석주 — 비행/활강 필요)
            List<ClothInteractable> linkedCloths = new List<ClothInteractable>
            {
                SpawnClothBanner(clothBannerPrefab, zone.transform, "SanctuaryCloth_01_LeftShrine", new Vector3(-10.5f, 3.2f, 62f), 45f),
                SpawnClothBanner(clothBannerPrefab, zone.transform, "SanctuaryCloth_02_RightMonolith", new Vector3(10.5f, 6.2f, 66f), -45f)
            };

            // 문 상단 공명 룬 표시기 2개
            List<Renderer> runes = new List<Renderer>();
            float[] runeX = { -1.8f, 1.8f };
            for (int i = 0; i < runeX.Length; i++)
            {
                GameObject rune = CreatePrimitiveChild(zone.transform, $"DoorRune_{i + 1}", PrimitiveType.Cube, new Vector3(runeX[i], 9.2f, -2.05f), new Vector3(0f, 0f, 45f), new Vector3(0.95f, 0.95f, 0.28f), palette.GateRune, false);
                runes.Add(rune.GetComponent<Renderer>());
            }

            // 좌/우 신전 석문
            GameObject leftDoor = CreatePrimitiveChild(zone.transform, "SanctuaryDoor_Left", PrimitiveType.Cube, new Vector3(-2.25f, 4.2f, 0f), Vector3.zero, new Vector3(4.4f, 8.4f, 1.4f), palette.SandstoneDark, true);
            GameObject rightDoor = CreatePrimitiveChild(zone.transform, "SanctuaryDoor_Right", PrimitiveType.Cube, new Vector3(2.25f, 4.2f, 0f), Vector3.zero, new Vector3(4.4f, 8.4f, 1.4f), palette.SandstoneDark, true);

            // 문 개방 시 점등되는 성소 내부 빛기둥
            GameObject beacon = CreatePrimitiveChild(zone.transform, "SanctuaryCompletionBeacon", PrimitiveType.Cylinder, new Vector3(0f, 12f, 8.5f), Vector3.zero, new Vector3(1.1f, 12f, 1.1f), palette.MountainBeacon, false);
            beacon.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            ResonanceGate gate = zone.AddComponent<ResonanceGate>();
            gate.ConfigureAsDoor(
                "성소 신전 문",
                linkedCloths,
                leftDoor.transform,
                rightDoor.transform,
                new Vector3(-4.1f, 0f, 0f),
                new Vector3(4.1f, 0f, 0f),
                runes,
                beacon
            );

            return gate;
        }

        private static ClothInteractable SpawnClothBanner(
            GameObject prefab,
            Transform parent,
            string instanceName,
            Vector3 worldPos,
            float yRot)
        {
            GameObject instance = SpawnPrefabInstance(prefab, parent, instanceName, worldPos);
            instance.transform.rotation = Quaternion.Euler(0f, yRot, 0f);
            return instance.GetComponent<ClothInteractable>();
        }

        private static GameObject SpawnPrefabInstance(GameObject prefab, Transform parent, string name, Vector3 worldPos)
        {
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.name = name;
            obj.transform.position = worldPos;
            return obj;
        }

        private static void BuildRuinArch(Transform parent, string name, Vector3 pos, float yRot, MaterialPalette palette)
        {
            GameObject arch = new GameObject(name);
            arch.transform.SetParent(parent, false);
            arch.transform.position = pos;
            arch.transform.rotation = Quaternion.Euler(0f, yRot, 0f);

            CreatePrimitiveChild(arch.transform, "ColLeft", PrimitiveType.Cube, new Vector3(-2.6f, 3.0f, 0f), Vector3.zero, new Vector3(1.1f, 6.0f, 1.1f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(arch.transform, "ColRight", PrimitiveType.Cube, new Vector3(2.6f, 3.0f, 0f), Vector3.zero, new Vector3(1.1f, 6.0f, 1.1f), palette.SandstoneRuin, true);
            CreatePrimitiveChild(arch.transform, "TopBeam", PrimitiveType.Cube, new Vector3(0f, 6.2f, 0f), Vector3.zero, new Vector3(6.8f, 1.0f, 1.4f), palette.SandstoneDark, true);
        }

        private static void BuildRuinPillar(Transform parent, string name, Vector3 pos, float height, MaterialPalette palette)
        {
            CreatePrimitiveChild(parent, name, PrimitiveType.Cube, pos + Vector3.up * (height * 0.5f), Vector3.zero, new Vector3(1.6f, height, 1.6f), palette.SandstoneRuin, true);
        }

        private static GameObject CreatePrimitiveChild(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material material,
            bool keepCollider)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = Quaternion.Euler(localEuler);
            obj.transform.localScale = localScale;

            if (!keepCollider && obj.TryGetComponent<Collider>(out Collider col))
            {
                Object.DestroyImmediate(col);
            }

            if (material != null && obj.TryGetComponent<Renderer>(out Renderer rend))
            {
                rend.sharedMaterial = material;
            }

            return obj;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
