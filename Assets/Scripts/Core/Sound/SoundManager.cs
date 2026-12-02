using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 씬마다 하나 (SceneScope에 등록, UIManager처럼 필요한 곳에서 주입받아 쓴다).
// BGM: 한 번에 하나만 반복 재생. 새 곡을 틀면 이전 곡은 바로 멈춘다 (씬 UI처럼).
// SFX: 여러 개 동시에. AudioSource를 풀링해서 재생이 끝난 것을 다시 쓴다 (팝업처럼). 핸들로 멈출 수 있다.
// 클립은 ResourceManager로 불러온다: 이 씬에서 쓸 효과음은 PrepareAsync에서 PreloadSfxAsync로 미리 로드해 두면 바로 재생된다.
// 오디오 오브젝트는 그 씬 안에 만들어지므로 씬이 내려가면 소리도 같이 멈추고 사라진다.
public class SoundManager
{
    // 클립 위치: Assets/Resources/Sounds/{BGM|SFX}/{key}.wav (ogg, mp3 등도 가능)
    const string BgmPath = "Sounds/BGM/";
    const string SfxPath = "Sounds/SFX/";

    sealed class SfxSlot
    {
        public AudioSource Source;
        public int Handle; // 이 자리에서 마지막으로 튼 SFX의 핸들 (0 = 없음)
    }

    readonly ResourceManager _resources;
    readonly AudioSource _bgm;
    readonly Transform _sfxRoot;
    readonly List<SfxSlot> _sfx = new();
    readonly HashSet<int> _pendingSfx = new(); // 로드가 끝나면 재생할 SFX 핸들 (StopSfx하면 빠진다)
    int _lastHandle;
    int _bgmRequest;                            // 마지막 BGM 요청 번호 (늦게 끝난 옛 요청은 무시)

    // root: SceneScope의 Transform. 오디오 오브젝트를 그 밑에 만들어 씬과 수명을 같이한다.
    public SoundManager(ResourceManager resources, Transform root)
    {
        _resources = resources;

        var go = new GameObject("Sound");
        go.transform.SetParent(root, false);

        _bgm = go.AddComponent<AudioSource>();
        _bgm.playOnAwake = false;
        _bgm.loop = true;

        _sfxRoot = new GameObject("SFX").transform;
        _sfxRoot.SetParent(go.transform, false);
    }

    // ───────────── BGM (한 번에 하나) ─────────────

    // BGM 재생. 로드가 끝나면 튼다. 같은 곡이 이미 나오고 있으면 처음부터 다시 틀지 않는다.
    // 로드 중에 다른 BGM을 틀거나 StopBgm을 부르면 이 요청은 버려지고 false. 로드에 실패하면 지금 곡을 유지하고 false.
    public async UniTask<bool> PlayBgmAsync(string key, CancellationToken ct = default)
    {
        int request = ++_bgmRequest;
        var name = ResourceManager.NormalizeKey(key, BgmPath);
        if (name.Length == 0)
        {
            Debug.LogError("[SoundManager] key가 비어 있음");
            return false;
        }

        var clip = await _resources.LoadAsync<AudioClip>(BgmPath + name, ct);
        if (clip == null || request != _bgmRequest) return false;
        if (_bgm.clip == clip && _bgm.isPlaying) return true;

        _bgm.clip = clip;
        _bgm.Play();
        return true;
    }

    public void StopBgm()
    {
        _bgmRequest++; // 로드 중인 BGM 요청도 버린다
        _bgm.Stop();
        _bgm.clip = null;
    }

    // ───────────── SFX (여러 개, 풀링) ─────────────

    // 이 씬에서 쓸 효과음을 미리 로드한다 (로딩 화면 뒤 PrepareAsync에서). 미리 로드한 효과음은 PlaySfx가 바로 재생한다.
    public UniTask PreloadSfxAsync(CancellationToken ct, params string[] keys)
        => _resources.PreloadAsync<AudioClip>(ct, keys.Select(key => SfxPath + ResourceManager.NormalizeKey(key, SfxPath)).ToArray());

    // SFX 재생. 핸들을 바로 반환한다 (StopSfx에 쓴다). 키가 비어 있으면 0.
    // 미리 로드했으면 바로 재생하고, 아니면 로드가 끝난 뒤 재생한다 (그 사이 StopSfx하면 재생하지 않는다).
    // 없는 에셋이면 로드가 끝난 뒤 에러 로그가 남는다.
    public int PlaySfx(string key)
    {
        var name = ResourceManager.NormalizeKey(key, SfxPath);
        if (name.Length == 0)
        {
            Debug.LogError("[SoundManager] key가 비어 있음");
            return 0;
        }

        int handle = ++_lastHandle;
        if (_resources.TryGet<AudioClip>(SfxPath + name, out var clip))
        {
            Play(clip, handle);
            return handle;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.LogWarning($"[SoundManager] 미리 로드 안 된 효과음: {name} → 로드가 끝난 뒤 늦게 재생된다. PrepareAsync에서 PreloadSfxAsync로 미리 로드할 것");
#endif
        _pendingSfx.Add(handle);
        PlayWhenLoadedAsync(SfxPath + name, handle).Forget();
        return handle;
    }

    // 특정 SFX 멈추기. 아직 로드 중이면 재생하지 않게 한다.
    // 이미 StopSfx 했거나, 자리를 다른 SFX에 내줬거나, 모르는 핸들이면 false.
    public bool StopSfx(int handle)
    {
        if (handle == 0) return false;
        if (_pendingSfx.Remove(handle)) return true;
        foreach (var slot in _sfx)
        {
            if (slot.Handle != handle) continue;
            slot.Source.Stop();
            slot.Handle = 0;
            return true;
        }
        return false;
    }

    public void StopAllSfx()
    {
        _pendingSfx.Clear();
        foreach (var slot in _sfx)
        {
            slot.Source.Stop();
            slot.Handle = 0;
        }
    }

    // 로드가 끝나면 재생. 씬이 내려가면 ResourceManager가 취소로 끝내므로 사라진 오디오 오브젝트를 건드리지 않는다.
    async UniTaskVoid PlayWhenLoadedAsync(string path, int handle)
    {
        var clip = await _resources.LoadAsync<AudioClip>(path);
        if (!_pendingSfx.Remove(handle) || clip == null) return; // 그 사이 StopSfx 했거나 로드 실패
        Play(clip, handle);
    }

    void Play(AudioClip clip, int handle)
    {
        var slot = FreeSlot();
        slot.Handle = handle;
        slot.Source.clip = clip;
        slot.Source.Play();
    }

    // 재생이 끝난 자리를 다시 쓰고, 전부 재생 중이면 하나 더 만든다
    SfxSlot FreeSlot()
    {
        foreach (var slot in _sfx)
            if (!slot.Source.isPlaying) return slot;

        var source = new GameObject("SfxSource").AddComponent<AudioSource>();
        source.transform.SetParent(_sfxRoot, false);
        source.playOnAwake = false;

        var created = new SfxSlot { Source = source };
        _sfx.Add(created);
        return created;
    }
}
