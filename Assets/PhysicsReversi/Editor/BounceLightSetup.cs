using UnityEditor;
using UnityEngine;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Gives the figures and the toys a third tone: light bounced up from the table, a hard-edged lighter
    // band along the lower silhouette on the shadow side (ToonLit's bounce light, 2026-12-01). It adds
    // depth now that nothing casts shadows (SPEC.md "影"). Stones, the board, the table and the room get
    // none: the board must stay plain to read, and the milk material is shared with the white stones.
    // Only material assets change, so it works whichever scene is open. Running it again sets the same values.
    public static class BounceLightSetup
    {
        static readonly string[] Lit = { "ToonPlayerBlack", "ToonPlayerWhite", "ToonFace", "ToonAccent", "ToonBlockMint" };
        const float Strength = 1f;
        const float Width = .4f;

        [MenuItem("Physics Reversi/Walk/Add Bounce Light (Trial)")]
        public static void Apply()
        {
            int count = 0;
            foreach (var name in Lit)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(ToonLookSetup.Folder + "/" + name + ".mat");
                if (material == null || !material.HasProperty("_BounceColor")) continue;
                material.SetColor("_BounceColor", Palette.Fade(Palette.Table, Strength));
                material.SetFloat("_BounceWidth", Width);
                EditorUtility.SetDirty(material);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Bounce light on " + count + " toon materials.");
        }
    }
}
