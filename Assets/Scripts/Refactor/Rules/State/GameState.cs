using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Refactor
{
    // 진행 중인 한 판의 상태. 규칙 판정과 연출은 별도 처리기가 담당한다.
    public sealed class GameState
    {
        private readonly Dictionary<int, PlayerState> players = new();
        private readonly Dictionary<int, UnitState> units = new();
        // 트리거 순서(§4.2)의 기준이므로 생성 순으로만 증가하고 재사용하지 않는다.
        private int nextUnitId = 1;
        private int nextStatusId = 1;
        private readonly int secondPlayerId;

        public GamePhase Phase { get; internal set; } = GamePhase.NotStarted;
        // 진영(맨 뒷줄)을 정하는 기준. CurrentPlayerId는 턴마다 바뀌므로 따로 둔다.
        public int FirstPlayerId { get; }
        public int CurrentPlayerId { get; internal set; }
        public int TurnNumber { get; internal set; } = 1;
        // GameOver일 때만 의미가 있다. null이면 무승부다.
        public int? WinnerId { get; internal set; }

        // 외부에서는 목록을 조회만 한다. 등록/제거는 아래 메서드를 거친다.
        public IReadOnlyDictionary<int, PlayerState> Players { get; }
        public IReadOnlyDictionary<int, UnitState> Units { get; }

        public BoardState Board { get; }

        // 플레이어의 선택을 기다리는 중이면 값이 있다(§2.3). 그동안 다른 명령은 받지 않는다.
        public PendingChoice PendingChoice { get; internal set; }

        // 선택 대기로 해결이 Submit 사이에서 멈출 수 있으므로, 진행 중인 해결 정보도 상태에 둔다.
        internal Queue<PendingEffect> TriggerQueue { get; } = new();
        // 사망은 큐가 빈 뒤 한꺼번에 처리하므로, 그때까지 마지막으로 피해를 준 플레이어를 기억한다.
        internal Dictionary<int, int> LastDamageSource { get; } = new();
        // 파괴도 사망 일괄 처리를 기다린다. 유닛 ID → 파괴한 플레이어.
        internal Dictionary<int, int> PendingDestroy { get; } = new();
        // 선택 대기로 멈춘 효과. 비용은 이미 지불했다.
        internal PendingEffect? ChoosingEffect { get; set; }
        // 킹 배치 단계에서 정한 위치. 두 플레이어가 모두 정하면 함께 보드에 올리고 비운다.
        internal Dictionary<int, GridPos> KingPositions { get; } = new();
        // 이번 해결 중 킹을 잃은 플레이어. 사망 일괄 처리가 끝나면 게임 종료를 판정한다.
        internal HashSet<int> KingLostPlayers { get; } = new();

        // 항상 2인 게임이므로 생성 시 두 플레이어를 받는다. firstPlayer가 선공이다.
        public GameState(PlayerState firstPlayer, PlayerState secondPlayer,
            int boardWidth = 7, int boardHeight = 7)
        {
            if (firstPlayer == null)
                throw new ArgumentNullException(nameof(firstPlayer));
            if (secondPlayer == null)
                throw new ArgumentNullException(nameof(secondPlayer));
            if (firstPlayer.Id == secondPlayer.Id)
                throw new ArgumentException("플레이어 ID가 중복되었습니다.", nameof(secondPlayer));

            players.Add(firstPlayer.Id, firstPlayer);
            players.Add(secondPlayer.Id, secondPlayer);
            FirstPlayerId = firstPlayer.Id;
            secondPlayerId = secondPlayer.Id;
            CurrentPlayerId = firstPlayer.Id;

            Board = new BoardState(boardWidth, boardHeight);
            Players = new ReadOnlyDictionary<int, PlayerState>(players);
            Units = new ReadOnlyDictionary<int, UnitState>(units);
        }

        public int GetOpponentId(int playerId) => playerId == FirstPlayerId ? secondPlayerId : FirstPlayerId;

        public int GetBackRow(int playerId) => playerId == FirstPlayerId ? 0 : Board.Height - 1;

        // 상태의 기본 제약만 검사한다. 소환 비용/범위는 행동 처리기가 검사한다.
        // 실패할 때는 유닛 목록과 보드를 모두 변경하지 않는다.
        public bool TrySpawnUnit(UnitState unit, int x, int y)
        {
            if (unit == null || units.ContainsKey(unit.Id) ||
                !players.ContainsKey(unit.OwnerId))
                return false;

            if (!Board.TryPlace(unit.Id, x, y))
                return false;

            units.Add(unit.Id, unit);
            return true;
        }

        public bool TryMoveUnit(int unitId, int x, int y)
        {
            if (!units.ContainsKey(unitId))
                return false;

            return Board.TryMove(unitId, x, y);
        }

        // 제거는 사망 판정이 아니다. 사망/귀환 등 의미는 호출하는 처리기가 결정한다.
        public bool TryRemoveUnit(int unitId)
        {
            if (!units.ContainsKey(unitId) || !Board.TryRemove(unitId))
                return false;

            units.Remove(unitId);
            return true;
        }

        internal int AllocateUnitId() => nextUnitId++;

        internal int AllocateStatusId() => nextStatusId++;

        // 보드에 있지만 사망 일괄 처리를 기다리는 유닛. 대상으로 고르거나 다시 때리지 않는다.
        internal bool IsDying(UnitState unit) => unit.CurrentHP <= 0 || PendingDestroy.ContainsKey(unit.Id);
    }
}
