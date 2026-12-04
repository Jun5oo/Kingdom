using System.Collections.Generic;

namespace Refactor
{
    public sealed class PlayerState
    {
        // 카드 ID 목록. 맨 앞이 덱 맨 위다.
        private readonly List<string> deck = new();
        private readonly List<string> hand = new();
        private readonly List<string> graveyard = new();

        public int Id { get; }
        public int ActionResource { get; internal set; }
        public int AbilityResource { get; internal set; }

        public IReadOnlyList<string> Hand => hand;
        public IReadOnlyList<string> Graveyard => graveyard;
        // 덱 순서는 숨겨진 정보이므로 장수만 공개한다.
        public int DeckCount => deck.Count;

        public PlayerState(int id)
        {
            Id = id;
        }

        internal void SetDeck(IEnumerable<string> cardIds)
        {
            deck.Clear();
            deck.AddRange(cardIds);
        }

        internal bool TryDraw(out string cardId)
        {
            if (deck.Count == 0)
            {
                cardId = null;
                return false;
            }

            cardId = deck[0];
            deck.RemoveAt(0);
            hand.Add(cardId);
            return true;
        }

        internal void RemoveFromHand(int index) => hand.RemoveAt(index);

        internal void AddToGraveyard(string cardId) => graveyard.Add(cardId);
    }
}
