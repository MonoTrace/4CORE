using UnityEngine;

namespace FourCore
{
    // Gives each chapter its own backdrop and grid colour, matching its enemies:
    // 1 ASSAULT deep navy / blue grid, 2 PHASE green, 3 ARTILLERY ember. When the chapter
    // changes the colours step over in four coarse beats (dot-art timing) rather than a smooth fade.
    // Infinite mode keeps its red grid and the default backdrop.
    public sealed class ChapterTheme : MonoBehaviour
    {
        private const float TransitionSeconds = 0.6f;
        private BoardView board;
        private Camera view;
        private EnemyManager encounter;
        private GameFlowController flow;
        private Color fromBackground, fromGrid;
        private int shownChapter = -1;
        private bool shownInfinite;
        private float age = TransitionSeconds;

        public static Color Background(int chapter) => StageCatalog.Theme(chapter) switch
        {
            StageTheme.Assault => new Color(0.008f, 0.014f, 0.032f, 1f),
            StageTheme.Phase => new Color(0.006f, 0.026f, 0.014f, 1f),
            _ => new Color(0.034f, 0.014f, 0.006f, 1f),
        };

        // Alpha 0.9 like the original grid; BoardView's fade multiplies it.
        public static Color Grid(int chapter) => StageCatalog.Theme(chapter) switch
        {
            StageTheme.Assault => new Color(0.11f, 0.28f, 0.48f, 0.9f),
            StageTheme.Phase => new Color(0.12f, 0.5f, 0.24f, 0.9f),
            _ => new Color(0.55f, 0.27f, 0.07f, 0.9f),
        };

        public static ChapterTheme Create(BoardView board, Camera view, EnemyManager encounter, GameFlowController flow = null)
        {
            if (board == null || view == null || encounter == null) return null;
            ChapterTheme theme = board.gameObject.AddComponent<ChapterTheme>();
            theme.board = board; theme.view = view; theme.encounter = encounter;
            theme.flow = flow;
            return theme;
        }

        private void LateUpdate()
        {
            RunState run = encounter.Run;
            if (run == null) return;
            if (run.IsInfinite)
            {
                // Leave the infinite red grid (BoardView.SetMode) alone; restore the default backdrop once.
                if (!shownInfinite) view.backgroundColor = Background(1);
                shownInfinite = true;
                shownChapter = -1;
                return;
            }
            if (shownInfinite || shownChapter < 0)
            {
                // First frame (or back from infinite): snap straight to the chapter's look.
                shownInfinite = false;
                shownChapter = run.Chapter;
                age = TransitionSeconds;
                Apply(Background(run.Chapter), Grid(run.Chapter));
                return;
            }
            if (run.Chapter != shownChapter)
            {
                fromBackground = view.backgroundColor;
                fromGrid = board.GridColor;
                shownChapter = run.Chapter;
                age = 0f;
            }
            if (age < TransitionSeconds)
            {
                age += Time.unscaledDeltaTime;
                float t = Mathf.Floor(Mathf.Clamp01(age / TransitionSeconds) * 4f) / 4f;
                Apply(Color.Lerp(fromBackground, Background(shownChapter), t), Color.Lerp(fromGrid, Grid(shownChapter), t));
            }
        }

        private void Apply(Color background, Color grid)
        {
            if (flow == null || !flow.ChapterFlightActive) view.backgroundColor = background;
            board.SetGridColor(grid);
        }
    }
}
