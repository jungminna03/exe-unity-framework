using System.Threading;
using Cysharp.Threading.Tasks;

// 씬 하나 안의 흐름 (순수 C#). MetaGame이 new로 만들고 RunAsync의 결과를 기다린다.
// RunAsync: 자기 씬을 연다(로딩 화면이 덮음) → 그 씬의 스코프가 [Inject]를 채워준다
//           → PrepareAsync(로딩 화면 뒤에서 준비) → 로딩 화면 걷힘 → OnRunAsync(씬 안의 흐름) → 다음에 갈 곳 반환.
public abstract class CoreLoop
{
    // 이 CoreLoop가 돌아갈 씬 (빌드 설정에 있어야 함)
    protected abstract string SceneName { get; }

    public async UniTask<SceneResult> RunAsync(SceneLoader scenes, CancellationToken ct)
    {
        var scope = await scenes.LoadAsync(SceneName, ct); // 로딩 화면이 덮은 채로 돌아온다

        // 씬 전용(UIManager 등)과 앱 전체(RootLifetimeScope에 등록한 것) 둘 다 여기서 들어온다
        scope.Container.Inject(this);

        // 씬이 먼저 사라지면(플레이 중지 등) 씬 안의 대기도 같이 취소
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct, scope.destroyCancellationToken);
        await PrepareAsync(cts.Token);            // 로딩 화면 뒤에서 준비
        await scenes.HideLoadingAsync(cts.Token); // 준비가 끝나야 걷힌다
        return await OnRunAsync(cts.Token);
    }

    // 로딩 화면 뒤에서 하는 준비 (씬 UI 띄우기, 이 씬에서 쓸 팝업·효과음 미리 로드, 데이터 로드, 배치 등). 이게 끝나야 로딩 화면이 걷힌다.
    protected virtual UniTask PrepareAsync(CancellationToken ct) => UniTask.CompletedTask;

    // 화면이 보인 뒤의 흐름. 다음에 갈 곳을 반환하면 MetaGame이 그곳의 CoreLoop를 돌린다.
    protected abstract UniTask<SceneResult> OnRunAsync(CancellationToken ct);
}
