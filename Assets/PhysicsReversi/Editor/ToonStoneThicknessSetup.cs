using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Sets the thickness of every stone in the toon scene (2026-12-01, trying 0.5 against the old 0.36).
    // Only the toon scene changes: its stones override the Stone.prefab scale, so the prefab and the
    // other scenes keep 0.36. Each stone keeps its bottom where it was, so it still rests on the table.
    // Along with the stones: the toon stone mesh is rebuilt so its rounded edge keeps its world size
    // on the new proportions, and the result stacks use the new spacing. Mass is unchanged.
    // Change Thickness and run the menu again to try another value.
    public static class ToonStoneThicknessSetup
    {
        const string SceneName = "PhysicsReversiToon";
        public static readonly float Thickness = .5f;
        // Unity's cylinder is 2 units tall, so the y scale is half the thickness; the width stays 2.6.
        public static Vector3 Scale => new Vector3(2.6f, Thickness / 2, 2.6f);

        [MenuItem("Physics Reversi/Walk/Set Toon Stone Thickness (Trial)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return; }
            if (ToonPolishSetup.StoneBevel >= Thickness / 2) { Debug.LogError("The stone bevel must stay below half the thickness."); return; }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ToonLookSetup.Folder + "/ToonStone.asset");
            if (mesh != null) FillMesh(mesh);

            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var stone in root.GetComponentsInChildren<CarryStone>(true))
                {
                    var t = stone.transform;
                    Undo.RecordObject(t, "Set stone thickness");
                    float oldHalf = t.lossyScale.y, newHalf = Thickness / 2;
                    // Keeps the lower face where it was. Stones lie flat, black or white side up, so the
                    // centre rises by the change in half-thickness whichever way the stone faces.
                    t.position += Vector3.up * ((newHalf - oldHalf) * Mathf.Abs(t.up.y));
                    t.localScale = Scale;
                    count++;
                }
                foreach (var stacker in root.GetComponentsInChildren<ResultStacker>(true))
                {
                    Undo.RecordObject(stacker, "Set stone thickness");
                    stacker.stoneThickness = Thickness;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"Toon stones set to thickness {Thickness}: {count} stones.");
        }

        // The toon mesh's rounded edge is sized in world units, so it is built for the toon thickness.
        public static void FillMesh(Mesh mesh)
        {
            FaceStoneSetup.Fill(mesh, ToonPolishSetup.StoneBevel, ToonPolishSetup.StoneBevelSteps, Scale);
            EditorUtility.SetDirty(mesh);
        }
    }
}
