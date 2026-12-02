using System;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;

// 앱 전체 스코프 (VContainerSettings의 Root로 지정). 씬이 바뀌어도 유지되고, 모든 SceneScope의 부모가 된다.
// 앱 전체에서 쓰는 것(MetaGame, SceneLoader, 로딩 화면, 입력 액션, 나중에 PlayerData 등)을 여기 등록한다.
// 앱 전체 라이브러리 설정(R3)도 여기서 한다.
public class RootLifetimeScope : LifetimeScope
{
    const string LoadingScreenPath = "Prefabs/UI/LoadingScreen";

    protected override void Configure(IContainerBuilder builder)
    {
        ConfigureR3();

        var loadingPrefab = Resources.Load<LoadingScreen>(LoadingScreenPath);
        if (loadingPrefab == null)
            throw new InvalidOperationException($"[RootLifetimeScope] 로딩 화면 프리팹 없음: Resources/{LoadingScreenPath}");
        builder.RegisterComponentInNewPrefab(loadingPrefab, Lifetime.Singleton).UnderTransform(transform); // 씬 넘어 유지

        // 키 할당이 담긴 입력 액션 (Project Settings > Input System Package의 Project-wide Actions = Assets/InputSystem_Actions)
        // 씬마다 있는 InputManager가 이걸 받아서 버스로 바꾼다.
        var inputActions = InputSystem.actions;
        if (inputActions == null)
            throw new InvalidOperationException("[RootLifetimeScope] Project-wide 입력 액션이 지정되지 않음 (Project Settings > Input System Package)");
        builder.RegisterInstance(inputActions);

        builder.Register<SceneLoader>(Lifetime.Singleton);
        builder.Register<MetaGame>(Lifetime.Singleton);
    }

    // R3 앱 전역 설정. 이 스코프가 모든 SceneScope의 부모라서, 어떤 씬의 구독보다도 먼저 적용된다.
    // R3는 처리 안 된 예외를 전역 핸들러로 보내고, R3.Unity의 기본 핸들러는 전부 Debug.LogException으로 찍는다.
    // 취소(OperationCanceledException)는 에러가 아니라 정상 흐름이라 로그에서 뺀다 (UniTask 기본 동작과 같음).
    // 예: 씬이 내려가면 입력 스트림이 취소로 끝난다 → InputManager.
    static void ConfigureR3()
    {
        ObservableSystem.RegisterUnhandledExceptionHandler(static e =>
        {
            if (e is OperationCanceledException) return;
            Debug.LogException(e);
        });
    }

    // VContainer는 주입만. 게임 흐름은 여기서 MetaGame을 직접 시작한다.
    void Start() => Container.Resolve<MetaGame>().RunAsync(destroyCancellationToken).Forget();
}
