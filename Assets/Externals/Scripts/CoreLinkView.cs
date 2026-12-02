using UnityEngine;

namespace FourCore
{
    public sealed class CoreLinkView : MonoBehaviour
    {
        private enum LinkPhase { Connected, Breaking, Disconnected, Reconnecting }
        private const int LinePointCount = 2;
        private const int PixelsPerCell = 12;   // same dot grid as the sprites (PixelArtSetup.PixelsPerUnit)
        [SerializeField] private LineRenderer[] lines;
        [SerializeField] private Color coreColor = new(1f, 0.1f, 0.15f, 0.38f);
        [SerializeField] private Color playerColor = new(0.05f, 0.65f, 1f, 0.38f);
        [SerializeField, Min(0.01f)] private float zoomInDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float damageBlinkInterval = 0.04f;
        [SerializeField, Min(0.01f)] private float breakFadeDuration = 0.04f;
        [SerializeField, Min(0.01f)] private float zoomOutDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float reconnectDuration = 0.5f;
        [Header("Dot link")]
        [SerializeField, Min(0.01f)] private float pulseStepSeconds = 0.07f;   // one texel per step
        [SerializeField, Min(2)] private int pulseSpacing = 6;                  // dots between energy pulses
        [SerializeField, Min(0f)] private float coreHalfSize = 5f / 12f;        // the core block is 10 px wide
        [SerializeField, Min(0f)] private float playerRadius = 5f / 12f;
        private MeshRenderer[] dotRenderers;
        private Mesh[] dotMeshes;
        private Material dotMaterial;
        private readonly System.Collections.Generic.List<Vector3> dotVertices = new();
        private readonly System.Collections.Generic.List<Color> dotColors = new();
        private readonly System.Collections.Generic.List<int> dotIndices = new();
        private CoreView coreView;
        private Transform player;
        private PlayerController controls;
        private bool[] alive;
        private LinkPhase[] phases;
        private float[] ages;
        private float visibility = 1f;
        private float stopRemaining;
        private float previousTimeScale;
        private bool ownsHitStop;
        private GameFlowController gameFlow;
        private float damageSequenceAge;
        private RunState run;
        private PlayerEnergyState energy;
        private float waveTime;
        public void SetRun(RunState run)=>this.run=run;
        public void SetEnergy(PlayerEnergyState energy)=>this.energy=energy;
        private float BreakDuration => zoomInDuration + damageBlinkInterval * 5f + breakFadeDuration;

        public void Initialize(CoreState state, CoreView view, Transform player, PlayerController controls,
            GameFlowController gameFlow = null)
        {
            if (lines == null || lines.Length != state.CellCount)
                throw new System.InvalidOperationException("Assign one connection line per core cell.");
            coreView = view; this.player = player; this.controls = controls;
            this.gameFlow = gameFlow;
            alive = new bool[state.CellCount]; phases = new LinkPhase[state.CellCount]; ages = new float[state.CellCount];
            Shader dotShader = Shader.Find("Sprites/Default");
            dotMaterial = new Material(dotShader) { name = "Core Link Dots" };
            dotRenderers = new MeshRenderer[lines.Length];
            dotMeshes = new Mesh[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                LineRenderer line = lines[i];
                if (line == null)
                    throw new System.InvalidOperationException("A CoreLink line reference is missing.");
                // The LineRenderer stays as the link's state (enabled, end points) but draws nothing.
                line.useWorldSpace = true;
                line.positionCount = LinePointCount;
                line.widthMultiplier = 0f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                // World-space dot mesh, kept unparented so the scaled core prefab can't stretch the dots.
                GameObject dots = new($"Core Link Dots {i + 1}", typeof(MeshFilter), typeof(MeshRenderer));
                dotMeshes[i] = new Mesh { name = $"Core Link Dots {i + 1}" };
                dotMeshes[i].MarkDynamic();
                dots.GetComponent<MeshFilter>().sharedMesh = dotMeshes[i];
                dotRenderers[i] = dots.GetComponent<MeshRenderer>();
                dotRenderers[i].sharedMaterial = dotMaterial;
                dotRenderers[i].sortingOrder = 3;   // over the board, under core blocks (5) and the player (10)
                dotRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dotRenderers[i].receiveShadows = false;
            }
            coreView.Applied += Sync;
            Sync(state, false);
        }

        public void SetVisibility(float value) => visibility = Mathf.Clamp01(value);

        private void Sync(CoreState state, bool animate)
        {
            if (!animate) ReleaseHitStop();
            for (int i = 0; i < alive.Length; i++)
            {
                bool next = state.IsAlive(i);
                if (!animate)
                {
                    phases[i] = next ? LinkPhase.Connected : LinkPhase.Disconnected;
                    ages[i] = 0f;
                }
                else if (next != alive[i])
                {
                    ages[i] = 0f;
                    phases[i] = next ? LinkPhase.Reconnecting : LinkPhase.Breaking;
                    if (!next) BeginHitStop(coreView.GetCellTransform(i).position);
                }
                alive[i] = next;
            }
            RenderLines();
        }

        private void BeginHitStop(Vector3 destroyedCorePosition)
        {
            if (!ownsHitStop)
            {
                previousTimeScale = Time.timeScale;
                ownsHitStop = true;
                Time.timeScale = 0f;
                controls.SetPresentationInputLock(true);
                damageSequenceAge = 0f;
                gameFlow?.BeginCoreDamageFocus(destroyedCorePosition);
            }
            stopRemaining = BreakDuration + zoomOutDuration;
        }

        private void ReleaseHitStop()
        {
            if (!ownsHitStop) return;
            gameFlow?.EndCoreDamageFocus();
            Time.timeScale = previousTimeScale;
            ownsHitStop = false;
            stopRemaining = 0f;
            if (controls != null) controls.SetPresentationInputLock(false);
        }

        private void LateUpdate()
        {
            if (alive == null) return;
            float dt = Time.unscaledDeltaTime;
            if(!ownsHitStop&&Time.timeScale>0f&&(run==null||run.FreezeMoves==0))waveTime+=dt;
            if (ownsHitStop)
            {
                stopRemaining -= dt;
                damageSequenceAge += dt;
                float focus = damageSequenceAge < zoomInDuration
                    ? damageSequenceAge / zoomInDuration
                    : 1f - Mathf.Clamp01((damageSequenceAge - BreakDuration) / zoomOutDuration);
                gameFlow?.SetCoreDamageFocus(focus);
                if (stopRemaining <= 0f) ReleaseHitStop();
            }
            for (int i = 0; i < ages.Length; i++)
            {
                ages[i] += dt;
                if (phases[i] == LinkPhase.Breaking && ages[i] >= BreakDuration)
                    phases[i] = LinkPhase.Disconnected;
                if (phases[i] == LinkPhase.Reconnecting && ages[i] >= reconnectDuration)
                    phases[i] = LinkPhase.Connected;
            }
            RenderLines();
        }

        // The link is drawn as dot art: 1-texel squares on the same 12 px-per-cell grid as the sprites,
        // rasterized from the core block's edge to the player's edge. Red on the core half, blue on the
        // player half, with bright pulses stepping toward the player while energy flows. The LineRenderer
        // keeps carrying the link's state and end points (checks read them) but draws nothing itself.
        private void RenderLines()
        {
            int availableIndex = 0;
            int step = Mathf.FloorToInt(waveTime / pulseStepSeconds);
            for (int i = 0; i < lines.Length; i++)
            {
                bool visible = phases[i] != LinkPhase.Disconnected && visibility > 0f;
                float progress = 1f;
                float damageOpacity = 1f;
                if (phases[i] == LinkPhase.Breaking)
                {
                    float blinkAge = ages[i] - zoomInDuration;
                    // Keep the link visible during zoom-in, then blink three times.
                    if (blinkAge >= 0f && blinkAge < damageBlinkInterval * 5f)
                        visible &= Mathf.FloorToInt(blinkAge / damageBlinkInterval) % 2 == 0;
                    if (blinkAge >= damageBlinkInterval * 5f)
                        damageOpacity = 1f - Mathf.Clamp01((blinkAge - damageBlinkInterval * 5f) / breakFadeDuration);
                }
                if (phases[i] == LinkPhase.Reconnecting)
                    progress = Mathf.SmoothStep(0f, 1f, ages[i] / reconnectDuration);

                LineRenderer line = lines[i];
                line.enabled = visible;
                Vector3 center = coreView.GetCellTransform(i).position;
                Vector3 target = player.position;
                center.z = target.z = 0f;
                Vector3 toPlayer = target - center;
                float distance = toPlayer.magnitude;
                Vector3 direction = distance > 0.0001f ? toPlayer / distance : Vector3.up;
                // Leave from the core block's edge and stop at the ship's edge, so links never tuck
                // under the block or bunch into one point on the player.
                float coreEdge = coreHalfSize / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                float startDistance = Mathf.Min(coreEdge, distance * 0.5f);
                float endDistance = Mathf.Max(startDistance, distance - playerRadius);
                Vector3 from = center + direction * startDistance;
                Vector3 lineEnd = center + direction * Mathf.Lerp(startDistance, endDistance, progress);
                from.z = lineEnd.z = -0.2f;
                for (int pointIndex = 0; pointIndex < line.positionCount; pointIndex++)
                    line.SetPosition(pointIndex, Vector3.Lerp(from, lineEnd, pointIndex / (float)(line.positionCount - 1)));

                bool powered = true;
                if (alive[i])
                {
                    powered = energy == null || availableIndex < energy.Current;
                    availableIndex++;
                }
                float opacity = visibility * damageOpacity;
                BuildDots(i, visible && opacity > 0f, from, lineEnd, powered, opacity, step);
            }
        }

        private void BuildDots(int index, bool visible, Vector3 from, Vector3 to, bool powered, float opacity, int step)
        {
            MeshRenderer renderer = dotRenderers[index];
            renderer.enabled = visible;
            if (!visible) return;
            const float texel = 1f / PixelsPerCell;
            int x0 = Mathf.FloorToInt(from.x * PixelsPerCell), y0 = Mathf.FloorToInt(from.y * PixelsPerCell);
            int x1 = Mathf.FloorToInt(to.x * PixelsPerCell), y1 = Mathf.FloorToInt(to.y * PixelsPerCell);
            int count = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 1;
            dotVertices.Clear(); dotColors.Clear(); dotIndices.Clear();
            // Bresenham walk over the texel grid.
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int error = dx + dy, x = x0, y = y0;
            for (int k = 0; k < count; k++)
            {
                float t = count > 1 ? k / (float)(count - 1) : 0f;
                Color zone = t < 0.5f ? coreColor : playerColor;
                zone.a = 1f;   // the serialized colours carry the old ribbon's low alpha
                Color color;
                int phase = ((k - step) % pulseSpacing + pulseSpacing) % pulseSpacing;
                if (!powered) color = new Color(zone.r * 0.35f, zone.g * 0.35f, zone.b * 0.35f, 0.5f);   // no energy: dim, no pulses
                else if (phase == 0) color = Color.Lerp(zone, Color.white, 0.6f);                         // pulse head
                else if (phase == pulseSpacing - 1) color = Color.Lerp(zone, Color.white, 0.25f);         // its trail
                else color = new Color(zone.r, zone.g, zone.b, 0.7f);
                color.a *= opacity;
                int v = dotVertices.Count;
                float px = x * texel, py = y * texel;
                dotVertices.Add(new Vector3(px, py, -0.2f));
                dotVertices.Add(new Vector3(px, py + texel, -0.2f));
                dotVertices.Add(new Vector3(px + texel, py + texel, -0.2f));
                dotVertices.Add(new Vector3(px + texel, py, -0.2f));
                for (int c = 0; c < 4; c++) dotColors.Add(color);
                dotIndices.Add(v); dotIndices.Add(v + 1); dotIndices.Add(v + 2);
                dotIndices.Add(v); dotIndices.Add(v + 2); dotIndices.Add(v + 3);
                if (x == x1 && y == y1) break;
                int doubled = 2 * error;
                if (doubled >= dy) { error += dy; x += sx; }
                if (doubled <= dx) { error += dx; y += sy; }
            }
            Mesh mesh = dotMeshes[index];
            mesh.Clear();
            mesh.SetVertices(dotVertices);
            mesh.SetColors(dotColors);
            mesh.SetTriangles(dotIndices, 0);
            mesh.RecalculateBounds();
        }

        private void OnDisable()
        {
            ReleaseHitStop();
            if (dotRenderers != null) foreach (MeshRenderer dots in dotRenderers) if (dots != null) dots.enabled = false;
        }
        private void OnDestroy()
        {
            ReleaseHitStop();
            if (coreView != null) coreView.Applied -= Sync;
            if (dotRenderers != null) foreach (MeshRenderer dots in dotRenderers) if (dots != null) Destroy(dots.gameObject);
            if (dotMeshes != null) foreach (Mesh mesh in dotMeshes) if (mesh != null) Destroy(mesh);
            if (dotMaterial != null) Destroy(dotMaterial);
        }
    }
}
