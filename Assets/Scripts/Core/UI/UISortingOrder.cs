// 캔버스 sortingOrder 한곳 정리: 씬 UI < 팝업 < 로딩 화면.
public static class UISortingOrder
{
    public const int Scene = 0;
    public const int PopupStart = 100;          // 팝업 핸들 = sortingOrder. 여기서부터 1씩 증가
    public const int PopupMax = Loading - 1;
    public const int Loading = short.MaxValue;  // Canvas.sortingOrder 상한
}
