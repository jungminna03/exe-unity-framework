using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

// 씬마다 하나 (SceneScope에 등록, 필요한 곳에서 주입받아 쓴다). 에셋 로드 + 캐시.
// 키 = Resources 기준 경로 (예: "Prefabs/UI/Popup/Shop"). 확장자, "Assets/Resources/", 역슬래시는 알아서 정리한다.
//
// - 캐시에 있으면 같은 프레임에 바로 끝난다. 같은 키를 동시에 요청하면 로드는 한 번만 하고 같이 기다린다.
//   기다리던 쪽 하나가 취소해도 다른 쪽을 위한 로드는 계속된다.
// - 없는 에셋은 에러 로그(같은 폴더에 있는 이름 목록 포함)를 남기고 null. 예외는 던지지 않는다.
// - 씬이 내려가면(VContainer가 Dispose) 캐시를 비우고, 로드를 기다리던 쪽은 취소(OperationCanceledException)로 끝난다.
//
// 지금 백엔드는 Resources. 백엔드를 직접 부르는 건 맨 아래 LoadFromBackendAsync / ReleaseToBackend 둘뿐이다
// → Addressables 등으로 바꾸거나 백엔드를 따로 뺄 때는 이 둘만 고치면 된다.
public sealed class ResourceManager : IDisposable
{
    const string ResourcesFolder = "Resources/";
    static readonly string[] Extensions = { ".prefab", ".wav", ".ogg", ".mp3", ".aif", ".aiff" };

    readonly Dictionary<(Type type, string key), Object> _loaded = new();
    readonly Dictionary<(Type type, string key), UniTask<Object>> _loading = new(); // 로드 중 (같은 키 요청은 이걸 같이 기다린다)
    readonly CancellationTokenSource _sceneEnd = new();                              // 씬이 내려가면 취소된다
    bool _disposed;

    // key 에셋을 불러온다 (캐시에 있으면 그걸 준다). 없으면 null.
    public async UniTask<T> LoadAsync<T>(string key, CancellationToken ct = default) where T : Object
    {
        if (_disposed) throw new OperationCanceledException("씬이 내려가서 더 이상 로드하지 않는다");

        var id = (typeof(T), NormalizeKey(key));
        if (id.Item2.Length == 0)
        {
            Debug.LogError("[ResourceManager] key가 비어 있음");
            return null;
        }
        if (_loaded.TryGetValue(id, out var cached) && cached != null) return (T)cached;

        if (!_loading.TryGetValue(id, out var loading))
        {
            loading = LoadAndCacheAsync<T>(id).Preserve(); // Preserve: 여러 곳에서 같이 await할 수 있게
            _loading[id] = loading;
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct, _sceneEnd.Token);
        return (T)await loading.AttachExternalCancellation(cts.Token); // 이 호출만 취소되고 로드 자체는 계속된다
    }

    // 이미 로드된 것만 바로 꺼낸다 (로드는 하지 않는다).
    public bool TryGet<T>(string key, out T asset) where T : Object
    {
        if (_loaded.TryGetValue((typeof(T), NormalizeKey(key)), out var cached) && cached != null)
        {
            asset = (T)cached;
            return true;
        }
        asset = null;
        return false;
    }

    // 여러 개를 동시에 불러 캐시에 넣는다. 이미 있는 건 건너뛴다 (여러 번 불러도 된다).
    public async UniTask PreloadAsync<T>(CancellationToken ct, params string[] keys) where T : Object
    {
        await UniTask.WhenAll(keys.Select(key => LoadAsync<T>(key, ct)));
    }

    // 씬이 내려가면 VContainer가 부른다
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _sceneEnd.Cancel(); // 로드를 기다리던 쪽은 취소로 끝난다
        _sceneEnd.Dispose();

        foreach (var asset in _loaded.Values)
            ReleaseToBackend(asset);
        _loaded.Clear();
        _loading.Clear();
    }

    async UniTask<Object> LoadAndCacheAsync<T>((Type type, string key) id) where T : Object
    {
        try
        {
            var asset = await LoadFromBackendAsync<T>(id.key);
            if (asset == null) return null;
            if (_disposed)
            {
                ReleaseToBackend(asset); // 로드 중에 씬이 끝났다 → 캐시에 넣지 않고 바로 놓는다
                return null;
            }
            _loaded[id] = asset;
            return asset;
        }
        finally
        {
            _loading.Remove(id);
        }
    }

    // 키 정리. root를 주면 그 아래 이름만 남긴다:
    //   root가 "Prefabs/UI/Popup/"면 "Shop", "Shop.prefab", "Assets/Resources/Prefabs/UI/Popup/Shop.prefab", "Prefabs\\UI\\Popup\\Shop" 모두 "Shop".
    //   하위 폴더("Shop/Main")는 유지.
    // root를 안 주면 Resources 기준 경로로 정리한다 ("Assets/Resources/Prefabs/UI/Popup/Shop.prefab" → "Prefabs/UI/Popup/Shop").
    // UIManager, SoundManager가 자기 폴더 기준 키를 맞출 때도 쓴다.
    internal static string NormalizeKey(string key, string root = ResourcesFolder)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;

        key = key.Trim().Replace('\\', '/');
        foreach (var extension in Extensions)
        {
            if (!key.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) continue;
            key = key[..^extension.Length];
            break;
        }

        // root는 폴더 경계에서만 찾는다 ("MyResources/" 안의 "Resources/"는 무시)
        int i = key.IndexOf(root, StringComparison.OrdinalIgnoreCase);
        while (i > 0 && key[i - 1] != '/')
            i = key.IndexOf(root, i + 1, StringComparison.OrdinalIgnoreCase);
        if (i >= 0)
            key = key[(i + root.Length)..];

        return key.Trim('/');
    }

    // ───────────── 백엔드 (지금은 Resources) ─────────────

    static async UniTask<T> LoadFromBackendAsync<T>(string key) where T : Object
    {
        var request = Resources.LoadAsync<T>(key);
        await request;

        var asset = request.asset as T;
        if (asset == null)
        {
            int slash = key.LastIndexOf('/');
            var folder = slash >= 0 ? key[..slash] : string.Empty;
            var names = Resources.LoadAll<T>(folder).Select(a => a.name);
            Debug.LogError($"[ResourceManager] 에셋 없음: Resources/{key} ({typeof(T).Name})\n같은 폴더에 있는 것: {string.Join(", ", names)}");
        }
        return asset;
    }

    // Resources는 따로 해제하지 않는다: 참조를 놓으면 씬이 바뀔 때 Unity가 안 쓰는 에셋을 메모리에서 내린다.
    static void ReleaseToBackend(Object asset) { }
}
