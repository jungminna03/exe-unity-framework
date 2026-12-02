using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer.Unity;

// 데모 에셋 생성기: VContainerSettings(+루트 스코프 프리팹), Title/Ingame 씬, UI 프리팹(씬 UI 2, 팝업 1, 로딩 화면 1),
// 데모 소리(BGM 2, SFX 1 — 사인파로 만든 임시 소리), 빌드 씬 목록.
// 데모 에셋이 하나라도 없으면 에디터가 스크립트를 불러올 때 자동 실행된다 (데모가 끝나면 이 파일을 지우면 됨).
// 없는 에셋만 만든다 (있는 건 건드리지 않음). 수동 실행: Tools > Demo > Build Demo Assets
[InitializeOnLoad]
public static class DemoSetup
{
    const string SettingsPath = "Assets/Settings/VContainerSettings.asset";
    const string RootScopePath = "Assets/Prefabs/RootLifetimeScope.prefab";
    const string ScenesDir = "Assets/Scenes";
    const string SceneUIDir = "Assets/Resources/Prefabs/UI/Scene";
    const string PopupDir = "Assets/Resources/Prefabs/UI/Popup";
    const string LoadingPath = "Assets/Resources/Prefabs/UI/LoadingScreen.prefab";
    const string BgmDir = "Assets/Resources/Sounds/BGM";
    const string SfxDir = "Assets/Resources/Sounds/SFX";

    static readonly string[] DemoAssets =
    {
        SettingsPath, RootScopePath, LoadingPath,
        ScenesDir + "/Title.unity", ScenesDir + "/Ingame.unity",
        SceneUIDir + "/TitleSceneUI.prefab", SceneUIDir + "/IngameSceneUI.prefab", PopupDir + "/ConfirmPopup.prefab",
        BgmDir + "/TitleBGM.wav", BgmDir + "/IngameBGM.wav", SfxDir + "/PopupOpen.wav",
    };

    static DemoSetup()
    {
        if (Application.isBatchMode) return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (DemoAssets.All(Exists)) return;
            Build();
        };
    }

    static bool Exists(string path) =>
        !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets));

    [MenuItem("Tools/Demo/Build Demo Assets")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[DemoSetup] 플레이 중에는 실행할 수 없음");
            return;
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (!string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) continue;
            Debug.LogWarning("[DemoSetup] 저장 안 된 씬이 열려 있어서 건너뜀. 씬을 저장한 뒤 Tools > Demo > Build Demo Assets 실행");
            return;
        }

        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/Settings");
        EnsureFolder(SceneUIDir);
        EnsureFolder(PopupDir);
        EnsureFolder(BgmDir);
        EnsureFolder(SfxDir);

        InScratchScene(() =>
        {
            CreateSettings(CreateRootScopePrefab());
            CreateSceneUI<TitleSceneUI>("TITLE", "Enter : 시작        Esc : 종료");
            CreateSceneUI<IngameSceneUI>("INGAME", "Esc : 메뉴");
            CreateConfirmPopup();
            CreateLoadingScreen();
        });
        CreateSounds();

        CreateScene("Title", new Color(0.09f, 0.11f, 0.20f));
        CreateScene("Ingame", new Color(0.08f, 0.18f, 0.11f));

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene($"{ScenesDir}/Title.unity", true),
            new EditorBuildSettingsScene($"{ScenesDir}/Ingame.unity", true),
        };

        AssetDatabase.SaveAssets();
        Debug.Log("[DemoSetup] 데모 에셋 준비 완료. Assets/Scenes/Title.unity를 열고 플레이하세요.");
    }

    // ───────────── VContainer ─────────────

    static RootLifetimeScope CreateRootScopePrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<RootLifetimeScope>(RootScopePath);
        if (existing != null) return existing;

        var go = new GameObject("RootLifetimeScope", typeof(RootLifetimeScope));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, RootScopePath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<RootLifetimeScope>();
    }

    // VContainerSettings: Root 스코프 지정 + Preloaded Assets 등록 (VContainer가 시작 시 찾는 곳)
    static void CreateSettings(RootLifetimeScope root)
    {
        var settings = AssetDatabase.LoadAssetAtPath<VContainerSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<VContainerSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        if (settings.RootLifetimeScope == null)
        {
            settings.RootLifetimeScope = root;
            EditorUtility.SetDirty(settings);
        }

        var preloaded = PlayerSettings.GetPreloadedAssets().Where(a => a != null).ToList();
        if (preloaded.Contains(settings)) return;
        preloaded.Add(settings);
        PlayerSettings.SetPreloadedAssets(preloaded.ToArray());
    }

    // ───────────── 씬 ─────────────

    static void CreateScene(string name, Color background)
    {
        var path = $"{ScenesDir}/{name}.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return;

        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            new GameObject("SceneScope", typeof(SceneScope));

            EditorSceneManager.SaveScene(scene, path);
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    // ───────────── UI 프리팹 ─────────────

    // 씬 UI 프리팹 (이름 = 스크립트 이름). 루트에 그 씬 UI의 스크립트 T를 붙인다 (없으면 UIManager가 만들지 않음).
    static void CreateSceneUI<T>(string title, string hint) where T : UIScene
    {
        var name = typeof(T).Name;
        var path = $"{SceneUIDir}/{name}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        var root = NewStretched(name, null);
        root.gameObject.AddComponent<T>();
        NewText(root, "Title", title, 140, new Vector2(0, 80), new Vector2(1600, 220)).fontStyle = FontStyle.Bold;
        NewText(root, "Hint", hint, 44, new Vector2(0, -160), new Vector2(1600, 100));
        SavePrefab(root.gameObject, path);
    }

    static void CreateConfirmPopup()
    {
        var path = $"{PopupDir}/ConfirmPopup.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        var root = NewStretched("ConfirmPopup", null);

        var dim = NewStretched("Dim", root).gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.6f); // 뒤쪽 클릭도 막는다

        var panel = NewImage(root, "Panel", new Color(0.13f, 0.14f, 0.18f), Vector2.zero, new Vector2(900, 440));
        var message = NewText(panel.transform, "Message", "", 48, new Vector2(0, 90), new Vector2(820, 140));
        var yes = NewButton(panel.transform, "YesButton", "예", new Vector2(-170, -70));
        var no = NewButton(panel.transform, "NoButton", "아니오", new Vector2(170, -70));
        NewText(panel.transform, "Hint", "Enter : 예      Esc : 아니오", 30, new Vector2(0, -175), new Vector2(820, 50))
            .color = new Color(1f, 1f, 1f, 0.6f);

        var popup = root.gameObject.AddComponent<ConfirmPopup>();
        var so = new SerializedObject(popup);
        so.FindProperty("message").objectReferenceValue = message;
        so.FindProperty("yesButton").objectReferenceValue = yes;
        so.FindProperty("noButton").objectReferenceValue = no;
        so.ApplyModifiedPropertiesWithoutUndo();

        SavePrefab(root.gameObject, path);
    }

    // 루트 스코프가 Resources에서 불러 씬 넘어 유지시키는 로딩 화면 (검은 배경 + Loading... + 진행 바)
    static void CreateLoadingScreen()
    {
        if (Exists(LoadingPath)) return;

        var root = NewUI("LoadingScreen", null);
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = UISortingOrder.Loading;
        var scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        root.gameObject.AddComponent<CanvasGroup>();

        NewStretched("Background", root).gameObject.AddComponent<Image>().color = Color.black; // 클릭도 막는다
        NewText(root, "Label", "Loading...", 56, new Vector2(0, 40), new Vector2(800, 100));

        var bar = NewImage(root, "ProgressBar", new Color(1f, 1f, 1f, 0.15f), new Vector2(0, -60), new Vector2(800, 16));
        var fill = NewStretched("Fill", bar.transform);
        fill.gameObject.AddComponent<Image>().color = Color.white;
        fill.anchorMax = new Vector2(0f, 1f); // 진행도 0 (LoadingScreen.SetProgress가 anchorMax.x를 바꾼다)

        var loading = root.gameObject.AddComponent<LoadingScreen>();
        var so = new SerializedObject(loading);
        so.FindProperty("progressFill").objectReferenceValue = fill;
        so.ApplyModifiedPropertiesWithoutUndo();

        SavePrefab(root.gameObject, LoadingPath);
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
        var rt = (RectTransform)go.transform;
        if (parent != null) rt.SetParent(parent, false);
        return rt;
    }

    static RectTransform NewStretched(string name, Transform parent)
    {
        var rt = NewUI(name, parent);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    static Text NewText(Transform parent, string name, string value, int size, Vector2 position, Vector2 boxSize)
    {
        var rt = NewUI(name, parent);
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;

        var text = rt.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    static Image NewImage(Transform parent, string name, Color color, Vector2 position, Vector2 boxSize)
    {
        var rt = NewUI(name, parent);
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;

        var image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static Button NewButton(Transform parent, string name, string label, Vector2 position)
    {
        var image = NewImage(parent, name, new Color(0.25f, 0.28f, 0.36f), position, new Vector2(260, 90));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        NewText(image.transform, "Label", label, 40, Vector2.zero, new Vector2(260, 90));
        return button;
    }

    // ───────────── 소리 (임시: 사인파) ─────────────

    static void CreateSounds()
    {
        // BGM: 조용한 4음 반복 (2초 루프), SFX: 짧게 올라가는 두 음
        CreateTone($"{BgmDir}/TitleBGM.wav", 0.12f, (523.25f, 0.5f), (659.25f, 0.5f), (783.99f, 0.5f), (659.25f, 0.5f));
        CreateTone($"{BgmDir}/IngameBGM.wav", 0.12f, (440f, 0.5f), (523.25f, 0.5f), (659.25f, 0.5f), (523.25f, 0.5f));
        CreateTone($"{SfxDir}/PopupOpen.wav", 0.3f, (880f, 0.06f), (1318.5f, 0.09f));
    }

    // 음(주파수, 길이)을 이어 붙인 WAV (PCM 16bit 모노). 음마다 앞뒤 10ms를 페이드해서 튀는 소리를 없앤다.
    static void CreateTone(string path, float volume, params (float hz, float seconds)[] notes)
    {
        if (Exists(path)) return;

        const int rate = 44100;
        var samples = new List<short>();
        foreach (var (hz, seconds) in notes)
        {
            int count = (int)(rate * seconds);
            int fade = Mathf.Min(count / 2, rate / 100);
            for (int i = 0; i < count; i++)
            {
                float envelope = Mathf.Clamp01(Mathf.Min(i, count - 1 - i) / (float)fade);
                float value = Mathf.Sin(2f * Mathf.PI * hz * i / rate) * envelope * volume;
                samples.Add((short)(value * short.MaxValue));
            }
        }

        using (var writer = new BinaryWriter(File.Create(path)))
        {
            int dataBytes = samples.Count * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataBytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);         // fmt 청크 크기
            writer.Write((short)1);   // PCM
            writer.Write((short)1);   // 모노
            writer.Write(rate);
            writer.Write(rate * 2);   // 초당 바이트
            writer.Write((short)2);   // 샘플당 바이트
            writer.Write((short)16);  // 비트 수
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataBytes);
            foreach (var sample in samples)
                writer.Write(sample);
        }
        AssetDatabase.ImportAsset(path);
    }

    // ───────────── 유틸 ─────────────

    // 프리팹 재료를 만들 임시 씬. 사용자가 열어둔 씬을 더럽히지 않게.
    static void InScratchScene(System.Action build)
    {
        var previous = SceneManager.GetActiveScene();
        var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scratch);
        try
        {
            build();
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scratch, true);
        }
    }

    static void SavePrefab(GameObject go, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
