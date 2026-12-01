using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Who plays (decided 2026-12-01): two people, one person (black) against the bot (white), or the
    // bot on both sides to watch.
    public enum PlayMode { TwoPlayers, VersusBot, BotDemo }

    // The mode chosen on the title. It outlives a restart, which loads the scene again, so the next
    // match is played the same way.
    public static class MatchMode
    {
        // Null until chosen; WalkBot then plays the mode set in its Inspector.
        public static PlayMode? Chosen;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Chosen = null;
    }
}
