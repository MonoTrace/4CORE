using TMPro;
using UnityEngine;

namespace FourCore
{
    // Portal endpoints in the game's dot art (12 dots per cell): a pixel-circle outer ring and an inner
    // ring spinning the other way in coarse steps, each with one bright white head and a stepped tail,
    // around a dark centre. A new endpoint opens with a small dot burst.
    public sealed class PortalView : MonoBehaviour
    {
        private const float Texel = 1f / 12f, StepSeconds = 0.07f;
        private static readonly Color ColorA = new(.25f,.85f,1f), ColorB = new(.8f,.42f,1f);
        private PortalState state;
        private PlayerController controls;
        private readonly Mesh[] meshes = new Mesh[2];
        private readonly Transform[] ends = new Transform[2];
        private readonly GridPosition?[] shown = new GridPosition?[2];
        private readonly System.Collections.Generic.List<Vector3> vertices = new();
        private readonly System.Collections.Generic.List<Color> colors = new();
        private readonly System.Collections.Generic.List<int> indices = new();
        private Material material;
        private TMP_Text status;
        private int step = -1;
        private bool linked;
        public void Initialize(PortalState portalState, PlayerController playerControls)
        {
            state = portalState; controls = playerControls;
            material = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < 2; i++)
            {
                GameObject obj = new(i == 0 ? "Portal A ring" : "Portal B ring", typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(transform,false);
                meshes[i] = new Mesh { name = obj.name }; meshes[i].MarkDynamic();
                obj.GetComponent<MeshFilter>().sharedMesh = meshes[i];
                MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material; renderer.sortingOrder = 8;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
                ends[i] = obj.transform;
            }
            GameObject hud = new("PortalStatus",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler));
            hud.transform.SetParent(transform,false);
            var canvas = hud.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30;
            var scaler = hud.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = .5f;
            GameObject label = new("PortalHint",typeof(RectTransform),typeof(CanvasRenderer)); label.transform.SetParent(hud.transform,false);
            status = label.AddComponent<TextMeshProUGUI>(); status.fontSize = 23; status.color = new Color(.5f,.84f,1f);
            status.raycastTarget = false; status.alignment = TextAlignmentOptions.Left;
            var rect = status.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,0);
            rect.anchoredPosition = new Vector2(48,40); rect.sizeDelta = new Vector2(1400,46);
        }
        private void Update()
        {
            if (state == null) return;
            int now = Mathf.FloorToInt(Time.unscaledTime / StepSeconds);
            bool redraw = now != step || linked != state.Linked;
            step = now; linked = state.Linked;
            for (int end = 0; end < 2; end++)
            {
                GridPosition? cell = end==0 ? state.A : state.B;
                ends[end].gameObject.SetActive(cell.HasValue);
                if (!cell.HasValue) { shown[end] = null; continue; }
                ends[end].localPosition = GameConfig.LogicalToWorld(cell.Value,-.18f);
                if (!shown[end].HasValue || !shown[end].Value.Equals(cell.Value))
                {
                    shown[end] = cell;
                    DotBurst.ShieldBreak(ends[end].position, end==0 ? ColorA : ColorB);   // opening burst
                    redraw = true;
                }
                if (redraw) Draw(meshes[end], end==0 ? ColorA : ColorB, end);
            }
            status.gameObject.SetActive(controls.GameplayInputEnabled && (state.Kits > 0 || state.A.HasValue));
            status.text = state.AwaitingSecond ? $"PORTAL  |  E : PLACE SECOND   |   PAIRS {state.Kits}"
                : state.Linked ? $"PORTAL  |  USES {state.RemainingUses} / 2" + (state.Kits > 0 ? $"   |   E : NEW PAIR ({state.Kits})" : "")
                : $"PORTAL  |  E : PLACE FIRST   |   PAIRS {state.Kits}";
        }
        private void Draw(Mesh mesh, Color tint, int end)
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            float alpha = linked ? 1f : .55f;   // an unlinked endpoint is dimmer
            Color dark = new(tint.r*.18f, tint.g*.18f, tint.b*.18f, .9f*alpha);
            int outerHead = (step + end*3) % 12, innerHead = 7 - (step + end*2) % 8;
            for (int y = -6; y < 6; y++)
                for (int x = -6; x < 6; x++)
                {
                    float cx = x + .5f, cy = y + .5f, r = Mathf.Sqrt(cx*cx + cy*cy);
                    float turn = (Mathf.Atan2(cy, cx) / (Mathf.PI*2f) + 1f) % 1f;
                    if (r >= 3.9f && r < 5.1f)   // outer ring, head turning counter-clockwise
                        Dot(x, y, Segment(tint, (outerHead - Mathf.FloorToInt(turn*12f) + 12) % 12, 12, alpha));
                    else if (r >= 1.9f && r < 3f)   // inner ring, head turning clockwise
                        Dot(x, y, Segment(tint, (Mathf.FloorToInt(turn*8f) - innerHead + 8) % 8, 8, alpha*.85f));
                    else if (r < 1.9f)   // dark core with a blinking white spark
                        Dot(x, y, (step/3 + end) % 4 == 0 && x == -1 + (step/6)%2 && y == -1 ? Color.white : dark);
                }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
        }

        // Colour by distance behind the spinning head: white head, two tint steps, then a dim base.
        private static Color Segment(Color tint, int behind, int count, float alpha)
        {
            Color c = behind == 0 ? Color.white : behind <= 2 ? tint : behind >= count - 1 ? Color.Lerp(tint, Color.white, .4f)
                : new Color(tint.r, tint.g, tint.b, .4f);
            c.a *= alpha;
            return c;
        }

        private void Dot(int x, int y, Color color)
        {
            float px = x*Texel, py = y*Texel; int v = vertices.Count;
            vertices.Add(new Vector3(px,py)); vertices.Add(new Vector3(px,py+Texel));
            vertices.Add(new Vector3(px+Texel,py+Texel)); vertices.Add(new Vector3(px+Texel,py));
            for (int i = 0; i < 4; i++) colors.Add(color);
            indices.Add(v); indices.Add(v+1); indices.Add(v+2); indices.Add(v); indices.Add(v+2); indices.Add(v+3);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            foreach (Mesh mesh in meshes) if (mesh != null) Destroy(mesh);
        }
    }
}
