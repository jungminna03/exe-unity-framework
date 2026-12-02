// CoreLoop가 끝나면서 반환하는 "다음에 갈 곳". MetaGame이 보고 그곳의 CoreLoop를 돌린다.
// 씬 추가: 여기에 값 하나 + MetaGame.RunAsync의 switch에 한 줄.
public enum SceneResult
{
    Title,
    Ingame,
    Quit, // 게임 종료
}
