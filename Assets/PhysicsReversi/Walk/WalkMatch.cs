using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PhysicsReversi.Walk
{
    // One match: a countdown, a timed round, then the result. Players can move only while the
    // round runs. The winner is decided by the stones recognized on the board once it has settled.
    public sealed class WalkMatch : MonoBehaviour
    {
        // Choose: after the title, how to play (UI.md, proposal C of 2026-12-01). Only with a bot in the scene.
        public enum Phase { Title, Choose, Countdown, Playing, Settling, Finished }

        [Tooltip("Open on a title that waits for a button, before the first countdown. Play again skips it.")]
        public bool showTitle;
        // Set once the title has been passed; a restart (the scene loaded again) goes straight to the countdown.
        static bool titlePassed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTitle() { titlePassed = false; lastChoice = 0; }
        // The modes in the order the cards stand, left to right, and the one picked last time.
        public static readonly PlayMode[] Modes = { PlayMode.TwoPlayers, PlayMode.VersusBot, PlayMode.BotDemo };
        static int lastChoice;
        [Tooltip("The bot. With one, the title is followed by choosing how to play; without, there is no choice.")]
        public WalkBot bot;
        [Tooltip("Two CPs: once the stones are stacked, the next match starts by itself after this long.")]
        [Min(0)] public float demoRestartSeconds = 3;

        public WalkBoardRecognition recognition;
        [Tooltip("Turned off outside the round, so nobody can move or grab.")]
        public LocalWalkInput input;
        [Min(1)] public float matchSeconds = 180;
        [Min(0)] public float countdownSeconds = 3;
        [Tooltip("After time is up, the count waits until no stone on the board moves, for at least this long.")]
        [Min(0)] public float settleSeconds = 1.5f;
        [Tooltip("A stone on the board slower than this (units per second) counts as settled.")]
        [Min(0)] public float settledSpeed = .05f;
        [Tooltip("The count is taken after this long even if a stone is still moving.")]
        [Min(0)] public float maxSettleSeconds = 4;
        [Tooltip("The result stays this long before a button can start the next match.")]
        [Min(0)] public float restartLockSeconds = 1;
        [Tooltip("When set, the next match can be started only once the counted stones have been stacked.")]
        public ResultStacker stacker;
        public Text timerText;
        public Text bannerText;
        public Text hintText;
        public string restartHint = "Press F / H / A to play again";

        public Phase Current { get; private set; }
        public float Remaining => Current == Phase.Countdown || Current == Phase.Title ? matchSeconds
            : Current == Phase.Playing ? Mathf.Max(0, matchSeconds - phaseTime) : 0;
        // Seconds since the current phase began; the HUD times its countdown and result from it.
        public float PhaseTime => phaseTime;
        public int BlackCount { get; private set; }
        public int WhiteCount { get; private set; }
        // The card picked on the choosing screen (an index into Modes).
        public int ChoiceIndex { get; private set; }
        // Two CPs playing on their own: any button goes back to the title, and matches follow one another.
        public bool IsDemo => bot != null && bot.isActiveAndEnabled && bot.Mode == PlayMode.BotDemo;
        float phaseTime;
        readonly Dictionary<int, int> padSides = new Dictionary<int, int>();

        void Start()
        {
            if (bot == null) bot = FindAnyObjectByType<WalkBot>();
            ChoiceIndex = lastChoice;
            Enter(showTitle && !titlePassed ? Phase.Title : FirstPhase);
        }
        Phase FirstPhase => countdownSeconds > 0 ? Phase.Countdown : Phase.Playing;

        void Update()
        {
            phaseTime += Time.deltaTime;
            // From a match, Esc or a pad's Start goes back to the title; watching two CPs, any button does.
            if (Current != Phase.Title && Current != Phase.Choose && (TitlePressed() || (IsDemo && ActionPressed()))) { ToTitle(); return; }
            switch (Current)
            {
                case Phase.Title:
                    if (StartPressed()) { titlePassed = true; Enter(bot != null ? Phase.Choose : FirstPhase); }
                    break;
                case Phase.Choose:
                    int step = ChoiceStep();
                    if (step != 0) lastChoice = ChoiceIndex = Mathf.Clamp(ChoiceIndex + step, 0, Modes.Length - 1);
                    if (BackPressed()) { titlePassed = false; Enter(Phase.Title); }
                    else if (StartPressed()) { MatchMode.Chosen = Modes[ChoiceIndex]; Enter(FirstPhase); }
                    break;
                case Phase.Countdown:
                    SetText(bannerText, Mathf.CeilToInt(countdownSeconds - phaseTime).ToString());
                    if (phaseTime >= countdownSeconds) Enter(Phase.Playing);
                    break;
                case Phase.Playing:
                    if (phaseTime < .8f) SetText(bannerText, "GO!");
                    else SetText(bannerText, "");
                    if (phaseTime >= matchSeconds) Enter(Phase.Settling);
                    break;
                case Phase.Settling:
                    if ((phaseTime >= settleSeconds && !AnyMoving()) || phaseTime >= maxSettleSeconds) Enter(Phase.Finished);
                    break;
                case Phase.Finished:
                    if (IsDemo)
                    {
                        if (stacker == null || stacker.Done) { demoWait += Time.deltaTime; if (demoWait >= Mathf.Max(restartLockSeconds, demoRestartSeconds)) Restart(); }
                    }
                    else if (phaseTime >= restartLockSeconds && (stacker == null || stacker.Done))
                    {
                        SetText(hintText, restartHint);
                        // Reloading rebuilds the board, the reserves and both players as authored.
                        // The scene must be in the build list (the setup menu adds it).
                        if (RestartPressed()) Restart();
                    }
                    break;
            }
            ShowTimer();
        }

        float demoWait;
        void Enter(Phase next)
        {
            Current = next; phaseTime = 0; demoWait = 0;
            if (input != null) input.enabled = next == Phase.Playing;
            SetText(hintText, "");
            if (next == Phase.Settling) { SetText(bannerText, "TIME UP"); DropHeldStones(); }
            if (next == Phase.Finished) ShowResult();
        }

        void ShowResult()
        {
            var snapshot = recognition != null && recognition.HasSnapshot ? recognition.Snapshot : null;
            BlackCount = snapshot != null ? snapshot.Count(1) : 0;
            WhiteCount = snapshot != null ? snapshot.Count(2) : 0;
            string winner = BlackCount > WhiteCount ? "BLACK WINS" : WhiteCount > BlackCount ? "WHITE WINS" : "DRAW";
            SetText(bannerText, winner + "\n" + BlackCount + " - " + WhiteCount);
        }

        void ShowTimer()
        {
            int seconds = Mathf.CeilToInt(Remaining);
            SetText(timerText, (seconds / 60) + ":" + (seconds % 60).ToString("00"));
        }

        // A stone still sliding may yet stop in a line and capture, so the count waits for it.
        bool AnyMoving()
        {
            if (recognition == null || recognition.stones == null) return false;
            float limit = settledSpeed * settledSpeed;
            foreach (var stone in recognition.stones)
            {
                if (stone == null) continue;
                if (stone.IsFlipping) return true;
                var body = stone.Body;
                if (stone.status != StoneStatus.OnBoard || body == null || body.isKinematic || body.IsSleeping()) continue;
                if (body.linearVelocity.sqrMagnitude > limit || body.angularVelocity.sqrMagnitude > limit) return true;
            }
            return false;
        }

        // Stones in hand at time-up are put down in front of their holders (decided 2026-11-25),
        // then counted with the rest once the board settles. Input is already off, so they fall straight.
        void DropHeldStones()
        {
            if (input == null || input.authority == null || input.players == null) return;
            foreach (var player in input.players) input.authority.ForceDrop(player);
        }

        void Restart()
        {
            int index = SceneManager.GetActiveScene().buildIndex;
            if (index < 0) { Debug.LogError("Add this scene to the build list (Physics Reversi/Walk/Add Match Flow (Flat)) to restart."); return; }
            SceneManager.LoadScene(index);
        }

        // Back to the title, choosing afresh: the scene is loaded again with nothing chosen.
        void ToTitle()
        {
            titlePassed = false; MatchMode.Chosen = null;
            Restart();
        }

        // If the match is switched off mid-round, players get their controls back.
        void OnDisable()
        {
            if (input != null) input.enabled = true;
        }

        // Play again: F, H, Enter, Space or a pad's A. A pad's Start goes to the title instead.
        static bool RestartPressed() => ActionPressed();
        static bool ActionPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.fKey.wasPressedThisFrame || keyboard.hKey.wasPressedThisFrame
                || keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all) if (pad.buttonSouth.wasPressedThisFrame) return true;
            return false;
        }
        // On the title and the choosing screen, a pad's Start goes on as well.
        static bool StartPressed()
        {
            if (ActionPressed()) return true;
            foreach (var pad in Gamepad.all) if (pad.startButton.wasPressedThisFrame) return true;
            return false;
        }
        // From a match back to the title: Esc, or a pad's Start.
        static bool TitlePressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all) if (pad.startButton.wasPressedThisFrame) return true;
            return false;
        }
        // From the choosing screen back to the title: Esc, or a pad's B.
        static bool BackPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all) if (pad.buttonEast.wasPressedThisFrame) return true;
            return false;
        }
        // Left or right on the choosing screen, from either player: A / D, J / L, the arrow keys, or
        // any pad's stick or d-pad (a pad counts once each time it is pushed over).
        int ChoiceStep()
        {
            int step = 0;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) step--;
                if (keyboard.dKey.wasPressedThisFrame || keyboard.lKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) step++;
            }
            foreach (var pad in Gamepad.all)
            {
                float x = pad.leftStick.ReadValue().x + pad.dpad.ReadValue().x;
                int side = x > .5f ? 1 : x < -.5f ? -1 : 0;
                padSides.TryGetValue(pad.deviceId, out int was);
                if (side != 0 && side != was) step += side;
                padSides[pad.deviceId] = side;
            }
            return System.Math.Sign(step);
        }

        static void SetText(Text target, string value)
        {
            if (target != null && target.text != value) target.text = value;
        }
    }
}
