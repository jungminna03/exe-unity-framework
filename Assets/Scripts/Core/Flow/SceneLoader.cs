using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

// 씬 올리기/바꾸기 + 로딩 화면 (앱 전체 스코프에 하나). CoreLoop가 자기 씬을 열 때 쓴다.
// 씬 전환은 Single 로드라 이전 씬은 자동으로 내려간다.
public class SceneLoader
{
    readonly LoadingScreen _loading;
    bool _firstLoad = true;

    public SceneLoader(LoadingScreen loading) => _loading = loading;

    // 로딩 화면으로 덮고 sceneName 씬을 연 뒤 그 씬의 SceneScope를 돌려준다.
    // 로딩 화면은 덮인 채로 둔다 → CoreLoop가 준비를 마치고 HideLoadingAsync로 걷는다.
    // 같은 씬이어도 새로 연다 (같은 씬으로 재시작 = 새 씬).
    // 예외는 첫 로드 한 번: Unity가 시작할 때 열어둔 씬이 바로 그 씬이면 로드도 로딩 화면도 없이 그대로 쓴다.
    public async UniTask<SceneScope> LoadAsync(string sceneName, CancellationToken ct)
    {
        bool reuseStartScene = _firstLoad && SceneManager.GetActiveScene().name == sceneName;
        _firstLoad = false;

        if (!reuseStartScene)
        {
            await _loading.ShowAsync(ct);

            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
                throw new InvalidOperationException($"[SceneLoader] 빌드 설정에 '{sceneName}' 씬이 없음");
            await op.ToUniTask(Progress.Create<float>(_loading.SetProgress), cancellationToken: ct);
            _loading.SetProgress(1f);
        }

        // Single 로드라 방금 연 씬이 활성 씬이다 (같은 이름의 씬을 다시 열 때도 새로 연 쪽)
        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent<SceneScope>(out var scope))
                return scope;
        }

        throw new InvalidOperationException($"[SceneLoader] '{sceneName}' 씬에 SceneScope가 없음");
    }

    // 로딩 화면 걷기. 안 덮여 있으면 바로 끝.
    public UniTask HideLoadingAsync(CancellationToken ct) => _loading.HideAsync(ct);
}
