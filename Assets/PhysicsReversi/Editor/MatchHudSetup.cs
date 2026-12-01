using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Builds the match HUD chosen on 2026-11-27 (UI.md, proposal B) in the toon trial: the score bar
    // with the timer under it, the controls in the bottom corners, and the countdown, time-up and
    // result. Generates what it needs: rounded-box and circle sprites, and the Fredoka font asset
    // with plain and outlined materials. Running it again rebuilds the HUD from scratch, so place
    // things here rather than by hand. The old Score Panel and match texts are switched off.
    public static class MatchHudSetup
    {
        const string SceneName = "PhysicsReversiToon";
        const string UiDir = "Assets/PhysicsReversi/WalkAssets/UI/";
        const string FontDir = "Assets/PhysicsReversi/Fonts/";
        const string RootName = "Toon HUD";
        // The controls, on a canvas of their own that the title's blur can reach.
        const string BehindName = "Toon HUD Behind Blur";
        // The rounded-box sprite's corner radius in pixels; Image.pixelsPerUnitMultiplier scales it.
        const float SpriteCorner = 48;

        static Sprite roundBox, circle, triangle;
        static TMP_FontAsset font, titleFont;
        static Material plain, fine, outlined, heavy, titleHeavy;
        // The game's name on the title (2026-11-30, a working name).
        const string GameName = "物理オセロ(仮)";
        static Color Plum => Palette.Outline;
        static Color Milk => Palette.StoneWhite;
        static Color Ink => Palette.StoneBlack;

        [MenuItem("Physics Reversi/Walk/Build Match HUD (Trial)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return; }
            WalkMatch match = Find<WalkMatch>(scene); WalkBoardRecognition recognition = Find<WalkBoardRecognition>(scene);
            LocalWalkInput input = Find<LocalWalkInput>(scene);
            if (match == null || recognition == null || input == null) { Debug.LogError("The match, board recognition or local input is missing."); return; }

            MakeAssets();
            RetireOldHud(scene, match);
            foreach (var oldName in new[] { RootName, BehindName })
            {
                var old = GameObject.Find(oldName);
                if (old != null) Undo.DestroyObjectImmediate(old);
            }

            var root = new GameObject(RootName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(MatchHud));
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Build match HUD");
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f;
            var hud = root.GetComponent<MatchHud>();
            hud.match = match; hud.recognition = recognition; hud.input = input; hud.view = input.view;
            hud.stacker = AddStacker(scene, match, recognition, input.view);

            BuildScoreBar(root.transform, hud);
            BuildTitle(root.transform, hud, scene);
            Undo.RecordObject(match, "Show the title"); match.showTitle = true;
            var behind = new GameObject(BehindName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(behind, scene);
            Undo.RegisterCreatedObjectUndo(behind, "Build match HUD");
            var behindCanvas = behind.GetComponent<Canvas>(); behindCanvas.renderMode = RenderMode.ScreenSpaceOverlay; behindCanvas.sortingOrder = 29;
            var behindScaler = behind.GetComponent<CanvasScaler>(); behindScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            behindScaler.referenceResolution = new Vector2(1280, 720); behindScaler.matchWidthOrHeight = .5f;
            hud.behindBlur = behindCanvas;
            var bot = Find<WalkBot>(scene);
            hud.bot = bot; Undo.RecordObject(match, "Choose how to play"); match.bot = bot;
            hud.controls = new[] { BuildControls(behind.transform, true).gameObject, BuildControls(behind.transform, false).gameObject };
            BuildCpPlates(behind.transform, hud);
            BuildCountdown(root.transform, behind.transform, hud);
            BuildTimeUp(root.transform, hud);
            BuildResult(root.transform, hud);
            BuildChoose(root.transform, hud);
            BuildMatchHints(root.transform, hud);

            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            Debug.Log("Match HUD built under " + RootName + ".");
        }

        // ---------- The parts ----------

        static void BuildScoreBar(Transform parent, MatchHud hud)
        {
            var group = Node(parent, "Score Bar", new Vector2(.5f, 1), new Vector2(0, -34), Vector2.zero);
            // The bar: a plum frame, the milk track inside it, and the ink fill clipped by the track.
            Box(group, "Bar", new Vector2(560, 30), Vector2.zero, Milk, 3.5f, 15, out var track);
            track.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var fill = Node(track, "Black Share", Vector2.zero, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(.5f, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = Ink;
            hud.barFill = fill;
            // The even split: a milk mark edged in plum, so it reads on either colour, standing out past the bar.
            Box(group, "Even Mark", new Vector2(8, 46), Vector2.zero, Milk, 2.5f, 3, out _);

            foreach (int side in new[] { -1, 1 })
            {
                bool black = side < 0; string who = black ? "Black" : "White";
                Chip(group, who + " Chip", new Vector2(side * 309, 0), 30, black ? Ink : Milk);
                var count = Text(group, who + " Count", "0", 38, Milk, outlined, black ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
                var rect = count.rectTransform; rect.pivot = new Vector2(black ? 1 : 0, .5f);
                rect.anchoredPosition = new Vector2(side * 332, 0); rect.sizeDelta = new Vector2(110, 48);
                if (black) hud.blackCount = count; else hud.whiteCount = count;
            }
            var delta = Text(group, "Gain (template)", "+1", 26, Palette.Accent, outlined, TextAlignmentOptions.Right);
            delta.rectTransform.sizeDelta = new Vector2(80, 34);
            hud.deltaTemplate = delta;

            // The timer hangs under the middle of the bar, so the bar itself is never covered.
            var timer = Node(group, "Timer", new Vector2(.5f, .5f), new Vector2(0, -23), new Vector2(84, 36));
            timer.pivot = new Vector2(.5f, 1); timer.anchoredPosition = new Vector2(0, -23);
            Box(timer, "Frame", new Vector2(84, 36), Vector2.zero, Milk, 3.5f, 10, out var back);
            var time = Text(back, "Time", "3:00", 26, Plum, plain, TextAlignmentOptions.Center);
            Stretch(time.rectTransform, 0, 1);
            hud.timer = timer; hud.timerBack = back.GetComponent<Image>(); hud.timerText = time;
            hud.scoreBar = group.gameObject;
        }

        // The title (UI.md, proposal A of 2026-11-30): the game's name large over the middle of the
        // board, the scene behind it blurred. The countdown's pins show with it (not its rule line); the
        // controls stay in their corners; "Press F H or A to start" blinks at the bottom.
        static void BuildTitle(Transform parent, MatchHud hud, Scene scene)
        {
            var group = Node(parent, "Title", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Stretch(group, 0, 0);
            var name = Text(group, "Name", GameName, 136, Milk, titleHeavy, TextAlignmentOptions.Center);
            name.font = titleFont;
            name.rectTransform.anchoredPosition = Vector2.zero;   // the middle of the screen, up and down name.rectTransform.sizeDelta = new Vector2(1240, 170);

            var hint = Node(group, "Start", new Vector2(.5f, 0), Vector2.zero, Vector2.zero);
            hint.pivot = new Vector2(.5f, 0); hint.anchoredPosition = new Vector2(0, 30);
            // Built from the same keys as the controls, then enlarged: it is the one thing to do here.
            hint.localScale = Vector3.one * 1.7f;
            var line = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 6; line.childAlignment = TextAnchor.MiddleCenter;
            line.childControlWidth = line.childControlHeight = true; line.childForceExpandWidth = line.childForceExpandHeight = false;
            Fit(hint.gameObject);
            Word(hint, "Press"); Key(hint, "F"); Key(hint, "H"); Word(hint, "or"); Pad(hint); Word(hint, "to start");
            hud.titleHint = hint.gameObject.AddComponent<CanvasGroup>();

            hud.title = group.gameObject; group.gameObject.SetActive(false);
            hud.titleBlur = BuildTitleBlur(scene); hud.blurClearSeconds = .12f;
        }

        // A global volume over the toon look, with a strong depth of field focused just in front of
        // the camera, so the whole table goes soft. The HUD fades its weight.
        static Volume BuildTitleBlur(Scene scene)
        {
            const string name = "Title Blur";
            string path = UiDir + "TitleBlur.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            if (!profile.TryGet(out DepthOfField focus))
            {
                focus = profile.Add<DepthOfField>(true);
                focus.name = "DepthOfField"; focus.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(focus, profile);
            }
            focus.active = true;
            focus.mode.Override(DepthOfFieldMode.Bokeh);
            focus.focusDistance.Override(.1f); focus.aperture.Override(1f); focus.focalLength.Override(300f);
            EditorUtility.SetDirty(profile);

            GameObject obj = null;
            foreach (var root in scene.GetRootGameObjects()) if (root.name == name) obj = root;
            if (obj == null)
            {
                obj = new GameObject(name, typeof(Volume)); SceneManager.MoveGameObjectToScene(obj, scene);
                Undo.RegisterCreatedObjectUndo(obj, "Title blur");
            }
            var volume = obj.GetComponent<Volume>();
            volume.isGlobal = true; volume.priority = 100; volume.sharedProfile = profile; volume.weight = 0; volume.enabled = false;
            return volume;
        }

        // The controls stay on screen for the whole match (UI.md), mirrored about the middle of the
        // screen: keys on the outer edge, words inside. No panel, no player colour: white letters edged in plum.
        static RectTransform BuildControls(Transform parent, bool black)
        {
            var group = Node(parent, black ? "Controls Black" : "Controls White", new Vector2(black ? 0 : 1, 0), new Vector2(black ? 26 : -26, 16), Vector2.zero);
            group.pivot = new Vector2(black ? 0 : 1, 0);
            var column = group.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 25; column.childAlignment = black ? TextAnchor.LowerLeft : TextAnchor.LowerRight;
            column.childControlWidth = column.childControlHeight = true; column.childForceExpandWidth = column.childForceExpandHeight = false;
            Fit(group.gameObject);

            string[] move = black ? new[] { "W", "A", "S", "D" } : new[] { "I", "J", "K", "L" };
            string grab = black ? "F" : "H";
            var first = Row(group, "Move", black);
            var second = Row(group, "Grab", black);
            if (black)
            {
                Cluster(first, move);
                Word(first, "/"); Stick(first); Word(first, "Move");
                GrabKeys(second, grab, true); Word(second, "Grab · Tap to place · Hold to throw");
            }
            else
            {
                Word(first, "Move"); Stick(first); Word(first, "/");
                Cluster(first, move);
                Word(second, "Grab · Tap to place · Hold to throw"); GrabKeys(second, grab, false);
            }
            // The stick and the words stand on the bottom row of the movement keys, not in the
            // middle of the two rows: each is a key tall, and the row lines its parts up at the bottom.
            first.GetComponent<HorizontalLayoutGroup>().childAlignment = black ? TextAnchor.LowerLeft : TextAnchor.LowerRight;
            foreach (Transform part in first)
                if (part.GetComponent<TMP_Text>() != null) part.gameObject.AddComponent<LayoutElement>().minHeight = KeySize;
            return group;
        }

        // In a CP's corner its controls give way to a plate: "WHITE: CP" in milk on ink (2026-12-01).
        static void BuildCpPlates(Transform parent, MatchHud hud)
        {
            hud.cpPlates = new GameObject[2]; hud.cpPlateTexts = new TMP_Text[2];
            for (int i = 0; i < 2; i++)
            {
                bool black = i == 0;
                var plate = Label(parent, black ? "CP Plate Black" : "CP Plate White", black ? "BLACK: CP" : "WHITE: CP", 24, Ink, Milk, Vector2.zero, new Vector2(black ? 0 : 1, 0));
                plate.anchorMin = plate.anchorMax = new Vector2(black ? 0 : 1, 0);
                plate.anchoredPosition = new Vector2(black ? 26 : -26, 26);
                hud.cpPlates[i] = plate.gameObject; hud.cpPlateTexts[i] = plate.Find("Inside/Text").GetComponent<TMP_Text>();
                plate.gameObject.SetActive(false);
            }
        }

        // Small at the bottom during a match: Esc or Start for the title. Watching two CPs, a bigger
        // blinking line instead: any of F, H or A goes back to the title, to play.
        static void BuildMatchHints(Transform parent, MatchHud hud)
        {
            var toTitle = HintLine(parent, "To Title", 1, 12);
            Prompt(toTitle, "Key Esc", "keyboard_escape", KeySize, false); Word(toTitle, "/"); Prompt(toTitle, "Pad Start", "xbox_button_menu", KeySize, true); Word(toTitle, "Title");
            hud.toTitleHint = toTitle.gameObject; toTitle.gameObject.SetActive(false);
            var demo = HintLine(parent, "Demo Play", 1.5f, 30);
            Word(demo, "Press"); Key(demo, "F"); Key(demo, "H"); Word(demo, "or"); Pad(demo); Word(demo, "to play");
            hud.demoHint = demo.gameObject.AddComponent<CanvasGroup>(); demo.gameObject.SetActive(false);
        }

        static RectTransform HintLine(Transform parent, string name, float scale, float bottom)
        {
            var hint = Node(parent, name, new Vector2(.5f, 0), Vector2.zero, Vector2.zero);
            hint.pivot = new Vector2(.5f, 0); hint.anchoredPosition = new Vector2(0, bottom);
            hint.localScale = Vector3.one * scale;
            var line = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 6; line.childAlignment = TextAnchor.MiddleCenter;
            line.childControlWidth = line.childControlHeight = true; line.childForceExpandWidth = line.childForceExpandHeight = false;
            Fit(hint.gameObject);
            return hint;
        }

        // Choosing how to play (UI.md, proposal C of 2026-12-01): after the title, over its blur, a
        // heading and three cards, one per mode. Each card names its mode and shows who plays black and
        // white as boxed words: P1 in the black figure's coral, P2 in the white's sky, CP in ink (CP1
        // and CP2 when both are). The picked card is milk with a breathing yellow ring (MatchHud).
        static void BuildChoose(Transform parent, MatchHud hud)
        {
            var group = Node(parent, "Choose", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Stretch(group, 0, 0);
            var shade = Node(group, "Shade", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); Stretch(shade, 0, 0);
            var shadeImage = shade.gameObject.AddComponent<Image>(); shadeImage.color = Palette.Fade(Ink, .35f); shadeImage.raycastTarget = false;
            var heading = Text(group, "Heading", "HOW TO PLAY?", 72, Milk, heavy, TextAlignmentOptions.Center);
            heading.rectTransform.anchorMin = heading.rectTransform.anchorMax = new Vector2(.5f, 1);
            heading.rectTransform.anchoredPosition = new Vector2(0, -92); heading.rectTransform.sizeDelta = new Vector2(900, 90);

            var cards = new (string mode, string black, string white, string sub)[]
            {
                ("2 PLAYERS", "P1", "P2", "Black: WASD + F, pad 1\nWhite: IJKL + H, pad 2"),
                ("VS CP", "P1", "CP", "You play Black\nWASD + F, or a pad"),
                ("CP VS CP", "CP1", "CP2", "Watch two CPs play\nAny button: back to title"),
            };
            const float w = 330, h = 400;
            hud.choiceCards = new MatchHud.ChoiceCard[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                var (mode, black, white, sub) = cards[i];
                var card = Node(group, "Card " + mode, new Vector2(.5f, .5f), new Vector2((i - 1) * (w + 30), -10), new Vector2(w, h));
                // Behind the card: the ring, a plum edge round yellow, seen only round the card's edge.
                var ring = Box(card, "Ring", new Vector2(w + 34, h + 34), Vector2.zero, Palette.Accent, 4, 26 + 17, out _);
                var frame = Box(card, "Frame", new Vector2(w + 10, h + 10), Vector2.zero, Milk, 5, 26 + 5, out var face);
                var texts = new System.Collections.Generic.List<TMP_Text>();
                var label = Text(face, "Mode", mode, 36, Plum, plain, TextAlignmentOptions.Center);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, 1);
                label.rectTransform.anchoredPosition = new Vector2(0, -56); label.rectTransform.sizeDelta = new Vector2(w, 48);
                texts.Add(label);
                for (int side = 0; side < 2; side++)
                {
                    string word = side == 0 ? black : white;
                    Color fill = word.StartsWith("CP") ? Ink : side == 0 ? Palette.PlayerBlack : Palette.PlayerWhite;
                    var tag = Box(face, "Tag " + (side == 0 ? "Black" : "White"), new Vector2(104, 62), new Vector2(side == 0 ? -64 : 64, 36), fill, 4, 14, out var tagInside);
                    var tagText = Text(tagInside, "Text", word, 32, Milk, outlined, TextAlignmentOptions.Center);
                    Stretch(tagText.rectTransform, 0, 2);
                    var caption = Text(face, side == 0 ? "Black" : "White", side == 0 ? "BLACK" : "WHITE", 15, Plum, plain, TextAlignmentOptions.Center);
                    caption.rectTransform.anchoredPosition = new Vector2(side == 0 ? -64 : 64, -12); caption.rectTransform.sizeDelta = new Vector2(120, 22);
                    texts.Add(caption);
                }
                var subText = Text(face, "About", sub, 19, Plum, plain, TextAlignmentOptions.Center);
                subText.rectTransform.anchorMin = subText.rectTransform.anchorMax = new Vector2(.5f, 0);
                subText.rectTransform.anchoredPosition = new Vector2(0, 74); subText.rectTransform.sizeDelta = new Vector2(w - 20, 60);
                subText.lineSpacing = 8;
                texts.Add(subText);
                ring.SetAsFirstSibling();
                hud.choiceCards[i] = new MatchHud.ChoiceCard { ring = ring, frame = frame.GetComponent<Image>(), face = face.GetComponent<Image>(), texts = texts.ToArray() };
            }

            var hint = HintLine(group, "Choose Keys", 1.3f, 26);
            Key(hint, "A"); Key(hint, "D"); Word(hint, "/"); Key(hint, "J"); Key(hint, "L"); Word(hint, "/"); Stick(hint); Word(hint, "Choose");
            Word(hint, "   "); Key(hint, "F"); Key(hint, "H"); Word(hint, "/"); Pad(hint); Word(hint, "Start");
            Word(hint, "   "); Prompt(hint, "Key Esc", "keyboard_escape", KeySize, false); Word(hint, "/"); Prompt(hint, "Pad B", "xbox_button_b", KeySize, true); Word(hint, "Back");

            hud.choose = group.gameObject; group.gameObject.SetActive(false);
        }

        static void BuildCountdown(Transform parent, Transform behind, MatchHud hud)
        {
            var group = Node(parent, "Countdown", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var number = Text(group, "Number", "3", 150, Milk, heavy, TextAlignmentOptions.Center);
            number.rectTransform.anchoredPosition = new Vector2(0, 29); number.rectTransform.sizeDelta = new Vector2(600, 200);
            var intro = Node(group, "Intro", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            // No rule line under the countdown or on the title (dropped 2026-11-30).
            // The pins point at the figures in the scene, so they sit behind the title's blur with them.
            var pinGroup = Node(behind, "Pins", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Stretch(pinGroup, 0, 0);
            hud.pinGroup = pinGroup.gameObject; pinGroup.gameObject.SetActive(false);
            hud.pins = new RectTransform[2]; hud.pinNames = new TMP_Text[2]; hud.pinFaces = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                bool black = i == 0;
                var pin = Node(pinGroup, black ? "Pin Black" : "Pin White", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                pin.pivot = new Vector2(.5f, 0);
                var arrow = Node(pin, "Arrow", new Vector2(.5f, 0), Vector2.zero, new Vector2(20, 13));
                arrow.pivot = new Vector2(.5f, 0);
                var arrowImage = arrow.gameObject.AddComponent<Image>(); arrowImage.sprite = triangle; arrowImage.color = Plum; arrowImage.raycastTarget = false;
                var name = Label(pin, "Name", black ? "BLACK" : "WHITE", 20, black ? Ink : Milk, black ? Milk : Plum, new Vector2(0, 12), new Vector2(.5f, 0));
                hud.pins[i] = pin;
                hud.pinNames[i] = name.Find("Inside/Text").GetComponent<TMP_Text>();
                hud.pinFaces[i] = name.Find("Inside/Back").GetComponent<Image>();
            }
            hud.countdown = group.gameObject; hud.countdownNumber = number; hud.countdownIntro = intro.gameObject;
            group.gameObject.SetActive(false);
        }

        static void BuildTimeUp(Transform parent, MatchHud hud)
        {
            var group = Node(parent, "Time Up", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var big = Text(group, "Title", "TIME UP!", 110, Palette.Accent, heavy, TextAlignmentOptions.Center);
            big.rectTransform.anchoredPosition = new Vector2(0, 29); big.rectTransform.sizeDelta = new Vector2(900, 160);
            var sub = Text(group, "Counting", "Counting stones…", 24, Milk, fine, TextAlignmentOptions.Center);
            sub.rectTransform.anchoredPosition = new Vector2(0, -79); sub.rectTransform.sizeDelta = new Vector2(600, 40);
            hud.timeUp = group.gameObject; group.gameObject.SetActive(false);
        }

        // For now: the result floats over the board, with no card and no dimming. The stones are to
        // be stacked and counted later (UI.md), and the numbers will then sit on the stacks.
        static void BuildResult(Transform parent, MatchHud hud)
        {
            var group = Node(parent, "Result", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Stretch(group, 0, 0);
            // Used only when there is no stacker: the result as text floating over the board.
            var floating = Node(group, "Floating", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var title = Text(floating, "Title", "BLACK WINS", 64, Milk, outlined, TextAlignmentOptions.Center);
            title.rectTransform.anchoredPosition = new Vector2(0, 70); title.rectTransform.sizeDelta = new Vector2(900, 100);
            var score = Node(floating, "Score", new Vector2(.5f, .5f), new Vector2(0, -20), Vector2.zero);
            var row = score.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 18; row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            Fit(score.gameObject);
            Sized(Chip(score, "Black Chip", Vector2.zero, 40, Ink), 40, 40);
            var black = Text(score, "Black", "0", 72, Milk, heavy, TextAlignmentOptions.Center);
            Text(score, "Dash", "–", 44, Milk, outlined, TextAlignmentOptions.Center);
            var white = Text(score, "White", "0", 72, Milk, heavy, TextAlignmentOptions.Center);
            Sized(Chip(score, "White Chip", Vector2.zero, 40, Milk), 40, 40);

            var hint = Node(group, "Play Again", new Vector2(.5f, 0), Vector2.zero, Vector2.zero);
            hint.pivot = new Vector2(.5f, 0); hint.anchoredPosition = new Vector2(0, 30);
            // Built from the same keys as the controls, then enlarged: it is the one thing to do here.
            hint.localScale = Vector3.one * 1.7f;
            var line = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 6; line.childAlignment = TextAnchor.MiddleCenter;
            line.childControlWidth = line.childControlHeight = true; line.childForceExpandWidth = line.childForceExpandHeight = false;
            Fit(hint.gameObject);
            Word(hint, "Press"); Key(hint, "F"); Key(hint, "H"); Word(hint, "or"); Pad(hint); Word(hint, "to play again");

            // On the stacks: each count stands over its stack's top, with WIN! (or DRAW) above it.
            foreach (int owner in new[] { 1, 2 })
            {
                bool isBlack = owner == 1;
                var label = Node(group, isBlack ? "Stack Black" : "Stack White", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                label.pivot = new Vector2(.5f, 0);
                var count = Text(label, "Count", "0", 56, Milk, heavy, TextAlignmentOptions.Bottom);
                count.rectTransform.anchorMin = count.rectTransform.anchorMax = new Vector2(.5f, 0); count.rectTransform.pivot = new Vector2(.5f, 0);
                count.rectTransform.anchoredPosition = Vector2.zero; count.rectTransform.sizeDelta = new Vector2(160, 64);
                var win = Text(label, "Win", "WIN!", 40, Palette.Accent, outlined, TextAlignmentOptions.Bottom);
                win.rectTransform.anchorMin = win.rectTransform.anchorMax = new Vector2(.5f, 0); win.rectTransform.pivot = new Vector2(.5f, 0);
                win.rectTransform.anchoredPosition = new Vector2(0, 62); win.rectTransform.sizeDelta = new Vector2(200, 48);
                win.gameObject.SetActive(false);
                if (isBlack) { hud.stackLabelBlack = label; hud.stackCountBlack = count; hud.winBlack = win; }
                else { hud.stackLabelWhite = label; hud.stackCountWhite = count; hud.winWhite = win; }
            }

            hud.floatingResult = floating.gameObject;
            hud.result = group.gameObject; hud.resultTitle = title; hud.resultBlack = black; hud.resultWhite = white; hud.restartHint = hint.gameObject;
            group.gameObject.SetActive(false);
        }

        // The result count that stacks the stones (ResultStacker) sits with the match. Its tuned values
        // are kept on a rerun; only the references are filled in.
        static ResultStacker AddStacker(Scene scene, WalkMatch match, WalkBoardRecognition recognition, Camera view)
        {
            var stacker = match.GetComponent<ResultStacker>();
            if (stacker == null) stacker = Undo.AddComponent<ResultStacker>(match.gameObject);
            Undo.RecordObject(stacker, "Stack the result"); Undo.RecordObject(match, "Stack the result");
            stacker.match = match; stacker.recognition = recognition; stacker.captures = Find<WalkCaptureController>(scene); stacker.view = view;
            match.stacker = stacker;
            return stacker;
        }

        // The old HUD stays in the scene, switched off: the Score Panel and the match's own texts.
        static void RetireOldHud(Scene scene, WalkMatch match)
        {
            Undo.RecordObject(match, "Retire old match texts");
            foreach (var text in new[] { match.timerText, match.bannerText, match.hintText })
                if (text != null) { Undo.RecordObject(text.gameObject, "Retire old match texts"); text.gameObject.SetActive(false); }
            match.timerText = match.bannerText = match.hintText = null;
            var score = Find<ScoreHud>(scene);
            if (score != null)
            {
                Undo.RecordObject(score, "Retire score panel"); score.enabled = false;
                var panel = score.transform.Find("Score Panel");
                if (panel != null) { Undo.RecordObject(panel.gameObject, "Retire score panel"); panel.gameObject.SetActive(false); }
            }
        }

        // ---------- Building blocks ----------

        static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform)); obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform; rect.anchorMin = rect.anchorMax = anchor; rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        static void Stretch(RectTransform rect, float inset, float bottomExtra)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset + bottomExtra); rect.offsetMax = new Vector2(-inset, -inset);
        }

        static Image Rounded(RectTransform rect, Color color, float radius)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = roundBox; image.type = Image.Type.Sliced; image.color = color; image.raycastTarget = false;
            image.pixelsPerUnitMultiplier = SpriteCorner / Mathf.Max(.5f, radius);
            return image;
        }

        // The rounded back of a box that a layout sizes to its contents. It sits on a child kept out of
        // the layout: on the box itself, the sliced image would claim its corners' size (96) as the
        // box's preferred size and stretch it.
        static void Backdrop(RectTransform box, Color color, float radius)
        {
            var back = Node(box, "Back", Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(back, 0, 0);
            back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Rounded(back, color, radius);
        }

        // A plum frame with a coloured inside; inner is the inside, to put things in.
        static RectTransform Box(Transform parent, string name, Vector2 size, Vector2 position, Color fill, float edge, float radius, out RectTransform inner)
        {
            var frame = Node(parent, name, new Vector2(.5f, .5f), position, size);
            Rounded(frame, Plum, radius);
            inner = Node(frame, "Inside", Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(inner, edge, 0);
            Rounded(inner, fill, Mathf.Max(.5f, radius - edge));
            return frame;
        }

        static RectTransform Chip(Transform parent, string name, Vector2 position, float size, Color color)
        {
            var frame = Node(parent, name, new Vector2(.5f, .5f), position, new Vector2(size, size));
            var ring = frame.gameObject.AddComponent<Image>(); ring.sprite = circle; ring.color = Plum; ring.raycastTarget = false;
            var face = Node(frame, "Face", Vector2.zero, Vector2.zero, Vector2.zero); Stretch(face, 3, 0);
            var image = face.gameObject.AddComponent<Image>(); image.sprite = circle; image.color = color; image.raycastTarget = false;
            return frame;
        }

        static void Sized(RectTransform rect, float width, float height)
        {
            var element = rect.gameObject.AddComponent<LayoutElement>(); element.preferredWidth = width; element.preferredHeight = height;
        }

        // A box sized to its text: a plum frame around a coloured inside, both following the text.
        static RectTransform Label(Transform parent, string name, string value, int size, Color fill, Color ink, Vector2 position, Vector2 pivot)
        {
            var frame = Node(parent, name, new Vector2(.5f, pivot.y), position, Vector2.zero);
            frame.pivot = pivot;
            Backdrop(frame, Plum, 12);
            var outer = frame.gameObject.AddComponent<HorizontalLayoutGroup>();
            outer.padding = new RectOffset(3, 3, 3, 3); outer.childControlWidth = outer.childControlHeight = true; outer.childForceExpandWidth = outer.childForceExpandHeight = false;
            Fit(frame.gameObject);
            var inside = Node(frame, "Inside", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Backdrop(inside, fill, 9);
            var inner = inside.gameObject.AddComponent<HorizontalLayoutGroup>();
            inner.padding = new RectOffset(16, 16, 3, 5); inner.childControlWidth = inner.childControlHeight = true; inner.childForceExpandWidth = inner.childForceExpandHeight = false;
            Text(inside, "Text", value, size, ink, plain, TextAlignmentOptions.Center);
            return frame;
        }

        static RectTransform Row(Transform parent, string name, bool black)
        {
            var row = Node(parent, name, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 4; layout.childAlignment = black ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return row;
        }

        // The four movement keys as they sit on a keyboard: the top one over the middle of the three
        // below, a quarter key to the left (the rows are staggered). keys: top, then left, middle, right.
        static void Cluster(Transform parent, string[] keys)
        {
            const float w = KeySize, h = KeySize, gap = 3, step = w + gap;
            var cluster = Node(parent, "Keys " + string.Concat(keys), new Vector2(.5f, .5f), Vector2.zero, new Vector2(3 * w + 2 * gap, 2 * h + 3));
            Sized(cluster, 3 * w + 2 * gap, 2 * h + 3);
            float top = (h + 3) * .5f;
            Key(cluster, keys[0]).anchoredPosition = new Vector2(-step * .25f, top);
            for (int i = 0; i < 3; i++) Key(cluster, keys[i + 1]).anchoredPosition = new Vector2((i - 1) * step, -top);
        }

        // A key cap: a plum frame, thicker at the bottom, around a milk face with the letter.
        // Kenney's Input Prompts (CC0, WalkAssets/UI/Prompts, 2026-11-30): white keys and buttons with
        // the letter cut out. Each sits on a plum backing a little bigger than it, which edges it and
        // shows through the letter, so the prompts match the HUD's milk-and-plum look.
        const float KeySize = 28, PromptEdge = 2.5f;
        // The drawn part fills the middle 96 of the images' 128 pixels.
        const float PromptFill = 96f / 128f;
        const string PromptDir = UiDir + "Prompts/";

        static RectTransform Key(Transform parent, string letter) => Prompt(parent, "Key " + letter, "keyboard_" + letter.ToLowerInvariant(), KeySize, false);

        static RectTransform Prompt(Transform parent, string name, string file, float size, bool round)
        {
            var node = Node(parent, name, new Vector2(.5f, .5f), Vector2.zero, new Vector2(size, size));
            Sized(node, size, size);
            if (round) { var ring = node.gameObject.AddComponent<Image>(); ring.sprite = circle; ring.color = Plum; ring.raycastTarget = false; }
            else Rounded(node, Plum, 6);
            float drawn = (size - 2 * PromptEdge) / PromptFill;
            var face = Node(node, "Prompt", new Vector2(.5f, .5f), Vector2.zero, new Vector2(drawn, drawn));
            var image = face.gameObject.AddComponent<Image>();
            image.sprite = PromptSprite(file); image.color = Milk; image.raycastTarget = false; image.preserveAspect = true;
            return node;
        }

        static Sprite PromptSprite(string file)
        {
            string path = PromptDir + file + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("Missing prompt image " + path); return null; }
            if (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled)
            {
                // Drawn at about a quarter of their size, so mipmaps keep the edges clean.
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true; importer.filterMode = FilterMode.Trilinear; importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // The grab key, "/" and the pad's A, packed as tightly as the other rows, the outer key on the
        // same outer edge as the movement keys above (tried 2026-11-30 in place of "/" under S).
        static void GrabKeys(Transform parent, string grab, bool black)
        {
            // Half a key, the row's spacing and the "/" with its margins either side of the middle.
            float reach = KeySize * .5f + 4 + 6, width = 2 * reach + KeySize;
            var group = Node(parent, "Grab Keys", new Vector2(.5f, .5f), Vector2.zero, new Vector2(width, KeySize));
            Sized(group, width, KeySize);
            float outer = black ? -reach : reach;
            Key(group, grab).anchoredPosition = new Vector2(outer, 0);
            Pad(group).anchoredPosition = new Vector2(-outer, 0);
            var slash = Text(group, "/", "/", 15, Milk, fine, TextAlignmentOptions.Center);
            slash.rectTransform.sizeDelta = new Vector2(KeySize, KeySize);
        }

        // The left stick, for moving with a gamepad.
        static void Stick(Transform parent) => Prompt(parent, "Pad Stick", "xbox_stick_l", KeySize, true);

        // The gamepad's south button.
        static RectTransform Pad(Transform parent) => Prompt(parent, "Pad A", "xbox_button_a", KeySize, true);

        static void Word(Transform parent, string value)
        {
            var text = Text(parent, value, value, 15, Milk, fine, TextAlignmentOptions.Center);
            text.margin = new Vector4(3, 0, 3, 0);
        }

        static TMP_Text Text(Transform parent, string name, string value, float size, Color color, Material material, TextAlignmentOptions alignment)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); obj.transform.SetParent(parent, false);
            var text = obj.GetComponent<TextMeshProUGUI>();
            text.font = font; text.fontSharedMaterial = material; text.text = value; text.fontSize = size; text.color = color;
            text.alignment = alignment; text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Overflow; text.raycastTarget = false;
            return text;
        }

        static void Fit(GameObject obj)
        {
            var fitter = obj.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        static T Find<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects()) { var found = root.GetComponentInChildren<T>(true); if (found != null) return found; }
            return null;
        }

        // ---------- Assets ----------

        static void MakeAssets()
        {
            Directory.CreateDirectory(UiDir);
            roundBox = MakeSprite("RoundBox", 128, (x, y) => RoundBox(x - 64, y - 64, 64, SpriteCorner), SpriteCorner);
            circle = MakeSprite("Circle", 128, (x, y) => new Vector2(x - 64, y - 64).magnitude <= 63.5f, 0);
            // Pointing down: the tip at the bottom middle.
            triangle = MakeSprite("Triangle", 64, (x, y) => y >= 2 && Mathf.Abs(x - 32) <= (y - 2) * 30f / 60f, 0);
            MakeFont();
            MakeTitleFont();
        }

        // M PLUS Rounded 1c Black (OFL) for the Japanese name: only its characters are drawn.
        static void MakeTitleFont()
        {
            string path = FontDir + "MPLUSRounded1c SDF.asset";
            titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (titleFont == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "MPLUSRounded1c-Black.ttf");
                titleFont = TMP_FontAsset.CreateFontAsset(source, 64, 16, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
                titleFont.name = "MPLUSRounded1c SDF";
                AssetDatabase.CreateAsset(titleFont, path);
                titleFont.atlasTextures[0].name = "MPLUSRounded1c SDF Atlas"; AssetDatabase.AddObjectToAsset(titleFont.atlasTextures[0], titleFont);
                titleFont.material.name = "MPLUSRounded1c SDF Material"; AssetDatabase.AddObjectToAsset(titleFont.material, titleFont);
            }
            BakeTitleFont(titleFont);
            titleHeavy = Preset(titleFont, "MPLUSRounded1c Heavy Outline", .11f);
        }

        // Draws the name's characters into the atlas and freezes it (Static). A Dynamic font asset ships its
        // whole source font for drawing at run time: 3.5 MB of Japanese glyphs for seven characters.
        // A changed GameName needs this again (the menu runs it); characters not baked show as boxes.
        public static void BakeTitleFont(TMP_FontAsset asset)
        {
            asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;   // characters can only be added while dynamic
            asset.TryAddCharacters(GameName, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("M PLUS Rounded 1c lacks: " + missing);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset); AssetDatabase.SaveAssets();
            Debug.Log($"Title font baked: {asset.characterTable.Count} characters, {asset.atlasPopulationMode}");
        }

        static bool RoundBox(float x, float y, float half, float radius)
        {
            float qx = Mathf.Abs(x) - (half - radius), qy = Mathf.Abs(y) - (half - radius);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) <= radius;
        }

        // A white shape, antialiased by 4x4 supersampling, imported as a sprite (sliced when border > 0).
        static Sprite MakeSprite(string name, int size, Func<float, float, bool> inside, float border)
        {
            string path = UiDir + name + ".png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++) if (inside(x + (sx + .5f) / 4, y + (sy + .5f) / 4)) hits++;
                    texture.SetPixel(x, y, new Color(1, 1, 1, hits / 16f));
                }
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false; importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
                importer.spritePixelsPerUnit = 100; importer.spriteBorder = new Vector4(border, border, border, border);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // The Fredoka font asset with a wide distance field, so that outlines several pixels thick
        // stay clean at every size, and three materials: plain, outlined, and heavily outlined for big titles.
        static void MakeFont()
        {
            string path = FontDir + "Fredoka SDF.asset";
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "Fredoka-SemiBold.ttf");
                font = TMP_FontAsset.CreateFontAsset(source, 64, 16, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                font.name = "Fredoka SDF";
                AssetDatabase.CreateAsset(font, path);
                font.atlasTextures[0].name = "Fredoka SDF Atlas"; AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
                font.material.name = "Fredoka SDF Material"; AssetDatabase.AddObjectToAsset(font.material, font);
                // Every character the HUD writes, so nothing has to be drawn into the atlas while playing.
                string ascii = ""; for (char c = ' '; c <= '~'; c++) ascii += c;
                font.TryAddCharacters(ascii + "…–·", out string missing);
                if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("Fredoka lacks: " + missing);
                EditorUtility.SetDirty(font); AssetDatabase.SaveAssets();
            }
            // An outline comes out about 0.47 x width x font size pixels wide (measured 2026-11-27 at
            // 1280x720), so one width per band of sizes gives the mock-ups' strokes: about 2-3 px on
            // small words, 3 px on the counts, 6-7 px on the big titles.
            plain = font.material;
            fine = Preset(font, "Fredoka Fine Outline", .28f);       // 15-24 pt: the controls, short notes
            outlined = Preset(font, "Fredoka Outlined", .18f);       // 26-64 pt: the counts, gains, result title
            heavy = Preset(font, "Fredoka Heavy Outline", .11f);     // 72-150 pt: the countdown, TIME UP, result numbers
        }

        static Material Preset(TMP_FontAsset of, string name, float width)
        {
            string path = FontDir + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(of.material) { name = name }; AssetDatabase.CreateAsset(material, path); }
            // The font's own material uses the mobile shader, which draws no outline unless told to;
            // the full one always does.
            material.shader = Shader.Find("TextMeshPro/Distance Field");
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            material.SetColor(ShaderUtilities.ID_OutlineColor, Plum);
            // The outline straddles the letter's edge; swelling the face by half of it keeps the letters as bold.
            material.SetFloat(ShaderUtilities.ID_FaceDilate, width * .5f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
