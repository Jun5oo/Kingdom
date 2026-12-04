using System;
using System.Collections.Generic;

namespace Refactor
{
    // 플레이어의 행동 요청. 데이터만 담고 실행은 GameEngine이 맡는다.
    public abstract class GameCommand
    {
    }

    public sealed class MoveCommand : GameCommand
    {
        public int UnitId { get; }
        public GridPos Target { get; }

        public MoveCommand(int unitId, GridPos target)
        {
            UnitId = unitId;
            Target = target;
        }
    }

    public sealed class AttackCommand : GameCommand
    {
        public int AttackerId { get; }
        public int DefenderId { get; }

        public AttackCommand(int attackerId, int defenderId)
        {
            AttackerId = attackerId;
            DefenderId = defenderId;
        }
    }

    public sealed class EndTurnCommand : GameCommand
    {
    }

    // EffectIndex는 유닛 카드의 효과 목록에서의 위치다.
    public sealed class ActivateEffectCommand : GameCommand
    {
        public int UnitId { get; }
        public int EffectIndex { get; }

        public ActivateEffectCommand(int unitId, int effectIndex)
        {
            UnitId = unitId;
            EffectIndex = effectIndex;
        }
    }

    // 킹 배치 단계에서 두 플레이어가 순서 없이 낸다.
    public sealed class PlaceKingCommand : GameCommand
    {
        public GridPos Position { get; }

        public PlaceKingCommand(GridPos position)
        {
            Position = position;
        }
    }

    // HandIndex는 손패 목록에서의 위치다.
    public sealed class SummonCommand : GameCommand
    {
        public int HandIndex { get; }
        public GridPos Position { get; }

        public SummonCommand(int handIndex, GridPos position)
        {
            HandIndex = handIndex;
            Position = position;
        }
    }

    // 선택 대기(GameState.PendingChoice)에 대한 응답.
    public sealed class ChooseCommand : GameCommand
    {
        public IReadOnlyList<int> UnitIds { get; }

        public ChooseCommand(params int[] unitIds)
        {
            UnitIds = unitIds ?? throw new ArgumentNullException(nameof(unitIds));
        }
    }
}
