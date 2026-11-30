using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Caps the game at 60 frames per second (2026-12-01). Without it, vSyncCount 0 and the default
    // target of -1 run as fast as the machine allows (in the browser: at the display's refresh rate,
    // 120 or 144 on fast monitors). WalkPlayer and the figures move in Update and were tuned at 60,
    // so a fixed rate also keeps walking, pushing and carrying the same on every machine.
    // Not placed in any scene: it runs once when Play or the player starts, like GameAudio.
    public static class FrameRateCap
    {
        public const int FramesPerSecond = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            // targetFrameRate is ignored while vSyncCount is above 0, on desktop and on the Web.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FramesPerSecond;
        }
    }
}
