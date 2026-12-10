# Journey (저니) 핵심 시스템 역구현 — 스카프 비행 & 울음소리 공명

> **작성자:** 김도원 (학번: 202634226)  
> **개발 환경:** Unity 6000.3.10f1 (URP 17.3.0 / New Input System 1.18.0 / C#)  
> **대상 게임:** *Journey* (thatgamecompany)

---

## 1. 프로젝트 개요

*Journey*의 핵심 탐험 플레이 루프를 구성하는 **스카프 비행 에너지 시스템**과 **울음소리(Chirp) 공명 상호작용 시스템**을 하나의 유기적인 구조로 통합하여 Unity로 역구현한 프로토타입입니다.

- **빛의 문양 수집 (`LightGlyph` → `ScarfEnergy.ExpandScarf`)**: 문양 획득 시 최대 비행 에너지(`maxEnergy`)와 물리적 스카프 길이가 영구 확장됩니다.
- **스카프 비행 & 활강 (`JourneyFlightController` + `ScarfVisual`)**: 공중에서 점프 키를 유지하면 `ScarfEnergy`를 프레임당 소모하며 상승·활강하고, 남은 에너지 비율이 스카프 세그먼트의 HDR 발광(Emission)으로 실시간 표현됩니다.
- **울음소리 차징 & 범위 공명 (`ChirpEmitter` → `IChirpInteractable`)**: 울음소리 키 유지 시간(`chargeTime`)에 비례해 파동 반경(`radius`)과 강도(`power`)가 커지며, `Physics.OverlapSphere`로 반경 내 공명 오브젝트를 탐색합니다.
- **천 오브젝트 충전 & 옵저버 기믹 (`ClothInteractable` → `ResonanceGate`)**: 울음소리로 활성화된 천 오브젝트는 주변 플레이어의 스카프 에너지를 빠르게 충전(`RechargeEnergy`)함과 동시에 `OnActivated` 이벤트를 발행해 협곡 천 다리를 펼치거나 성소 신전 문을 개방합니다.

---

## 2. 핵심 스크립트 구성

| 보고서 항목 | 스크립트 | 역할 |
| :--- | :--- | :--- |
| **코드 설명 1-1** | [`Assets/Scripts/Flight/ScarfEnergy.cs`](Assets/Scripts/Flight/ScarfEnergy.cs) | `currentEnergy`/`maxEnergy` 관리, `ExpandScarf`·`ConsumeEnergy`·`RechargeEnergy` 클램핑 및 발광 강도 갱신 |
| **코드 설명 1-2** | [`Assets/Scripts/Flight/JourneyFlightController.cs`](Assets/Scripts/Flight/JourneyFlightController.cs) | `CharacterController` 기반 지상 이동·점프·공중 비행/활강 및 에너지 소진 시 자연 하강 물리 |
| **코드 설명 2-1** | [`Assets/Scripts/Chirp/ChirpEmitter.cs`](Assets/Scripts/Chirp/ChirpEmitter.cs) | `chargeTime` 누적, `radius` 보간, 구형 파동 이펙트 재생, `Physics.OverlapSphere` 탐색 및 쿨타임/중복 제어 |
| **코드 설명 3-1** | [`Assets/Scripts/Chirp/IChirpInteractable.cs`](Assets/Scripts/Chirp/IChirpInteractable.cs)<br>[`Assets/Scripts/Interactables/ClothInteractable.cs`](Assets/Scripts/Interactables/ClothInteractable.cs) | 공명 인터페이스 추상화, 천 활성화·발광 전환, 트리거 영역 내 `ScarfEnergy.RechargeEnergy` 호출, `OnActivated` 발행 |
| **코드 설명 3-2** | [`Assets/Scripts/Interactables/ResonanceGate.cs`](Assets/Scripts/Interactables/ResonanceGate.cs) | 옵저버 패턴으로 여러 `ClothInteractable.OnActivated` 구독, 조건 충족 시 협곡 천 다리 펼침 / 신전 문 개방 |
| **보조/연출** | [`ScarfVisual.cs`](Assets/Scripts/Flight/ScarfVisual.cs), [`ChirpWaveEffect.cs`](Assets/Scripts/Chirp/ChirpWaveEffect.cs), [`LightGlyph.cs`](Assets/Scripts/Interactables/LightGlyph.cs), [`JourneyCameraController.cs`](Assets/Scripts/Camera/JourneyCameraController.cs), [`JourneyAudioSynthesizer.cs`](Assets/Scripts/Audio/JourneyAudioSynthesizer.cs), [`JourneyHUD.cs`](Assets/Scripts/UI/JourneyHUD.cs) | 다중 세그먼트 스카프 물리·발광, 파동 링 VFX, 빛의 문양, 3인칭 비행 카메라, 5음계 프로시저럴 사운드, 미니멀 HUD |
| **에디터 툴** | [`Assets/Scripts/Editor/JourneyDemoSceneBuilder.cs`](Assets/Scripts/Editor/JourneyDemoSceneBuilder.cs)<br>[`Assets/Scripts/Editor/JourneyFeatureScreenshotTool.cs`](Assets/Scripts/Editor/JourneyFeatureScreenshotTool.cs) | `Journey > Build Journey Demo Scene` 원클릭 데모 씬 생성 및 `Journey > Capture Feature Screenshots (Auto 1~3)` 기능 1~3 자동 플레이 캡처 |

---

## 3. 실행 방법 및 조작법

1. Unity `6000.3.10f1` 이상에서 프로젝트를 엽니다.
2. `Assets/Scenes/JourneyDemo.unity` 씬을 열거나 상단 메뉴 **`Journey > Build Journey Demo Scene`**을 실행합니다.
3. **Play** 버튼을 눌러 테스트합니다. *(보고서용 기능 1~3 자동 캡처는 상단 메뉴 **`Journey > Capture Feature Screenshots (Auto 1~3)`** 클릭)*

| 입력 | 기능 |
| :--- | :--- |
| `W A S D` / 방향키 | 이동 (모래 경사면 하강 슬라이딩 포함) |
| `Space` (유지) | 점프 / 공중 상승·활강 비행 (스카프 에너지 소모) |
| `E` / `F` / `마우스 좌클릭` (길게 누른 뒤 뗌) | 울음소리(Chirp) 파동 차징 및 발신 |
| `마우스 우클릭 드래그` / `Tab` | 3인칭 시점 회전 / 커서 잠금 토글 (`Esc` 해제) |
| `H` / `R` / `F12` | HUD 숨김·표시 / 시작 위치 초기화 / 수동 스크린샷 저장 |

---

## 4. 구현 실행 화면 및 핵심 코드 캡처

### 제작할 기능 1~3 실제 실행 화면 (`Docs/FeatureCaptures/`)
- `Docs/FeatureCaptures/제작할기능_1_스카프비행.png` — 스카프 확장(Lv.3) 및 공중 활강·발광 시각화
- `Docs/FeatureCaptures/제작할기능_2_울음소리파동.png` — 울음소리 구형 파동·수평 공명 링 및 주변 천 공명
- `Docs/FeatureCaptures/제작할기능_3_천공명_다리개방.png` — 3개 룬 점등 및 옵저버 기반 협곡 천 다리 개방

### 핵심 코드 캡처 (`Docs/CodeCaptures/`)
- `Docs/CodeCaptures/코드설명_1-1_ScarfEnergy.png`
- `Docs/CodeCaptures/코드설명_1-2_JourneyFlightController.png`
- `Docs/CodeCaptures/코드설명_2-1_ChirpEmitter.png`
- `Docs/CodeCaptures/코드설명_3-1_IChirpInteractable_ClothInteractable.png`
- `Docs/CodeCaptures/코드설명_3-2_ResonanceGate.png`
