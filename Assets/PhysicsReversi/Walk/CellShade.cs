using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Display only (2026-11-30, in place of the corner marks, which hardly showed): while a stone is
    // recognized in a cell, the cell is a little darker, so the cells in play stand apart from the
    // open ones. The change eases over a short time so a stone sliding through does not flicker
    // the cells. Each cell gets its own copy of its material at run time; a MaterialPropertyBlock
    // on these toon materials drew the whole board darker even unchanged (tried the same day).
    public sealed class CellShade : MonoBehaviour
    {
        public WalkBoardRecognition recognition;
        [Tooltip("Brightness of an empty cell against the board's colour (1 is unchanged).")]
        [Range(.5f, 1.3f)] public float emptyBrightness = 1;
        [Tooltip("Brightness of a cell with a stone in it.")]
        [Range(.5f, 1.3f)] public float takenBrightness = .88f;
        [Tooltip("Seconds for a cell to go from one to the other.")]
        [Min(0)] public float fadeSeconds = .15f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Material[] copies;
        Color[] colors;
        float[] level;

        void Start()
        {
            if (recognition == null) recognition = GetComponent<WalkBoardRecognition>();
            if (recognition == null || recognition.cells == null) { enabled = false; return; }
            int n = recognition.cells.Length;
            copies = new Material[n]; colors = new Color[n]; level = new float[n];
            for (int i = 0; i < n; i++)
            {
                var tile = recognition.cells[i] != null ? recognition.cells[i].GetComponent<Renderer>() : null;
                if (tile == null || tile.sharedMaterial == null || !tile.sharedMaterial.HasProperty(BaseColor)) continue;
                colors[i] = tile.sharedMaterial.GetColor(BaseColor);
                copies[i] = new Material(tile.sharedMaterial) { name = tile.sharedMaterial.name + " (cell)" };
                tile.sharedMaterial = copies[i];
                level[i] = -1;   // not set yet
            }
        }

        void LateUpdate()
        {
            bool known = recognition.isActiveAndEnabled && recognition.HasSnapshot;
            float step = fadeSeconds > 0 ? Time.deltaTime / fadeSeconds : 1;
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] == null) continue;
                int index = recognition.cells[i].cellIndex;
                float target = known && recognition.Snapshot.Ids[index] >= 0 ? 1 : 0;
                if (level[i] == target) continue;
                level[i] = level[i] < 0 ? target : Mathf.MoveTowards(level[i], target, step);
                var c = colors[i] * Mathf.Lerp(emptyBrightness, takenBrightness, level[i]); c.a = colors[i].a;
                copies[i].SetColor(BaseColor, c);
            }
        }

        void OnDestroy()
        {
            if (copies != null) foreach (var m in copies) if (m != null) Destroy(m);
        }
    }
}
