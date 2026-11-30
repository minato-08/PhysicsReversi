using System.Collections.Generic;
using UnityEngine;

namespace PhysicsReversi.Walk
{
    public sealed class WalkBoardRecognition : MonoBehaviour
    {
        public Transform boardOrigin;
        public float cellWidth = 4;
        public RecognitionCell[] cells;
        public CarryStone[] stones;
        [Header("Continuous recognition")]
        [Range(.02f, .2f)] public float updateInterval = .05f;
        [Range(.25f, 1)] public float minimumOverlap = .5f;
        [Range(.001f, .1f)] public float boundaryTolerance = .03f;
        [Range(0, .5f)] public float edgeFaceTolerance = .1f;
        [Header("Confirmed stones")]
        [Tooltip("A stone recognized in the same cell for this long becomes confirmed.")]
        [Min(0)] public float confirmSeconds = 1.5f;
        [Tooltip("A confirmed stone out of its cell for this long comes loose again. Shorter dropouts are ignored.")]
        [Min(0)] public float loosenSeconds = .5f;
        [Tooltip("A confirmed stone at the center of its cell weighs this many times as much, and so is harder to shove. 1 turns the hold off.")]
        [Min(1)] public float holdMultiplier = 1;
        [Tooltip("Within this distance of the cell's center, in cells, a confirmed stone is held fully.")]
        [Range(0, .5f)] public float fullHoldDistance = .1f;
        [Tooltip("At this distance from the cell's center, in cells, a confirmed stone is not held at all. The middle of an edge is at .5.")]
        [Range(0, .75f)] public float zeroHoldDistance = .45f;
        [Tooltip("Trial (2026-11-27): a stone slides to the middle of its cell the moment it is confirmed (SPEC.md 試遊で出た課題 2).")]
        public bool snapToCenter;
        [Tooltip("How long the slide to the middle takes.")]
        [Min(.05f)] public float snapSeconds = .25f;
        [Tooltip("Trial (2026-11-27): every confirmed stone is held at the full Hold Multiplier, however far from the middle it lies. Meant to go with Snap To Center, which puts them all in the middle anyway.")]
        public bool uniformHold;
        [Tooltip("Trial (2026-11-28): only a stone near the middle of its cell is confirmed (Centered Distance).")]
        public bool requireCentered;
        [Tooltip("With Require Centered: how far from the middle of its cell, in cells, a stone may lie and still be confirmed. The middle of an edge is at .5.")]
        [Range(0, .5f)] public float centeredDistance = .2f;
        [Tooltip("Trial (2026-11-28): only a stone put down or thrown by hand is confirmed, not one pushed into its cell. Capturing ends are still confirmed on the spot.")]
        public bool handPlacedOnly;
        [Tooltip("Trial (2026-11-30): only a stone in a cell next to a rival's recognized stone, diagonals included, is confirmed. While a player holds a stone, the empty cells where it could be confirmed show their corner marks in that player's hint color.")]
        public bool requireRivalNeighbor;
        [Tooltip("With Require Rival Neighbor: the corner marks of the cells open to black, to white, and to both while both hold a stone.")]
        public Color blackHint = new Color(.12f, .12f, .14f, 1), whiteHint = Color.white, bothHint = new Color(.6f, .6f, .62f, 1);
        [Tooltip("Color of the corner marks around a confirmed stone. Other recognized cells keep the mark material's own color.")]
        public Color confirmedMark = new Color(.82f, .95f, .9f, 1);
        [Header("Current board")]
        [SerializeField] string recognitionState = "Starting";
        [SerializeField] int blackRecognized;
        [SerializeField] int whiteRecognized;
        [SerializeField] int confirmedStones;
        public string RecognitionState => recognitionState;
        public BoardRules.Snapshot Snapshot { get; private set; } = new BoardRules.Snapshot();
        public bool HasSnapshot { get; private set; }
        public event System.Action<BoardRules.Snapshot> SnapshotUpdated;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock confirmedLook;
        float elapsed;
        MeshFilter[] filters;
        Vector3[][] meshVertices;

        void Start()
        {
            if (boardOrigin == null || cellWidth <= 0 || cells == null || cells.Length != 64 || stones == null)
            { Debug.LogError("Recognition references missing: run Add Recognition Rings in edit mode.", this); enabled = false; return; }
            filters = new MeshFilter[stones.Length]; meshVertices = new Vector3[stones.Length][];
            for (int i = 0; i < stones.Length; i++)
            {
                if (stones[i] == null) continue;
                filters[i] = stones[i].GetComponentInChildren<MeshFilter>();
                if (filters[i] != null && filters[i].sharedMesh != null)
                {
                    // The two-sided mesh repeats vertices for material seams and hard normals.
                    // Deduplicate once, rather than sorting all duplicates every live sample.
                    var unique = new HashSet<Vector3>(filters[i].sharedMesh.vertices);
                    meshVertices[i] = new Vector3[unique.Count]; unique.CopyTo(meshVertices[i]);
                }
            }
        }
        void FixedUpdate()
        {
            elapsed += Time.fixedDeltaTime;
            float interval = Mathf.Max(.02f, updateInterval);
            if (elapsed < interval) return;
            elapsed -= interval;
            Recognize();
            Confirm(interval);
            HasSnapshot = true;
            recognitionState = "Live";
            SnapshotUpdated?.Invoke(Snapshot);
        }
        void Recognize()
        {
            var candidates = new List<BoardRules.Candidate>();
            for (int i = 0; i < stones.Length; i++)
            {
                var stone = stones[i]; if (stone == null) continue;
                if (!stone.isActiveAndEnabled || stone.status != StoneStatus.OnBoard)
                { stone.SetRecognition("Excluded: reserve, held or removed"); continue; }
                stone.ReadUpperFace(boardOrigin.up, edgeFaceTolerance);
                if (stone.ownerId == 0)
                { stone.SetRecognition("Unrecognized: standing on edge"); continue; }
                if (!stone.TouchingBoard)
                { stone.SetRecognition("Unrecognized: airborne, stacked or outside"); continue; }
                if (meshVertices[i] == null)
                { stone.SetRecognition("Unrecognized: missing readable mesh"); continue; }
                var points = new List<BoardRules.Point>(meshVertices[i].Length);
                foreach (var vertex in meshVertices[i])
                {
                    Vector3 local = boardOrigin.InverseTransformPoint(filters[i].transform.TransformPoint(vertex)) / cellWidth;
                    points.Add(new BoardRules.Point(local.x, local.z));
                }
                candidates.Add(new BoardRules.Candidate { Id = i, Owner = stone.ownerId, Polygon = BoardRules.Hull(points) });
            }
            Snapshot = BoardRules.Recognize(candidates, minimumOverlap, boundaryTolerance);
            foreach (var c in candidates)
            {
                int cell = System.Array.IndexOf(Snapshot.Ids, c.Id);
                stones[c.Id].SetRecognition(cell >= 0
                    ? "Live cell " + cell % 8 + "," + cell / 8 + " / " + c.Ratio.ToString("P0")
                    : "Unrecognized: boundary / overlap / competition");
            }
            foreach (var cell in cells)
                if (cell != null && cell.marker != null) cell.marker.enabled = Snapshot.Ids[cell.cellIndex] >= 0;
            blackRecognized = Snapshot.Count(1); whiteRecognized = Snapshot.Count(2);
        }
        // Every stone is ticked, not only the recognized ones: time out of a cell counts too.
        void Confirm(float deltaSeconds)
        {
            confirmedStones = 0;
            if (wasConfirmed == null || wasConfirmed.Length != stones.Length) wasConfirmed = new bool[stones.Length];
            for (int i = 0; i < stones.Length; i++)
            {
                var stone = stones[i]; if (stone == null) continue;
                int recognized = System.Array.IndexOf(Snapshot.Ids, i);
                bool centered = true;
                if (requireCentered && recognized >= 0)
                {
                    Vector3 at = boardOrigin.InverseTransformPoint(stone.transform.position) / cellWidth;
                    centered = StoneHold.CenterDistance(at.x, at.z, recognized) <= centeredDistance;
                }
                bool besideRival = !requireRivalNeighbor || recognized < 0 || RivalNeighbor.Has(Snapshot.Owners, recognized, stone.ownerId);
                stone.TickConfirmation(recognized, deltaSeconds, confirmSeconds, loosenSeconds, centered, handPlacedOnly, besideRival);
                if (stone.Confirmed) confirmedStones++;
                // Confirmed since the last sample, by time or by a capture: slide it into the middle.
                if (snapToCenter && stone.Confirmed && !wasConfirmed[i]) stone.SnapTo(CellCenter(stone.ConfirmedCell, stone.transform.position), snapSeconds);
                wasConfirmed[i] = stone.Confirmed;
                // The better a confirmed stone is centered in its cell, the more firmly it is held.
                float hold = 0;
                if (stone.Confirmed && holdMultiplier > 1 && uniformHold) hold = 1;
                else if (stone.Confirmed && holdMultiplier > 1)
                {
                    Vector3 local = boardOrigin.InverseTransformPoint(stone.transform.position) / cellWidth;
                    hold = (float)StoneHold.Strength(StoneHold.CenterDistance(local.x, local.z, stone.ConfirmedCell), fullHoldDistance, zeroHoldDistance);
                }
                stone.SetHold(hold, holdMultiplier);
            }
            // The marks of a cell deepen once its stone is confirmed there.
            if (confirmedLook == null) confirmedLook = new MaterialPropertyBlock();
            confirmedLook.SetColor(BaseColor, confirmedMark);
            // While a player holds a stone, the empty cells where it could be confirmed show their marks
            // in that player's color.
            bool blackHolds = false, whiteHolds = false;
            if (requireRivalNeighbor)
            {
                if (players == null) players = FindObjectsByType<WalkPlayer>();
                foreach (var player in players)
                {
                    if (player == null || player.HeldStone == null) continue;
                    if (player.playerId == 1) blackHolds = true; else if (player.playerId == 2) whiteHolds = true;
                }
                if (hintLooks == null) hintLooks = new[] { new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock() };
                hintLooks[0].SetColor(BaseColor, blackHint); hintLooks[1].SetColor(BaseColor, whiteHint); hintLooks[2].SetColor(BaseColor, bothHint);
            }
            foreach (var cell in cells)
            {
                if (cell == null || cell.marker == null) continue;
                int id = Snapshot.Ids[cell.cellIndex];
                if (id < 0)
                {
                    bool forBlack = blackHolds && RivalNeighbor.Has(Snapshot.Owners, cell.cellIndex, 1);
                    bool forWhite = whiteHolds && RivalNeighbor.Has(Snapshot.Owners, cell.cellIndex, 2);
                    cell.marker.enabled = forBlack || forWhite;
                    cell.marker.SetPropertyBlock(forBlack && forWhite ? hintLooks[2] : forBlack ? hintLooks[0] : forWhite ? hintLooks[1] : null);
                    continue;
                }
                cell.marker.SetPropertyBlock(stones[id].ConfirmedCell == cell.cellIndex ? confirmedLook : null);
            }
        }
        bool[] wasConfirmed;
        WalkPlayer[] players;
        MaterialPropertyBlock[] hintLooks;

        // The middle of a cell in the world, at the height of the given point.
        Vector3 CellCenter(int cell, Vector3 at)
        {
            var local = new Vector3((cell % 8 - 3.5f) * cellWidth, 0, (cell / 8 - 3.5f) * cellWidth);
            var world = boardOrigin.TransformPoint(local); world.y = at.y;
            return world;
        }

        void OnDisable()
        {
            if (cells == null) return;
            foreach (var cell in cells) if (cell != null && cell.marker != null) cell.marker.enabled = false;
        }
    }
}
