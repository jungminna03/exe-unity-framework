# exe-unity-framework

Unity 6 · VContainer · UniTask · R3로 만든 씬 단위 게임 프레임워크. 소규모 게임용 프레임워크를 만들어 봤다. PC 디펜스 게임 project.exe 에서 프레임워크 프로그래밍을 맡아 만든 부분을 따로 떼어 냈다.

**설계 이유와 구조 설명: [기술 노트 — project.exe](https://jungminna03.github.io/diary/2026-12-02-project-exe/)**

![스코프 구조](docs/images/scope-structure.svg)

- `MetaGame`(순수 C#)이 씬 단위의 얕은 FSM을 돌린다. 상태는 씬마다 하나인 `CoreLoop`, 전이는 `CoreLoop` 가 반환한 `SceneResult`(다음에 갈 곳)다.
- 앱 전체에서 쓰는 것은 `RootLifetimeScope`, 씬 전용 매니저 넷(Resource · UI · Sound · Input)은 씬마다 하나인 `SceneScope` 에 등록한다. 씬이 내려가면 같이 정리된다.
- 입력은 액션 하나 = R3 스트림 하나인 이벤트 버스, UI 구독은 `WhileOpen` 으로 수명을 관리한다.

## 요구 사항

| | 버전 |
| --- | --- |
| Unity | 6000.3.10f1 |
| [VContainer](https://github.com/hadashiA/VContainer) | 1.19.0 |
| [UniTask](https://github.com/Cysharp/UniTask) | 2.5.11 |
| [R3](https://github.com/Cysharp/R3) · R3.Unity | 1.3.1 (R3 본체는 [NuGetForUnity](https://github.com/GlitchEnzo/NuGetForUnity) 4.5.0으로 설치) |
| Input System | 1.18.0 |
| uGUI | 2.0.0 |

이 저장소의 프로젝트는 URP 템플릿에서 시작했지만, 프레임워크 코드와 데모 씬은 URP를 쓰지 않는다.

## 시작하기

1. 저장소를 받고 Unity Hub에서 저장소 폴더를 연다 (Unity 6000.3.10f1). 의존 패키지는 `Packages/manifest.json` 과 `Assets/packages.config` 로 들어온다.
2. `Assets/Scenes/Title.unity` 를 열고 플레이한다.

| 씬 | 입력 |
| --- | --- |
| Title | Enter → Ingame, Esc → 게임 종료 |
| Ingame | Esc → "타이틀로 돌아가시겠습니까?" 팝업. 예(Enter) → Title, 아니오(Esc) → 계속 |

## Unity 패키지로 가져오기

[Releases](https://github.com/jungminna03/exe-unity-framework/releases) 의 `exe-unity-framework_0.1.0.unitypackage` 에는 `Assets/Scripts` 전체와 데모 씬 · UI 프리팹 · 데모 소리 · VContainer 설정 · 입력 액션이 들어 있다. `MetaGame` 이 씬의 `CoreLoop` 를 직접 만들기 때문에 Core만 따로 떼면 컴파일되지 않는다.

1. 의존 패키지를 먼저 설치한다. Package Manager > + > Install package from git URL 에 차례로 넣는다.
   ```
   https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.19.0
   https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11
   https://github.com/GlitchEnzo/NuGetForUnity.git?path=/src/NuGetForUnity#v4.5.0
   ```
   NuGet > Manage NuGet Packages 에서 `R3` 를 설치한 뒤, R3.Unity를 git URL로 설치한다.
   ```
   https://github.com/Cysharp/R3.git?path=src/R3.Unity/Assets/R3.Unity#1.3.1
   ```
2. Assets > Import Package > Custom Package 로 `.unitypackage` 를 가져온다. `Assets/InputSystem_Actions.inputactions` 가 이미 있으면 겹칠 수 있다. 자기 입력 액션을 쓰고 있다면 이 파일은 체크를 풀고, 쓰던 액션 에셋에 `UI/Submit` · `UI/Cancel` · `Player/Pause` 를 추가한다.
3. Tools > Demo > Build Demo Assets 를 한 번 실행한다. `VContainerSettings` 를 Preloaded Assets 에 등록하고, Build Settings 의 씬 목록을 Title · Ingame 으로 바꾼다 (기존 목록은 덮어쓴다).
4. Project Settings > Input System Package 의 Project-wide Actions 가 위 세 액션이 있는 에셋인지 확인한다.
5. `Assets/Scenes/Title.unity` 를 열고 플레이한다.

## 폴더

| 폴더 | 들어가는 것 |
| --- | --- |
| `Assets/Scripts/Core` | 프레임워크: 흐름 · 스코프 · UI · 입력 · 사운드 · 리소스 |
| `Assets/Scripts/Title`, `Ingame` | 씬마다 하나. 그 씬의 CoreLoop와 그 씬에서만 쓰는 UI 스크립트 |
| `Assets/Scripts/Utils` | 여러 씬이 같이 쓰는 것 (`ConfirmPopup`) |
| `Assets/Resources/Prefabs/UI/{Scene,Popup}` | UI 프리팹. 이름 = 그 UI의 스크립트 이름 |
| `Assets/Resources/Sounds/{BGM,SFX}` | 소리 (데모 소리는 사인파로 만든 임시 소리) |
| `Assets/Editor/DemoSetup.cs` | 데모 에셋 생성기. 없는 에셋만 만든다 |

## 씬 흐름

![씬 흐름](docs/images/scene-fsm.svg)

`CoreLoop.RunAsync` 가 씬 하나의 순서를 고정한다. 각 씬은 `PrepareAsync` 와 `OnRunAsync` 만 채운다.

![CoreLoop 순서](docs/images/coreloop-steps.svg)

### 새 씬 추가

1. 씬을 만들고 루트에 `SceneScope` 컴포넌트를 붙인 오브젝트를 하나 둔다. Build Settings 에 씬을 추가한다.
2. `Assets/Scripts/<씬 이름>/` 에 `CoreLoop` 를 상속한 Loop를 만든다.

   ```csharp
   using System.Threading;
   using Cysharp.Threading.Tasks;
   using R3;
   using VContainer;

   public class ShopLoop : CoreLoop
   {
       protected override string SceneName => "Shop";

       UIManager _ui;
       InputManager _input;

       [Inject]
       void Construct(UIManager ui, InputManager input)
       {
           _ui = ui;
           _input = input;
       }

       // 로딩 화면 뒤에서 준비. 이게 끝나야 로딩 화면이 걷힌다
       protected override async UniTask PrepareAsync(CancellationToken ct)
       {
           await _ui.SetSceneUIAsync("ShopSceneUI", ct);
       }

       // 화면이 보인 뒤의 흐름. 다음에 갈 곳을 반환한다
       protected override async UniTask<SceneResult> OnRunAsync(CancellationToken ct)
       {
           await _input.Cancel.FirstAsync(ct);
           return SceneResult.Title;
       }
   }
   ```
3. `SceneResult` 에 값을 하나 추가하고, `MetaGame.RunAsync` 의 `switch` 에 한 줄을 추가한다.

   ```csharp
   SceneResult.Shop => await new ShopLoop().RunAsync(_scenes, ct),
   ```

## UI

- UI 프리팹 루트에는 `UIScene` 또는 `UIPopup` 을 상속한 그 UI의 스크립트가 있어야 한다. 하는 일이 없어도 둔다. 없으면 `UIManager` 가 만들지 않는다.
- 씬 UI는 씬당 하나, 팝업은 스택 + 풀링. 팝업 핸들 = 캔버스 `sortingOrder` 라서 나중에 연 팝업이 항상 위에 온다.
- 팝업은 풀링되므로 초기화와 구독은 `OnEnable` 에서 하고, 구독에는 `.AddTo(WhileOpen)` 을 붙인다. 닫힐 때 프레임워크가 비운다.

```csharp
void OnEnable()
{
    _input.Cancel.Subscribe(_ => Close()).AddTo(WhileOpen);
}
```

## 입력

![입력 흐름](docs/images/input-bus.svg)

새 입력은 `InputSystem_Actions` 에 액션을 추가하고, `InputManager` 에 속성 하나와 `Link` 한 줄을 추가한다. 마우스 · 터치로 UI를 누르는 건 uGUI가 처리한다.

## 매니저 요약

씬마다 하나씩 `SceneScope` 에 등록되고, `[Inject]` 로 받아 쓴다.

| 매니저 | 주요 API |
| --- | --- |
| `UIManager` | `SetSceneUIAsync(key)` · `PopupUIAsync(key)` → 핸들 · `GetUI<T>(handle)` · `Close()` · `Close(handle)` · `CloseAll()` · `PreloadPopupsAsync(ct, keys)` |
| `SoundManager` | `PlayBgmAsync(key)` · `StopBgm()` · `PlaySfx(key)` → 핸들 · `StopSfx(handle)` · `StopAllSfx()` · `PreloadSfxAsync(ct, keys)` |
| `InputManager` | `Submit` · `Cancel` · `Pause` (`Observable<Unit>`) |
| `ResourceManager` | `LoadAsync<T>(key)` · `TryGet<T>(key, out asset)` · `PreloadAsync<T>(ct, keys)` |

이 씬에서 쓸 팝업 · 효과음은 `PrepareAsync` 에서 미리 로드해 두면 열 때 · 울릴 때 바로 나온다. 미리 로드하지 않으면 에디터 · 개발 빌드에서 경고가 남는다.

## 라이선스

[MIT](LICENSE)
