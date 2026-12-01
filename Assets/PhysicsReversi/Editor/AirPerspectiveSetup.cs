using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhysicsReversi.Editor
{
    // The miniature look (2026-12-01): takes the air out of the picture. Turns the warm haze off and takes a little
    // blue out of the whole picture (a colour filter), since colour fading with distance tells the eye there is a thick
    // layer of air, so a large place. Only this, without the rest of Apply Toon Look (which would turn the
    // sun's shadows back on). Open the toon scene first. Values in ToonLookSetup.
    public static class AirPerspectiveSetup
    {
        [MenuItem("Physics Reversi/Walk/Remove Air Perspective (Trial)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "PhysicsReversiToon") { Debug.LogWarning("Open PhysicsReversiToon first."); return; }
            ToonLookSetup.RemoveHaze();
            ToonLookSetup.RefreshVolume(); // saves the scene and the profile
            Debug.Log($"Air perspective removed: no haze, colour filter {ToonLookSetup.ColorFilter}.");
        }
    }
}
