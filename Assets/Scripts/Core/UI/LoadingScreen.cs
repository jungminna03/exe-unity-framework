using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 씬 전환 동안 화면을 덮는 로딩 화면. 앱 전체 스코프에 하나 (씬이 바뀌어도 유지).
// SceneLoader가 ShowAsync → 씬 로드(SetProgress) → [CoreLoop.PrepareAsync] → HideAsync 순서로 쓴다.
// 프리팹: Resources/Prefabs/UI/LoadingScreen (Canvas + CanvasGroup + 이 컴포넌트)
[RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
public class LoadingScreen : MonoBehaviour
{
    [SerializeField] RectTransform progressFill = null; // anchorMax.x = 진행도
    [SerializeField] float fadeSeconds = 0.2f;
    [SerializeField] float minShowSeconds = 0.4f;       // 로드가 빨라도 이만큼은 보여서 깜빡임 방지

    Canvas _canvas;
    CanvasGroup _group;
    float _shownAt;

    public bool IsShown { get; private set; }

    void Awake()
    {
        _canvas = GetComponent<Canvas>();
        _group = GetComponent<CanvasGroup>();
        _canvas.sortingOrder = UISortingOrder.Loading;
        SetVisible(false);
    }

    // 화면을 덮는다 (페이드 인). 이미 덮여 있으면 바로 끝.
    public async UniTask ShowAsync(CancellationToken ct)
    {
        if (IsShown) return;
        IsShown = true;
        SetProgress(0f);
        SetVisible(true);
        await FadeAsync(0f, 1f, ct);
        _shownAt = Time.unscaledTime;
    }

    // 걷는다 (페이드 아웃). 최소 표시 시간은 채운다. 안 덮여 있으면 바로 끝.
    public async UniTask HideAsync(CancellationToken ct)
    {
        if (!IsShown) return;

        var remain = minShowSeconds - (Time.unscaledTime - _shownAt);
        if (remain > 0f)
            await UniTask.Delay(TimeSpan.FromSeconds(remain), ignoreTimeScale: true, cancellationToken: ct);

        await FadeAsync(1f, 0f, ct);
        SetVisible(false);
        IsShown = false;
    }

    public void SetProgress(float value)
    {
        if (progressFill != null)
            progressFill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
    }

    void SetVisible(bool visible)
    {
        _canvas.enabled = visible;
        _group.blocksRaycasts = visible; // 덮여 있는 동안 뒤쪽 클릭 차단
        if (!visible) _group.alpha = 0f;
    }

    async UniTask FadeAsync(float from, float to, CancellationToken ct)
    {
        for (var t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            _group.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
            await UniTask.Yield(PlayerLoopTiming.Update, ct);
        }
        _group.alpha = to;
    }
}
