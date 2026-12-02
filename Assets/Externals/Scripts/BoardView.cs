using UnityEngine;
using UnityEngine.Rendering;

namespace FourCore
{
    public sealed class BoardView : MonoBehaviour
    {
        public const string GridTileResource = "PixelArt/GridTile";
        public const string PixelRampShader = "4CORE/Pixel Ramp";
        [SerializeField] private Color gridColor = new(0.11f, 0.28f, 0.48f, 0.9f);

        private Mesh gridMesh;
        private Material gridMaterial;
        private Color modeColor;
        private float visibility = 1f;

        public void Initialize()
        {
            if (gridMesh != null)
            {
                return;
            }

            GameObject gridObject = new("Grid Lines");
            gridObject.transform.SetParent(transform, false);

            MeshFilter meshFilter = gridObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = gridObject.AddComponent<MeshRenderer>();

            modeColor = gridColor;
            // PIXELFX-style pixel grid tile (see PixelArtSetup); plain lines when it hasn't been built.
            Texture2D tile = Resources.Load<Texture2D>(GridTileResource);
            Shader pixelShader = Shader.Find(PixelRampShader);
            if (tile != null && pixelShader != null)
            {
                gridMesh = CreatePixelGridMesh(tile.width);
                gridMaterial = new Material(pixelShader) { name = "Pixel Grid Material", color = gridColor, mainTexture = tile };
            }
            else
            {
                gridMesh = CreateGridMesh();
                gridMaterial = CreateUnlitMaterial(gridColor, "Grid Material");
                gridMaterial.SetOverrideTag("RenderType", "Transparent");
                gridMaterial.renderQueue = (int)RenderQueue.Transparent;
                gridMaterial.SetFloat("_Surface", 1f);
                gridMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                gridMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                gridMaterial.SetFloat("_ZWrite", 0f);
                gridMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            meshFilter.sharedMesh = gridMesh;
            meshRenderer.sharedMaterial = gridMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.sortingOrder = 0;
        }

        // One quad over the board with the tile repeated once per cell. It reaches one texel past the
        // top/right edge so the closing grid line (the next tile's first row/column) is drawn too.
        private static Mesh CreatePixelGridMesh(int tilePixels)
        {
            float halfBoard = GameConfig.PlayableGridSize * GameConfig.CellSize * 0.5f;
            float texel = GameConfig.CellSize / Mathf.Max(1, tilePixels);
            float max = halfBoard + texel;
            float uvMax = GameConfig.PlayableGridSize + 1f / Mathf.Max(1, tilePixels);
            Mesh mesh = new() { name = "16x16 Pixel Grid Mesh" };
            mesh.vertices = new[]
            {
                new Vector3(-halfBoard, -halfBoard, 0f), new Vector3(-halfBoard, max, 0f),
                new Vector3(max, max, 0f), new Vector3(max, -halfBoard, 0f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, uvMax), new Vector2(uvMax, uvMax), new Vector2(uvMax, 0f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateGridMesh()
        {
            int lineCount = (GameConfig.PlayableGridSize + 1) * 2;
            Vector3[] vertices = new Vector3[lineCount * 2];
            int[] indices = new int[vertices.Length];
            float halfBoard = GameConfig.PlayableGridSize * GameConfig.CellSize * 0.5f;
            int vertexIndex = 0;

            for (int index = 0; index <= GameConfig.PlayableGridSize; index++)
            {
                float offset = -halfBoard + index * GameConfig.CellSize;

                vertices[vertexIndex] = new Vector3(offset, -halfBoard, 0f);
                indices[vertexIndex] = vertexIndex++;
                vertices[vertexIndex] = new Vector3(offset, halfBoard, 0f);
                indices[vertexIndex] = vertexIndex++;

                vertices[vertexIndex] = new Vector3(-halfBoard, offset, 0f);
                indices[vertexIndex] = vertexIndex++;
                vertices[vertexIndex] = new Vector3(halfBoard, offset, 0f);
                indices[vertexIndex] = vertexIndex++;
            }

            Mesh mesh = new() { name = "16x16 Grid Mesh" };
            mesh.vertices = vertices;
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public void SetVisibility(float opacity)
        {
            visibility = Mathf.Clamp01(opacity);
            if (gridMaterial == null) return;
            Color color = modeColor;
            color.a *= visibility;
            gridMaterial.color = color;
        }

        public void SetMode(GameMode mode)
        {
            modeColor = mode == GameMode.Infinite ? new Color(1f, 0.12f, 0.16f, 1f) : gridColor;
            SetVisibility(visibility);
        }

        // Per-chapter grid tint (ChapterTheme); keeps the current fade visibility.
        public void SetGridColor(Color color)
        {
            modeColor = color;
            SetVisibility(visibility);
        }

        public Color GridColor => modeColor;

        public static Material CreateUnlitMaterial(Color color, string materialName)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");

            Material material = new(shader)
            {
                name = materialName,
                color = color
            };
            return material;
        }

        private void OnDestroy()
        {
            if (gridMesh != null) Destroy(gridMesh);
            if (gridMaterial != null) Destroy(gridMaterial);
        }
    }
}
