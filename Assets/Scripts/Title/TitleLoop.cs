using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using VContainer;

// 타이틀: 씬 UI와 BGM을 띄우고 Submit(Enter) = 인게임으로, Cancel(Esc) = 게임 종료.
public class TitleLoop : CoreLoop
{
    protected override string SceneName => "Title";

    UIManager _ui;
    SoundManager _sound;
    InputManager _input;

    [Inject]
    void Construct(UIManager ui, SoundManager sound, InputManager input)
    {
        _ui = ui;
        _sound = sound;
        _input = input;
    }

    // 로딩 화면 뒤에서 씬 UI와 BGM까지 준비 → 걷히면 바로 완성된 화면
    protected override async UniTask PrepareAsync(CancellationToken ct)
    {
        await _ui.SetSceneUIAsync("TitleSceneUI", ct);
        await _sound.PlayBgmAsync("TitleBGM", ct);
    }

    protected override async UniTask<SceneResult> OnRunAsync(CancellationToken ct)
    {
        // 입력을 "갈 곳"으로 바꾼 뒤, 먼저 눌린 쪽 하나
        return await Observable.Merge(
            _input.Submit.Select(_ => SceneResult.Ingame),
            _input.Cancel.Select(_ => SceneResult.Quit)
        ).FirstAsync(ct);
    }
}
