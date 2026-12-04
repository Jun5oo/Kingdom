using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Refactor
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class UnitView : MonoBehaviour
    {
        [SerializeField] private Image artwork;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text cpText;

        private int cp;
        private int maxHP;
        private int currentHP;
        private string statusText = string.Empty;

        public int UnitId { get; private set; }
        public int OwnerId { get; private set; }
        public bool IsConfigured => artwork != null && nameText != null && cpText != null;

        // 소환 이벤트로도 만들 수 있게 UnitState 대신 값을 받는다.
        public void Bind(int unitId, int ownerId, int cp, int maxHP, int currentHP, CardDefinition card)
        {
            // 클릭은 부모 칸의 Button으로 전달한다.
            foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            UnitId = unitId;
            OwnerId = ownerId;
            this.cp = cp;
            this.maxHP = maxHP;
            // shortcut: 그림이 있는 카드가 없어 숨긴다, 그림이 생기면 카드 ID → Sprite 연결 추가
            artwork.enabled = false;
            nameText.text = $"P{ownerId} · {card.CardName}";
            nameText.color = ownerId == 1
                ? new Color(0.4f, 0.75f, 1f)
                : new Color(1f, 0.55f, 0.4f);
            SetHP(currentHP);
        }

        public void SetHP(int currentHP)
        {
            this.currentHP = currentHP;
            Refresh();
        }

        public void SetCP(int cp)
        {
            this.cp = cp;
            Refresh();
        }

        // 붙은 상태 이상 이름 목록. 비어 있으면 표시하지 않는다.
        public void SetStatuses(string statusText)
        {
            this.statusText = statusText;
            Refresh();
        }

        // 기존 프리팹의 능력치 텍스트 하나에 모두 표시한다.
        private void Refresh()
        {
            cpText.text = string.IsNullOrEmpty(statusText)
                ? $"CP {cp}\nHP {currentHP}/{maxHP}"
                : $"CP {cp}\nHP {currentHP}/{maxHP}\n{statusText}";
        }
    }
}
