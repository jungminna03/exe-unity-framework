using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

// 예/아니오 팝업. AskAsync로 묻고 답(예 = true)을 기다린다. 답하면 스스로 닫힌다.
// 예: 예 버튼 / Submit(Enter), 아니오: 아니오 버튼 / Cancel(Esc)
public class ConfirmPopup : UIPopup
{
    [SerializeField] Text message = null;
    [SerializeField] Button yesButton = null;
    [SerializeField] Button noButton = null;

    InputManager _input;
    SoundManager _sound;

    [Inject]
    void Construct(InputManager input, SoundManager sound)
    {
        _input = input;
        _sound = sound;
    }

    public async UniTask<bool> AskAsync(string text, CancellationToken ct)
    {
        message.text = text;
        _sound.PlaySfx("PopupOpen");

        // 지난번에 마우스로 누른 버튼이 선택된 채로 남아 있으면 Enter(Submit)에 바로 눌려버리므로 해제
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        try
        {
            // 버튼 둘 + 키 둘 중 먼저 온 답 하나. 답이 오면 FirstAsync가 나머지 구독을 끊는다.
            return await Observable.Merge(
                yesButton.OnClickAsObservable().Select(_ => true),
                _input.Submit.Select(_ => true),
                noButton.OnClickAsObservable().Select(_ => false),
                _input.Cancel.Select(_ => false)
            ).FirstAsync(ct);
        }
        finally
        {
            Close();
        }
    }
}
