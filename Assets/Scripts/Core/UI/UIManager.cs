using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

// 씬마다 하나 (SceneScope에 등록, 필요한 곳에서 주입받아 쓴다).
// 그 씬의 컨테이너로 UI를 만들기 때문에 UI의 [Inject]가 채워진다 (Awake보다 먼저).
// 씬 UI: 씬당 하나. 팝업: 스택 + 풀링, 핸들 = 캔버스 sortingOrder.
// UI 프리팹 루트에는 그 UI의 스크립트(UIScene 또는 UIPopup을 상속)가 있어야 한다. 없으면 만들지 않는다.
// 프리팹은 ResourceManager로 불러온다: 이 씬에서 쓸 팝업은 PrepareAsync에서 PreloadPopupsAsync로 미리 로드해 두면 같은 프레임에 열린다.
// 캔버스와 UI는 전부 그 씬 안에 만들어지므로 씬이 내려가면 같이 사라진다.
public class UIManager
{
    // 프리팹 위치: Assets/Resources/Prefabs/UI/{Scene|Popup}/{key}.prefab
    const string ScenePath = "Prefabs/UI/Scene/";
    const string PopupPath = "Prefabs/UI/Popup/";

    // 팝업은 핸들 = sortingOrder (UISortingOrder.PopupStart부터 1씩 증가 → 나중에 연 게 항상 위)
    struct Entry
    {
        public int Handle;
        public string Key;
        public UIPopup Popup;
    }

    readonly IObjectResolver _resolver;
    readonly ResourceManager _resources;
    readonly Transform _sceneCanvas;
    readonly Transform _popupCanvas;
    readonly Transform _staging; // 비활성. 여기서 생성·주입해서 Awake/OnEnable이 [Inject] 뒤에 오게 한다.

    readonly List<Entry> _stack = new();                       // 마지막 = 맨 위
    readonly Dictionary<string, Stack<UIPopup>> _pool = new();
    int _lastHandle = UISortingOrder.PopupStart - 1;
    UIScene _sceneUI;

    public int Count => _stack.Count;

    // root: SceneScope의 Transform. 캔버스를 그 밑에 만들어 씬과 수명을 같이한다.
    public UIManager(IObjectResolver resolver, ResourceManager resources, Transform root)
    {
        _resolver = resolver;
        _resources = resources;
        _sceneCanvas = CreateCanvas("SceneCanvas", UISortingOrder.Scene, root);
        _popupCanvas = CreateCanvas("PopupCanvas", UISortingOrder.PopupStart, root);

        _staging = new GameObject("UIStaging").transform;
        _staging.SetParent(root, false);
        _staging.gameObject.SetActive(false);
    }

    // ───────────── Scene UI (씬당 하나) ─────────────

    // 씬 UI 생성. 프리팹 로드가 끝나면 기존 씬 UI는 즉시 제거된다.
    // 프리팹이 없거나 UIScene을 상속한 스크립트가 없으면 기존 것을 유지하고 null.
    public async UniTask<UIScene> SetSceneUIAsync(string key, CancellationToken ct = default)
    {
        key = ResourceManager.NormalizeKey(key, ScenePath);
        var prefab = await LoadUIAsync<UIScene>(ScenePath, key, ct);
        if (prefab == null) return null;

        DestroySceneUI();

        var go = InstantiateInactive(prefab);
        var ui = go.GetComponent<UIScene>();
        InjectAndAttach(go, _sceneCanvas);
        go.SetActive(true);             // 여기서 Awake → OnEnable

        _sceneUI = ui;
        return ui;
    }

    void DestroySceneUI()
    {
        if (_sceneUI == null) return;
        _sceneUI.ClearWhileOpen();            // Destroy는 프레임 끝에 처리되니 구독은 지금 끊고
        _sceneUI.gameObject.SetActive(false); // 화면·입력에서도 즉시 빠지게
        Object.Destroy(_sceneUI.gameObject);
        _sceneUI = null;
    }

    // ───────────── Popup UI (스택) ─────────────

    // 이 씬에서 쓸 팝업 프리팹을 미리 로드한다 (로딩 화면 뒤 PrepareAsync에서). 미리 로드한 팝업은 PopupUIAsync가 같은 프레임에 연다.
    public UniTask PreloadPopupsAsync(CancellationToken ct, params string[] keys)
        => _resources.PreloadAsync<GameObject>(ct, keys.Select(key => PopupPath + ResourceManager.NormalizeKey(key, PopupPath)).ToArray());

    // key 팝업을 풀에서 꺼내(없으면 생성) 맨 위에 연다. 핸들(= sortingOrder) 반환.
    // 풀에 있거나 미리 로드했으면 같은 프레임에 끝난다. 아니면 로드를 기다린다 (게임은 멈추지 않는다).
    // 프리팹이 없거나 UIPopup을 상속한 스크립트가 없으면 0.
    public async UniTask<int> PopupUIAsync(string key, CancellationToken ct = default)
    {
        key = ResourceManager.NormalizeKey(key, PopupPath);
        var popup = await SpawnAsync(key, ct);
        if (popup == null) return 0;

        int handle = NextHandle();
        popup.SetOpened(this, handle);
        _stack.Add(new Entry { Handle = handle, Key = key, Popup = popup });

        popup.gameObject.SetActive(true); // (첫 오픈이면 Awake →) OnEnable

        var canvas = popup.GetComponent<Canvas>(); // 중첩 캔버스 정렬은 켜진 상태에서 지정
        canvas.overrideSorting = true;
        canvas.sortingOrder = handle;
        return handle;
    }

    // 핸들로 열린 팝업 가져오기. 닫혔거나 모르는 핸들이면 null (GetUI<T>는 타입이 달라도 null).
    public UIPopup GetUI(int handle)
    {
        for (int i = _stack.Count - 1; i >= 0; i--)
            if (_stack[i].Handle == handle) return _stack[i].Popup;
        return null;
    }

    public T GetUI<T>(int handle) where T : UIPopup => GetUI(handle) as T;

    // 맨 위 팝업 닫기. 열린 게 없으면 false (뒤로가기 처리에 활용).
    public bool Close()
    {
        if (_stack.Count == 0) return false;
        CloseAt(_stack.Count - 1);
        return true;
    }

    // 특정 팝업 닫기. 이미 닫혔거나 모르는 핸들이면 false.
    public bool Close(int handle)
    {
        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            if (_stack[i].Handle != handle) continue;
            CloseAt(i);
            return true;
        }
        return false;
    }

    public void CloseAll()
    {
        while (_stack.Count > 0)
            CloseAt(_stack.Count - 1);
    }

    int NextHandle()
    {
        // 스택이 비었을 때만 되감는다 (열린 팝업과 순서/핸들이 겹치지 않게).
        if (_lastHandle >= UISortingOrder.PopupMax && _stack.Count == 0)
            _lastHandle = UISortingOrder.PopupStart - 1;
        if (_lastHandle >= UISortingOrder.PopupMax)
            Debug.LogWarning("[UIManager] 팝업 sortingOrder 상한 도달. 팝업이 닫히지 않고 계속 쌓이는지 확인 필요.");
        return ++_lastHandle;
    }

    async UniTask<UIPopup> SpawnAsync(string key, CancellationToken ct)
    {
        if (_pool.TryGetValue(key, out var pool))
        {
            while (pool.Count > 0)
            {
                var pooled = pool.Pop();
                if (pooled != null) return pooled; // 외부에서 Destroy된 건 건너뜀
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (key.Length > 0 && !_resources.TryGet<GameObject>(PopupPath + key, out _))
            Debug.LogWarning($"[UIManager] 미리 로드 안 된 팝업: {key} → 로드가 끝날 때까지 늦게 열린다. PrepareAsync에서 PreloadPopupsAsync로 미리 로드할 것");
#endif
        var prefab = await LoadUIAsync<UIPopup>(PopupPath, key, ct);
        if (prefab == null) return null;

        var go = InstantiateInactive(prefab);
        GetOrAdd<Canvas>(go);              // 팝업마다 자체 캔버스 (핸들 = sortingOrder)
        GetOrAdd<GraphicRaycaster>(go);    // 중첩 캔버스는 레이캐스터도 따로 필요
        var popup = go.GetComponent<UIPopup>();
        InjectAndAttach(go, _popupCanvas); // 주입은 생성 때 한 번 (같은 씬 안에서만 재사용하니까)
        return popup;
    }

    void CloseAt(int index)
    {
        var e = _stack[index];
        _stack.RemoveAt(index); // 먼저 빼서 OnDisable 안에서 Close()를 불러도 안전
        if (e.Popup == null) return; // 외부에서 Destroy된 경우

        e.Popup.SetClosed(); // WhileOpen 구독 해제, Handle = 0
        e.Popup.gameObject.SetActive(false);

        if (!_pool.TryGetValue(e.Key, out var pool))
            _pool[e.Key] = pool = new Stack<UIPopup>();
        pool.Push(e.Popup);
    }

    // ───────────── 생성 ─────────────

    // UI 프리팹 불러오기. 루트에 T(UIScene/UIPopup)를 상속한 그 UI의 스크립트가 없으면 만들지 않고 null.
    async UniTask<GameObject> LoadUIAsync<T>(string root, string key, CancellationToken ct) where T : UIBase
    {
        if (key.Length == 0)
        {
            Debug.LogError("[UIManager] key가 비어 있음");
            return null;
        }

        var prefab = await _resources.LoadAsync<GameObject>(root + key, ct);
        if (prefab == null || prefab.GetComponent<T>() != null) return prefab;

        Debug.LogError($"[UIManager] UI 스크립트 없음: Resources/{root}{key}\n프리팹 루트에 {typeof(T).Name}을 상속한 그 UI의 스크립트를 붙여야 만들 수 있음");
        return null;
    }

    // 비활성 staging 밑에 생성 → Awake/OnEnable이 아직 안 불린 상태
    GameObject InstantiateInactive(GameObject prefab)
    {
        var go = Object.Instantiate(prefab, _staging, false);
        go.name = prefab.name;
        go.SetActive(false);
        return go;
    }

    // 이 씬의 컨테이너로 [Inject]를 채우고 parent로 옮긴다. 활성화는 호출한 쪽에서.
    void InjectAndAttach(GameObject go, Transform parent)
    {
        _resolver.InjectGameObject(go);
        go.transform.SetParent(parent, false);
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var component = go.GetComponent<T>(); // Unity fake-null 때문에 ?? 쓰면 안 됨
        return component != null ? component : go.AddComponent<T>();
    }

    static Transform CreateCanvas(string name, int sortingOrder, Transform parent)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        return go.transform;
    }
}
