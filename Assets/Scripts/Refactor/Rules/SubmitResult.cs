using System;
using System.Collections.Generic;
using System.Linq;

namespace Refactor
{
    // Submit의 결과. 실패하면 Reason에 사유가 있고 Events는 비어 있다.
    public sealed class SubmitResult
    {
        public bool Succeeded { get; }
        public string Reason { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        private SubmitResult(bool succeeded, string reason, IReadOnlyList<GameEvent> events)
        {
            Succeeded = succeeded;
            Reason = reason;
            Events = events;
        }

        // 그 플레이어가 받아도 되는 이벤트만 남긴다. 서버가 보내기 전에 쓴다(10단계).
        public IReadOnlyList<GameEvent> EventsFor(int playerId)
            => Events.Where(e => e.VisibleTo == null || e.VisibleTo == playerId).ToList();

        public static SubmitResult Ok(IReadOnlyList<GameEvent> events) => new SubmitResult(true, string.Empty, events);
        public static SubmitResult Fail(string reason) => new SubmitResult(false, reason, Array.Empty<GameEvent>());
    }
}
