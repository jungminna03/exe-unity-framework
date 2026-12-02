using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 게임 전체의 흐름 (순수 C#, 앱 전체 스코프). 씬 단위의 얕은 FSM이다.
// 상태 = CoreLoop, 전이 = CoreLoop가 반환한 SceneResult(다음에 갈 곳).
// 어디로 갈지는 각 CoreLoop가 정하고, MetaGame은 그곳의 CoreLoop를 만들어 돌린다. Quit이면 게임 종료.
public class MetaGame
{
    readonly SceneLoader _scenes;

    public MetaGame(SceneLoader scenes) => _scenes = scenes;

    public async UniTask RunAsync(CancellationToken ct)
    {
        var next = SceneResult.Title; // 첫 씬
        while (next != SceneResult.Quit)
        {
            next = next switch
            {
                SceneResult.Title  => await new TitleLoop().RunAsync(_scenes, ct),
                SceneResult.Ingame => await new IngameLoop().RunAsync(_scenes, ct),
                _ => throw new ArgumentOutOfRangeException(nameof(next), next, "MetaGame에 연결 안 된 목적지"),
            };
        }

        Quit();
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
