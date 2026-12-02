using R3;
using UnityEngine;

// 모든 UI의 베이스. 구독 수명(WhileOpen)을 책임진다.
//
// 쓰는 쪽은 구독 뒤에 .AddTo(WhileOpen)만 붙이면 된다. 구독은 OnEnable에서 한다 (팝업은 풀링돼서 열 때마다 OnEnable이 불린다).
//   void OnEnable()
//   {
//       _player.Gold.SubscribeToText(_goldText).AddTo(WhileOpen);
//       _input.Cancel.Subscribe(_ => Close()).AddTo(WhileOpen);
//   }
//
// 주의: R3 습관대로 .AddTo(this)를 쓰면 파괴될 때만 풀린다.
//       팝업은 닫혀도 파괴되지 않고 풀로 돌아가므로, OnEnable에서 .AddTo(this)를 쓰면 열 때마다 구독이 쌓인다.
public abstract class UIBase : MonoBehaviour
{
    // 이 UI가 떠 있는 동안만 살아 있는 구독 묶음.
    // 팝업은 닫힐 때, 씬 UI는 교체될 때, 모든 UI는 파괴될 때 프레임워크가 비운다 (담긴 구독이 전부 해제된다).
    protected CompositeDisposable WhileOpen { get; } = new();

    // UIManager/UIPopup 전용: UI가 닫힐 때 부른다. 비운 뒤에도 다음에 열 때 다시 담을 수 있다.
    internal void ClearWhileOpen() => WhileOpen.Clear();

    // OnDestroy가 필요하면 override 하고 base.OnDestroy()를 꼭 호출.
    protected virtual void OnDestroy() => WhileOpen.Dispose();
}
