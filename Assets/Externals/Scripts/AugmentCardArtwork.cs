using UnityEngine;

namespace FourCore
{
    // Augment card frame and emblem in the game's dot art, drawn directly by the UI canvas: everything is
    // whole dots on a grid (notched corners, 1-dot border, header band, dotted divider), the emblem is a
    // 15x15 dot map per augment, and hover lights the card in coarse steps with corner brackets outside,
    // like the menu buttons.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AugmentCardArtwork : UnityEngine.UI.MaskableGraphic
    {
        private const float Dot = 6f;         // frame dot size in UI px
        private const float IconDot = 8f;     // emblem dot size
        private const float IconY = 109f;     // emblem centre above the card centre (matches the text layout)
        private const float DividerY = -80f;  // between the name and the description
        private static readonly Color Body = new(0.025f, 0.035f, 0.065f, 1f);

        [SerializeField] private AugmentType augment;
        [SerializeField] private Color accent = new(1f, 0.78f, 0.36f);
        private float emphasis;
        private int emphasisStep = -1;

        public void Configure(AugmentType type, Color tint) { augment = type; accent = tint; SetVerticesDirty(); }

        public void SetEmphasis(float value)
        {
            emphasis = value;
            int step = Mathf.FloorToInt(Mathf.Clamp01(value) * 3f + 0.001f);   // 0..3: lights up in steps
            if (step == emphasisStep) return;
            emphasisStep = step;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            float e = Mathf.Max(0, emphasisStep) / 3f;
            float w = Mathf.Floor(r.width / Dot) * Dot, h = Mathf.Floor(r.height / Dot) * Dot;
            float x = Mathf.Round(r.center.x - w * 0.5f), y = Mathf.Round(r.center.y - h * 0.5f);
            Vector2 center = new(x + w * 0.5f, y + h * 0.5f);
            Color bright = Color.Lerp(accent, Color.white, 0.35f);

            // Body with 1-dot notched corners.
            Rect(mesh, x + Dot, y, w - 2 * Dot, h, Body);
            Rect(mesh, x, y + Dot, Dot, h - 2 * Dot, Body);
            Rect(mesh, x + w - Dot, y + Dot, Dot, h - 2 * Dot, Body);

            // 1-dot border; the corners touch diagonally, which reads as a pixel-rounded corner.
            Color border = Tint(accent, 0.45f + 0.55f * e);
            Rect(mesh, x + Dot, y + h - Dot, w - 2 * Dot, Dot, border);
            Rect(mesh, x + Dot, y, w - 2 * Dot, Dot, border);
            Rect(mesh, x, y + Dot, Dot, h - 2 * Dot, border);
            Rect(mesh, x + w - Dot, y + Dot, Dot, h - 2 * Dot, border);

            // Header band under the top border with a dotted underline (the category sits in it).
            float bandTop = y + h - Dot;
            Rect(mesh, x + Dot, bandTop - 11 * Dot, w - 2 * Dot, 11 * Dot, Tint(accent, 0.1f + 0.08f * e));
            DottedRow(mesh, x + 2 * Dot, bandTop - 12 * Dot, w - 4 * Dot, Tint(accent, 0.55f));

            // Dotted divider between the name and the description.
            DottedRow(mesh, x + 4 * Dot, Mathf.Round((center.y + DividerY) / Dot) * Dot, w - 8 * Dot, Tint(accent, 0.3f));

            // Emblem with a dithered diamond halo behind it.
            Vector2 icon = new(center.x, center.y + IconY);
            for (int dy = -11; dy <= 11; dy++)
                for (int dx = -11; dx <= 11; dx++)
                {
                    int d = Mathf.Abs(dx) + Mathf.Abs(dy);
                    if (d > 11 || ((dx + dy) & 1) != 0) continue;
                    float a = (d < 6 ? 0.12f : 0.06f) + 0.08f * e;
                    Rect(mesh, icon.x + (dx - 0.5f) * IconDot, icon.y + (dy - 0.5f) * IconDot, IconDot, IconDot, Tint(accent, a));
                }
            string[] map = Emblem(augment);
            for (int row = 0; row < map.Length; row++)
                for (int col = 0; col < map[row].Length; col++)
                {
                    char c = map[row][col];
                    if (c == '.') continue;
                    Color color = c == 'w' ? bright : c == 'd' ? Tint(accent, 0.55f) : accent;
                    Rect(mesh, icon.x + (col - 7.5f) * IconDot, icon.y + (7.5f - row - 1f) * IconDot, IconDot, IconDot, color);
                }

            // Hover: corner brackets two dots outside the card, like the menu buttons.
            if (e > 0.5f)
            {
                Color bracket = Tint(bright, e);
                float gap = 2 * Dot, arm = 6 * Dot;
                foreach (var (cx, cy, sx, sy) in new[] { (x - gap, y - gap, 1f, 1f), (x + w + gap, y - gap, -1f, 1f),
                                                        (x - gap, y + h + gap, 1f, -1f), (x + w + gap, y + h + gap, -1f, -1f) })
                {
                    Rect(mesh, sx > 0 ? cx : cx - arm, sy > 0 ? cy : cy - Dot, arm, Dot, bracket);
                    Rect(mesh, sx > 0 ? cx : cx - Dot, sy > 0 ? cy : cy - arm, Dot, arm, bracket);
                }
            }
        }

        // 15x15 dot emblems: w = bright, a = accent, d = dim.
        private static string[] Emblem(AugmentType type) => type switch
        {
            AugmentType.PortalKit => new[]
            {
                "...............", "...............", "...............", "...............",
                "...a.......d...", "..a.a.....d.d..", ".a...a...d...d.", "a..w..aad..w..d",
                ".a...a...d...d.", "..a.a.....d.d..", "...a.......d...", "...............",
                "...............", "...............", "...............",
            },
            AugmentType.ChainBarrier => new[]
            {
                "...............", "...............", "...............", "...............",
                "...............", ".aaa..aaa..aaa.", ".awaddawaddawa.", ".aaa..aaa..aaa.",
                "...............", "..w....w....w..", "...............", "...............",
                "...............", "...............", "...............",
            },
            AugmentType.TimedBarrier => new[]
            {
                "...............", "...............", "...aaaaaaaaa...", "...a.......a...",
                "...a...w...a...", "...a...w...a...", "...a...w...a...", "...a...www.a...",
                "...a.......a...", "...a.......a...", "...aaaaaaaaa...", "....d.....d....",
                "...............", "...............", "...............",
            },
            AugmentType.LongerFreeze => new[]
            {
                "...............", "...............", "...aaaaaaaaa...", "....a.....a....",
                ".....a.w.a.....", "......a.a......", ".......a.......", "......a.a......",
                ".....a...a.....", "....a.www.a....", "...aaaaaaaaa...", "...............",
                "...............", "...............", "...............",
            },
            AugmentType.ShieldEnergy => new[]
            {
                "...............", "...............", "...aaaaaaaaa...", "...a....w..a...",
                "...a...ww..a...", "...a..ww...a...", "...a.wwwww.a...", "....a..ww.a....",
                ".....a.w.a.....", "......a.a......", ".......a.......", "...............",
                "...............", "...............", "...............",
            },
            _ => new[]   // core repair
            {
                "...............", "...............", ".d.............", "...aaaaaaaaa...",
                "...a.......a...", "...a...w...a...", "...a...w...a...", "...a.wwwww.a...",
                "...a...w...a...", "...a...w...a...", "...a.......a...", "...aaaaaaaaa...",
                ".............d.", "...............", "...............",
            },
        };

        private static void DottedRow(UnityEngine.UI.VertexHelper mesh, float x, float y, float width, Color color)
        {
            for (float px = x; px + Dot <= x + width; px += 2 * Dot) Rect(mesh, px, y, Dot, Dot, color);
        }

        private static Color Tint(Color c, float alpha) { c.a = alpha; return c; }

        private static void Rect(UnityEngine.UI.VertexHelper mesh, float x, float y, float width, float height, Color c)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), c, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y), c, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y + height), c, Vector2.zero);
            mesh.AddVert(new Vector3(x, y + height), c, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2); mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
