/// <summary>
/// [기말] 게임 모드. 로비의 버튼이 정하고 Game 씬의 각 스크립트가 읽는다.
///  - Stage    : 중간 프로젝트의 세로 슈팅 (위에서 내려오는 적, 장벽 기믹)
///  - Survival : 뱀서라이크 서바이벌 (넓은 바다, 사방에서 몰려오는 적, 레벨업 강화 선택)
/// static 이라 씬이 바뀌어도 유지됨. Game 씬을 에디터에서 바로 재생하면 Stage.
/// </summary>
public enum GameModeType { Stage, Survival }

public static class GameMode
{
    public static GameModeType Current = GameModeType.Stage;
    public static bool Survival => Current == GameModeType.Survival;
}
