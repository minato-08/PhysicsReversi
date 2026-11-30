using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Trial (2026-11-30), with WalkBoardRecognition.requireRivalNeighbor. Display only: changes nothing.
    // While a player holds a stone, the whole cell under it blinks a faintly glowing white when the
    // stone could be confirmed there. The white is brighter than white, so the camera's bloom
    // (threshold 1.1, ART.md) lets it bleed a little. Nothing is shown on the rest of the board: marking every open cell,
    // in either player's colour, was too much to read (tried and dropped the same day).
    // The fill is made at run time on the cell's recognition mark, with the mark's material.
    public sealed class OpenCellHints : MonoBehaviour
    {
        public WalkBoardRecognition recognition;
        [Tooltip("Found in the scene when empty.")]
        public WalkPlayer[] players;
        public Color colour = Color.white;
        [Tooltip("How many times brighter than Colour the fill is drawn. Above about 1.5 the bloom starts to catch it.")]
        [Min(1)] public float glow = 1.5f;
        [Tooltip("Opacity of the fill at the brightest point of a blink.")]
        [Range(0, 1)] public float alpha = .25f;
        [Tooltip("Opacity at the dimmest point, as a share of Alpha.")]
        [Range(0, 1)] public float dimmest = .4f;
        [Tooltip("Blinks per second. 0 for steady.")]
        [Min(0)] public float blinksPerSecond = 2.5f;
        // Half a cell, in the recognition mark's own space (unscaled, the cell being 4 wide).
        const float Reach = 2f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Renderer[] landing;
        MaterialPropertyBlock look;

        void Start()
        {
            if (recognition == null) recognition = GetComponent<WalkBoardRecognition>();
            if (players == null || players.Length == 0) players = FindObjectsByType<WalkPlayer>();
            Material material = null;
            if (recognition != null && recognition.cells != null)
                foreach (var cell in recognition.cells) if (cell != null && cell.marker != null) { material = cell.marker.sharedMaterial; break; }
            if (material == null) { enabled = false; return; }
            var fill = Fill();
            landing = new Renderer[players.Length];
            for (int i = 0; i < players.Length; i++)
            {
                var obj = new GameObject("Landing Hint", typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(transform, false);
                obj.GetComponent<MeshFilter>().sharedMesh = fill;
                var r = obj.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
                landing[i] = r;
            }
            look = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            bool on = recognition.requireRivalNeighbor && recognition.isActiveAndEnabled && recognition.HasSnapshot;
            var board = recognition.Snapshot;
            // Eased between the dimmest and the brightest, so it pulses rather than flickers.
            float wave = blinksPerSecond > 0 ? .5f + .5f * Mathf.Cos(Time.time * blinksPerSecond * 2 * Mathf.PI) : 1;
            var shown = colour * glow; shown.a = alpha * Mathf.Lerp(dimmest, 1, wave);
            look.SetColor(BaseColor, shown);
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                bool holds = on && player != null && player.HeldStone != null;
                int cell = holds ? CellUnder(player.HeldStone.transform.position) : -1;
                var mark = cell >= 0 ? recognition.cells[cell].marker : null;
                bool open = mark != null && board.Ids[cell] < 0 && RivalNeighbor.Has(board.Owners, cell, player.playerId);
                landing[i].enabled = open;
                if (!open) continue;
                // Lies on the cell exactly where its recognition mark does, a little above it.
                var t = landing[i].transform;
                if (t.parent != mark.transform.parent) t.SetParent(mark.transform.parent, false);
                t.localPosition = mark.transform.localPosition + Vector3.up * .005f;
                t.localRotation = mark.transform.localRotation; t.localScale = mark.transform.localScale;
                landing[i].SetPropertyBlock(look);
            }
        }

        void OnDisable()
        {
            if (landing != null) foreach (var r in landing) if (r != null) r.enabled = false;
        }

        int CellUnder(Vector3 world)
        {
            Vector3 local = recognition.boardOrigin.InverseTransformPoint(world) / recognition.cellWidth;
            int x = Mathf.FloorToInt(local.x + 4), z = Mathf.FloorToInt(local.z + 4);
            return x < 0 || x > 7 || z < 0 || z > 7 ? -1 : z * 8 + x;
        }

        // A square as large as the cell, double-sided like the recognition mark.
        static Mesh Fill()
        {
            var vertices = new[] { new Vector3(-Reach, 0, -Reach), new Vector3(Reach, 0, -Reach), new Vector3(Reach, 0, Reach), new Vector3(-Reach, 0, Reach) };
            var mesh = new Mesh { name = "Landing Fill", vertices = vertices, triangles = new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 } };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
