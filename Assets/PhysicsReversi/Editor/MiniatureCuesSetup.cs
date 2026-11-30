using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Scale cues for the miniature look (2026-12-01, trial). Everyday things everyone knows the size of,
    // a wood grain at real-desk fineness, and a camera that looks down more steeply with a wider lens.
    // Real sizes use one stone (2.6 units) as a real reversi stone (about 3.5 cm): 1 unit ~ 1.35 cm.
    // Decor only: nothing here has a collider. Each menu can be run again; it rebuilds what it made.
    public static class MiniatureCuesSetup
    {
        const string SceneName = "PhysicsReversiToon";
        const string GroupName = "Desk Things";
        const string GrainPath = "Assets/PhysicsReversi/WalkAssets/Toon/TableGrain.png";
        // One repeat of the grain texture covers this many world units of the table.
        const float GrainTileWorld = 20f;

        static bool Ready(out UnityEngine.SceneManagement.Scene scene)
        {
            scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return false; }
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return false; }
            return true;
        }

        // ---- 0. A desk of real size, with the old table top as a play mat on it -------------------

        const string DeskName = "Desk";
        const string MatGridPath = "Assets/PhysicsReversi/WalkAssets/Toon/MatGrid.png";
        // The desk (about 69 x 120 cm, a real desk's depth) around the mat: x is depth (camera side +), z is
        // width. Its back stands against the room's wall, which the menu moves up to it; its front edge shows
        // at the bottom of the picture, with the floor beyond it (2026-12-01).
        const float DeskBack = -26.5f, DeskFront = 24.5f, DeskHalfWidth = 44f, DeskThickness = 1.6f;
        // One repeat of the mat grid covers 10 cm.
        const float MatGridTileWorld = 7.4f;

        [MenuItem("Physics Reversi/Walk/Make Real Desk (Trial)")]
        public static void MakeRealDesk()
        {
            if (!Ready(out var scene)) return;
            var shader = Shader.Find(ToonLookSetup.ShaderName);
            var mat = GameObject.Find("Walkable surrounding floor");
            if (shader == null || mat == null) { Debug.LogError("The toon shader or the table top is missing."); return; }
            var matBounds = mat.GetComponent<Collider>().bounds;
            float deskTop = matBounds.min.y; // the mat lies on the desk

            // The old table top becomes a play mat: lavender with a faint cutting-mat grid (1 cm and 5 cm).
            WriteMatGrid();
            var matMaterial = Existing(shader, "ToonMat", Palette.Rug, 2f);
            matMaterial.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(MatGridPath));
            matMaterial.SetTextureScale("_BaseMap", new Vector2(matBounds.size.x / MatGridTileWorld, matBounds.size.z / MatGridTileWorld));
            EditorUtility.SetDirty(matMaterial);
            var matRenderer = mat.GetComponent<Renderer>();
            Undo.RecordObject(matRenderer, "Make real desk"); matRenderer.sharedMaterial = matMaterial;

            // Stones that leave the mat go back to the reserve, as they did when they fell off the table.
            var authority = Object.FindAnyObjectByType<CarryAuthority>();
            if (authority != null) { Undo.RecordObject(authority, "Make real desk"); authority.playArea = mat.GetComponent<Collider>(); }
            // The desk sits below the board's focus band; keep it sharp in the miniature look.
            var lens = Object.FindAnyObjectByType<MiniatureLens>();
            // Tilt-shift: the band across the screen at the board's depth stays sharp; the desk above and
            // below it (farther and nearer) goes soft quickly. Left and right at that depth stay sharp.
            if (lens != null)
            {
                Undo.RecordObject(lens, "Make real desk");
                // Half strength (2026-12-01): a camera this close to a desk would still be mostly in focus,
                // so the desk itself is told by the things around it; the blur only softens the distance.
                lens.tableOffset = .6f; lens.nearFalloff = 5f; lens.farFalloff = 8f; lens.spread = 4f; lens.strength = .5f;
            }

            // The toy room's apron and legs were sized for the old table; the desk brings its own.
            var room = GameObject.Find("Toy Room");
            if (room != null)
                foreach (Transform child in room.GetComponentsInChildren<Transform>(true))
                    if (child != null && child.parent == room.transform && (child.name == "Apron" || child.name == "Leg"))
                        Undo.DestroyObjectImmediate(child.gameObject);

            foreach (var root in scene.GetRootGameObjects()) if (root.name == DeskName) Undo.DestroyObjectImmediate(root);
            var desk = new GameObject(DeskName);
            Undo.RegisterCreatedObjectUndo(desk, "Make real desk");
            var wood = AssetDatabase.LoadAssetAtPath<Material>(ToonLookSetup.Folder + "/ToonTable.mat");
            var edge = Existing(shader, "ToonTableEdge", Palette.TableEdge, 0f);
            float depth = DeskFront - DeskBack, width = DeskHalfWidth * 2, centreX = (DeskBack + DeskFront) / 2;
            var top = Part("Desk Top", PrimitiveType.Cube, desk.transform, new Vector3(centreX, deskTop - DeskThickness / 2, 0), new Vector3(depth, DeskThickness, width), wood, Vector3.zero);
            top.gameObject.AddComponent<BoxCollider>(); // something under a stone that slips off the mat before it is sent back
            if (wood != null) { wood.SetTextureScale("_BaseMap", new Vector2(depth / GrainTileWorld, width / GrainTileWorld)); EditorUtility.SetDirty(wood); }
            float underY = deskTop - DeskThickness, floorY = matBounds.max.y - 12; // the toy room's floor
            Part("Apron", PrimitiveType.Cube, desk.transform, new Vector3(centreX, underY - .6f, 0), new Vector3(depth - 1, 1.2f, width - 1), edge, Vector3.zero);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float legTop = underY - 1.2f, height = legTop - floorY;
                    Part("Leg", PrimitiveType.Cylinder, desk.transform, new Vector3(centreX + sx * (depth / 2 - 2.5f), floorY + height / 2, sz * (DeskHalfWidth - 2.5f)), new Vector3(2.4f, height / 2, 2.4f), edge, Vector3.zero);
                }

            // The desk meets the wall: the toy room's wall, baseboard and window move up to the desk's back
            // (the wall's face to DeskBack), and the window rises to sit above the desk top, not inside it.
            var wall = GameObject.Find("Toy Room/Wall");
            if (wall != null)
            {
                float face = wall.GetComponent<Renderer>().bounds.max.x, shift = DeskBack - face;
                foreach (var name in new[] { "Wall", "Baseboard", "Window" })
                {
                    var part = GameObject.Find("Toy Room/" + name);
                    if (part == null) continue;
                    Undo.RecordObject(part.transform, "Make real desk");
                    part.transform.position += new Vector3(shift, 0, 0);
                }
            }
            var window = GameObject.Find("Toy Room/Window");
            if (window != null) { Undo.RecordObject(window.transform, "Make real desk"); var p = window.transform.position; p.y = deskTop + 6f; window.transform.position = p; }

            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            AddDeskThings();
            Debug.Log($"Real desk: {depth} x {width} units under the play mat; stones leaving the mat return to the reserve.");
        }

        static void WriteMatGrid()
        {
            const int size = 512;
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    // Ten 1 cm cells per repeat; every fifth line (5 cm) a little stronger.
                    int cx = px % (size / 10), cy = py % (size / 10);
                    bool five = px % (size / 2) < 2 || py % (size / 2) < 2;
                    bool one = cx < 1 || cy < 1;
                    float shade = five ? .86f : one ? .93f : 1f;
                    byte c = (byte)Mathf.RoundToInt(255 * shade);
                    pixels[py * size + px] = new Color32(c, c, c, 255);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(MatGridPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(MatGridPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(MatGridPath);
            importer.wrapMode = TextureWrapMode.Repeat; importer.mipmapEnabled = true; importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        // ---- 1. Everyday things at their real size -------------------------------------------------

        [MenuItem("Physics Reversi/Walk/Add Desk Things (Trial)")]
        public static void AddDeskThings()
        {
            if (!Ready(out var scene)) return;
            var shader = Shader.Find(ToonLookSetup.ShaderName);
            var top = GameObject.Find("Walkable surrounding floor");
            if (shader == null || top == null) { Debug.LogError("The toon shader or the table top is missing."); return; }
            foreach (var root in scene.GetRootGameObjects()) if (root.name == GroupName) Undo.DestroyObjectImmediate(root);
            var group = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(group, "Add desk things");

            // The existing toy materials are only loaded: ToonLookSetup.Toon would reset values other menus
            // set on them (the face's extra ambient). Only the coffee's colour is new.
            var yellow = Existing(shader, "ToonAccent", Palette.Accent, 2f);
            var coral = Existing(shader, "ToonPlayerBlack", Palette.PlayerBlack, 2.5f);
            var sky = Existing(shader, "ToonPlayerWhite", Palette.PlayerWhite, 2.5f);
            var milk = Existing(shader, "ToonStoneWhite", Palette.StoneWhite, ToonLookSetup.StoneOutline);
            var ink = Existing(shader, "ToonInk", Palette.Outline, 0f);
            var wood = Existing(shader, "ToonFace", Palette.Face, 2.5f);
            var latte = Existing(shader, "ToonLatte", Palette.RoomFloor, 0f);

            // On the real desk (Make Real Desk) the things lie on the desk around the play mat; without it,
            // in the strips of the table top beyond the reserves.
            var deskTop = GameObject.Find(DeskName + "/Desk Top");
            bool onDesk = deskTop != null;
            float y = onDesk ? deskTop.GetComponent<Renderer>().bounds.max.y : top.GetComponent<Renderer>().bounds.max.y;
            float side = onDesk ? 29.7f : 26.95f; // the pencil and ruler's distance from the middle (z)

            // A yellow pencil (17.5 cm) beside the black side, at the board's depth so it stays sharp and no HUD covers it.
            var pencil = Empty("Pencil", group.transform, new Vector3(-5.2f, y + .28f, -side), 90);
            Part("Body", PrimitiveType.Cylinder, pencil, Vector3.zero, new Vector3(.55f, 5.6f, .55f), yellow, new Vector3(90, 0, 0));
            Part("Ferrule", PrimitiveType.Cylinder, pencil, new Vector3(0, 0, -5.9f), new Vector3(.58f, .35f, .58f), milk, new Vector3(90, 0, 0));
            Part("Eraser", PrimitiveType.Cylinder, pencil, new Vector3(0, 0, -6.6f), new Vector3(.55f, .4f, .55f), coral, new Vector3(90, 0, 0));
            Part("Wood", PrimitiveType.Sphere, pencil, new Vector3(0, 0, 6.2f), new Vector3(.55f, .55f, 1.8f), wood, Vector3.zero);
            Part("Lead", PrimitiveType.Sphere, pencil, new Vector3(0, 0, 7.05f), new Vector3(.16f, .16f, .45f), ink, Vector3.zero);

            // A mug (8 cm wide, 9 cm tall) of milky coffee in the far right corner.
            var mug = Empty("Mug", group.transform, onDesk ? new Vector3(-19f, y, 34.5f) : new Vector3(-18.6f, y, 20.2f), 0);
            Part("Cup", PrimitiveType.Cylinder, mug, new Vector3(0, 3.3f, 0), new Vector3(5.9f, 3.3f, 5.9f), sky, Vector3.zero);
            Part("Coffee", PrimitiveType.Cylinder, mug, new Vector3(0, 6.62f, 0), new Vector3(5.1f, .02f, 5.1f), latte, Vector3.zero);
            Part("Handle", PrimitiveType.Capsule, mug, new Vector3(0, 3.4f, -3.6f), new Vector3(.9f, 1.7f, .9f), sky, Vector3.zero);

            // Two coins (2.3 cm), a little smaller than a stone, near the pencil's far end.
            Vector3 coin = onDesk ? new Vector3(-15.5f, y, -31.6f) : new Vector3(-17.2f, y, -20.4f);
            Part("Coin", PrimitiveType.Cylinder, group.transform, coin + new Vector3(0, .06f, 0), new Vector3(1.7f, .06f, 1.7f), yellow, Vector3.zero);
            Part("Coin", PrimitiveType.Cylinder, group.transform, coin + new Vector3(.8f, .18f, -1f), new Vector3(1.7f, .06f, 1.7f), yellow, new Vector3(4, 0, 0));

            // A 30 cm ruler with centimetre marks beside the white side: the plainest scale cue.
            var rulerMat = RulerMaterial(shader);
            Part("Ruler", PrimitiveType.Cube, group.transform, new Vector3(0, y + .08f, side), new Vector3(RulerLength, .15f, 1.85f), rulerMat, Vector3.zero);

            if (onDesk)
            {
                // A stack of three books (A5, 21 x 15 cm) in the far left corner of the desk.
                var books = Empty("Books", group.transform, new Vector3(-18f, y, -36.5f), -12);
                Part("Book", PrimitiveType.Cube, books, new Vector3(0, .75f, 0), new Vector3(11.1f, 1.5f, 15.5f), coral, Vector3.zero);
                Part("Pages", PrimitiveType.Cube, books, new Vector3(.25f, .75f, 0), new Vector3(10.7f, 1.3f, 15.3f), milk, Vector3.zero);
                Part("Book", PrimitiveType.Cube, books, new Vector3(.3f, 2.25f, .2f), new Vector3(10.4f, 1.5f, 14.6f), Existing(shader, "ToonBlockMint", Palette.BoardDark, 2f), new Vector3(0, 7, 0));
                Part("Book", PrimitiveType.Cube, books, new Vector3(-.2f, 3.6f, -.3f), new Vector3(10f, 1.2f, 14f), yellow, new Vector3(0, -5, 0));
                // A pen pot (7 cm wide, 10 cm tall) with two pencils and a crayon standing in it, left of the mug.
                var pot = Empty("Pen Pot", group.transform, new Vector3(-22.5f, y, 29.5f), 0);
                Part("Pot", PrimitiveType.Cylinder, pot, new Vector3(0, 3.7f, 0), new Vector3(5.2f, 3.7f, 5.2f), coral, Vector3.zero);
                Part("Pencil", PrimitiveType.Cylinder, pot, new Vector3(-.8f, 8.2f, .4f), new Vector3(.55f, 5f, .55f), yellow, new Vector3(6, 0, -8));
                Part("Pencil", PrimitiveType.Cylinder, pot, new Vector3(.9f, 8f, -.6f), new Vector3(.55f, 4.8f, .55f), sky, new Vector3(-7, 0, 9));
                Part("Crayon", PrimitiveType.Cylinder, pot, new Vector3(.2f, 7.4f, 1.1f), new Vector3(.6f, 4f, .6f), Existing(shader, "ToonBlockMint", Palette.BoardDark, 2f), new Vector3(10, 0, 3));
            }

            // A white eraser (6 cm) in a blue sleeve, near the ruler's near end.
            var eraser = Empty("Eraser", group.transform, onDesk ? new Vector3(14.5f, y, 32.2f) : new Vector3(17.6f, y, 19.6f), 24);
            Part("Rubber", PrimitiveType.Cube, eraser, new Vector3(0, .45f, 0), new Vector3(1.7f, .9f, 4.4f), milk, Vector3.zero);
            Part("Sleeve", PrimitiveType.Cube, eraser, new Vector3(0, .46f, .5f), new Vector3(1.76f, .94f, 2.8f), sky, Vector3.zero);

            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Desk things placed under " + GroupName + ".");
        }

        // 30 cm at 1 unit ~ 1.35 cm.
        const float RulerLength = 22.2f;
        const string RulerPath = "Assets/PhysicsReversi/WalkAssets/Toon/RulerMarks.png";

        // Milk plastic with marks in the outline colour: a long mark every 5 cm, a middle one every
        // centimetre, a short one every half centimetre, along the edge nearer the board.
        static Material RulerMaterial(Shader shader)
        {
            const int width = 1024, height = 64, cm = 30;
            var pixels = new Color32[width * height];
            // The texture multiplies the milk base colour, so the marks are the outline colour divided by milk.
            var mark = new Color(Palette.Outline.r / Palette.StoneWhite.r, Palette.Outline.g / Palette.StoneWhite.g, Palette.Outline.b / Palette.StoneWhite.b);
            Color32 paper = Color.white, ink = mark;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = paper;
            for (int half = 1; half < cm * 2; half++)
            {
                int x = Mathf.RoundToInt(half * width / (cm * 2f));
                float length = half % 10 == 0 ? .55f : half % 2 == 0 ? .38f : .22f;
                int thick = half % 10 == 0 ? 3 : 2;
                for (int py = 0; py < Mathf.RoundToInt(height * length); py++)
                    for (int dx = 0; dx < thick; dx++)
                        if (x + dx < width) pixels[py * width + x + dx] = ink;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(RulerPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(RulerPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(RulerPath);
            importer.wrapMode = TextureWrapMode.Clamp; importer.mipmapEnabled = true; importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var material = Existing(shader, "ToonRuler", Palette.StoneWhite, 2f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RulerPath));
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Existing(Shader shader, string name, Color colour, float outline) =>
            AssetDatabase.LoadAssetAtPath<Material>(ToonLookSetup.Folder + "/" + name + ".mat")
            ?? ToonLookSetup.Toon(shader, name, colour, outline);

        static Transform Empty(string name, Transform parent, Vector3 position, float yaw)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false); obj.transform.localPosition = position; obj.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            return obj.transform;
        }

        // Boxes and cylinders take the outline meshes (corners joined), as Polish Toon Look gives the toys.
        static Transform Part(string name, PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 euler)
        {
            var obj = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(obj.GetComponent<Collider>()); // decor never touches the game
            obj.name = name; obj.isStatic = true;
            obj.transform.SetParent(parent, false); obj.transform.localPosition = position; obj.transform.localScale = scale;
            obj.transform.localRotation = Quaternion.Euler(euler);
            var outlineMesh = shape == PrimitiveType.Cube ? "OutlineCube" : shape == PrimitiveType.Cylinder ? "OutlineCylinder" : null;
            if (outlineMesh != null)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ToonLookSetup.Folder + "/" + outlineMesh + ".asset");
                if (mesh != null) obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            }
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }

        // ---- 2. Wood grain at real-desk fineness ---------------------------------------------------

        [MenuItem("Physics Reversi/Walk/Add Table Grain (Trial)")]
        public static void AddTableGrain()
        {
            if (!Ready(out var scene)) return;
            var top = GameObject.Find("Walkable surrounding floor");
            if (top == null) { Debug.LogError("The table top is missing."); return; }
            WriteGrainTexture();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(GrainPath);
            var material = top.GetComponent<Renderer>().sharedMaterial;
            Undo.RecordObject(material, "Add table grain");
            var size = top.GetComponent<Renderer>().bounds.size;
            material.SetTexture("_BaseMap", texture);
            // Planks run along the table's long side (z); the texture's v runs along the planks.
            material.SetTextureScale("_BaseMap", new Vector2(size.x / GrainTileWorld, size.z / GrainTileWorld));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("Table grain on " + material.name + ".");
        }

        // White with faint grain lines (about 7 mm apart) and plank seams (about 9 cm apart), tinted by
        // the material's palette colour. It only multiplies, so the table stays the palette's cream.
        static void WriteGrainTexture()
        {
            const int size = 512;
            const float planks = 3;        // seams per repeat: 20 units / 3 ~ 6.7 units ~ 9 cm
            const float lines = 40;        // grain lines per repeat: 20 / 40 = 0.5 units ~ 7 mm
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float u = px / (float)size, v = py / (float)size;
                    float plank = Mathf.Floor(u * planks);
                    // Each plank's grain wanders on its own, so the seams read as separate boards.
                    float wander = Mathf.Sin(v * Mathf.PI * 2 * 2 + plank * 1.7f) * .018f + Mathf.Sin(v * Mathf.PI * 2 * 5 + plank * 3.1f) * .006f;
                    float g = Mathf.Repeat((u + wander) * lines + plank * .37f, 1f);
                    float line = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(g - .5f) * 2) ; // 1 at a line's centre
                    float shade = 1 - .045f * Mathf.Pow(line, 6);
                    float seamDist = Mathf.Abs(Mathf.Repeat(u * planks + .5f, 1f) - .5f) / planks * size; // pixels to the nearest seam
                    if (seamDist < 1.5f) shade *= .86f;
                    byte c = (byte)Mathf.RoundToInt(255 * shade);
                    pixels[py * size + px] = new Color32(c, c, c, 255);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(GrainPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(GrainPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GrainPath);
            importer.wrapMode = TextureWrapMode.Repeat; importer.mipmapEnabled = true; importer.anisoLevel = 4;
            importer.sRGBTexture = true; importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        // ---- 3. A steeper, wider camera -----------------------------------------------------------

        // Before (2026-12-01): position (27.7, 37.4, 0), looking 56 degrees down, field of view 40.
        // With the desk against the wall (2026-12-01): pitch 58, distance 53, aimed 5 nearer than the board's
        // centre, so the wall shows at the top and the desk's front edge, with the floor beyond, at the bottom.
        public static float CameraPitch = 58f, CameraFov = 50f, CameraDistance = 53f;
        public static Vector3 CameraAim = new Vector3(5f, -.5f, 0);

        [MenuItem("Physics Reversi/Walk/Set Miniature Camera (Trial)")]
        public static void SetCamera()
        {
            if (!Ready(out var scene)) return;
            var camera = Camera.main;
            Undo.RecordObject(camera.transform, "Set miniature camera"); Undo.RecordObject(camera, "Set miniature camera");
            // The board's near side is +x (black on the left), as the current camera looks along -x.
            var rotation = Quaternion.Euler(CameraPitch, -90, 0);
            camera.transform.SetPositionAndRotation(CameraAim - rotation * Vector3.forward * CameraDistance, rotation);
            camera.fieldOfView = CameraFov;
            // A slow hand-held drift around this pose while playing.
            if (camera.GetComponent<CameraDrift>() == null) Undo.AddComponent<CameraDrift>(camera.gameObject);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"Miniature camera: pitch {CameraPitch}, fov {CameraFov}, distance {CameraDistance}, at {camera.transform.position}.");
        }
    }
}
