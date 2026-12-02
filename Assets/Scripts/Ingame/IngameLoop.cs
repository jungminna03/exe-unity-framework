using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using VContainer;

// 인게임: 씬 UI와 BGM을 띄우고, Pause(Esc) = "타이틀로 돌아가시겠습니까?" 팝업. 예 → 타이틀로, 아니오 → 계속.
public class IngameLoop : CoreLoop
{
    protected override string SceneName => "Ingame";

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

    protected override async UniTask PrepareAsync(CancellationToken ct)
    {
        await _ui.SetSceneUIAsync("IngameSceneUI", ct);
        await _sound.PlayBgmAsync("IngameBGM", ct);

        // 이 씬에서 쓸 팝업·효과음은 미리 로드 → 열 때·울릴 때 바로 (나중에 폴더·라벨 규칙으로 자동화 예정)
        await UniTask.WhenAll(
            _ui.PreloadPopupsAsync(ct, "ConfirmPopup"),
            _sound.PreloadSfxAsync(ct, "PopupOpen"));

        // 데모: 무거운 준비(데이터 로드, 적 배치 등) 흉내. 끝날 때까지 로딩 화면이 덮고 있다.
        await UniTask.Delay(TimeSpan.FromSeconds(1), cancellationToken: ct);
    }

    protected override async UniTask<SceneResult> OnRunAsync(CancellationToken ct)
    {
        while (true)
        {
            await _input.Pause.FirstAsync(ct);

            var popup = _ui.GetUI<ConfirmPopup>(await _ui.PopupUIAsync("ConfirmPopup", ct));
            if (await popup.AskAsync("타이틀로 돌아가시겠습니까?", ct))
                return SceneResult.Title;
        }
    }
}
