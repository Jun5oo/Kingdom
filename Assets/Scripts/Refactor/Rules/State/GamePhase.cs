namespace Refactor
{
    // 한 판의 진행 단계. 단계마다 받을 수 있는 명령이 다르다.
    public enum GamePhase
    {
        NotStarted,
        KingPlacement,
        Main,
        GameOver,
    }
}
