using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Display only (2026-11-30): while a player holds a stone, a dotted ring in the holder's colour, the size of the
    // stone lies on the table straight under it, where a short press would put it down. It goes
    // the moment the stone leaves the hand. Shadows stay as the sun casts them (ContactShadows), so
    // a stone's shadow never jumps when it is let go.
    // The ring is made at run time and drawn with the recognition marks' material, coloured white.
    public sealed class LandingRings : MonoBehaviour
    {
        public WalkBoardRecognition recognition;
        [Tooltip("Found in the scene when empty.")]
        public WalkPlayer[] players;
        [Tooltip("The ring is in the holder's stone colour: white dashes edged in plum for white, ink dashes edged in white for black (2026-11-30).")]
        [UnityEngine.Serialization.FormerlySerializedAs("color")]
        public Color color = Color.white;
        [Tooltip("Each dash is edged in this colour, so the white reads on the pale cells and the cream table.")]
        [UnityEngine.Serialization.FormerlySerializedAs("edgeColor")]
        public Color edgeColor = Palette.Outline;
        [Tooltip("Black's ring.")]
        public Color blackColor = Palette.StoneBlack;
        public Color blackEdgeColor = Color.white;
        [Tooltip("Width of that edge on each side of a dash (world units). 0 for none.")]
        [Min(0)] public float edgeWidth = .06f;
        [Tooltip("Number of dashes around the ring.")]
        [Range(6, 48)] public int dashes = 16;
        [Tooltip("Share of each dash's slot that is drawn; the rest is the gap.")]
        [Range(.1f, .9f)] public float dashFill = .6f;
        [Tooltip("Width of the dashes (world units).")]
        [Min(.01f)] public float width = .2f;
        [Tooltip("Height above the table, so the ring is not lost in it.")]
        public float lift = .02f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MeshRenderer[] rings, edges;
        MaterialPropertyBlock look, edgeLook, blackLook, blackEdgeLook;
        float builtRadius;
        Mesh ringMesh, edgeMesh;

        void Start()
        {
            if (recognition == null) recognition = GetComponent<WalkBoardRecognition>();
            if (players == null || players.Length == 0) players = FindObjectsByType<WalkPlayer>();
            Material material = null;
            if (recognition != null && recognition.cells != null)
                foreach (var cell in recognition.cells) if (cell != null && cell.marker != null) { material = cell.marker.sharedMaterial; break; }
            if (material == null || recognition.boardOrigin == null) { enabled = false; return; }
            rings = new MeshRenderer[players.Length]; edges = new MeshRenderer[players.Length];
            for (int i = 0; i < players.Length; i++)
            {
                // The edge first and below; the white over it.
                edges[i] = Part("Landing Ring Edge", material, 0);
                rings[i] = Part("Landing Ring", material, 1);
            }
            look = new MaterialPropertyBlock(); edgeLook = new MaterialPropertyBlock();
            blackLook = new MaterialPropertyBlock(); blackEdgeLook = new MaterialPropertyBlock();
        }

        MeshRenderer Part(string name, Material material, int order)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(transform, false);
            var r = obj.GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
            return r;
        }

        void LateUpdate()
        {
            look.SetColor(BaseColor, color); edgeLook.SetColor(BaseColor, edgeColor);
            blackLook.SetColor(BaseColor, blackColor); blackEdgeLook.SetColor(BaseColor, blackEdgeColor);
            float table = recognition.boardOrigin.position.y + lift;
            for (int i = 0; i < players.Length; i++)
            {
                var stone = players[i] != null ? players[i].HeldStone : null;
                rings[i].enabled = stone != null;
                edges[i].enabled = stone != null && edgeWidth > 0;
                if (stone == null) continue;
                float radius = stone.transform.lossyScale.x * .5f;
                if (!Mathf.Approximately(radius, builtRadius) || ringMesh == null)
                {
                    ringMesh = Ring(radius, width, 0); edgeMesh = Ring(radius, width + 2 * edgeWidth, edgeWidth); builtRadius = radius;
                }
                rings[i].GetComponent<MeshFilter>().sharedMesh = ringMesh;
                edges[i].GetComponent<MeshFilter>().sharedMesh = edgeMesh;
                var p = stone.transform.position;
                rings[i].transform.SetPositionAndRotation(new Vector3(p.x, table + .006f, p.z), Quaternion.identity);
                edges[i].transform.SetPositionAndRotation(new Vector3(p.x, table, p.z), Quaternion.identity);
                bool black = players[i].playerId == 1;
                rings[i].SetPropertyBlock(black ? blackLook : look); edges[i].SetPropertyBlock(black ? blackEdgeLook : edgeLook);
            }
        }

        void OnDisable()
        {
            if (rings != null) foreach (var r in rings) if (r != null) r.enabled = false;
            if (edges != null) foreach (var r in edges) if (r != null) r.enabled = false;
        }

        // Dashes around a circle of this radius, the stone's edge running down their middle; flat,
        // facing up and down. overhang lengthens each dash at both ends (for the edge around it).
        Mesh Ring(float radius, float width, float overhang)
        {
            const int steps = 4;
            int n = Mathf.Max(3, dashes);
            var vertices = new Vector3[n * (steps + 1) * 2];
            var triangles = new int[n * steps * 12];
            float inner = radius - width * .5f, outer = radius + width * .5f, slot = 2 * Mathf.PI / n;
            float extra = overhang / Mathf.Max(.01f, radius);
            int v = 0, t = 0;
            for (int d = 0; d < n; d++)
            {
                int first = v;
                for (int s = 0; s <= steps; s++)
                {
                    float a = slot * (d + dashFill * s / steps) + Mathf.Lerp(-extra, extra, (float)s / steps);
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
