using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FourCore.EditorTools
{
    // Simple dot art (12 px per board cell) in the PIXELFX style, applied to the existing prefabs.
    // Each sprite is a hand-placed dot map. Textures hold a palette index (R) and alpha (A); the
    // "4CORE/Pixel Ramp" shader turns the renderer's tint into an 8-step ramp, so every runtime tint
    // (_BaseColor blocks, SpriteRenderer colours) keeps working. Rerunning redraws and reapplies.
    public static class PixelArtSetup
    {
        public const int PixelsPerUnit = 12;
        public const string ShaderName = "4CORE/Pixel Ramp";
        private const string ArtFolder = "Assets/Externals/Textures/PixelArt";
        private const string GridFolder = ArtFolder + "/Resources/PixelArt";
        private const string MaterialFolder = "Assets/Externals/Datas/PrototypeVisuals";
        private const string PrefabFolder = "Assets/Externals/Prefabs/Gameplay";

        // Palette indices: 0 near-black, 4 the tint itself, 7 near-white.
        private static float P(int index) => index / 7f;

        // Dot map legend: w white, h light, l lit, b body (the tint), d shadow, k darkest,
        // g translucent fill, i/e/c energy field (inner band, middle, core), . empty.
        private static (float Shade, float Alpha) Dot(char c) => c switch
        {
            'w' => (P(7), 1f),
            'h' => (P(6), 1f),
            'l' => (P(5), 1f),
            'b' => (P(4), 1f),
            'd' => (P(3), 1f),
            'k' => (P(1), 1f),
            'i' => (P(5), 1f),
            'e' => (P(4), 0.6f),
            'c' => (P(4), 0.38f),
            'g' => (P(4), 0.3f),
            _ => (0f, 0f)
        };

        [MenuItem("4CORE/Art/Build PIXELFX-Style Pixel Art")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            Shader shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException($"Shader '{ShaderName}' is missing.");
            Directory.CreateDirectory(GridFolder);

            Dictionary<string, Texture2D> art = new()
            {
                ["Core"] = Save("Core", Map(Core)),
                ["Player"] = Save("Player", Map(Player)),
                ["Straight"] = Save("EnemyStraight", Map(Straight)),
                ["Diagonal"] = Save("EnemyDiagonal", Map(Diagonal)),
                ["RightAngle"] = Save("EnemyRightAngle", Map(RightAngle)),
                ["Zigzag"] = Save("EnemyZigzag", Map(Zigzag)),
                ["Missile"] = Save("EnemyMissile", Map(Missile)),
                ["Boss"] = Save("Boss", Map(Boss)),
                ["ShieldFill"] = Save("Shield", DrawShield()),
                ["PathCell"] = Save("PathCell", Map(PathCell)),
                ["Repair"] = Save("PickupRepair", Map(Repair)),
                ["PersonalShield"] = Save("PickupPersonalShield", Map(PersonalShield)),
                ["TimeFreeze"] = Save("PickupTimeFreeze", Map(TimeFreeze)),
            };
            Save("GridTile", DrawGridTile(), GridFolder, repeat: true);
            // Loaded at runtime by RunPresentation for the shield-item bubble around the player.
            Save("PersonalShield", DrawBubble(), GridFolder);
            // Loaded at runtime by PixelMenuButton for title / game-over button highlights.
            Save("MenuFrame", DrawMenuFrame(), GridFolder, border: 5);
            // Loaded at runtime by FreezeBadge (the remaining time-stop moves next to the player).
            Save("FreezeBadge", Map(FreezeBadgePlate, keepEdges: true), GridFolder, border: 2);
            Save("HourglassIcon", Map(Hourglass, keepEdges: true), GridFolder);
            // The earlier aura assets were dropped; remove them if a previous run created them.
            foreach (string old in new[] { $"{ArtFolder}/ShieldGlow.png", $"{GridFolder}/PersonalShieldGlow.png", $"{MaterialFolder}/ShieldGlow.mat" })
                if (AssetDatabase.LoadMainAssetAtPath(old) != null) AssetDatabase.DeleteAsset(old);

            Mesh quad = GetPixelQuad();
            foreach (string name in new[] { "Core", "Player", "Straight", "Diagonal", "RightAngle", "Zigzag", "Missile", "Boss", "ShieldFill" })
                ConvertMaterial(name, shader, art[name], name == "ShieldFill" ? new Color(0.15f, 0.6f, 1f, 1f) : null);
            ConvertMaterial("PathCell", shader, null, Color.white);

            EditPrefab("Core", root =>
            {
                for (int i = 1; i <= 4; i++) UseQuad(root.transform.Find($"Cell{i}/Visual"), quad);
            });
            EditPrefab("Player", root => UseQuad(root.transform.Find("Visual"), quad));
            foreach (EnemyType type in Enum.GetValues(typeof(EnemyType)))
                EditPrefab($"Enemies/{type}Enemy", root => UseQuad(root.transform.Find("Visual"), quad));
            EditPrefab("FirstBoss", root =>
            {
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.name.StartsWith("Cell")) filter.sharedMesh = quad;
            });
            EditPrefab("Shield", root =>
            {
                UseQuad(root.transform.Find("Fill"), quad);
                // Above the player (10) and enemies (8); it is additive, so what's under it still shows.
                root.transform.Find("Fill").GetComponent<MeshRenderer>().sortingOrder = ShieldSortingOrder;
                foreach (string edge in new[] { "Top", "Bottom", "Left", "Right" })
                    root.transform.Find(edge)?.gameObject.SetActive(false);
                Transform glow = root.transform.Find("Glow");   // aura from an earlier version
                if (glow != null) UnityEngine.Object.DestroyImmediate(glow.gameObject);
            });
            EditPrefab("PathCell", root => root.GetComponent<SpriteRenderer>().sprite = SpriteOf(art["PathCell"]));
            EditPrefab("RepairPickup", root => root.GetComponent<SpriteRenderer>().sprite = SpriteOf(art["Repair"]));
            EditPrefab("PersonalShieldPickup", root =>
            {
                SpriteRenderer sprite = root.GetComponent<SpriteRenderer>();
                sprite.sprite = SpriteOf(art["PersonalShield"]);
                sprite.color = RunPresentation.ShieldItemColor;   // the shield item is yellow everywhere
            });
            EditPrefab("TimeFreezePickup", root => root.GetComponent<SpriteRenderer>().sprite = SpriteOf(art["TimeFreeze"]));

            AssetDatabase.SaveAssets();
            Debug.Log("[PIXEL ART] Dot art drawn and applied to the gameplay prefabs.");
        }

        // ---------- Dot maps (12x12, top row first; light comes from the top-left) ----------

        private static readonly string[] Core =
        {
            "............",
            ".whhhhhhhhl.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".hbbbwhbbbd.",
            ".hbbwhhlbbd.",
            ".hbbhlldbbd.",
            ".hbbbldbbbd.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".lddddddddk.",
            "............",
        };

        // Points up; PlayerView rotates it to the facing direction.
        private static readonly string[] Player =
        {
            "............",
            ".....wh.....",
            ".....hb.....",
            "....hbbd....",
            "....hbbd....",
            "...hbwlbd...",
            "...hbllbd...",
            "..hbbbbbbd..",
            "..hbbbbbbd..",
            ".hbbbddbbbd.",
            ".hbd.ww.dbd.",
            "............",
        };

        private static readonly string[] Straight =
        {
            "............",
            ".....wh.....",
            "....hbbl....",
            "...hbbbbl...",
            "..hbbbbbbl..",
            ".hbbbbbbbbb.",
            ".bbbbbbbbbd.",
            "..bbbbbbbd..",
            "...bbbbbd...",
            "....bbdd....",
            ".....dd.....",
            "............",
        };

        private static readonly string[] Diagonal =
        {
            "............",
            "............",
            "..whhhhhhl..",
            "..hlbbbbbd..",
            "..hblbbbbd..",
            "..hbblbbbd..",
            "..hbbblbbd..",
            "..hbbbblbd..",
            "..hbbbbbld..",
            "..lddddddk..",
            "............",
            "............",
        };

        private static readonly string[] RightAngle =
        {
            "............",
            ".whhhhl.....",
            ".hbbbbd.....",
            ".hbbbbd.....",
            ".hbbbbd.....",
            ".hbbbbbhhhl.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".lddddddddk.",
            "............",
        };

        private static readonly string[] Zigzag =
        {
            "............",
            "...whhhhl...",
            "..hbbbbbbl..",
            ".hbbbbbbbbl.",
            ".hbbbbbbbbd.",
            ".hlblblblbd.",
            ".bblblblbld.",
            ".bbbbbbbbbd.",
            ".bbbbbbbbbd.",
            "..bbbbbbdd..",
            "...dddddd...",
            "............",
        };

        // A T: EnemyView turns the stem away from the firing direction.
        private static readonly string[] Missile =
        {
            "............",
            "............",
            ".whhhhhhhhl.",
            ".hbbbbbbbbd.",
            ".lddhbbdddk.",
            "....hbbd....",
            "....hbbd....",
            "....hbbd....",
            "....hbbd....",
            "....hbbd....",
            "....lddk....",
            "............",
        };

        private static readonly string[] Boss =
        {
            "............",
            ".whhhhhhhhl.",
            ".hwbbbbbbhd.",
            ".hbbbbbbbbd.",
            ".hbbddddbbd.",
            ".hbbdwhdbbd.",
            ".hbbdhldbbd.",
            ".hbbllllbbd.",
            ".hbbbbbbbbd.",
            ".hhbbbbbbdd.",
            ".lddddddddk.",
            "............",
        };

        private static readonly string[] PathCell =
        {
            "............",
            ".ww......ww.",
            ".wggggggggw.",
            ".gggggggggg.",
            ".gggggggggg.",
            ".gggggggggg.",
            ".gggggggggg.",
            ".gggggggggg.",
            ".gggggggggg.",
            ".wggggggggw.",
            ".ww......ww.",
            "............",
        };

        private static readonly string[] Repair =
        {
            "............",
            "....whhl....",
            "....hbbd....",
            "....hbbd....",
            ".whhhbbhhhl.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".lddhbbdddk.",
            "....hbbd....",
            "....hbbd....",
            "....lddk....",
            "............",
        };

        private static readonly string[] PersonalShield =
        {
            "............",
            ".whhhhhhhhl.",
            ".hbbbbbbbbd.",
            ".hbbbbbbbbd.",
            ".hbbbwhbbbd.",
            ".hbbbhlbbbd.",
            "..hbbbbbbd..",
            "..hbbbbbbd..",
            "...hbbbbd...",
            "....hbbd....",
            ".....ld.....",
            "............",
        };

        private static readonly string[] TimeFreeze =
        {
            "............",
            ".whhhhhhhhl.",
            ".lddddddddk.",
            "..hbwwwwbd..",
            "...hbwwbd...",
            "....hbbd....",
            "....hbbd....",
            "...hbbbbd...",
            "..hbbwwbbd..",
            ".whhhhhhhhl.",
            ".lddddddddk.",
            "............",
        };

        // A clean energy field: white-hot rim, a bright inner band, then a faint core. No pane or
        // scanlines; ShieldView adds the flash and pulse.
        private static PixelCanvas DrawShield() => Map(new[]
        {
            "............",
            "..wwwwwwww..",
            ".wiiiiiiiiw.",
            ".wieeeeeeiw.",
            ".wiecccceiw.",
            ".wiecccceiw.",
            ".wiecccceiw.",
            ".wiecccceiw.",
            ".wieeeeeeiw.",
            ".wiiiiiiiiw.",
            "..wwwwwwww..",
            "............",
        });

        private static PixelCanvas DrawGridTile()
        {
            const int n = PixelsPerUnit;
            PixelCanvas c = new(n, keepEdges: true);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Faint dotted lines so the board stays behind the pieces.
                    if (x == 0 || y == 0) c.Set(x, y, P(4), ((x + y) & 1) == 0 ? 0.32f : 0f);
                    else c.Set(x, y, P(2), 0.03f);
                }
            c.Set(0, 0, P(6), 0.75f);   // a single brighter dot where the lines cross
            return c;
        }

        // The shield-item bubble: a lit dot ring with a faint inside and a couple of glints.
        private static PixelCanvas DrawBubble()
        {
            const int n = 16;
            PixelCanvas c = new(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f - n * 0.5f, py = y + 0.5f - n * 0.5f;
                    float d = Mathf.Sqrt(px * px + py * py);
                    float facing = (-px + py) / Mathf.Max(0.001f, d);   // light from the top-left
                    if (d >= 5.6f && d < 6.8f) c.Set(x, y, facing > 0.5f ? P(6) : facing < -0.5f ? P(4) : P(5), 1f);
                    else if (d >= 4.6f && d < 5.6f) c.Set(x, y, P(5), 0.45f);
                    else if (d < 4.6f) c.Set(x, y, P(5), 0.14f);
                }
            c.Set(5, 10, P(7), 0.9f); c.Set(6, 11, P(7), 0.9f); c.Set(5, 11, P(6), 0.6f);
            return c;
        }

        // Menu button highlight, 9-sliced (5 px borders): bright corner brackets only, no panel fill.
        // Drawn by PixelMenuButton through the default UI shader, so R is used directly as grey.
        private static PixelCanvas DrawMenuFrame() => Map(new[]
        {
            "wwhh....hhww",
            "w..........h",
            "h..........h",
            "h..........d",
            "............",
            "............",
            "............",
            "............",
            "h..........d",
            "h..........d",
            "h..........d",
            "hhdd....ddkd",
        }, keepEdges: true);

        // Dark plate with a lit rim and shaded bottom; 9-sliced with 2 px borders so it fits 1 or 2 digits.
        private static readonly string[] FreezeBadgePlate =
        {
            ".hhhhhh.",
            "hkkkkkkl",
            "lkkkkkkl",
            "lkkkkkkl",
            "lkkkkkkl",
            "lkkkkkkl",
            "lkkkkkkd",
            ".dddddd.",
        };

        private static readonly string[] Hourglass =
        {
            "wwwww",
            ".hlh.",
            "..h..",
            ".hlh.",
            "wwwww",
        };

        private static PixelCanvas Map(string[] rows, bool keepEdges = false)
        {
            int n = rows.Length;
            PixelCanvas c = new(n, keepEdges);
            for (int r = 0; r < n; r++)
            {
                if (rows[r].Length != n) throw new InvalidOperationException($"Dot map row {r} is {rows[r].Length} wide, expected {n}.");
                for (int x = 0; x < n; x++)
                {
                    var (s, a) = Dot(rows[r][x]);
                    c.Set(x, n - 1 - r, s, a);
                }
            }
            return c;
        }

        // ---------- Asset plumbing ----------

        private static Texture2D Save(string name, PixelCanvas canvas, string folder = ArtFolder, bool repeat = false, int border = 0)
        {
            string path = $"{folder}/{name}.png";
            Texture2D texture = canvas.ToTexture();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.spritePivot = new Vector2(0.5f, 0.5f);
            importer.spriteBorder = new Vector4(border, border, border, border);   // 9-slice for UI frames
            TextureImporterSettings settings = new();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.sRGBTexture = false;   // R is a palette index, not a colour.
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Sprite SpriteOf(Texture2D texture) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(texture));

        private static Mesh GetPixelQuad()
        {
            string path = $"{MaterialFolder}/PixelQuad.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            mesh ??= new Mesh { name = "PixelQuad" };
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void ConvertMaterial(string name, Shader shader, Texture2D texture, Color? overrideColor)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path)
                ?? throw new InvalidOperationException($"Missing material {path}");
            Color color = overrideColor ?? (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color);
            material.shader = shader;
            material.shaderKeywords = Array.Empty<string>();
            material.renderQueue = -1;
            // Converted URP materials still carry opaque One/Zero blend values; force alpha blending.
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            // The shield is pure energy: it adds light instead of covering what is under it.
            material.SetFloat("_DstBlend", name == "ShieldFill"
                ? (float)UnityEngine.Rendering.BlendMode.One
                : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetTexture("_MainTex", texture);
            // HDR boost so Bloom makes the energy shield blaze; everything else stays at 1.
            material.SetFloat("_Glow", name == "ShieldFill" ? ShieldGlow : 1f);
            EditorUtility.SetDirty(material);
        }

        public const float ShieldGlow = 2.4f;
        public const int ShieldSortingOrder = 12;

        private static void UseQuad(Transform visual, Mesh quad)
        {
            if (visual == null) throw new InvalidOperationException("Prefab visual is missing.");
            visual.GetComponent<MeshFilter>().sharedMesh = quad;
            visual.localScale = Vector3.one;
        }

        private static void EditPrefab(string name, Action<GameObject> edit)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private sealed class PixelCanvas
        {
            private readonly int size;
            private readonly bool keepEdges;
            private readonly float[] shade, alpha;

            public PixelCanvas(int size, bool keepEdges = false)
            {
                this.size = size;
                this.keepEdges = keepEdges;
                shade = new float[size * size];
                alpha = new float[size * size];
            }

            public void Set(int x, int y, float s, float a)
            {
                if (x < 0 || y < 0 || x >= size || y >= size) return;
                shade[y * size + x] = s;
                alpha[y * size + x] = a;
            }

            public Texture2D ToTexture()
            {
                Texture2D texture = new(size, size, TextureFormat.RGBA32, false, linear: true);
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        // Sprites keep a clear border so repeat-sampling never bleeds across edges.
                        bool edge = !keepEdges && (x == 0 || y == 0 || x == size - 1 || y == size - 1);
                        byte s = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade[i]) * 255f);
                        byte a = edge ? (byte)0 : (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[i]) * 255f);
                        pixels[i] = new Color32(s, s, s, a);
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                return texture;
            }
        }
    }
}
