using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

// 씬마다 하나 (SceneScope에 등록, UIManager처럼 필요한 곳에서 주입받아 쓴다).
// 입력 액션 하나를 R3 스트림(Observable<Unit>) 하나로 바꿔서 제공한다: 할당된 키가 눌리면 한 번 울린다.
// 키 할당은 Assets/InputSystem_Actions.inputactions에서 한다.
// 마우스·터치로 UI를 누르는 건 uGUI가 처리하므로 여기서 다루지 않는다.
//
// 쓰는 쪽은 R3 그대로 쓰면 된다:
//   await _input.Pause.FirstAsync(ct);                        // 한 번 기다리기
//   await Observable.Merge(_input.Submit.Select(_ => true),
//                          _input.Cancel.Select(_ => false))
//                   .FirstAsync(ct);                          // 먼저 눌린 쪽 하나
//   _input.Cancel.Subscribe(_ => ...);                        // 눌릴 때마다
//
// 프레임워크가 보장하는 것 (쓰는 쪽은 신경 쓰지 않아도 된다):
//   1. 구독한 그 프레임에 울린 입력은 받지 않는다.
//      → Esc로 연 팝업이 같은 Esc에 바로 닫히는 식으로, 키 한 번이 두 번 처리되는 일이 없다.
//   2. 씬이 내려가면 모든 스트림이 취소(OperationCanceledException)로 끝난다.
//      → 남은 구독은 자동으로 풀리고, 기다리던 FirstAsync 등은 토큰을 안 넘겼어도 취소로 끝난다.
//        취소는 에러 로그에 남지 않는다 (RootLifetimeScope.ConfigureR3).
//   3. 구독자 하나가 예외를 던져도 다른 구독자는 계속 받는다 (R3 기본 동작, 예외는 콘솔에 남는다).
public sealed class InputManager : IDisposable
{
    public Observable<Unit> Submit { get; } // UI/Submit: Enter, 패드 A
    public Observable<Unit> Cancel { get; } // UI/Cancel: Esc, 패드 B
    public Observable<Unit> Pause { get; }  // Player/Pause: Esc, 패드 Start

    readonly List<(InputAction action, Action<InputAction.CallbackContext> onPerformed, Subject<Unit> subject)> _links = new();

    public InputManager(InputActionAsset actions)
    {
        Submit = Link(actions, "UI/Submit");
        Cancel = Link(actions, "UI/Cancel");
        Pause = Link(actions, "Player/Pause");
    }

    // 액션이 performed 될 때마다 (버튼 액션이면 누를 때 한 번) 스트림이 울린다
    Observable<Unit> Link(InputActionAsset actions, string actionPath)
    {
        var action = actions.FindAction(actionPath, throwIfNotFound: true);
        var subject = new Subject<Unit>();
        Action<InputAction.CallbackContext> onPerformed = _ => subject.OnNext(Unit.Default);
        action.performed += onPerformed;
        _links.Add((action, onPerformed, subject));
        return IgnoreSubscribeFrame(subject);
    }

    // 보장 1: 구독할 때마다 그 프레임을 기억해 두고, 같은 프레임에 온 값은 버린다
    static Observable<Unit> IgnoreSubscribeFrame(Observable<Unit> source) =>
        Observable.Defer(() =>
        {
            int subscribedFrame = Time.frameCount;
            return source.Where(_ => Time.frameCount != subscribedFrame);
        });

    // 보장 2: 씬이 내려가면 VContainer가 부른다.
    // Subject를 Dispose하지 않고 취소로 "완료"만 시킨다 → 이 뒤에 늦게 구독한 쪽도 바로 같은 취소를 받는다.
    public void Dispose()
    {
        foreach (var (action, onPerformed, subject) in _links)
        {
            action.performed -= onPerformed;
            subject.OnCompleted(Result.Failure(new OperationCanceledException("씬이 내려가서 입력 스트림이 끝났다")));
        }
        _links.Clear();
    }
}
