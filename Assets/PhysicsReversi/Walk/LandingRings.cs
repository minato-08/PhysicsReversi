using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Display only (2026-11-30): while a player holds a stone, a dotted white ring the size of the
    // stone lies on the table straight under it, where a short press would put it down. It goes
    // the moment the stone leaves the hand. Shadows stay as the sun casts them (ContactShadows), so
    // a stone's shadow never jumps when it is let go.
    // The ring is made at run time and drawn with the recognition marks' material, coloured white.
    public sealed class LandingRings : MonoBehaviour
    {
        public WalkBoardRecognition recognition;
        [Tooltip("Found in the scene when empty.")]
        public WalkPlayer[] players;
        public Color color = Color.white;
        [Tooltip("Number of dashes around the ring.")]
        [Range(6, 48)] public int dashes = 18;
        [Tooltip("Share of each dash's slot that is drawn; the rest is the gap.")]
        [Range(.1f, .9f)] public float dashFill = .55f;
        [Tooltip("Width of the dashes (world units).")]
        [Min(.01f)] public float width = .12f;
        [Tooltip("Height above the table, so the ring is not lost in it.")]
        public float lift = .02f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MeshRenderer[] rings;
        MaterialPropertyBlock look;
        float builtRadius;

        void Start()
        {
            if (recognition == null) recognition = GetComponent<WalkBoardRecognition>();
            if (players == null || players.Length == 0) players = FindObjectsByType<WalkPlayer>();
            Material material = null;
            if (recognition != null && recognition.cells != null)
                foreach (var cell in recognition.cells) if (cell != null && cell.marker != null) { material = cell.marker.sharedMaterial; break; }
            if (material == null || recognition.boardOrigin == null) { enabled = false; return; }
            rings = new MeshRenderer[players.Length];
            for (int i = 0; i < players.Length; i++)
            {
                var obj = new GameObject("Landing Ring", typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(transform, false);
                var r = obj.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
                rings[i] = r;
            }
            look = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            look.SetColor(BaseColor, color);
            float table = recognition.boardOrigin.position.y + lift;
            for (int i = 0; i < players.Length; i++)
            {
                var stone = players[i] != null ? players[i].HeldStone : null;
                rings[i].enabled = stone != null;
                if (stone == null) continue;
                float radius = stone.transform.lossyScale.x * .5f;
                var filter = rings[i].GetComponent<MeshFilter>();
                if (filter.sharedMesh == null || !Mathf.Approximately(radius, builtRadius)) { filter.sharedMesh = Ring(radius); builtRadius = radius; }
                var p = stone.transform.position;
                rings[i].transform.SetPositionAndRotation(new Vector3(p.x, table, p.z), Quaternion.identity);
                rings[i].transform.localScale = Vector3.one;
                rings[i].SetPropertyBlock(look);
            }
        }

        void OnDisable()
        {
            if (rings != null) foreach (var r in rings) if (r != null) r.enabled = false;
        }

        // Dashes around a circle of this radius, the stone's edge running down their middle; flat,
        // facing up and down.
        Mesh Ring(float radius)
        {
            const int steps = 4;
            int n = Mathf.Max(3, dashes);
            var vertices = new Vector3[n * (steps + 1) * 2];
            var triangles = new int[n * steps * 12];
            float inner = radius - width * .5f, outer = radius + width * .5f, slot = 2 * Mathf.PI / n;
            int v = 0, t = 0;
            for (int d = 0; d < n; d++)
            {
                int first = v;
                for (int s = 0; s <= steps; s++)
                {
                    float a = slot * (d + dashFill * s / steps);
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    vertices[v++] = dir * inner; vertices[v++] = dir * outer;
                }
                for (int s = 0; s < steps; s++)
                {
                    int a = first + s * 2;
                    foreach (int k in new[] { a, a + 1, a + 3, a, a + 3, a + 2, a + 3, a + 1, a, a + 2, a + 3, a }) triangles[t++] = k;
                }
            }
            var mesh = new Mesh { name = "Landing Ring", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
