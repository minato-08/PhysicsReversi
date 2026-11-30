using UnityEngine;

namespace PhysicsReversi.Walk
{
    // The miniature look's focus (2026-12-01). Keeps the board's band of depth sharp and lets
    // MiniatureBlurFeature blur what is nearer or farther. The band is worked out every frame from
    // the camera and the board, so moving the camera keeps the board in focus. Display only.
    [RequireComponent(typeof(Camera))]
    public sealed class MiniatureLens : MonoBehaviour
    {
        [Tooltip("The board; its 8 x 8 cells (and the reserves beside it, at the same depth) stay sharp.")]
        public WalkBoardRecognition board;
        [Tooltip("Height above the board kept sharp too: the figures' heads and the stones they carry.")]
        public float heightKept = 4f;
        [Tooltip("Extra depth kept sharp beyond the board's nearest and farthest corners (world units).")]
        public float margin = 1f;
        [Tooltip("How far past the sharp band (world units, along the view) the blur reaches full strength, nearer side.")]
        public float nearFalloff = 10f;
        [Tooltip("The same, farther side.")]
        public float farFalloff = 12f;
        [Tooltip("How far below the table top (world units) the blur reaches full strength: the floor and rug under the table.")]
        public float belowFalloff = 3f;
        [Tooltip("The table top's height below the board origin (world units); the stones' lower faces rest here.")]
        public float tableOffset = .02f;
        [Tooltip("The play mat. What lies outside it (seen from above) goes soft, more the farther out: the desk and the things on it.")]
        public Collider playArea;
        [Tooltip("How far outside the play mat (world units) the blur reaches full strength. 0 turns it off.")]
        public float outsideFalloff = 6f;
        [Range(0, 1)] public float strength = 1f;
        [Tooltip("Blur width, in pixels of the half-size copy between taps.")]
        [Range(.5f, 4)] public float spread = 2f;

        static readonly int Band = Shader.PropertyToID("_MiniatureBand");
        static readonly int Params = Shader.PropertyToID("_MiniatureParams");
        static readonly int Ground = Shader.PropertyToID("_MiniatureGround");
        static readonly int Area = Shader.PropertyToID("_MiniatureArea");
        static readonly int AreaParams = Shader.PropertyToID("_MiniatureAreaParams");
        static MiniatureLens active;
        Camera view;

        public static MiniatureLens ActiveFor(Camera camera) =>
            active != null && active.isActiveAndEnabled && active.view == camera ? active : null;

        void OnEnable() { view = GetComponent<Camera>(); active = this; }
        void OnDisable() { if (active == this) active = null; }

        void LateUpdate()
        {
            if (view == null) return;
            float near = float.MaxValue, far = float.MinValue;
            var origin = board != null && board.boardOrigin != null ? board.boardOrigin : null;
            Vector3 centre = origin != null ? origin.position : Vector3.zero;
            Vector3 right = origin != null ? origin.right : Vector3.right, forward = origin != null ? origin.forward : Vector3.forward;
            Vector3 up = origin != null ? origin.up : Vector3.up;
            float half = (board != null ? board.cellWidth : 4f) * 4f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = centre + right * ((i & 1) == 0 ? -half : half) + forward * ((i & 2) == 0 ? -half : half) + up * ((i & 4) == 0 ? 0 : heightKept);
                float depth = Vector3.Dot(corner - view.transform.position, view.transform.forward);
                near = Mathf.Min(near, depth); far = Mathf.Max(far, depth);
            }
            Shader.SetGlobalVector(Band, new Vector4(near - margin, far + margin, nearFalloff, farFalloff));
            Shader.SetGlobalVector(Params, new Vector4(strength, spread, 0, 0));
            // The table edge sits a little below the top; a small allowance keeps its rim sharp.
            Shader.SetGlobalVector(Ground, new Vector4(centre.y - tableOffset - .3f, belowFalloff, 0, 0));
            if (playArea != null)
            {
                var area = playArea.bounds;
                Shader.SetGlobalVector(Area, new Vector4(area.min.x, area.min.z, area.max.x, area.max.z));
            }
            Shader.SetGlobalVector(AreaParams, new Vector4(playArea != null ? outsideFalloff : 0, 0, 0, 0));
        }
    }
}
