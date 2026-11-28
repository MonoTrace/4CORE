using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace FourCore.EditorTools
{
    // Switches every TextMeshPro text in the gameplay scene and prefabs to the Press Start 2P dot font
    // (SIL OFL, see Fonts/PressStart2P/OFL.txt), puts the remaining Korean scene text in English, and
    // gives the full-screen encounter progress backdrop the dot-matrix UI material. Safe to rerun.
    public static class PixelUiSetup
    {
        private const string FontFolder = "Assets/Externals/Fonts/PressStart2P";
        private const string FontPath = FontFolder + "/PressStart2P-Regular.ttf";
        private const string FontAssetPath = FontFolder + "/PressStart2P SDF.asset";
        private const string DotMatrixMaterialPath = "Assets/Externals/Datas/PrototypeVisuals/UIDotMatrix.mat";
        private const string PrefabFolder = "Assets/Externals/Prefabs";
        // Press Start 2P is a full-width 8x8 font, roughly twice as wide as Paperlogy at the same size.
        private const float SizeScale = 0.62f;

        private static readonly Dictionary<string, string> SceneText = new()
        {
            ["Prompt"] = "CHOOSE AN AUGMENT",
            ["FooterHint"] = "PICK A CARD TO START THE NEXT STAGE",
            ["SelectionHint"] = "SELECT >",
            ["FreezeDescription"] = "Time stop lasts\nlonger.\n10 -> 12 turns",
            ["ShieldDescription"] = "Energy and shield\ncap +1.\nBonus +0 -> +1",
            ["RepairDescription"] = "Cores repair faster\nevery move.\nRepair 1 -> 2",
        };

        // Labels named "Label" are told apart by their parent (reward cards, menu buttons).
        private static readonly Dictionary<string, string> ParentLabels = new()
        {
            ["FreezeReward"] = "TIME STOP +2",
            ["ShieldReward"] = "SHIELD ENERGY +1",
            ["RepairReward"] = "CORE REPAIR +1",
            ["StageModeButton"] = "STAGE MODE",
            ["InfiniteModeButton"] = "INFINITE MODE",
        };

        // Extra line gap for multi-line body text; the 8x8 glyphs fill the whole line height.
        private const float DescriptionLineSpacing = 45f;

        [MenuItem("4CORE/Art/Apply Pixel Font and UI")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            TMP_FontAsset pixelFont = GetFontAsset();
            SetDefaultFont(pixelFont);

            foreach (TMP_Text text in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(text, "Pixel font");
                Convert(text, pixelFont);
                if (SceneText.TryGetValue(text.name, out string english)) text.text = english;
                if (text.name == "Label" && text.transform.parent != null && ParentLabels.TryGetValue(text.transform.parent.name, out string label))
                    text.text = label;
                if (text.name.EndsWith("Description")) text.lineSpacing = DescriptionLineSpacing;
                EditorUtility.SetDirty(text);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
                    if (texts.Length == 0) continue;
                    foreach (TMP_Text text in texts) Convert(text, pixelFont);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            ApplyDotMatrixBackdrop();

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[PIXEL UI] Dot font, English scene text and dot-matrix backdrop applied.");
        }

        private static void Convert(TMP_Text text, TMP_FontAsset pixelFont)
        {
            if (text.font == pixelFont) return;   // already converted: keep its size
            text.font = pixelFont;
            text.fontSharedMaterial = pixelFont.material;
            text.fontSize = Mathf.Max(1f, text.fontSize * SizeScale);
            if (text.enableAutoSizing)
            {
                text.fontSizeMin *= SizeScale;
                text.fontSizeMax *= SizeScale;
            }
            text.fontStyle &= ~FontStyles.Bold;   // the dot font is already heavy; faux bold smears it
            text.characterSpacing = 0f;
            text.text = text.text?.Replace("→", "->").Replace("·", " ");
        }

        private static TMP_FontAsset GetFontAsset()
        {
            TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (asset != null) return asset;
            AssetDatabase.ImportAsset(FontPath, ImportAssetOptions.ForceSynchronousImport);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath)
                ?? throw new InvalidOperationException($"Missing {FontPath}");
            // Sampled at 32 (a multiple of the 8 px glyph grid) so the SDF keeps the square dots crisp.
            asset = TMP_FontAsset.CreateFontAsset(font, 32, 4, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
            asset.name = "PressStart2P SDF";
            AssetDatabase.CreateAsset(asset, FontAssetPath);
            asset.atlasTextures[0].name = "PressStart2P Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = "PressStart2P Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            const string ascii = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
            asset.TryAddCharacters(ascii, out _);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static void SetDefaultFont(TMP_FontAsset font)
        {
            SerializedObject settings = new(TMP_Settings.instance);
            settings.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(TMP_Settings.instance);
        }

        private static void ApplyDotMatrixBackdrop()
        {
            GameObject progress = GameObject.Find("HUD/EncounterProgress");
            if (progress == null || !progress.TryGetComponent(out UnityEngine.UI.Image image))
            {
                Debug.LogWarning("[PIXEL UI] HUD/EncounterProgress not found; backdrop left as is.");
                return;
            }
            Material material = AssetDatabase.LoadAssetAtPath<Material>(DotMatrixMaterialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("4CORE/UI Dot Matrix") ?? throw new InvalidOperationException("Missing 4CORE/UI Dot Matrix shader.");
                material = new Material(shader) { name = "UIDotMatrix" };
                AssetDatabase.CreateAsset(material, DotMatrixMaterialPath);
            }
            Undo.RecordObject(image, "Dot matrix backdrop");
            image.material = material;
            EditorUtility.SetDirty(image);
        }
    }
}
