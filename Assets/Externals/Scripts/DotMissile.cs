using System.Collections.Generic;
using UnityEngine;

namespace FourCore
{
    // A projectile drawn in the game's dot art (12 dots per cell) instead of the hi-res PIXELFX plasma
    // sheet: a 4x4 notched head with a white core, a trail of dots stepping tint -> dark that scrolls
    // backward, and a few flickering sparks. Points along local +x; rotate the transform by 90 degree
    // steps so every dot stays on the grid. Animates in coarse steps on unscaled time.
    public sealed class DotMissile : MonoBehaviour
    {
        private const float Texel = 1f / 12f;
        private const float StepSeconds = 0.06f;

        // Head, rows top to bottom, columns x = -2..1 (w = white core, a = tint).
        private static readonly string[] Head = { ".aa.", "awwa", "awwa", ".aa." };

        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();
        private Mesh mesh;
        private Color tint = Color.white;
        private int step = -1;
        private static Material material;

        public static DotMissile Create(Transform parent, string name, int sortingOrder)
        {
            if (material == null) material = new Material(Shader.Find("Sprites/Default")) { name = "Dot Missile" };
            GameObject obj = new(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            DotMissile missile = obj.AddComponent<DotMissile>();
            missile.mesh = new Mesh { name = name };
            missile.mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = missile.mesh;
            MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            missile.Rebuild(0);
            return missile;
        }

        public Color Tint
        {
            get => tint;
            set { value.a = 1f; if (value == tint) return; tint = value; Rebuild(Mathf.Max(0, step)); }
        }

        // Point the head along a grid direction.
        public void Face(Vector2Int direction) =>
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

        private void Update()
        {
            int now = Mathf.FloorToInt(Time.unscaledTime / StepSeconds);
            if (now != step) Rebuild(now);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        private void Rebuild(int frame)
        {
            step = frame;
            vertices.Clear(); colors.Clear(); indices.Clear();
            Color dark = new(tint.r * 0.35f, tint.g * 0.35f, tint.b * 0.35f, 1f);
            Color dim = tint; dim.a = 0.55f;

            // Trail: two rows of dots behind the head that scroll back one dot per step and fade out.
            for (int x = -3; x >= -10; x--)
            {
                int along = -3 - x;                          // 0 right behind the head
                if ((along + frame) % 3 == 2) continue;      // gaps that move backward
                Color c = along < 2 ? tint : along < 5 ? dim : dark;
                Dot(x, along < 4 ? 0 : (frame + x) % 2 == 0 ? 0 : -1, c);
                if (along < 4) Dot(x, -1, c);
            }

            // Sparks: a dot or two shed off the trail, jumping between frames.
            var random = new System.Random(frame * 7919);
            for (int i = 0; i < 2; i++)
            {
                int x = -3 - random.Next(0, 6), y = random.Next(0, 2) == 0 ? 1 + random.Next(0, 2) : -2 - random.Next(0, 2);
                Dot(x, y, random.Next(0, 2) == 0 ? tint : dark);
            }

            // Head; the core flashes white on alternate steps.
            bool flash = frame % 2 == 0;
            for (int row = 0; row < Head.Length; row++)
                for (int col = 0; col < Head[row].Length; col++)
                {
                    char ch = Head[row][col];
                    if (ch == '.') continue;
                    Color c = ch == 'w' ? (flash ? Color.white : Color.Lerp(tint, Color.white, 0.7f)) : tint;
                    Dot(col - 2, 1 - row, c);
                }
            Dot(2, flash ? 0 : -1, Color.Lerp(tint, Color.white, 0.5f));   // a flickering tip dot

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        // One dot at grid (x, y); (0, 0) is the dot just up-right of the cell centre.
        private void Dot(int x, int y, Color color)
        {
            float px = x * Texel, py = y * Texel;
            int v = vertices.Count;
            vertices.Add(new Vector3(px, py, 0f));
            vertices.Add(new Vector3(px, py + Texel, 0f));
            vertices.Add(new Vector3(px + Texel, py + Texel, 0f));
            vertices.Add(new Vector3(px + Texel, py, 0f));
            for (int i = 0; i < 4; i++) colors.Add(color);
            indices.Add(v); indices.Add(v + 1); indices.Add(v + 2);
            indices.Add(v); indices.Add(v + 2); indices.Add(v + 3);
        }
    }
}
