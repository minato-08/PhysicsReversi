using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // The miniature look (2026-12-01): adds MiniatureBlurFeature to the PC renderer (the Editor and the
    // Web build both use the PC quality level), MiniatureLens to the toon scene's main camera, and refreshes
    // the toon post-processing (saturation up, the old far-only blur off). Running it again adds nothing twice.
    public static class MiniatureLensSetup
    {
        const string SceneName = "PhysicsReversiToon";
        const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        const string ShaderName = "Hidden/PhysicsReversi/MiniatureBlur";

        [MenuItem("Physics Reversi/Walk/Add Miniature Lens (Trial)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return; }
            var shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogError(ShaderName + " is missing."); return; }

            AddFeature(shader);

            var camera = Camera.main;
            if (camera == null) { Debug.LogError("No main camera."); return; }
            var lens = camera.GetComponent<MiniatureLens>();
            if (lens == null) lens = Undo.AddComponent<MiniatureLens>(camera.gameObject);
            Undo.RecordObject(lens, "Add miniature lens");
            lens.board = Object.FindAnyObjectByType<WalkBoardRecognition>();

            ToonLookSetup.RefreshVolume(); // saves the scene and the assets
            Debug.Log("Miniature lens on " + camera.name + ", board " + (lens.board != null ? lens.board.name : "missing") + ".");
        }

        static void AddFeature(Shader shader)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null) { Debug.LogError(RendererPath + " is missing."); return; }
            MiniatureBlurFeature feature = null;
            foreach (var existing in data.rendererFeatures)
                if (existing is MiniatureBlurFeature found) feature = found;
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<MiniatureBlurFeature>();
                feature.name = "Miniature Blur";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                // The renderer keeps its features in two parallel lists; both must gain the new entry.
                var serialized = new SerializedObject(data);
                var list = serialized.FindProperty("m_RendererFeatures");
                var map = serialized.FindProperty("m_RendererFeatureMap");
                list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            feature.shader = shader;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature); EditorUtility.SetDirty(data);
            data.SetDirty();
            AssetDatabase.SaveAssets();
        }
    }
}
