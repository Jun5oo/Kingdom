using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Refactor
{
    // 입력을 명령으로 보내고, 엔진이 돌려준 이벤트를 화면에 재생한다.
    public sealed class GamePresenter : MonoBehaviour
    {
        private readonly Dictionary<int, UnitView> unitViews = new();
        private readonly Dictionary<int, GridPos> unitPositions = new();
        private readonly Dictionary<int, int> abilityResources = new();
        // 플레이어별 손패 카드 ID. 엔진의 손패와 순서가 같다.
        private readonly Dictionary<int, List<string>> hands = new();
        // 유닛 ID → 상태 이상 ID → 표시 이름.
        private readonly Dictionary<int, Dictionary<int, string>> unitStatuses = new();

        private IReadOnlyList<GameCommand> availableCommands = Array.Empty<GameCommand>();

        private GameEngine engine;
        private CardDatabase database;
        private BoardView boardView;
        private UnitView unitPrefab;

        private int? selectedUnitId;
        private int? selectedHandIndex;
        // 핫시트라 한 화면에서 두 플레이어가 번갈아 조작한다. 지금 조작하는 플레이어다.
        private int currentPlayerId;
        private int turnNumber;
        private int remainingActions;
        private bool isGameOver;
        private string status = string.Empty;

        // 임시 HUD. 별도 HUD View를 만들면 옮긴다.
        private void OnGUI()
        {
            if (engine == null)
                return;

            GUILayout.BeginArea(new Rect(12, 12, Mathf.Min(520, Screen.width - 24), 150), GUI.skin.box);
            GUILayout.Label($"{turnNumber}턴 · 플레이어 {currentPlayerId}");
            GUILayout.Label($"남은 행동: {remainingActions} / {GameEngine.ActionsPerTurn} · 능력 자원: {abilityResources[currentPlayerId]}");
            GUILayout.Label(status);
            if (GUILayout.Button("턴 종료"))
                SubmitCommand(new EndTurnCommand());
            GUILayout.EndArea();

            DrawHand();
        }

        private void OnDestroy()
        {
            if (boardView != null)
                boardView.CellClicked -= OnCellClicked;
        }

        // 엔진 상태는 여기서만 읽는다. 이후 변화는 이벤트로만 받는다.
        public void Initialize(GameEngine engine, CardDatabase database, BoardView boardView, UnitView unitPrefab)
        {
            if (this.engine != null)
                throw new InvalidOperationException("이미 초기화되었습니다.");

            this.database = database ?? throw new ArgumentNullException(nameof(database));
            this.unitPrefab = unitPrefab != null ? unitPrefab : throw new ArgumentNullException(nameof(unitPrefab));
            this.boardView = boardView != null ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.boardView.CellClicked += OnCellClicked;

            GameState state = engine.State;
            // Show는 기존 칸을 다시 만들므로 유닛 UI 생성 전에 한 번 호출한다.
            this.boardView.Show(state.Board);
            foreach (UnitState unit in state.Units.Values)
            {
                if (!state.Board.TryGetPosition(unit.Id, out int x, out int y))
                    throw new InvalidOperationException($"보드에 없는 유닛입니다: {unit.Id}");

                CreateUnitView(unit.Id, unit.OwnerId, unit.CardDefinitionId, new GridPos(x, y),
                    engine.GetCP(unit.Id), unit.MaxHP, unit.CurrentHP);
            }

            foreach (PlayerState player in state.Players.Values)
            {
                abilityResources[player.Id] = player.AbilityResource;
                hands[player.Id] = new List<string>(player.Hand);
            }

            currentPlayerId = state.CurrentPlayerId;
            turnNumber = state.TurnNumber;
            remainingActions = state.Players[currentPlayerId].ActionResource;
            availableCommands = engine.GetAvailableCommands(currentPlayerId);
            status = state.Phase == GamePhase.KingPlacement
                ? KingPlacementMessage(currentPlayerId)
                : $"플레이어 {currentPlayerId}의 유닛을 선택해주세요.";
            RefreshHighlights();
        }

        private void OnCellClicked(int x, int y)
        {
            if (!isActiveAndEnabled)
                return;

            GridPos cell = new(x, y);
            if (availableCommands.Any(command => command is PlaceKingCommand))
            {
                SubmitCommand(new PlaceKingCommand(cell));
                return;
            }

            int? occupant = FindUnitAt(x, y);
            if (occupant.HasValue && unitViews[occupant.Value].OwnerId == currentPlayerId)
            {
                selectedHandIndex = null;
                selectedUnitId = selectedUnitId == occupant ? null : occupant;
                status = selectedUnitId.HasValue ? "빈칸은 이동, 적 유닛은 공격입니다." : "선택을 해제했습니다.";
                RefreshHighlights();
                return;
            }

            if (selectedHandIndex.HasValue)
            {
                SubmitCommand(new SummonCommand(selectedHandIndex.Value, cell));
                return;
            }

            if (!selectedUnitId.HasValue)
            {
                status = "먼저 아군 유닛이나 손패를 선택해주세요.";
                return;
            }

            if (occupant.HasValue)
                SubmitCommand(new AttackCommand(selectedUnitId.Value, occupant.Value));
            else
                SubmitCommand(new MoveCommand(selectedUnitId.Value, cell));
        }

        // 지금 조작하는 플레이어의 손패만 보여준다. 상대 손패는 장수만 보인다.
        private void DrawHand()
        {
            List<string> hand = hands[currentPlayerId];
            GUILayout.BeginArea(new Rect(12, Screen.height - 96, Screen.width - 24, 84), GUI.skin.box);
            GUILayout.Label($"플레이어 {currentPlayerId}의 손패 · 상대 손패 {hands[GetOpponentId(currentPlayerId)].Count}장");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < hand.Count; i++)
            {
                string label = GetCardName(hand[i]);
                if (GUILayout.Button(selectedHandIndex == i ? $"[{label}]" : label, GUILayout.Width(100)))
                    SelectHandCard(i);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void SelectHandCard(int handIndex)
        {
            selectedUnitId = null;
            selectedHandIndex = selectedHandIndex == handIndex ? null : handIndex;
            status = selectedHandIndex.HasValue ? "소환할 칸을 선택해주세요." : "선택을 해제했습니다.";
            RefreshHighlights();
        }

        private void SubmitCommand(GameCommand command)
        {
            SubmitResult result = engine.Submit(currentPlayerId, command);
            if (!result.Succeeded)
            {
                status = result.Reason;
                return;
            }

            // 손패 위치는 소환으로 바뀌므로 선택을 유지하지 않는다.
            selectedHandIndex = null;
            foreach (GameEvent gameEvent in result.Events)
                Play(gameEvent);

            if (remainingActions == 0 && !isGameOver && command is MoveCommand or AttackCommand or SummonCommand)
            {
                status = command is MoveCommand
                    ? "행동을 모두 사용했습니다. 턴 종료 버튼을 눌러주세요."
                    : status + " 턴 종료 버튼을 눌러주세요.";
            }

            availableCommands = engine.GetAvailableCommands(currentPlayerId);
            RefreshHighlights();
        }

        private void Play(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case UnitMoved moved:
                    boardView.MoveUnitView(unitViews[moved.UnitId], moved.To.X, moved.To.Y);
                    unitPositions[moved.UnitId] = moved.To;
                    status = "이동했습니다. 같은 유닛으로 한 번 더 행동할 수 있습니다.";
                    break;

                case UnitDamaged damaged:
                    unitViews[damaged.UnitId].SetHP(damaged.RemainingHP);
                    status = damaged.RemainingHP > 0
                        ? $"{damaged.Amount} 피해. 상대 HP: {damaged.RemainingHP}"
                        : $"{damaged.Amount} 피해. 적을 처치했습니다.";
                    break;

                case UnitDied died:
                    UnitView view = unitViews[died.UnitId];
                    view.gameObject.SetActive(false);
                    Destroy(view.gameObject);
                    unitViews.Remove(died.UnitId);
                    unitPositions.Remove(died.UnitId);
                    unitStatuses.Remove(died.UnitId);
                    if (selectedUnitId == died.UnitId)
                        selectedUnitId = null;
                    break;

                case UnitSummoned summoned:
                    CreateUnitView(summoned.UnitId, summoned.OwnerId, summoned.CardId, summoned.Position,
                        summoned.CP, summoned.HP, summoned.HP);
                    break;

                case UnitCPChanged cpChanged:
                    unitViews[cpChanged.UnitId].SetCP(cpChanged.CP);
                    break;

                case StatusAdded added:
                    if (!unitStatuses.TryGetValue(added.UnitId, out Dictionary<int, string> statuses))
                        unitStatuses[added.UnitId] = statuses = new Dictionary<int, string>();
                    statuses[added.StatusId] = added.Type.HasValue ? added.Type.Value.ToString() : GetCardName(added.SourceCardId);
                    unitViews[added.UnitId].SetStatuses(string.Join(", ", statuses.Values));
                    break;

                case StatusRemoved removed:
                    if (unitStatuses.TryGetValue(removed.UnitId, out Dictionary<int, string> remaining))
                    {
                        remaining.Remove(removed.StatusId);
                        unitViews[removed.UnitId].SetStatuses(string.Join(", ", remaining.Values));
                    }
                    break;

                case ActionResourceChanged changed:
                    // 효과로 상대 자원이 바뀔 수 있으므로 현재 플레이어 것만 반영한다.
                    if (changed.PlayerId == currentPlayerId)
                        remainingActions = changed.Remaining;
                    break;

                case AbilityResourceChanged ability:
                    abilityResources[ability.PlayerId] = ability.Remaining;
                    break;

                case CardDrawn drawn:
                    hands[drawn.PlayerId].Add(drawn.CardId);
                    break;

                case OpponentDrewCard:
                    // 핫시트는 두 플레이어의 CardDrawn을 모두 받으므로 장수를 따로 세지 않는다.
                    // 네트워크 클라이언트(9단계)는 상대 CardDrawn을 받지 못하므로 이 이벤트로 센다.
                    break;

                case CardPlayed played:
                    hands[played.PlayerId].RemoveAt(played.HandIndex);
                    status = $"{GetCardName(played.CardId)}을(를) 소환했습니다.";
                    break;

                case KingPositionChosen chosen:
                    // 위치를 정한 플레이어 다음은 상대가 고른다. 둘 다 정하면 TurnStarted가 선공으로 바꾼다.
                    currentPlayerId = GetOpponentId(chosen.PlayerId);
                    status = KingPlacementMessage(currentPlayerId);
                    break;

                case TurnStarted started:
                    currentPlayerId = started.PlayerId;
                    turnNumber = started.TurnNumber;
                    selectedUnitId = null;
                    selectedHandIndex = null;
                    status = $"플레이어 {started.PlayerId}의 턴입니다.";
                    break;

                case GameEnded ended:
                    isGameOver = true;
                    selectedUnitId = null;
                    status = ended.WinnerId.HasValue ? $"플레이어 {ended.WinnerId}의 승리입니다." : "무승부입니다.";
                    break;

                default:
                    throw new ArgumentException($"재생할 수 없는 이벤트입니다: {gameEvent.GetType().Name}", nameof(gameEvent));
            }
        }

        private void RefreshHighlights()
        {
            boardView.ClearHighlights();
            foreach (GameCommand command in availableCommands)
            {
                switch (command)
                {
                    case PlaceKingCommand place:
                        boardView.HighlightCell(place.Position.X, place.Position.Y, CellHighlight.Move);
                        break;

                    case SummonCommand summon when summon.HandIndex == selectedHandIndex:
                        boardView.HighlightCell(summon.Position.X, summon.Position.Y, CellHighlight.Move);
                        break;

                    case MoveCommand move when move.UnitId == selectedUnitId:
                        boardView.HighlightCell(move.Target.X, move.Target.Y, CellHighlight.Move);
                        break;

                    case AttackCommand attack when attack.AttackerId == selectedUnitId:
                        GridPos target = unitPositions[attack.DefenderId];
                        boardView.HighlightCell(target.X, target.Y, CellHighlight.Attack);
                        break;
                }
            }

            if (!selectedUnitId.HasValue)
                return;

            GridPos selected = unitPositions[selectedUnitId.Value];
            boardView.HighlightCell(selected.X, selected.Y, CellHighlight.Selected);
        }

        private void CreateUnitView(int unitId, int ownerId, string cardId, GridPos position,
            int cp, int maxHP, int currentHP)
        {
            if (!database.TryGetCard(cardId, out CardDefinition card))
                throw new InvalidOperationException($"등록되지 않은 카드입니다: {cardId}");

            UnitView view = boardView.CreateUnitView(unitPrefab, position.X, position.Y);
            view.Bind(unitId, ownerId, cp, maxHP, currentHP, card);
            unitViews.Add(unitId, view);
            unitPositions.Add(unitId, position);
        }

        private int? FindUnitAt(int x, int y)
        {
            foreach (KeyValuePair<int, GridPos> entry in unitPositions)
            {
                if (entry.Value.X == x && entry.Value.Y == y)
                    return entry.Key;
            }

            return null;
        }

        // 2인 게임이므로 손패를 가진 다른 플레이어가 상대다.
        private int GetOpponentId(int playerId) => hands.Keys.First(id => id != playerId);

        private string GetCardName(string cardId)
            => database.TryGetCard(cardId, out CardDefinition card) ? card.CardName : cardId;

        private static string KingPlacementMessage(int playerId)
            => $"플레이어 {playerId}: 킹을 놓을 맨 뒷줄 칸을 선택해주세요.";
    }
}
