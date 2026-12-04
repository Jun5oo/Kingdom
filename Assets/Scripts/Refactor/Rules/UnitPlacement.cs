namespace Refactor
{
    // 게임 시작 시 보드에 미리 놓을 유닛 하나의 설정.
    // 실제 규칙에는 없는 시작 배치다. 테스트에서 보드를 바로 세팅할 때만 쓴다.
    public readonly struct UnitPlacement
    {
        public int OwnerId { get; }
        public string CardId { get; }
        public GridPos Position { get; }

        public UnitPlacement(int ownerId, string cardId, GridPos position)
        {
            OwnerId = ownerId;
            CardId = cardId;
            Position = position;
        }
    }
}
