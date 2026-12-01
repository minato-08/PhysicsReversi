using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Puts the bot (WalkBot, 2026-12-01) beside the toon scene's LocalWalkInput. Run again: it keeps
    // the bot already there and its values. Who the bot plays is chosen on the title; without one,
    // by the bot's Mode in the Inspector.
    public static class BotSetup
    {
        const string SceneName = "PhysicsReversiToon";

        [MenuItem("Physics Reversi/Walk/Add Bot (Trial)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return; }
            LocalWalkInput input = null;
            foreach (var root in scene.GetRootGameObjects())
                if (input == null) input = root.GetComponentInChildren<LocalWalkInput>(true);
            if (input == null) { Debug.LogError("No LocalWalkInput in the scene."); return; }
            var bot = input.GetComponent<WalkBot>();
            if (bot == null) bot = Undo.AddComponent<WalkBot>(input.gameObject);
            // The match follows its title with choosing how to play once it knows the bot.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var match in root.GetComponentsInChildren<WalkMatch>(true)) { Undo.RecordObject(match, "Add bot"); match.bot = bot; }
            foreach (var root in scene.GetRootGameObjects())
                foreach (var hud in root.GetComponentsInChildren<MatchHud>(true)) { Undo.RecordObject(hud, "Add bot"); hud.bot = bot; }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("Bot on " + input.name + ", mode " + bot.mode + " when none is chosen on the title.");
        }
    }
}
