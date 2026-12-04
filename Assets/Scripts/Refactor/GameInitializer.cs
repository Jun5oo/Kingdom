using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Refactor
{
    // 씬 시작 시 게임 객체를 생성하고 연결한다.
    public sealed class GameInitializer : MonoBehaviour
    {
        private const int FirstPlayerId = 1;
        private const int SecondPlayerId = 2;

        [SerializeField] private BoardView boardView;
        [SerializeField] private UnitView unitPrefab;
        [SerializeField] private GamePresenter presenter;
        // 카드 ID 목록. 기본값은 폰 8장, 나이트 2장이다.
        // shortcut: 덱빌딩 화면이 없어 인스펙터에서 정한다. 덱빌딩(10.3)이 생기면 그 결과를 받는다.
        [SerializeField] private List<string> firstDeck = CreateDefaultDeck();
        [SerializeField] private List<string> secondDeck = CreateDefaultDeck();

        private void Start()
        {
            if (!IsSceneConfigured())
                return;

            if (!CardFiles.TryCreateDatabase(this, out CardDatabase database))
                return;

            GameState state = new(new PlayerState(FirstPlayerId), new PlayerState(SecondPlayerId));

            GameEngine engine = new(state, database);
            SubmitResult result = engine.StartGame(firstDeck, secondDeck, Environment.TickCount);
            if (!result.Succeeded)
            {
                Debug.LogError(result.Reason, this);
                return;
            }

            presenter.Initialize(engine, database, boardView, unitPrefab);
        }

        private static List<string> CreateDefaultDeck()
        {
            List<string> deck = new();
            for (int i = 0; i < 8; i++)
                deck.Add("1");
            deck.Add("2");
            deck.Add("2");
            return deck;
        }

        private bool IsSceneConfigured()
        {
            if (boardView == null || unitPrefab == null || presenter == null)
            {
                Debug.LogError("보드, 유닛 프리팹, Presenter를 지정해주세요.", this);
                return false;
            }

            if (!unitPrefab.IsConfigured)
            {
                Debug.LogError("유닛 프리팹의 Artwork, Name Text, CP Text를 연결해주세요.", this);
                return false;
            }

            Canvas canvas = boardView.GetComponentInParent<Canvas>();
            if (canvas == null || EventSystem.current == null)
            {
                Debug.LogError("보드의 Canvas와 씬의 EventSystem이 필요합니다.", this);
                return false;
            }

            if (canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();

            return true;
        }
    }
}
