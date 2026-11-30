using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Trial (2026-11-30), the toon scene's only shadows: contact shadows worked out on the screen
    // (ScreenContactShadow.shader). Put on the game camera; it draws one quad over the whole
    // screen with the material, after the opaque things and before the transparent ones.
    // Looks only: it reads the depth the camera has drawn and changes nothing else.
    [RequireComponent(typeof(Camera))]
    public sealed class ScreenContactShadows : MonoBehaviour
    {
        public Material material;
        MeshRenderer quad;

        void OnEnable()
        {
            if (material == null) return;
            if (quad == null)
            {
                var obj = new GameObject("Screen Contact Shadows", typeof(MeshFilter), typeof(MeshRenderer));
                obj.hideFlags = HideFlags.DontSave;
                obj.transform.SetParent(transform, false);
                // In front of the camera so it is never culled; the shader stretches it over the screen.
                obj.transform.localPosition = Vector3.forward * (GetComponent<Camera>().nearClipPlane + .1f);
                obj.GetComponent<MeshFilter>().sharedMesh = Quad();
                quad = obj.GetComponent<MeshRenderer>();
                quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; quad.receiveShadows = false;
            }
            quad.sharedMaterial = material;
            quad.gameObject.SetActive(true);
        }

        void OnDisable() { if (quad != null) quad.gameObject.SetActive(false); }
        void OnDestroy() { if (quad != null) Destroy(quad.gameObject); }

        static Mesh Quad()
        {
            var mesh = new Mesh { name = "Screen quad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            // Large, so the camera never culls it however it looks.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000);
            return mesh;
        }
    }
}
