using VContainer;
using VContainer.Unity;

// 씬마다 하나 배치하는 스코프. 부모는 자동으로 RootLifetimeScope (VContainerSettings).
// 이 씬 전용 ResourceManager, UIManager, SoundManager, InputManager를 등록한다. 씬 전용으로 등록할 게 늘면 상속해서 Configure에 추가 (base 호출).
public class SceneScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // 이 씬에서 불러온 에셋의 캐시. 씬이 내려가면 VContainer가 Dispose를 부른다 → 캐시를 비우고, 로드를 기다리던 쪽은 취소로 끝난다
        builder.Register<ResourceManager>(Lifetime.Singleton);

        // 캔버스·오디오를 이 오브젝트 밑에 만들어서 씬과 수명을 같이한다
        builder.Register<UIManager>(Lifetime.Singleton).WithParameter(transform);
        builder.Register<SoundManager>(Lifetime.Singleton).WithParameter(transform);

        // 씬이 내려가면 VContainer가 Dispose를 부른다 → 입력 스트림이 전부 취소로 끝나고 남은 구독은 자동으로 풀린다
        builder.Register<InputManager>(Lifetime.Singleton);
    }
}
