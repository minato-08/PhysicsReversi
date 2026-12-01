using UnityEngine;

namespace PhysicsReversi.Walk
{
    // The miniature look's focus (2026-12-01). Three ways a point goes out of focus, the strongest wins,
    // and MiniatureBlurFeature blurs it over a wider disc the further out it is:
    //  1. Depth of field: the lens is focused at the board's centre; blur grows with |d - focus| / d past
    //     what the board's own corners need, so the room behind and anything close to the camera soften.
    //  2. Tilt-shift: the focus plane is laid along the table top, so a band across the screen stays sharp;
    //     on the ground, nearer and farther than the board soften (the bottom and top of the picture).
    //  3. Off that plane: below the table top (the floor) and high above it soften; up to the figures' heads
    //     and a carried stone stays sharp.
    // Worked out every frame from the camera and the board, so it follows the camera. Display only.
    [RequireComponent(typeof(Camera))]
    public sealed class MiniatureLens : MonoBehaviour
    {
        [Tooltip("The board; its 8 x 8 cells stay in focus.")]
        public WalkBoardRecognition board;
        [Header("1. Depth of field")]
        [Tooltip("Height above the board kept in focus too: the figures' heads and the stones they carry.")]
        public float heightKept = 4f;
        [Tooltip("Relative defocus |d - focus| / d past the board's corners over which the blur grows to full. Smaller is a shallower lens.")]
        public float lensFalloff = .12f;
        [Header("2. Tilt-shift band (on the ground, along the view)")]
        [Tooltip("Extra ground kept sharp beyond the board's nearest and farthest edges (world units).")]
        public float margin = 1f;
        [Tooltip("How far past the band, toward the camera (world units on the ground), the blur grows to full.")]
        public float nearFalloff = 7f;
        [Tooltip("The same, away from the camera.")]
        public float farFalloff = 7f;
        [Header("3. Off the table top")]
        [Tooltip("How far below the table top the blur grows to full: the floor (12 below) and what lies on it.")]
        public float belowFalloff = 5f;
        [Tooltip("How far above the table top below which things stay sharp.")]
        public float aboveKept = 4f;
        [Tooltip("How far above that the blur grows to full.")]
        public float aboveFalloff = 10f;
        [Tooltip("The table top's height below the board origin (world units); the stones' lower faces rest here.")]
        public float tableOffset = .02f;
        [Header("Blur")]
        [Range(0, 1)] public float strength = 1f;
        [Tooltip("Blur width. The same scale as the earlier cross-fade version (texels of its blurred copies between taps); the blur keeps its share of the picture at any screen size.")]
        [Range(.5f, 4)] public float spread = 2f;

        static readonly int Focus = Shader.PropertyToID("_MiniatureFocus");
        static readonly int Band = Shader.PropertyToID("_MiniatureBand");
        static readonly int Axis = Shader.PropertyToID("_MiniatureAxis");
        static readonly int Ground = Shader.PropertyToID("_MiniatureGround");
        static readonly int Params = Shader.PropertyToID("_MiniatureParams");
        static MiniatureLens active;
        Camera view;

        public static MiniatureLens ActiveFor(Camera camera) =>
            active != null && active.isActiveAndEnabled && active.view == camera ? active : null;

        void OnEnable() { view = GetComponent<Camera>(); active = this; }
        void OnDisable() { if (active == this) active = null; }

        void LateUpdate()
        {
            if (view == null) return;
            var origin = board != null && board.boardOrigin != null ? board.boardOrigin : null;
            Vector3 centre = origin != null ? origin.position : Vector3.zero;
            Vector3 right = origin != null ? origin.right : Vector3.right, forward = origin != null ? origin.forward : Vector3.forward;
            Vector3 up = origin != null ? origin.up : Vector3.up;
            float half = (board != null ? board.cellWidth : 4f) * 4f;
            Vector3 eye = view.transform.position, look = view.transform.forward;

            // 1. Focused on the board's centre; the corners (and above them) must stay in focus.
            float focus = Vector3.Dot(centre - eye, look), sharp = 0;
            Vector3 flat = look; flat.y = 0;
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward; // looking straight down: any axis
            flat.Normalize();
            float near = float.MaxValue, far = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = centre + right * ((i & 1) == 0 ? -half : half) + forward * ((i & 2) == 0 ? -half : half) + up * ((i & 4) == 0 ? 0 : heightKept);
                float depth = Mathf.Max(Vector3.Dot(corner - eye, look), .01f);
                sharp = Mathf.Max(sharp, Mathf.Abs(depth - focus) / depth);
                if ((i & 4) != 0) continue;
                // 2. The board's span on the ground along the flattened view.
                float along = corner.x * flat.x + corner.z * flat.z;
                near = Mathf.Min(near, along); far = Mathf.Max(far, along);
            }
            Shader.SetGlobalVector(Focus, new Vector4(focus, sharp + .01f, lensFalloff, 0));
            Shader.SetGlobalVector(Band, new Vector4(near - margin, far + margin, nearFalloff, farFalloff));
            Shader.SetGlobalVector(Axis, new Vector4(flat.x, flat.z, 0, 0));
            // 3. The table top's height, and how far off it stays sharp.
            Shader.SetGlobalVector(Ground, new Vector4(centre.y - tableOffset, belowFalloff, aboveKept, aboveFalloff));
            Shader.SetGlobalVector(Params, new Vector4(strength, spread, 0, 0));
        }
    }
}
