using UnityEngine;

namespace PhysicsReversi.Walk
{
    // A slow, slight drift of the fixed camera (2026-12-01), as if the shot were held by hand over the
    // desk: the picture breathes a little instead of standing frozen like a screenshot. Smooth noise moves
    // the camera a fraction of a unit and turns it a fraction of a degree around the pose it starts in.
    // Display only: the board, the stones and the input do not depend on it.
    [RequireComponent(typeof(Camera))]
    public sealed class CameraDrift : MonoBehaviour
    {
        [Tooltip("How far the camera wanders from where it was placed (world units).")]
        [Range(0, 2)] public float distance = .35f;
        [Tooltip("How far it turns (degrees).")]
        [Range(0, 2)] public float angle = .25f;
        [Tooltip("Seconds for one slow wander; larger is calmer.")]
        [Range(2, 30)] public float period = 9f;

        Vector3 basePosition;
        Quaternion baseRotation;
        float seed;

        void OnEnable()
        {
            basePosition = transform.localPosition; baseRotation = transform.localRotation;
            seed = Random.value * 100;
        }

        void OnDisable() { transform.localPosition = basePosition; transform.localRotation = baseRotation; }

        void LateUpdate()
        {
            float t = Time.unscaledTime / Mathf.Max(period, .1f) + seed;
            Vector3 offset = new Vector3(Noise(t, 0), Noise(t, 1) * .5f, Noise(t, 2)) * distance;
            Vector3 turn = new Vector3(Noise(t, 3), Noise(t, 4), Noise(t, 5) * .4f) * angle;
            transform.localPosition = basePosition + baseRotation * offset;
            transform.localRotation = baseRotation * Quaternion.Euler(turn);
        }

        // Smooth noise in -1..1, one independent line per channel.
        static float Noise(float t, int channel) => Mathf.PerlinNoise(t, channel * 7.31f) * 2 - 1;
    }
}
