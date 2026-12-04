using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Refactor;

namespace Kingdom.Tests
{
    public sealed class GameEngineTests
    {
        private const int DeckSize = 6;

        private GameEngine engine;

        [Test]
        public void MoveOneStepSucceedsAndReportsEvents()
        {
            StartWithTwoPawns();

            SubmitResult result = engine.Submit(1, new MoveCommand(1, new GridPos(2, 1)));

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.IsTrue(engine.State.Board.TryGetPosition(1, out int x, out int y));
            Assert.AreEqual((2, 1), (x, y));
            Assert.IsInstanceOf<UnitMoved>(result.Events[0]);
            Assert.AreEqual(1, ((ActionResourceChanged)result.Events[1]).Remaining);
        }

        [Test]
        public void NextSubmitDoesNotChangePreviousResultEvents()
        {
            // Processor를 게임 내내 쓰므로, 이전 결과의 이벤트 목록이 다음 Submit과 섞이지 않는지 확인한다.
            StartWithTwoPawns();

            SubmitResult first = engine.Submit(1, new MoveCommand(1, new GridPos(2, 1)));
            SubmitResult second = engine.Submit(1, new MoveCommand(1, new GridPos(2, 2)));

            Assert.IsTrue(second.Succeeded, second.Reason);
            Assert.AreEqual(2, first.Events.Count);
            Assert.AreEqual(2, second.Events.Count);
            Assert.AreEqual(new GridPos(2, 1), ((UnitMoved)first.Events[0]).To);
            Assert.AreEqual(new GridPos(2, 2), ((UnitMoved)second.Events[0]).To);
        }

        [Test]
        public void MoveBeyondMaxDistanceFailsWithoutChangingState()
        {
            StartWithTwoPawns();

            SubmitResult result = engine.Submit(1, new MoveCommand(1, new GridPos(2, 2)));

            Assert.IsFalse(result.Succeeded);
            Assert.IsNotEmpty(result.Reason);
            Assert.IsEmpty(result.Events);
            Assert.IsTrue(engine.State.Board.TryGetPosition(1, out int x, out int y));
            Assert.AreEqual((2, 0), (x, y));
            Assert.AreEqual(GameEngine.ActionsPerTurn, engine.State.Players[1].ActionResource);
        }

        [Test]
        public void NonLethalAttackKeepsDefender()
        {
            StartAdjacent("tank");

            SubmitResult result = engine.Submit(1, new AttackCommand(1, 2));

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(20, engine.State.Units[2].CurrentHP);
            Assert.AreEqual(20, ((UnitDamaged)result.Events[0]).RemainingHP);
            Assert.IsFalse(result.Events.OfType<UnitDied>().Any());
        }

        [Test]
        public void LethalAttackRemovesDefenderAfterDamageAndCost()
        {
            StartAdjacent("fighter");

            SubmitResult result = engine.Submit(1, new AttackCommand(1, 2));

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(3, result.Events.Count);
            Assert.IsInstanceOf<UnitDamaged>(result.Events[0]);
            Assert.IsInstanceOf<ActionResourceChanged>(result.Events[1]);
            Assert.AreEqual(DeathCause.Damage, ((UnitDied)result.Events[2]).Cause);
            Assert.IsFalse(engine.State.Units.ContainsKey(2));
            Assert.IsNull(engine.State.Board.GetUnitIdAt(2, 1));
        }

        [Test]
        public void AttackOnOpponentTurnFailsWithoutChangingState()
        {
            StartAdjacent("tank");

            SubmitResult result = engine.Submit(2, new AttackCommand(2, 1));

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(10, engine.State.Units[1].CurrentHP);
        }

        [Test]
        public void EndTurnPassesTurnAndGrantsActions()
        {
            StartWithTwoPawns();

            SubmitResult result = engine.Submit(1, new EndTurnCommand());

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(2, engine.State.CurrentPlayerId);
            Assert.AreEqual(2, engine.State.TurnNumber);
            Assert.AreEqual(GameEngine.ActionsPerTurn, engine.State.Players[2].ActionResource);
            Assert.AreEqual(2, result.Events.OfType<TurnStarted>().Single().PlayerId);
        }

        [Test]
        public void EndTurnOnOpponentTurnFails()
        {
            StartWithTwoPawns();

            Assert.IsFalse(engine.Submit(2, new EndTurnCommand()).Succeeded);
            Assert.AreEqual(1, engine.State.CurrentPlayerId);
        }

        [Test]
        public void AvailableCommandsListCurrentPlayerActionsOnly()
        {
            StartAdjacent("fighter");

            IReadOnlyList<GameCommand> commands = engine.GetAvailableCommands(1);

            Assert.IsTrue(commands.OfType<EndTurnCommand>().Any());
            Assert.IsTrue(commands.OfType<AttackCommand>().Any(c => c.AttackerId == 1 && c.DefenderId == 2));
            Assert.IsTrue(commands.OfType<MoveCommand>().Any(c => c.UnitId == 1 && c.Target.X == 1 && c.Target.Y == 0));
            Assert.IsEmpty(engine.GetAvailableCommands(2));
        }

        [Test]
        public void DrawIsVisibleOnlyToDrawer()
        {
            SubmitResult result = StartWithDecks();

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(GameEngine.InitialHandSize, engine.State.Players[1].Hand.Count);
            Assert.AreEqual(DeckSize - GameEngine.InitialHandSize, engine.State.Players[1].DeckCount);

            IReadOnlyList<GameEvent> seenByFirst = result.EventsFor(1);
            Assert.AreEqual(engine.State.Players[1].Hand, seenByFirst.OfType<CardDrawn>().Select(e => e.CardId));
            Assert.IsTrue(seenByFirst.OfType<OpponentDrewCard>().All(e => e.PlayerId == 2));

            // 상대의 드로우는 장수만 보인다.
            IReadOnlyList<GameEvent> seenBySecond = result.EventsFor(2);
            Assert.IsTrue(seenBySecond.OfType<CardDrawn>().All(e => e.PlayerId == 2));
            Assert.AreEqual(GameEngine.InitialHandSize, seenBySecond.OfType<OpponentDrewCard>().Count(e => e.PlayerId == 1));
        }

        [Test]
        public void KingsArePlacedSimultaneouslyAndRevealedTogether()
        {
            StartWithDecks();

            Assert.IsTrue(engine.GetAvailableCommands(1).OfType<PlaceKingCommand>().All(c => c.Position.Y == 0));
            Assert.AreEqual(engine.State.Board.Width, engine.GetAvailableCommands(2).OfType<PlaceKingCommand>().Count());
            Assert.IsFalse(engine.Submit(1, new EndTurnCommand()).Succeeded);

            // 후공이 먼저 정해도 되고, 두 명이 모두 정할 때까지 위치를 공개하지 않는다.
            SubmitResult first = engine.Submit(2, new PlaceKingCommand(new GridPos(3, 6)));
            Assert.IsTrue(first.Succeeded, first.Reason);
            Assert.IsEmpty(first.Events.OfType<UnitSummoned>());
            Assert.IsEmpty(engine.State.Units);
            Assert.IsFalse(engine.Submit(2, new PlaceKingCommand(new GridPos(4, 6))).Succeeded);
            Assert.IsFalse(engine.Submit(1, new PlaceKingCommand(new GridPos(3, 1))).Succeeded);

            SubmitResult second = engine.Submit(1, new PlaceKingCommand(new GridPos(3, 0)));

            Assert.IsTrue(second.Succeeded, second.Reason);
            List<UnitSummoned> kings = second.Events.OfType<UnitSummoned>().ToList();
            Assert.AreEqual(new[] { 1, 2 }, kings.Select(e => e.OwnerId));
            Assert.AreEqual(new[] { new GridPos(3, 0), new GridPos(3, 6) }, kings.Select(e => e.Position));
            Assert.AreEqual(GamePhase.Main, engine.State.Phase);
            Assert.AreEqual(1, engine.State.CurrentPlayerId);
            Assert.AreEqual(GameEngine.ActionsPerTurn, engine.State.Players[1].ActionResource);
        }

        [Test]
        public void SummonMovesCardFromHandToBoard()
        {
            StartWithDecks();
            PlaceKings();
            string cardId = engine.State.Players[1].Hand[0];

            Assert.IsFalse(engine.Submit(1, new SummonCommand(0, new GridPos(0, 1))).Succeeded);
            SubmitResult result = engine.Submit(1, new SummonCommand(0, new GridPos(0, 0)));

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(cardId, ((CardPlayed)result.Events[0]).CardId);
            Assert.AreEqual(cardId, ((UnitSummoned)result.Events[1]).CardId);
            Assert.AreEqual(GameEngine.InitialHandSize - 1, engine.State.Players[1].Hand.Count);
            Assert.AreEqual(GameEngine.ActionsPerTurn - 1, engine.State.Players[1].ActionResource);
        }

        [Test]
        public void TurnStartDrawsOneCard()
        {
            StartWithDecks();
            PlaceKings();

            SubmitResult result = engine.Submit(1, new EndTurnCommand());

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(1, result.EventsFor(2).OfType<CardDrawn>().Count());
            Assert.AreEqual(GameEngine.InitialHandSize + 1, engine.State.Players[2].Hand.Count);
        }

        [Test]
        public void DestroyedUnitGoesToGraveyard()
        {
            StartAdjacent("fighter");

            engine.Submit(1, new AttackCommand(1, 2));

            Assert.AreEqual(new[] { "fighter" }, engine.State.Players[2].Graveyard);
        }

        [Test]
        public void KillingKingEndsGame()
        {
            // 킹(HP 20)을 CP 10으로 두 번 공격한다.
            StartGame(new UnitPlacement(1, "fighter", new GridPos(2, 0)),
                new UnitPlacement(2, GameEngine.KingCardId, new GridPos(2, 1)));

            Assert.IsTrue(engine.Submit(1, new AttackCommand(1, 2)).Succeeded);
            SubmitResult result = engine.Submit(1, new AttackCommand(1, 2));

            Assert.IsTrue(result.Succeeded, result.Reason);
            Assert.AreEqual(1, result.Events.OfType<GameEnded>().Single().WinnerId);
            Assert.AreEqual(GamePhase.GameOver, engine.State.Phase);
            Assert.AreEqual(1, engine.State.WinnerId);
            Assert.IsEmpty(engine.GetAvailableCommands(1));
            Assert.IsEmpty(engine.GetAvailableCommands(2));
            Assert.IsFalse(engine.Submit(1, new EndTurnCommand()).Succeeded);
        }

        private SubmitResult StartWithDecks()
        {
            CreateEngine();
            string[] deck = { "pawn", "fighter", "tank", "pawn", "fighter", "tank" };
            return engine.StartGame(deck, deck, 7);
        }

        private void PlaceKings()
        {
            Assert.IsTrue(engine.Submit(1, new PlaceKingCommand(new GridPos(3, 0))).Succeeded);
            Assert.IsTrue(engine.Submit(2, new PlaceKingCommand(new GridPos(3, 6))).Succeeded);
        }

        // 상하좌우 1칸을 공격할 수 있는 테스트 카드를 만든다.
        private static string FighterJson(string id, int hp) => CardLoaderTests.PawnJson
            .Replace(@"""id"": ""pawn""", $@"""id"": ""{id}""")
            .Replace(@"""baseHP"": 10", $@"""baseHP"": {hp}")
            .Replace(@"""movement""", @"""attack"": { ""directions"": ""Orthogonal"", ""maxDistance"": 1 }, ""movement""");

        private void StartGame(params UnitPlacement[] placements)
        {
            CreateEngine();
            Assert.IsTrue(engine.StartGame(placements, out string reason), reason);
        }

        private void CreateEngine()
        {
            CardDatabase database = new(CardLoader.Load(new[]
            {
                ("pawn.json", CardLoaderTests.PawnJson),
                ("fighter.json", FighterJson("fighter", 10)),
                ("tank.json", FighterJson("tank", 30)),
                ("king.json", FighterJson(GameEngine.KingCardId, 20)),
            }));
            engine = new GameEngine(new GameState(new PlayerState(1), new PlayerState(2)), database);
        }

        private void StartWithTwoPawns() => StartGame(
            new UnitPlacement(1, "pawn", new GridPos(2, 0)),
            new UnitPlacement(2, "pawn", new GridPos(4, 6)));

        private void StartAdjacent(string defenderCardId) => StartGame(
            new UnitPlacement(1, "fighter", new GridPos(2, 0)),
            new UnitPlacement(2, defenderCardId, new GridPos(2, 1)));
    }
}
