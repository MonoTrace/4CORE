using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FourCore.EditorTools
{
    // Adds a global URP Volume with Bloom to the gameplay scene. The threshold sits just under white, so
    // the white-hot PIXELFX cores and highlights bloom softly, while HDR materials (_Glow > 1 on the
    // Pixel Ramp shader, e.g. the energy shield) bloom strongly. Safe to rerun: it updates in place.
    public static class BloomSetup
    {
        private const string ProfilePath = "Assets/Externals/Datas/PostProcess/GameBloom.asset";
        private const string VolumeName = "Post Process Volume";

        [MenuItem("4CORE/Art/Set Up Bloom")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            if (UniversalRenderPipeline.asset == null) throw new InvalidOperationException("URP is not the active render pipeline.");

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ProfilePath));
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
                bloom.name = "Bloom";
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.active = true;
            Set(bloom.threshold, 0.9f);
            Set(bloom.intensity, 1.1f);
            Set(bloom.scatter, 0.6f);
            Set(bloom.clamp, 65472f);
            Set(bloom.tint, Color.white);
            Set(bloom.highQualityFiltering, false);   // the cheaper filter keeps the glow a little blocky
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(profile);

            GameObject host = GameObject.Find(VolumeName);
            if (host == null)
            {
                host = new GameObject(VolumeName) { layer = 0 };
                Undo.RegisterCreatedObjectUndo(host, "Create bloom volume");
            }
            Volume volume = host.GetComponent<Volume>() ?? host.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = profile;

            Camera camera = Camera.main;
            if (camera != null && camera.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                data.renderPostProcessing = true;
                data.volumeLayerMask |= 1 << host.layer;
                EditorUtility.SetDirty(data);
            }

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[BLOOM] Global bloom volume ready.");
        }

        private static void Set<T>(VolumeParameter<T> parameter, T value)
        {
            parameter.overrideState = true;
            parameter.value = value;
        }
    }
}
