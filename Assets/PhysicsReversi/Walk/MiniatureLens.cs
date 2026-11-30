using UnityEngine;

namespace PhysicsReversi.Walk
{
    // The miniature (tilt-shift) look's focus (2026-12-01). A tilt-shift lens lays its plane of focus
    // along the ground, so the sharp part of the picture is a band across the screen. Here that band is
    // the board's span on the ground, measured along the camera's flattened forward direction: what
    // stands on it stays sharp whatever its height (figures, held stones, the reserves and the things
    // beside them at the same distance), and MiniatureBlurFeature softens what lies nearer or farther,
    // which on screen is below and above the board. Worked out every frame, so it follows the camera.
    // Display only.
    [RequireComponent(typeof(Camera))]
    public sealed class MiniatureLens : MonoBehaviour
    {
        [Tooltip("The board; its 8 x 8 cells' span on the ground stays sharp.")]
        public WalkBoardRecognition board;
        [Tooltip("Extra ground kept sharp beyond the board's nearest and farthest edges (world units).")]
        public float margin = 1f;
        [Tooltip("How far past the sharp band (world units on the ground, toward the camera) the blur reaches full strength: the bottom of the screen.")]
        public float nearFalloff = 6f;
        [Tooltip("The same, away from the camera: the top of the screen.")]
        public float farFalloff = 8f;
        [Tooltip("How far below the table top (world units) the blur reaches full strength: the floor and rug under the table.")]
        public float belowFalloff = 3f;
        [Tooltip("The table top's height below the board origin (world units); the stones' lower faces rest here.")]
        public float tableOffset = .02f;
        [Range(0, 1)] public float strength = 1f;
        [Tooltip("Blur width, in pixels of the half-size copy between taps.")]
        [Range(.5f, 4)] public float spread = 2f;

        static readonly int Band = Shader.PropertyToID("_MiniatureBand");
        static readonly int Axis = Shader.PropertyToID("_MiniatureAxis");
        static readonly int Params = Shader.PropertyToID("_MiniatureParams");
        static readonly int Ground = Shader.PropertyToID("_MiniatureGround");
        static MiniatureLens active;
        Camera view;

        public static MiniatureLens ActiveFor(Camera camera) =>
            active != null && active.isActiveAndEnabled && active.view == camera ? active : null;

        void OnEnable() { view = GetComponent<Camera>(); active = this; }
        void OnDisable() { if (active == this) active = null; }

        void LateUpdate()
        {
            if (view == null) return;
            Vector3 flat = view.transform.forward; flat.y = 0;
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward; // looking straight down: any axis
            flat.Normalize();
            var origin = board != null && board.boardOrigin != null ? board.boardOrigin : null;
            Vector3 centre = origin != null ? origin.position : Vector3.zero;
            Vector3 right = origin != null ? origin.right : Vector3.right, forward = origin != null ? origin.forward : Vector3.forward;
            float half = (board != null ? board.cellWidth : 4f) * 4f;
            float near = float.MaxValue, far = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = centre + right * ((i & 1) == 0 ? -half : half) + forward * ((i & 2) == 0 ? -half : half);
                float along = corner.x * flat.x + corner.z * flat.z;
                near = Mathf.Min(near, along); far = Mathf.Max(far, along);
            }
            Shader.SetGlobalVector(Band, new Vector4(near - margin, far + margin, nearFalloff, farFalloff));
            Shader.SetGlobalVector(Axis, new Vector4(flat.x, flat.z, 0, 0));
            Shader.SetGlobalVector(Params, new Vector4(strength, spread, 0, 0));
            // The table edge sits a little below the top; a small allowance keeps its rim sharp.
            Shader.SetGlobalVector(Ground, new Vector4(centre.y - tableOffset - .3f, belowFalloff, 0, 0));
        }
    }
}
