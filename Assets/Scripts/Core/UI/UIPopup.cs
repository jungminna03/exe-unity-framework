// 팝업 UI의 원형. UIManager.PopupUIAsync(key)로 열고 핸들(int)을 받는다. GetUI<T>(handle)로 꺼낼 수 있다.
// 풀링되므로 초기화는 Start(인스턴스당 1번)가 아니라 OnEnable에서. [Inject]는 생성될 때 한 번.
// 팝업마다 이걸 상속한 자기 스크립트가 프리팹 루트에 있어야 만들어진다 (하는 일이 없어도).
// abstract라서 UIPopup 자체는 프리팹에 붙일 수 없다.
public abstract class UIPopup : UIBase
{
    UIManager _owner;

    // 이번에 열린 핸들 (= 캔버스 sortingOrder). 닫혀 있으면 0.
    public int Handle { get; private set; }
    public bool IsOpen => Handle != 0;

    // 자기 자신 닫기. 버튼 OnClick에 바로 연결 가능.
    public void Close() => _owner?.Close(Handle);

    // 아래 둘은 UIManager 전용
    internal void SetOpened(UIManager owner, int handle)
    {
        _owner = owner;
        Handle = handle;
    }

    internal void SetClosed()
    {
        ClearWhileOpen();
        Handle = 0;
    }
}
