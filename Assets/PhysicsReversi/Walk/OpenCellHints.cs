using System.Collections.Generic;
using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Trial (2026-11-30), with WalkBoardRecognition.requireRivalNeighbor. Display only: changes nothing.
    // While a player holds a stone:
    // - the empty cells where it could be confirmed show corner marks in that player's colour
    //   (Palette.Player); where both players could, two opposite corners take each colour;
    // - the cell under the held stone is filled in that colour when the stone could be confirmed there.
    // The marks are made at run time beside each cell's recognition mark, with the same shape and material.
    public sealed class OpenCellHints : MonoBehaviour
    {
        public WalkBoardRecognition recognition;
        [Tooltip("Found in the scene when empty.")]
        public WalkPlayer[] players;
        [Tooltip("Opacity of the corner marks on every open cell.")]
        [Range(0, 1)] public float boardAlpha = .85f;
        [Tooltip("Opacity of the fill on the open cell under a held stone.")]
        [Range(0, 1)] public float landingAlpha = .5f;
        // The recognition mark's shape (WalkRecognitionSetup.BuildCorners), in the mark's own space.
        const float Reach = 1.72f, Arm = .55f, Width = .14f; // twice the recognition mark's line, so it reads from afar
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Renderer[] halfA, halfB, landing;
        MaterialPropertyBlock blackLook, whiteLook;
        MaterialPropertyBlock landingLook;

        void Start()
        {
            if (recognition == null) recognition = GetComponent<WalkBoardRecognition>();
            if (players == null || players.Length == 0) players = FindObjectsByType<WalkPlayer>();
            Material material = null;
            if (recognition != null && recognition.cells != null)
                foreach (var cell in recognition.cells) if (cell != null && cell.marker != null) { material = cell.marker.sharedMaterial; break; }
            if (material == null) { enabled = false; return; }
            Mesh cornersA = Corners(0, 2), cornersB = Corners(1, 3), fill = Fill();
            halfA = new Renderer[64]; halfB = new Renderer[64];
            foreach (var cell in recognition.cells)
            {
                if (cell == null || cell.marker == null) continue;
                halfA[cell.cellIndex] = Make("Open Cell Hint", cornersA, material, cell.marker.transform, .01f);
                halfB[cell.cellIndex] = Make("Open Cell Hint", cornersB, material, cell.marker.transform, .01f);
            }
            landing = new Renderer[players.Length];
            for (int i = 0; i < players.Length; i++) landing[i] = Make("Landing Hint", fill, material, null, 0);
            blackLook = Look(1, boardAlpha); whiteLook = Look(2, boardAlpha); landingLook = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            bool on = recognition.requireRivalNeighbor && recognition.isActiveAndEnabled && recognition.HasSnapshot;
            var board = recognition.Snapshot;
            bool blackHolds = false, whiteHolds = false;
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                bool holds = on && player != null && player.HeldStone != null;
                if (holds && player.playerId == 1) blackHolds = true;
                if (holds && player.playerId == 2) whiteHolds = true;
                int cell = holds ? CellUnder(player.HeldStone.transform.position) : -1;
                bool open = cell >= 0 && board.Ids[cell] < 0 && RivalNeighbor.Has(board.Owners, cell, player.playerId);
                landing[i].enabled = open && halfA[cell] != null;
                if (!landing[i].enabled) continue;
                Place(landing[i].transform, recognition.cells[cell].marker.transform, .005f);
                var colour = Palette.Player(player.playerId); colour.a = landingAlpha;
                landingLook.SetColor(BaseColor, colour); landing[i].SetPropertyBlock(landingLook);
            }
            for (int cell = 0; cell < 64; cell++)
            {
                if (halfA[cell] == null) continue;
                bool empty = board.Ids[cell] < 0;
                bool black = blackHolds && empty && RivalNeighbor.Has(board.Owners, cell, 1);
                bool white = whiteHolds && empty && RivalNeighbor.Has(board.Owners, cell, 2);
                halfA[cell].enabled = halfB[cell].enabled = black || white;
                if (!black && !white) continue;
                halfA[cell].SetPropertyBlock(black ? blackLook : whiteLook);
                halfB[cell].SetPropertyBlock(white ? whiteLook : blackLook);
            }
        }

        void OnDisable()
        {
            if (halfA == null) return;
            foreach (var r in halfA) if (r != null) r.enabled = false;
            foreach (var r in halfB) if (r != null) r.enabled = false;
            foreach (var r in landing) if (r != null) r.enabled = false;
        }

        int CellUnder(Vector3 world)
        {
            Vector3 local = recognition.boardOrigin.InverseTransformPoint(world) / recognition.cellWidth;
            int x = Mathf.FloorToInt(local.x + 4), z = Mathf.FloorToInt(local.z + 4);
            return x < 0 || x > 7 || z < 0 || z > 7 ? -1 : z * 8 + x;
        }

        static MaterialPropertyBlock Look(int playerId, float alpha)
        {
            var look = new MaterialPropertyBlock(); var colour = Palette.Player(playerId); colour.a = alpha;
            look.SetColor(BaseColor, colour); return look;
        }

        Renderer Make(string name, Mesh mesh, Material material, Transform beside, float lift)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = obj.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
            if (beside != null) Place(obj.transform, beside, lift); else obj.transform.SetParent(transform, false);
            return r;
        }

        // Lies on a cell exactly where its recognition mark does, a little above it.
        static void Place(Transform t, Transform mark, float lift)
        {
            if (t.parent != mark.parent) t.SetParent(mark.parent, false);
            t.localPosition = mark.localPosition + Vector3.up * lift; t.localRotation = mark.localRotation; t.localScale = mark.localScale;
        }

        // Two opposite L-shaped corners of the recognition mark (corners 0 to 3 go round the cell).
        static Mesh Corners(int first, int second)
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            foreach (int corner in new[] { first, second })
            {
                float x = corner == 0 || corner == 3 ? -1 : 1, z = corner < 2 ? -1 : 1;
                Quad(vertices, triangles, x * (Reach - Arm), x * Reach, z * (Reach - Width), z * Reach);
                Quad(vertices, triangles, x * (Reach - Width), x * Reach, z * (Reach - Arm), z * (Reach - Width));
            }
            return Build("Open Cell Corners", vertices, triangles);
        }

        static Mesh Fill()
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            Quad(vertices, triangles, -Reach, Reach, -Reach, Reach);
            return Build("Landing Fill", vertices, triangles);
        }

        static Mesh Build(string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // Double-sided, like the recognition mark.
        static void Quad(List<Vector3> vertices, List<int> triangles, float x0, float x1, float z0, float z1)
        {
            int start = vertices.Count;
            vertices.Add(new Vector3(x0, 0, z0)); vertices.Add(new Vector3(x1, 0, z0));
            vertices.Add(new Vector3(x1, 0, z1)); vertices.Add(new Vector3(x0, 0, z1));
            foreach (int index in new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 }) triangles.Add(start + index);
        }
    }
}
