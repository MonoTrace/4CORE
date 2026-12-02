using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace FourCore.EditorTools
{
    public static class ChapterTransitionChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        public static string Result { get; private set; } = "Not run";
        private static T Read<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
        private static void Need(bool value, string message) { if (!value) throw new Exception(message); }

        public static void Run()
        {
            Result = "RUNNING";
            UnityEngine.Object.FindAnyObjectByType<GameFlowController>().StartCoroutine(Report());
        }

        private static IEnumerator Report()
        {
            IEnumerator test = Check();
            while (true)
            {
                object next;
                try { if (!test.MoveNext()) break; next = test.Current; }
                catch (Exception error) { Result = "FAIL: " + error; Debug.LogException(error); yield break; }
                yield return next;
            }
            Result = "PASS: chapters 1->2 and 2->3 fly before the descending reward panel, preserve card absorption, fly during banners, and restore coordinates/input on arrival";
            Debug.Log(Result);
        }

        private static IEnumerator Check()
        {
            var flow = UnityEngine.Object.FindAnyObjectByType<GameFlowController>();
            var manager = UnityEngine.Object.FindAnyObjectByType<EnemyManager>();
            var controls = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            var board = UnityEngine.Object.FindAnyObjectByType<BoardView>();
            var presentation = UnityEngine.Object.FindAnyObjectByType<RunPresentation>();
            if (flow.State == GameFlowState.Title) flow.BeginStageMode();
            float deadline = Time.realtimeSinceStartup + 10f;
            while (flow.State != GameFlowState.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Need(flow.State == GameFlowState.Playing, "initial stage did not start");
            var group = Read<CanvasGroup>(flow, "rewardGroup");
            var button = Read<UnityEngine.UI.Button>(flow, "freezeReward");
            var player = Read<PlayerState>(manager, "playerState");
            var view = Read<PlayerView>(controls, "playerView");
            for (int chapter = 1; chapter <= 2; chapter++)
            {
                Need(manager.Run.Chapter == chapter, "unexpected source chapter");
                if (chapter == 2)
                {
                    player.Restore(new GridPosition(18, 5), FacingDirection.Left);
                    view.Apply(player);
                }
                // A completed chapter fixture, preserving all gameplay state and world placement.
                var snapshot = manager.Capture();
                typeof(EnemyManager.Snapshot).GetField("States", Fields | BindingFlags.Public).SetValue(snapshot, Array.Empty<EnemyState>());
                manager.Restore(snapshot);
                manager.Run.BeginBoss();
                manager.Run.CompleteBoss();
                Vector3 departure = view.transform.position;
                int turn = controls.CurrentTurn;
                typeof(GameFlowController).GetMethod("ShowReward", Fields).Invoke(flow, null);
                var iris = Read<RewardIris>(flow, "rewardIris");
                var panel = Read<RectTransform>(flow, "rewardPanel");
                float initialPanelY = panel.anchoredPosition.y, lastPanelY = initialPanelY;
                bool exit = false, descended = false;
                float lastPlayerX = departure.x;
                deadline = Time.realtimeSinceStartup + 8f;
                while (!group.interactable && Time.realtimeSinceStartup < deadline)
                {
                    Need(!controls.GameplayInputEnabled && !controls.TryMove(Vector2Int.up) && !controls.TryWait(), "input accepted before reward selection");
                    Need(controls.CurrentTurn == turn, "turn advanced during departure");
                    Need(view.transform.position.x + .01f >= lastPlayerX, "player moved left during departure");
                    lastPlayerX = view.transform.position.x;
                    Need(panel.anchoredPosition.y <= lastPanelY + .01f, "reward panel moved upward");
                    lastPanelY = panel.anchoredPosition.y;
                    descended |= lastPanelY < initialPanelY - 1f;
                    if (flow.ChapterFlightActive && lastPanelY >= initialPanelY - .01f && view.transform.position.x > departure.x + 1f) exit = true;
                    yield return null;
                }
                Need(group.interactable, "cards not ready");
                Need(exit && descended && flow.ChapterFlightActive, "flight must precede the descending panel");
                Vector3 viewport = Camera.main.WorldToViewportPoint(view.transform.position);
                float screenY = Read<float>(flow, "chapterPlayerScreenY");
                Need(Mathf.Abs(viewport.x - .5f) < .02f && Mathf.Abs(viewport.y - screenY) < .02f, "player not framed below center");
                float origin = board.transform.position.x;
                button.onClick.Invoke();
                button.onClick.Invoke();
                Need(manager.Run.Chapter == chapter + 1, "reward must be applied once");
                bool banner = false, entry = false, gapChecked = false, absorption = false;
                float lastX = Camera.main.transform.position.x;
                lastPlayerX = view.transform.position.x;
                deadline = Time.realtimeSinceStartup + 12f;
                while (flow.State != GameFlowState.Playing && Time.realtimeSinceStartup < deadline)
                {
                    Need(!controls.GameplayInputEnabled && !controls.TryMove(Vector2Int.up) && !controls.TryWait(), "input accepted during transition");
                    Need(controls.CurrentTurn == turn, "turn advanced during transition");
                    float x = Camera.main.transform.position.x;
                    Need(x + .01f >= lastX, "camera moved left");
                    lastX = x;
                    Need(view.transform.position.x + .01f >= lastPlayerX, "player moved left after selection");
                    lastPlayerX = view.transform.position.x;
                    absorption |= view.GetComponentsInChildren<SpawnPulse>().Length > 0;
                    entry |= flow.Stage == IntroStage.ChapterEntry;
                    if (presentation.ChapterBannerActive)
                    {
                        banner = true;
                        viewport = Camera.main.WorldToViewportPoint(view.transform.position);
                        if (!gapChecked)
                        {
                            float left = x - Camera.main.orthographicSize * Camera.main.aspect;
                            float right = x + Camera.main.orthographicSize * Camera.main.aspect;
                            Need(left > origin + 9f && right < board.transform.position.x - 9f, "grid visible at banner start");
                            Need(Camera.main.backgroundColor == Color.black, "banner backdrop must start black");
                            gapChecked = true;
                        }
                        if (flow.Stage != IntroStage.ChapterEntry)
                            Need(Mathf.Abs(viewport.x - .5f) < .025f && viewport.y < .4f, "banner overlaps player framing");
                    }
                    yield return null;
                }
                Need(flow.State == GameFlowState.Playing && controls.GameplayInputEnabled && exit && banner && entry && absorption, "flight/card absorption/transition incomplete");
                Need(!flow.ChapterFlightActive, "flight not released on arrival");
                Need(board.transform.position.x > origin && Mathf.Abs(Camera.main.transform.position.x - board.transform.position.x) < .01f, "camera did not arrive at next grid");
                Vector3 expected = view.transform.parent.TransformPoint(GameConfig.LogicalToWorld(player.Position, -.1f));
                Need(Vector3.Distance(expected, view.transform.position) < .01f, "player lost logical alignment");
                yield return null;
                Need(!Read<TMPro.TMP_Text>(presentation, "noticeText").gameObject.activeSelf, "banner repeated after arrival");
                Need(controls.TryMove(Vector2Int.up), "gameplay did not resume");
            }
        }
    }
}
