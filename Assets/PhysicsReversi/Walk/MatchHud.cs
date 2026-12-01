using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PhysicsReversi.Walk
{
    // The match HUD (UI.md, chosen 2026-11-27 as proposal B): a tug-of-war bar of black and white
    // stones at the top with the timer hanging under its middle, the controls in the bottom corners,
    // and the countdown, time-up and result over the board. The parts are built by the setup menu
    // (Build Match HUD); this only moves them. It reads the match and the board, and never changes them.
    public sealed class MatchHud : MonoBehaviour
    {
        public WalkMatch match;
        public WalkBoardRecognition recognition;
        [Tooltip("The players, for the name pins over their heads during the countdown.")]
        public LocalWalkInput input;
        public Camera view;

        [Header("Title")]
        [Tooltip("The game's name, shown with the countdown's pins and rule while the match waits on its title.")]
        public GameObject title;
        [Tooltip("Press ... to start: blinks.")]
        public CanvasGroup titleHint;
        public float hintBlinksPerSecond = .9f;
        [Range(0, 1)] public float hintDimmest = .25f;
        [Tooltip("Blurs the scene behind the title (its weight goes 1 on the title, 0 after).")]
        public Volume titleBlur;
        [Tooltip("Seconds for the blur to clear once the countdown starts.")]
        public float blurClearSeconds = .12f;
        [Tooltip("The match's own UI (the controls): drawn by the camera while the title blur is on, so it goes soft with the scene; over the screen otherwise.")]
        public Canvas behindBlur;
        [Tooltip("Hidden on the title: the score bar with the timer.")]
        public GameObject scoreBar;

        [Header("Choosing how to play (UI.md, proposal C of 2026-12-01)")]
        [Tooltip("The screen after the title, over the same blur.")]
        public GameObject choose;
        [Tooltip("One per mode, in the order of WalkMatch.Modes.")]
        public ChoiceCard[] choiceCards;
        [Tooltip("The yellow ring round the picked card breathes: swells by this much and back.")]
        public float ringSwell = .035f;
        public float ringBreathsPerSecond = .55f;
        [System.Serializable]
        public sealed class ChoiceCard
        {
            public RectTransform ring;
            // The edge and the face inside it. An unpicked card is plum and see-through as a whole:
            // its edge fades with it and its face is clear, or the edge would show solid behind the face.
            public Image frame, face;
            [Tooltip("Turn plum on the picked card, milk on the others.")]
            public TMP_Text[] texts;
        }

        [Header("CP (computer players)")]
        [Tooltip("Who the bot plays. Empty: found at start.")]
        public WalkBot bot;
        [Tooltip("The text and face of each pin's label: a CP's pin reads CP (CP1, CP2 with two) in ink and milk, and stays up during play.")]
        public TMP_Text[] pinNames;
        public Image[] pinFaces;
        [Tooltip("Each player's controls in their corner, and the plate that stands there instead when a CP plays them.")]
        public GameObject[] controls;
        public GameObject[] cpPlates;
        public TMP_Text[] cpPlateTexts;
        [Tooltip("Esc / Start: back to the title, small at the bottom during a match.")]
        public GameObject toTitleHint;
        [Tooltip("Watching two CPs: Press F H or A to play, blinking at the bottom.")]
        public CanvasGroup demoHint;

        [Header("Score bar")]
        [Tooltip("The black part of the bar. Its right edge is set to black's share of the stones.")]
        public RectTransform barFill;
        public TMP_Text blackCount, whiteCount;
        [Tooltip("Copied for each \"+n\" that floats up on the outer side of a count when it grows.")]
        public TMP_Text deltaTemplate;
        [Tooltip("How quickly the bar slides to a new share (seconds to settle, roughly).")]
        public float barSmoothing = .12f;

        [Header("Timer")]
        public RectTransform timer;
        public Image timerBack;
        public TMP_Text timerText;
        [Tooltip("In the last this many seconds the timer turns yellow, grows and beats each second.")]
        public float lastSeconds = 10;
        public float lastScale = 1.2f;

        [Header("Countdown")]
        public GameObject countdown;
        public TMP_Text countdownNumber;
        [Tooltip("Shown only before GO: the name pins and the one-line rule.")]
        public GameObject countdownIntro;
        [Tooltip("Holds the pins; on the canvas behind the title's blur.")]
        public GameObject pinGroup;
        [Tooltip("One per player, in the order of Local Walk Input's players.")]
        public RectTransform[] pins;
        [Tooltip("The size of 3, 2, 1 against GO! (which is drawn at full size). Kept modest: GO! is the moment.")]
        public float countdownScale = .72f;
        [Tooltip("How much 3, 2, 1 swell as each appears.")]
        public float countdownPop = .12f;
        [Tooltip("How far above a player's feet its pin points (world units).")]
        public float pinHeight = 3.4f;
        [Header("GO!")]
        [Tooltip("GO! stays this long after the countdown, from its entrance to its exit.")]
        public float goSeconds = 1.1f;
        [Tooltip("The entrance: it swells from small to Go Size in this long.")]
        public float goIn = .16f;
        [Tooltip("The size it swells to, then holds while growing very slowly by Go Drift.")]
        public float goSize = 1.15f;
        public float goDrift = .07f;
        [Tooltip("The exit at the end: a little swell (the anticipation) by Go Swell, then a quick shrink to nothing, in this long all told.")]
        public float goOut = .24f;
        public float goSwell = .1f;

        [Header("Time up and result")]
        public GameObject timeUp;
        public GameObject result;
        public TMP_Text resultTitle, resultBlack, resultWhite;
        public GameObject restartHint;
        [Tooltip("The result as floating text over the board, used when there is no stacker.")]
        public GameObject floatingResult;

        [Header("Result on the stacks")]
        [Tooltip("Stacks the counted stones; the counts and WIN! then ride on the stacks.")]
        public ResultStacker stacker;
        public RectTransform stackLabelBlack, stackLabelWhite;
        public TMP_Text stackCountBlack, stackCountWhite;
        public TMP_Text winBlack, winWhite;
        [Tooltip("How far above a stack's top its count floats (world units).")]
        public float labelLift = .8f;

        int shownBlack = -1, shownWhite = -1;
        float barShare = .5f, barVelocity;
        string lastCountdown;
        WalkMatch.Phase lastPhase = (WalkMatch.Phase)(-1);
        readonly Dictionary<RectTransform, (float start, float rest, float amount)> pops = new Dictionary<RectTransform, (float, float, float)>();
        readonly List<(TMP_Text text, float born, Vector2 from)> deltas = new List<(TMP_Text, float, Vector2)>();
        const float PopSeconds = .38f, DeltaSeconds = .9f;

        // The pins' own look, as built, for a person's pin.
        string[] pinWords; Color[] pinFills, pinInks;

        void Start()
        {
            if (deltaTemplate != null) deltaTemplate.gameObject.SetActive(false);
            if (view == null) view = Camera.main;
            if (bot == null) bot = FindAnyObjectByType<WalkBot>();
            if (pinNames != null && pinFaces != null)
            {
                int n = Mathf.Min(pinNames.Length, pinFaces.Length);
                pinWords = new string[n]; pinFills = new Color[n]; pinInks = new Color[n];
                for (int i = 0; i < n; i++)
                {
                    if (pinNames[i] != null) { pinWords[i] = pinNames[i].text; pinInks[i] = pinNames[i].color; }
                    if (pinFaces[i] != null) pinFills[i] = pinFaces[i].color;
                }
            }
        }

        // Whether the bot plays players[index] in this match (not on the title or the choosing screen,
        // where nothing is chosen yet).
        bool IsCp(int index, WalkMatch.Phase phase)
            => bot != null && bot.isActiveAndEnabled && phase != WalkMatch.Phase.Title && phase != WalkMatch.Phase.Choose && bot.Drives(index);
        string CpName(int index) => bot != null && bot.Mode == PlayMode.BotDemo ? "CP" + (index + 1) : "CP";

        void LateUpdate()
        {
            if (match == null) return;
            var phase = match.Current;
            bool entered = phase != lastPhase; lastPhase = phase;

            UpdateTitle(phase);
            UpdateChoose(phase);
            UpdateCp(phase);
            UpdateCounts();
            UpdateTimer(phase);
            UpdateCountdown(phase);
            SetActive(timeUp, phase == WalkMatch.Phase.Settling);
            SetActive(result, phase == WalkMatch.Phase.Finished);
            if (phase == WalkMatch.Phase.Finished) UpdateResult(entered);
            Animate();
        }

        void UpdateTitle(WalkMatch.Phase phase)
        {
            bool named = phase == WalkMatch.Phase.Title;
            // The choosing screen keeps the title's blur.
            bool titling = named || phase == WalkMatch.Phase.Choose;
            SetActive(title, named);
            SetActive(scoreBar, !titling);
            if (named && titleHint != null)
            {
                float wave = .5f + .5f * Mathf.Cos(Time.unscaledTime * hintBlinksPerSecond * 2 * Mathf.PI);
                titleHint.alpha = Mathf.Lerp(hintDimmest, 1, wave);
            }
            if (titleBlur != null)
            {
                float target = titling ? 1 : 0;
                titleBlur.weight = blurClearSeconds <= 0 ? target : Mathf.MoveTowards(titleBlur.weight, target, Time.deltaTime / blurClearSeconds);
                titleBlur.enabled = titleBlur.weight > 0;
            }
            // A canvas over the screen is drawn after the post effects and stays sharp; one drawn by
            // the camera is blurred with the scene (and toned like it, so only while the blur is on).
            if (behindBlur != null && view != null)
            {
                bool blurred = titling && titleBlur != null;
                var mode = blurred ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
                if (behindBlur.renderMode != mode)
                {
                    behindBlur.renderMode = mode;
                    if (blurred) { behindBlur.worldCamera = view; behindBlur.planeDistance = view.nearClipPlane + .5f; }
                }
            }
        }

        // The picked card gets the yellow ring, breathing (it swells and shrinks, never blinks), a yellow
        // edge, a milk face and a plum name; the others are plum, see-through, with a milk name.
        void UpdateChoose(WalkMatch.Phase phase)
        {
            bool choosing = phase == WalkMatch.Phase.Choose;
            SetActive(choose, choosing);
            if (!choosing || choiceCards == null) return;
            float breath = .5f - .5f * Mathf.Cos(Time.unscaledTime * ringBreathsPerSecond * 2 * Mathf.PI);
            for (int i = 0; i < choiceCards.Length; i++)
            {
                var card = choiceCards[i]; if (card == null) continue;
                bool picked = i == match.ChoiceIndex;
                if (card.ring != null)
                {
                    SetActive(card.ring.gameObject, picked);
                    card.ring.localScale = Vector3.one * (1 + ringSwell * breath);
                }
                // The picked card's edge is yellow too, so nothing dark runs round the yellow ring.
                if (card.frame != null) card.frame.color = picked ? Palette.Accent : Palette.Fade(Palette.Outline, .78f);
                if (card.face != null) card.face.color = picked ? Palette.StoneWhite : Palette.Fade(Palette.Outline, 0);
                if (card.texts != null) foreach (var text in card.texts) if (text != null) text.color = picked ? Palette.Outline : Palette.StoneWhite;
            }
        }

        // A CP's controls make way for a plate naming it, and its pin reads CP; Esc (title) shows small
        // at the bottom in a match, or, watching two CPs, a blinking Press F H or A to play.
        void UpdateCp(WalkMatch.Phase phase)
        {
            bool inMatch = phase != WalkMatch.Phase.Title && phase != WalkMatch.Phase.Choose;
            bool demo = inMatch && match.IsDemo;
            for (int i = 0; controls != null && i < controls.Length; i++)
            {
                bool cp = IsCp(i, phase);
                SetActive(controls[i], !cp);
                if (cpPlates != null && i < cpPlates.Length) SetActive(cpPlates[i], cp);
                if (cp && cpPlateTexts != null && i < cpPlateTexts.Length) SetText(cpPlateTexts[i], (i == 0 ? "BLACK: " : "WHITE: ") + CpName(i));
            }
            for (int i = 0; pinWords != null && i < pinWords.Length; i++)
            {
                bool cp = IsCp(i, phase);
                if (pinNames[i] != null) { SetText(pinNames[i], cp ? CpName(i) : pinWords[i]); pinNames[i].color = cp ? Palette.StoneWhite : pinInks[i]; }
                if (pinFaces[i] != null) pinFaces[i].color = cp ? Palette.StoneBlack : pinFills[i];
            }
            SetActive(toTitleHint, !demo && (phase == WalkMatch.Phase.Countdown || phase == WalkMatch.Phase.Playing));
            if (demoHint != null)
            {
                SetActive(demoHint.gameObject, demo);
                float wave = .5f + .5f * Mathf.Cos(Time.unscaledTime * hintBlinksPerSecond * 2 * Mathf.PI);
                demoHint.alpha = Mathf.Lerp(hintDimmest, 1, wave);
            }
        }

        void UpdateCounts()
        {
            if (recognition == null || !recognition.HasSnapshot) return;
            int black = recognition.Snapshot.Count(1), white = recognition.Snapshot.Count(2);
            if (black != shownBlack) { Grew(blackCount, black - shownBlack, shownBlack >= 0, -1); shownBlack = black; SetText(blackCount, black.ToString()); }
            if (white != shownWhite) { Grew(whiteCount, white - shownWhite, shownWhite >= 0, 1); shownWhite = white; SetText(whiteCount, white.ToString()); }
            int total = black + white;
            float target = total > 0 ? (float)black / total : .5f;
            barShare = Mathf.SmoothDamp(barShare, target, ref barVelocity, barSmoothing);
            if (barFill != null) { var max = barFill.anchorMax; max.x = barShare; barFill.anchorMax = max; }
        }

        // A count that grows bumps, and the gain floats up on the outer side of it: left of black's
        // number, right of white's, so the two mirror each other about the middle of the screen.
        void Grew(TMP_Text count, int change, bool counted, int side)
        {
            if (!counted || change <= 0 || count == null) return;
            Pop(count.rectTransform);
            if (deltaTemplate == null) return;
            var delta = Instantiate(deltaTemplate, deltaTemplate.transform.parent);
            delta.gameObject.SetActive(true);
            delta.text = "+" + change;
            var rect = delta.rectTransform; var countRect = count.rectTransform;
            // The count is aligned to its inner edge, so its outer edge is its preferred width away.
            float outer = countRect.anchoredPosition.x + side * (count.preferredWidth + 6);
            rect.pivot = new Vector2(side < 0 ? 1 : 0, .5f);
            delta.alignment = side < 0 ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            var from = new Vector2(outer, countRect.anchoredPosition.y + 12);
            rect.anchoredPosition = from;
            deltas.Add((delta, Time.time, from));
        }

        void UpdateTimer(WalkMatch.Phase phase)
        {
            if (timerText == null) return;
            float remaining = match.Remaining;
            int seconds = Mathf.CeilToInt(remaining);
            SetText(timerText, seconds / 60 + ":" + (seconds % 60).ToString("00"));
            bool last = phase == WalkMatch.Phase.Playing && remaining <= lastSeconds;
            if (timerBack != null) timerBack.color = last ? Palette.Accent : Palette.StoneWhite;
            if (timer == null) return;
            float scale = 1;
            if (last)
            {
                // A beat just after each second ticks over: up to 14% bigger, back within a third of a second.
                float sinceTick = Mathf.Ceil(remaining) - remaining;
                scale = lastScale * Mathf.Lerp(1.14f, 1, Mathf.Clamp01((1 - sinceTick) / .35f));
                if (remaining <= 0) scale = lastScale;
            }
            timer.localScale = Vector3.one * scale;
        }

        void UpdateCountdown(WalkMatch.Phase phase)
        {
            bool counting = phase == WalkMatch.Phase.Countdown;
            bool go = phase == WalkMatch.Phase.Playing && match.PhaseTime < goSeconds;
            // The title shows the countdown's pins, without the number.
            bool titling = phase == WalkMatch.Phase.Title;
            SetActive(countdown, counting || go || titling);
            SetActive(countdownIntro, counting || titling);
            if (countdownNumber != null) SetActive(countdownNumber.gameObject, !titling);
            // A CP's pin stays up through the match, so it is always clear which figure no one is holding.
            bool cpPins = false;
            for (int i = 0; pins != null && i < pins.Length; i++)
            {
                bool show = counting || titling || IsCp(i, phase);
                if (pins[i] != null) SetActive(pins[i].gameObject, show);
                cpPins |= IsCp(i, phase);
            }
            bool playingOn = phase == WalkMatch.Phase.Playing || phase == WalkMatch.Phase.Settling;
            SetActive(pinGroup, counting || titling || (playingOn && cpPins));
            if (titling || (playingOn && cpPins)) PlacePins();
            if (titling) { lastCountdown = null; return; }
            if (!counting && !go) { lastCountdown = null; return; }
            string value = counting ? Mathf.CeilToInt(match.countdownSeconds - match.PhaseTime).ToString() : "GO!";
            if (value != lastCountdown && countdownNumber != null)
            {
                SetText(countdownNumber, value); lastCountdown = value;
                if (counting) Pop(countdownNumber.rectTransform, countdownScale, countdownPop); else pops.Remove(countdownNumber.rectTransform);
            }
            if (counting) { if (countdownNumber != null) countdownNumber.alpha = 1; PlacePins(); }
            else if (countdownNumber != null) Go(match.PhaseTime);
        }

        // GO! in four beats: it swells in, holds while growing very slightly, swells a little more
        // (the anticipation), then shrinks away fast and fades.
        void Go(float t)
        {
            float scale, alpha = 1;
            float outStart = goSeconds - goOut, swellEnd = outStart + goOut * .35f;
            if (t < goIn)
            {
                float u = t / goIn;
                scale = Mathf.Lerp(.3f, goSize, 1 - (1 - u) * (1 - u) * (1 - u));
            }
            else if (t < outStart) scale = goSize + goDrift * Mathf.InverseLerp(goIn, outStart, t);
            else if (t < swellEnd)
            {
                float u = Mathf.InverseLerp(outStart, swellEnd, t);
                scale = goSize + goDrift + goSwell * (1 - (1 - u) * (1 - u));
            }
            else
            {
                float u = Mathf.InverseLerp(swellEnd, goSeconds, t);
                scale = (goSize + goDrift + goSwell) * (1 - u * u);
                alpha = 1 - u;
            }
            countdownNumber.rectTransform.localScale = Vector3.one * Mathf.Max(0, scale);
            countdownNumber.alpha = alpha;
        }

        // Each pin hangs over its player's head, so a first-time player can see which figure is theirs.
        void PlacePins()
        {
            if (pins == null || input == null || input.players == null || view == null) return;
            float bob = Mathf.Sin(Time.time * Mathf.PI / .6f) * 6;
            for (int i = 0; i < pins.Length && i < input.players.Length; i++)
            {
                if (pins[i] == null || input.players[i] == null) continue;
                // The pins' canvas is drawn by the camera while the title is blurred, over the screen otherwise.
                var area = (RectTransform)pins[i].parent;
                var drawnBy = pins[i].GetComponentInParent<Canvas>();
                var eye = drawnBy != null && drawnBy.renderMode != RenderMode.ScreenSpaceOverlay ? drawnBy.worldCamera : null;
                Vector3 screen = view.WorldToScreenPoint(input.players[i].transform.position + Vector3.up * pinHeight);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, eye, out var local))
                    pins[i].anchoredPosition = local + Vector2.up * (6 + bob);
            }
        }

        // For now the result floats over the board as text. The stones are to be stacked and counted
        // later (UI.md); the numbers will then move onto the stacks.
        void UpdateResult(bool entered)
        {
            bool stacking = stacker != null;
            SetActive(floatingResult, !stacking);
            if (stacking) { UpdateStacks(entered); return; }
            int black = match.BlackCount, white = match.WhiteCount;
            if (entered)
            {
                SetText(resultTitle, black > white ? "BLACK WINS" : white > black ? "WHITE WINS" : "DRAW");
                SetText(resultBlack, black.ToString()); SetText(resultWhite, white.ToString());
                Fade(resultBlack, black < white ? .55f : 1); Fade(resultWhite, white < black ? .55f : 1);
                if (resultTitle != null) Pop(resultTitle.rectTransform);
            }
            SetActive(restartHint, !match.IsDemo && match.PhaseTime >= match.restartLockSeconds);
        }

        // A bump from rest size: up by amount in the first third, a small dip under rest, then settled.
        // The counts stand on the stacks and count up as the stones land; once all are down the
        // winner's stack gets WIN! (or both DRAW) and the loser's count fades back.
        void UpdateStacks(bool entered)
        {
            if (entered)
            {
                stackedShown[1] = stackedShown[2] = -1; resultShown = false;
                foreach (var win in new[] { winBlack, winWhite }) SetActive(win != null ? win.gameObject : null, false);
                Fade(stackCountBlack, 1); Fade(stackCountWhite, 1);
            }
            bool started = stacker.Started;
            SetActive(stackLabelBlack != null ? stackLabelBlack.gameObject : null, started);
            SetActive(stackLabelWhite != null ? stackLabelWhite.gameObject : null, started);
            if (!started) { SetActive(restartHint, false); return; }
            Follow(stackLabelBlack, 1); Follow(stackLabelWhite, 2);
            Count(stackCountBlack, 1); Count(stackCountWhite, 2);
            if (stacker.Done && !resultShown)
            {
                resultShown = true;
                int black = match.BlackCount, white = match.WhiteCount;
                ShowWin(winBlack, black > white ? "WIN!" : black == white ? "DRAW" : null);
                ShowWin(winWhite, white > black ? "WIN!" : black == white ? "DRAW" : null);
                if (black < white) Fade(stackCountBlack, .55f);
                if (white < black) Fade(stackCountWhite, .55f);
            }
            SetActive(restartHint, !match.IsDemo && stacker.Done && match.PhaseTime >= match.restartLockSeconds);
        }

        readonly int[] stackedShown = { 0, -1, -1 };
        bool resultShown;

        void Count(TMP_Text text, int owner)
        {
            int n = stacker.Stacked(owner);
            if (text == null || n == stackedShown[owner]) return;
            bool grew = stackedShown[owner] >= 0 && n > stackedShown[owner];
            stackedShown[owner] = n; SetText(text, n.ToString());
            if (grew) Pop(text.rectTransform, 1, .2f);
        }

        void Follow(RectTransform label, int owner)
        {
            if (label == null || view == null) return;
            Vector3 screen = view.WorldToScreenPoint(stacker.StackTop(owner) + Vector3.up * labelLift);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out var local))
                label.anchoredPosition = local;
        }

        void ShowWin(TMP_Text text, string value)
        {
            if (text == null || value == null) return;
            SetText(text, value); SetActive(text.gameObject, true); Pop(text.rectTransform, 1, .6f);
        }

        void Pop(RectTransform rect, float rest = 1, float amount = .35f) { if (rect != null) pops[rect] = (Time.time, rest, amount); }

        void Animate()
        {
            List<RectTransform> done = null;
            foreach (var pair in pops)
            {
                if (pair.Key == null) { (done ??= new List<RectTransform>()).Add(pair.Key); continue; }
                var (start, rest, amount) = pair.Value;
                float t = (Time.time - start) / PopSeconds;
                if (t >= 1) { pair.Key.localScale = Vector3.one * rest; (done ??= new List<RectTransform>()).Add(pair.Key); continue; }
                float s = t < .3f ? Mathf.Sin(t / .3f * Mathf.PI * .5f) : Mathf.Cos((t - .3f) / .7f * Mathf.PI * 1.5f) * (1 - (t - .3f) / .7f);
                pair.Key.localScale = Vector3.one * rest * (1 + amount * s);
            }
            if (done != null) foreach (var rect in done) pops.Remove(rect);

            for (int i = deltas.Count - 1; i >= 0; i--)
            {
                var (text, born, from) = deltas[i];
                float t = (Time.time - born) / DeltaSeconds;
                if (text == null || t >= 1) { if (text != null) Destroy(text.gameObject); deltas.RemoveAt(i); continue; }
                text.rectTransform.anchoredPosition = from + Vector2.up * 30 * (1 - (1 - t) * (1 - t));
                text.alpha = 1 - t;
            }
        }

        static void Fade(TMP_Text text, float alpha) { if (text != null) text.alpha = alpha; }
        static void SetActive(GameObject target, bool on) { if (target != null && target.activeSelf != on) target.SetActive(on); }
        static void SetText(TMP_Text target, string value) { if (target != null && target.text != value) target.text = value; }
    }
}
