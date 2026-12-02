// 씬 UI의 원형. CoreLoop가 UIManager.SetSceneUIAsync(key)로 만든다.
// 씬당 하나: 새로 만들면 기존 것은 즉시 사라지고, 씬이 내려가면 같이 파괴된다.
// 씬 UI마다 이걸 상속한 자기 스크립트가 프리팹 루트에 있어야 만들어진다 (하는 일이 없어도).
// abstract라서 UIScene 자체는 프리팹에 붙일 수 없다.
public abstract class UIScene : UIBase
{
}
