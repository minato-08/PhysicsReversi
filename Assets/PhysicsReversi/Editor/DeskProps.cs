using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // The desk things, built with real-world detail (2026-12-01): a hexagonal pencil with a sharpened
    // tip, a ferrule and printing; a ruler with numbers; a hollow mug with a looped handle; coins with a
    // rim and a face; a rounded eraser in a banded sleeve; crayons with tips and wrapper lines; a spiral
    // notepad with ruled pages; lettered toy blocks; a die with pips on every face. Sizes are real, at one
    // unit ~ 1.35 cm (one stone, 2.6 units, is a real reversi stone). Colours come only from the palette;
    // printed marks are drawn so that, multiplied by the base colour, they come out in the outline colour.
    // Decor only: no colliders.
    public static class DeskProps
    {
        static Shader shader;
        static Material Mat(string name, Color colour, float outline = 2f)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(ToonLookSetup.Folder + "/" + name + ".mat");
            return existing != null ? existing : ToonLookSetup.Toon(shader, name, colour, outline);
        }

        static Transform Root(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false); obj.transform.localPosition = position; obj.transform.localRotation = rotation;
            return obj.transform;
        }

        static Transform Piece(string name, Mesh mesh, Transform parent, Vector3 position, Vector3 euler, Material material, float scale = 1)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.isStatic = true;
            obj.transform.SetParent(parent, false); obj.transform.localPosition = position;
            obj.transform.localRotation = Quaternion.Euler(euler); obj.transform.localScale = Vector3.one * scale;
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }

        public static void Begin(Shader toon) => shader = toon;

        // ---- Pencil: 17.5 cm, hexagonal (7 mm across), sharpened, with ferrule and eraser -------------
        // Lies along the root's local +Y; place the root with its Y along the desk.
        public static void Pencil(Transform parent, Vector3 position, float yaw)
        {
            var root = Root("Pencil", parent, position, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, -90));
            var body = Mat("ToonPencil", Palette.Accent);
            body.SetTexture("_BaseMap", PencilPrint()); EditorUtility.SetDirty(body);
            var wood = Mat("ToonFace", Palette.Face, 2.5f);
            var ink = Mat("ToonInk", Palette.Outline, 0f);
            var metal = Mat("ToonStoneWhite", Palette.StoneWhite, ToonLookSetup.StoneOutline);
            var rubber = Mat("ToonPlayerBlack", Palette.PlayerBlack, 2.5f);
            float r = .3f;
            // Eraser end at y = 0; the body; the sharpened wood and the graphite at the far end.
            Piece("Eraser", PropMeshes.Prism("PencilEraser", 16, .27f, .6f, true), root, Vector3.zero, Vector3.zero, rubber);
            Piece("Ferrule", PropMeshes.Prism("PencilFerrule", 16, .31f, .85f, true), root, new Vector3(0, .55f, 0), Vector3.zero, metal);
            var ridge = PropMeshes.Torus("PencilRidge", .31f, .03f, 20, 6);
            for (int i = 0; i < 3; i++) Piece("Ridge", ridge, root, new Vector3(0, .72f + i * .22f, 0), Vector3.zero, metal);
            // A face, not a corner, lies on top: the hexagon is turned by 30 degrees about its axis.
            Piece("Body", PropMeshes.Prism("PencilBody", 6, r, 10.2f, false), root, new Vector3(0, 1.38f, 0), new Vector3(0, 30, 0), body);
            Piece("Wood", PropMeshes.Cone("PencilWood", 18, r * .9f, 1.55f, .075f), root, new Vector3(0, 11.58f, 0), Vector3.zero, wood);
            Piece("Graphite", PropMeshes.Cone("PencilGraphite", 12, .075f, .32f, .012f), root, new Vector3(0, 13.13f, 0), Vector3.zero, ink);
        }

        static Texture2D PencilPrint()
        {
            const int w = 384, h = 1024;
            var paint = PropMeshes.Fill(w, h, new Color32(255, 255, 255, 255));
            var ink = PropMeshes.InkOver(Palette.Accent);
            // "HB" and a short line of marks on every face, near the eraser end, running along the pencil.
            for (int face = 0; face < 6; face++)
            {
                int x = face * w / 6 + 18;
                PropMeshes.Print(paint, w, h, "HB", x, 140, 3, ink, true);
                PropMeshes.Print(paint, w, h, "2 0 1", x + 4, 240, 2, ink, true);
            }
            return PropMeshes.SaveTexture("PencilPrint", paint, w, h, TextureWrapMode.Repeat);
        }

        // ---- Ruler: 30 cm x 2.5 cm, centimetre and millimetre-ish marks, numbers every centimetre ------
        public static void Ruler(Transform parent, Vector3 position, float yaw, float length)
        {
            var material = Mat("ToonRuler", Palette.StoneWhite);
            material.SetTexture("_BaseMap", RulerMarks()); material.SetTextureScale("_BaseMap", Vector2.one); EditorUtility.SetDirty(material);
            var root = Root("Ruler", parent, position, Quaternion.Euler(0, yaw, 0));
            Piece("Plastic", PropMeshes.RoundedBox("Ruler", new Vector3(length, .16f, 1.85f), .06f, 2), root, new Vector3(0, .08f, 0), Vector3.zero, material);
        }

        static Texture2D RulerMarks()
        {
            const int w = 2048, h = 128, cm = 30;
            var paper = PropMeshes.Fill(w, h, new Color32(255, 255, 255, 255));
            var ink = PropMeshes.InkOver(Palette.StoneWhite);
            for (int mm = 1; mm < cm * 10; mm++)
            {
                if (mm % 5 != 0 && mm % 2 != 0) continue; // every 2 mm, and every half centimetre
                int x = Mathf.RoundToInt(mm * w / (cm * 10f));
                float length = mm % 50 == 0 ? .5f : mm % 10 == 0 ? .38f : mm % 5 == 0 ? .26f : .16f;
                int thick = mm % 10 == 0 ? 3 : 2;
                for (int py = h - 1; py > h - 1 - Mathf.RoundToInt(h * length); py--)
                    for (int dx = 0; dx < thick; dx++)
                        if (x + dx < w) paper[py * w + x + dx] = ink;
            }
            for (int c = 0; c <= cm; c++)
            {
                string label = c.ToString();
                int x = Mathf.RoundToInt(c * w / (float)cm) - label.Length * 6 / 2 * 2;
                PropMeshes.Print(paper, w, h, label, Mathf.Clamp(x, 2, w - 30), h - 1 - Mathf.RoundToInt(h * .42f), 2, ink);
            }
            return PropMeshes.SaveTexture("RulerMarks", paper, w, h);
        }

        // ---- Mug: 8 cm wide, 9 cm tall, hollow, with a looped handle and milky coffee inside -----------
        public static void Mug(Transform parent, Vector3 position, float yaw)
        {
            var root = Root("Mug", parent, position, Quaternion.Euler(0, yaw, 0));
            var glaze = Mat("ToonPlayerWhite", Palette.PlayerWhite, 2.5f);
            var latte = Mat("ToonLatte", Palette.RoomFloor, 0f);
            Piece("Cup", PropMeshes.Cup("MugCup", 40, 2.95f, 2.68f, 6.6f, .5f), root, Vector3.zero, Vector3.zero, glaze);
            Piece("Coffee", PropMeshes.Prism("MugCoffee", 40, 2.68f, .05f, true), root, new Vector3(0, 5.4f, 0), Vector3.zero, latte);
            // A half ring standing on the +z side: from the top of the wall, out, and back to the bottom.
            Piece("Handle", PropMeshes.Torus("MugHandle", 1.55f, .34f, 20, 10, 180), root, new Vector3(0, 3.5f, 2.75f), new Vector3(0, 0, 90), glaze);
        }

        // ---- Coin: 2.3 cm, with a raised rim and a face ---------------------------------------------
        public static void Coin(Transform parent, Vector3 position, Vector3 euler, string name = "Coin")
        {
            var face = Mat("ToonCoin", Palette.Accent);
            face.SetTexture("_BaseMap", CoinFace()); EditorUtility.SetDirty(face);
            var rim = Mat("ToonAccent", Palette.Accent);
            var root = Root(name, parent, position, Quaternion.Euler(euler));
            Piece("Disc", PropMeshes.Prism("CoinDisc", 40, .84f, .12f, true), root, Vector3.zero, Vector3.zero, face);
            Piece("Rim", PropMeshes.Torus("CoinRim", .8f, .045f, 40, 6), root, new Vector3(0, .12f, 0), Vector3.zero, rim);
        }

        static Texture2D CoinFace()
        {
            const int s = 256;
            var metal = PropMeshes.Fill(s, s, new Color32(255, 255, 255, 255));
            var ink = PropMeshes.InkOver(Palette.Accent);
            // A thin circle inside the rim, and "10" in the middle.
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    if (d > .72f && d < .75f) metal[y * s + x] = ink;
                }
            PropMeshes.Print(metal, s, s, "10", s / 2 - 34, s / 2 + 27, 6, ink);
            return PropMeshes.SaveTexture("CoinFace", metal, s, s);
        }

        // ---- Eraser: 6 x 2.3 x 1.2 cm, rounded, in a paper sleeve with a band ------------------------
        public static void Eraser(Transform parent, Vector3 position, float yaw)
        {
            var root = Root("Eraser", parent, position, Quaternion.Euler(0, yaw, 0));
            var rubber = Mat("ToonStoneWhite", Palette.StoneWhite, ToonLookSetup.StoneOutline);
            var sleeve = Mat("ToonPlayerWhite", Palette.PlayerWhite, 2.5f);
            var ink = Mat("ToonInk", Palette.Outline, 0f);
            Piece("Rubber", PropMeshes.RoundedBox("EraserRubber", new Vector3(1.7f, .9f, 4.4f), .16f), root, new Vector3(0, .45f, 0), Vector3.zero, rubber);
            Piece("Sleeve", PropMeshes.RoundedBox("EraserSleeve", new Vector3(1.78f, .96f, 2.9f), .1f), root, new Vector3(0, .45f, .55f), Vector3.zero, sleeve);
            Piece("Band", PropMeshes.RoundedBox("EraserBand", new Vector3(1.8f, .98f, .45f), .1f), root, new Vector3(0, .45f, .15f), Vector3.zero, rubber);
            Piece("Line", PropMeshes.RoundedBox("EraserLine", new Vector3(1.81f, .99f, .12f), .05f), root, new Vector3(0, .45f, 1.6f), Vector3.zero, ink);
        }

        // ---- Crayon: 9 cm x 8 mm, with a tip and the paper wrapper's lines ------------------------
        public static void Crayon(Transform parent, Vector3 position, float yaw, Material colour, string name = "Crayon")
        {
            var root = Root(name, parent, position, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, -90));
            var ink = Mat("ToonInk", Palette.Outline, 0f);
            Piece("Body", PropMeshes.Prism("CrayonBody", 16, .3f, 5.6f, true), root, Vector3.zero, Vector3.zero, colour);
            Piece("Tip", PropMeshes.Cone("CrayonTip", 16, .3f, .8f, .09f), root, new Vector3(0, 5.6f, 0), Vector3.zero, colour);
            var line = PropMeshes.Torus("CrayonLine", .3f, .035f, 24, 6);
            foreach (float y in new[] { .9f, 1.05f, 4.2f, 4.35f }) Piece("Wrapper Line", line, root, new Vector3(0, y, 0), Vector3.zero, ink);
        }

        // ---- Notepad: 9 x 13 cm, ruled pages, a spiral along the top ---------------------------------
        public static void Notepad(Transform parent, Vector3 position, float yaw)
        {
            var root = Root("Notepad", parent, position, Quaternion.Euler(0, yaw, 0));
            var cover = Mat("ToonPlayerWhite", Palette.PlayerWhite, 2.5f);
            var page = Mat("ToonNotePage", Palette.StoneWhite);
            page.SetTexture("_BaseMap", NoteLines()); EditorUtility.SetDirty(page);
            var ink = Mat("ToonInk", Palette.Outline, 0f);
            Piece("Back Cover", PropMeshes.RoundedBox("NoteCover", new Vector3(6.8f, .1f, 9.7f), .04f, 2), root, new Vector3(0, .05f, 0), Vector3.zero, cover);
            Piece("Pages", PropMeshes.RoundedBox("NotePages", new Vector3(6.5f, .45f, 9.4f), .05f, 2), root, new Vector3(0, .32f, -.05f), Vector3.zero, page);
            // Spiral rings across the top (+z) edge, each standing through the pages.
            var ring = PropMeshes.Torus("NoteRing", .32f, .045f, 20, 6);
            for (int i = 0; i < 10; i++) Piece("Ring", ring, root, new Vector3(-2.9f + i * .64f, .42f, 4.55f), new Vector3(0, 0, 90), ink);
        }

        static Texture2D NoteLines()
        {
            const int w = 256, h = 384;
            var paper = PropMeshes.Fill(w, h, new Color32(255, 255, 255, 255));
            var line = (Color32)new Color(Palette.PlayerWhite.r / Palette.StoneWhite.r, Palette.PlayerWhite.g / Palette.StoneWhite.g, Palette.PlayerWhite.b / Palette.StoneWhite.b);
            var margin = (Color32)new Color(Palette.PlayerBlack.r / Palette.StoneWhite.r, Palette.PlayerBlack.g / Palette.StoneWhite.g, Palette.PlayerBlack.b / Palette.StoneWhite.b);
            // Ruled lines about 6 mm apart (the pad is 13 cm): 21 of them, and a margin line.
            for (int i = 1; i < 21; i++) { int y = i * h / 21; for (int x = 0; x < w; x++) { paper[y * w + x] = line; } }
            for (int y = 0; y < h; y++) for (int dx = 0; dx < 2; dx++) paper[y * w + 40 + dx] = margin;
            return PropMeshes.SaveTexture("NoteLines", paper, w, h);
        }

        // ---- Toy blocks: 3 cm wooden cubes with rounded edges and a letter on each face --------------
        public static void Blocks(Transform parent, Vector3 position, float yaw)
        {
            var root = Root("Blocks", parent, position, Quaternion.Euler(0, yaw, 0));
            var mesh = PropMeshes.RoundedBox("ToyBlock", Vector3.one * 2.2f, .2f, 3);
            Piece("Block A", mesh, root, new Vector3(0, 1.1f, 0), Vector3.zero, LetterBlock("A", Palette.PlayerBlack));
            Piece("Block B", mesh, root, new Vector3(.15f, 3.3f, -.1f), new Vector3(0, 14, 0), LetterBlock("B", Palette.Accent));
            Piece("Block C", mesh, root, new Vector3(-.1f, 5.5f, .1f), new Vector3(0, -9, 0), LetterBlock("C", Palette.BoardDark));
        }

        static Material LetterBlock(string letter, Color colour)
        {
            const int s = 128;
            var wood = PropMeshes.Fill(s, s, new Color32(255, 255, 255, 255));
            var ink = PropMeshes.InkOver(colour);
            // An engraved square border and the letter.
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                    if ((x >= 14 && x <= 17 || x >= s - 18 && x <= s - 15) && y >= 14 && y <= s - 15 || (y >= 14 && y <= 17 || y >= s - 18 && y <= s - 15) && x >= 14 && x <= s - 15) wood[y * s + x] = ink;
            PropMeshes.Print(wood, s, s, letter, s / 2 - 25, s / 2 + 35, 10, ink);
            var material = Mat("ToonBlock" + letter, colour);
            material.SetTexture("_BaseMap", PropMeshes.SaveTexture("Block" + letter, wood, s, s)); EditorUtility.SetDirty(material);
            return material;
        }

        // ---- Die: 2.4 cm, rounded, pips on every face (opposite faces add up to 7) --------------------
        public static void Die(Transform parent, Vector3 position, float yaw)
        {
            var root = Root("Die", parent, position, Quaternion.Euler(0, yaw, 0));
            var body = Mat("ToonStoneWhite", Palette.StoneWhite, ToonLookSetup.StoneOutline);
            var ink = Mat("ToonInk", Palette.Outline, 0f);
            const float size = 1.8f, half = size / 2;
            Piece("Cube", PropMeshes.RoundedBox("Die", Vector3.one * size, .3f), root, new Vector3(0, half, 0), Vector3.zero, body);
            var pip = PropMeshes.Prism("DiePip", 20, .17f, .04f, true);
            var faces = new (Vector3 normal, int count)[] { (Vector3.up, 5), (Vector3.down, 2), (Vector3.forward, 1), (Vector3.back, 6), (Vector3.right, 3), (Vector3.left, 4) };
            foreach (var (normal, count) in faces)
            {
                var rotation = Quaternion.FromToRotation(Vector3.up, normal);
                foreach (var spot in Pips(count))
                {
                    var local = rotation * new Vector3(spot.x * .48f, half - .025f, spot.y * .48f);
                    var piece = Piece("Pip", pip, root, new Vector3(0, half, 0) + local, Vector3.zero, ink);
                    piece.localRotation = rotation;
                }
            }
        }

        static Vector2[] Pips(int n)
        {
            switch (n)
            {
                case 1: return new[] { Vector2.zero };
                case 2: return new[] { new Vector2(-1, -1), new Vector2(1, 1) };
                case 3: return new[] { new Vector2(-1, -1), Vector2.zero, new Vector2(1, 1) };
                case 4: return new[] { new Vector2(-1, -1), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1) };
                case 5: return new[] { new Vector2(-1, -1), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), Vector2.zero };
                default: return new[] { new Vector2(-1, -1), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, 0), new Vector2(1, 0) };
            }
        }
    }
}
