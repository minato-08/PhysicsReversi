using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Trial (2026-11-30) in the toon scene: no shadows but contact shadows worked out on the screen.
    // The sun casts none, the flat patches under stones and figures (ContactShadows) are switched
    // off, and the game camera draws ScreenContactShadow.shader over the screen. Safe to run again.
    public static class ScreenContactShadowSetup
    {
        const string SceneName = "PhysicsReversiToon";
        const string MaterialPath = "Assets/PhysicsReversi/WalkAssets/Toon/ScreenContactShadow.mat";

        [MenuItem("Physics Reversi/Walk/Try Screen Contact Shadows Only (Trial)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return; }
            var input = Object.FindAnyObjectByType<LocalWalkInput>();
            var view = input != null && input.view != null ? input.view : Camera.main;
            if (view == null) { Debug.LogError("No game camera."); return; }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("PhysicsReversi/ScreenContactShadow")) { name = "ScreenContactShadow" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) { Undo.RecordObject(light, "No sun shadows"); light.shadows = LightShadows.None; }
            // Measured in Play 2026-11-30: shorter or fainter, the shadows hardly showed past the bodies.
            material.SetFloat("_Distance", 2); material.SetFloat("_Thickness", 1.5f); material.SetFloat("_Amount", .9f); material.SetFloat("_Steps", 24);
            EditorUtility.SetDirty(material);
            var patches = Object.FindAnyObjectByType<ContactShadows>();
            if (patches != null) { Undo.RecordObject(patches, "No shadow patches"); patches.enabled = false; }

            var screen = view.GetComponent<ScreenContactShadows>();
            if (screen == null) screen = Undo.AddComponent<ScreenContactShadows>(view.gameObject);
            Undo.RecordObject(screen, "Screen contact shadows"); screen.material = material;

            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Only screen contact shadows now: the sun casts none and the shadow patches are off.");
        }
    }
}
