using System.Collections.Generic;
using UnityEngine;

namespace FourCore
{
    // One-shot burst drawn in the same dot art as the sprites: square particles on the 12 px-per-cell
    // grid, an expanding square ring, a white flash, colours stepping white -> tint -> dark, and
    // movement snapped to whole dots. Runs on unscaled time so it plays through the core-damage
    // hit stop. Replaces the hi-res PIXELFX sheets for shield breaks and core destruction.
    public sealed class DotBurst : MonoBehaviour
    {
        private const float Texel = 1f / 12f;
        private const int SortingOrder = 22;

        private struct Bit
        {
            public Vector2 Position, Velocity;
            public float Size, Life, Delay;
        }

        private readonly List<Bit> bits = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();
        private Mesh mesh;
        private Color tint, dark;
        private float age, duration, ringReach, ringLife, flashLife, flashHalf;
        private static Material material;

        // Core cell destroyed: big flash, a ring out to ~1.5 cells, heavy chunks and lingering embers.
        // Enemies use the same burst in their own body colour.
        public static void CoreBreak(Vector3 position) => CoreBreak(position, new Color(1f, 0.12f, 0.16f, 1f));

        public static void CoreBreak(Vector3 position, Color tint)
        {
            tint.a = 1f;
            DotBurst burst = Create("Dot Burst core-break", position, tint, 0.95f);
            burst.flashLife = 0.12f; burst.flashHalf = 7f * Texel;
            burst.ringReach = 1.5f; burst.ringLife = 0.32f;
            var random = new System.Random(Mathf.RoundToInt(position.x * 97f + position.y * 31f));
            burst.Scatter(random, 18, 1.6f, 3.4f, 2f, 3f, 0.45f, 0.8f, 0f);     // chunks
            burst.Scatter(random, 14, 0.6f, 1.6f, 1f, 1f, 0.6f, 0.95f, 0.06f);  // embers
        }

        // An enemy breaks a shield: quick flash of the tile, a tight ring and light shards in its colour.
        public static void ShieldBreak(Vector3 position, Color tint)
        {
            DotBurst burst = Create("Dot Burst shield-break", position, tint, 0.5f);
            burst.flashLife = 0.08f; burst.flashHalf = 5f * Texel;
            burst.ringReach = 0.9f; burst.ringLife = 0.22f;
            var random = new System.Random(Mathf.RoundToInt(position.x * 53f + position.y * 17f));
            burst.Scatter(random, 12, 2f, 3.6f, 1f, 2f, 0.25f, 0.45f, 0f);
        }

        // Timed-barrier explosion: a wider orange ring and sparks.
        public static void Blast(Vector3 position)
        {
            DotBurst burst = Create("Dot Burst blast", position, new Color(1f, 0.5f, 0.2f, 1f), 0.5f);
            burst.flashLife = 0.08f; burst.flashHalf = 6f * Texel;
            burst.ringReach = 1.5f; burst.ringLife = 0.35f;
            var random = new System.Random(Mathf.RoundToInt(position.x * 71f + position.y * 13f));
            burst.Scatter(random, 14, 2.2f, 3.8f, 1f, 2f, 0.25f, 0.45f, 0f);
        }

        private static DotBurst Create(string name, Vector3 position, Color tint, float duration)
        {
            if (material == null) material = new Material(Shader.Find("Sprites/Default")) { name = "Dot Burst" };
            GameObject obj = new(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.position = new Vector3(position.x, position.y, -0.4f);
            DotBurst burst = obj.AddComponent<DotBurst>();
            burst.mesh = new Mesh { name = name };
            burst.mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = burst.mesh;
            MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = SortingOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            burst.tint = tint;
            burst.dark = new Color(tint.r * 0.3f, tint.g * 0.3f, tint.b * 0.3f, 1f);
            burst.duration = duration;
            burst.Rebuild();
            return burst;
        }

        // Evenly spread directions with a little jitter, so bursts read as radial but not mechanical.
        private void Scatter(System.Random random, int count, float minSpeed, float maxSpeed,
            float minSize, float maxSize, float minLife, float maxLife, float maxDelay)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + (float)random.NextDouble() * 0.6f) / count * Mathf.PI * 2f;
                float speed = Mathf.Lerp(minSpeed, maxSpeed, (float)random.NextDouble());
                bits.Add(new Bit
                {
                    Position = Vector2.zero,
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Size = Mathf.Round(Mathf.Lerp(minSize, maxSize, (float)random.NextDouble())),
                    Life = Mathf.Lerp(minLife, maxLife, (float)random.NextDouble()),
                    Delay = (float)random.NextDouble() * maxDelay,
                });
            }
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age >= duration) { Destroy(gameObject); return; }
            Rebuild();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // White, then the tint, then a dark ember: the three-step ramp the sprites use.
        private Color Ramp(float t)
        {
            t = Mathf.Floor(Mathf.Clamp01(t) * 4f) / 4f;   // coarse steps
            return t < 0.25f ? Color.white : t < 0.75f ? tint : dark;
        }

        private void Rebuild()
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            Vector3 origin = transform.position;

            // Flash: a solid square the size of the tile/block, gone after a couple of frames.
            if (age < flashLife) Square(origin, flashHalf, Color.white);

            // Ring: a 1-dot square outline growing in whole-dot steps.
            if (age < ringLife)
            {
                float t = age / ringLife;
                float reach = Mathf.Max(2f * Texel, Mathf.Round(Mathf.Lerp(0.3f, ringReach, 1f - (1f - t) * (1f - t)) / Texel) * Texel);
                Color ring = Ramp(t); ring.a = t > 0.6f ? 0.5f : 1f;
                Outline(origin, reach, ring);
            }

            // Particles: snapped to the dot grid, slowing down, stepping through the ramp.
            foreach (Bit bit in bits)
            {
                float life = age - bit.Delay;
                if (life < 0f || life >= bit.Life) continue;
                float t = life / bit.Life;
                Vector2 travel = bit.Velocity * (life * (1f - 0.5f * t));   // eased drag
                Color color = Ramp(t);
                if (bit.Delay > 0f && Mathf.FloorToInt(life / 0.08f) % 2 == 1) color.a = 0.35f;   // embers flicker
                Dot(origin + (Vector3)travel, bit.Size, color);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        // A size x size block of dots, its corner snapped to the world dot grid (in mesh-local space).
        private void Dot(Vector3 world, float size, Color color)
        {
            float x = Mathf.Floor(world.x / Texel) * Texel, y = Mathf.Floor(world.y / Texel) * Texel;
            Quad(x, y, size * Texel, size * Texel, color);
        }

        private void Square(Vector3 center, float half, Color color)
        {
            float x = Mathf.Floor((center.x - half) / Texel) * Texel, y = Mathf.Floor((center.y - half) / Texel) * Texel;
            Quad(x, y, half * 2f, half * 2f, color);
        }

        private void Outline(Vector3 center, float half, Color color)
        {
            float x0 = Mathf.Floor((center.x - half) / Texel) * Texel, y0 = Mathf.Floor((center.y - half) / Texel) * Texel;
            float side = Mathf.Round(half * 2f / Texel) * Texel;
            Quad(x0, y0, side, Texel, color);                       // bottom
            Quad(x0, y0 + side - Texel, side, Texel, color);        // top
            Quad(x0, y0 + Texel, Texel, side - 2f * Texel, color);  // left
            Quad(x0 + side - Texel, y0 + Texel, Texel, side - 2f * Texel, color);   // right
        }

        private void Quad(float worldX, float worldY, float width, float height, Color color)
        {
            Vector3 origin = transform.position;
            float x = worldX - origin.x, y = worldY - origin.y;
            int v = vertices.Count;
            vertices.Add(new Vector3(x, y, 0f));
            vertices.Add(new Vector3(x, y + height, 0f));
            vertices.Add(new Vector3(x + width, y + height, 0f));
            vertices.Add(new Vector3(x + width, y, 0f));
            for (int i = 0; i < 4; i++) colors.Add(color);
            indices.Add(v); indices.Add(v + 1); indices.Add(v + 2);
            indices.Add(v); indices.Add(v + 2); indices.Add(v + 3);
        }
    }
}
