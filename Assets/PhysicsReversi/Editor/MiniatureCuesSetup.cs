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

            float y = top.GetComponent<Renderer>().bounds.max.y;
            DeskProps.Begin(shader);

            // The toys on the table top that Build Toy Room used to make from plain boxes and cylinders are
            // rebuilt here with detail, where they stood (or where they were written to stand).
            var room = GameObject.Find("Toy Room");
            Pose Take(string name, Vector3 fallback, float yaw)
            {
                var found = room != null ? room.transform.Find(name) : null;
                if (found == null) return new Pose(fallback, Quaternion.Euler(0, yaw, 0));
                var pose = new Pose(found.position, Quaternion.Euler(0, found.eulerAngles.y, 0));
                Undo.DestroyObjectImmediate(found.gameObject);
                return pose;
            }
            var blocks = Take("Blocks", new Vector3(-18.8f, y, -24.8f), 18);
            var die = Take("Die", new Vector3(18.8f, y, 24.8f), 27);
            var notebook = Take("Notebook", new Vector3(18.8f, y, -24.2f), -14);
            while (room != null && room.transform.Find("Crayon") != null) Undo.DestroyObjectImmediate(room.transform.Find("Crayon").gameObject);

            DeskProps.Blocks(group.transform, new Vector3(blocks.position.x, y, blocks.position.z), blocks.rotation.eulerAngles.y);
            DeskProps.Die(group.transform, new Vector3(die.position.x, y, die.position.z), die.rotation.eulerAngles.y);
            // The notepad is larger than the old notebook, so it sits a little inward, clear of the table edge;
            // two crayons lie on it.
            var pad = new Vector3(18.1f, y, -22.7f);
            DeskProps.Notepad(group.transform, pad, notebook.rotation.eulerAngles.y);
            DeskProps.Crayon(group.transform, pad + new Vector3(-1.6f, .85f, -1.5f), 35, AssetDatabase.LoadAssetAtPath<Material>(ToonLookSetup.Folder + "/ToonPlayerBlack.mat"));
            DeskProps.Crayon(group.transform, pad + new Vector3(-.2f, .85f, -.3f), 70, AssetDatabase.LoadAssetAtPath<Material>(ToonLookSetup.Folder + "/ToonBlockMint.mat"));

            // A yellow pencil (about 18 cm) in the strip between the black reserve and the table's left edge:
            // at the board's depth it stays sharp, and no HUD covers it there. Its eraser end is at the root.
            DeskProps.Pencil(group.transform, new Vector3(-11.9f, y + .26f, -26.95f), 0);
            // A 30 cm ruler with centimetre marks and numbers in the strip beyond the white reserve.
            DeskProps.Ruler(group.transform, new Vector3(0, y, 26.95f), 0, RulerLength);
            // A mug (8 cm wide, 9 cm tall) of milky coffee in the far right corner, its handle toward the camera.
            DeskProps.Mug(group.transform, new Vector3(-18.6f, y, 20.2f), 150);
            // Two coins (2.3 cm), a little smaller than a stone, by the blocks in the far left corner.
            // Turned so their "10" reads upright from the camera, which looks along -x.
            DeskProps.Coin(group.transform, new Vector3(-17.2f, y, -20.4f), new Vector3(0, -80, 0));
            DeskProps.Coin(group.transform, new Vector3(-16.4f, y + .12f, -21.4f), new Vector3(4, -105, 0));
            // A rounded eraser (6 cm) in a banded sleeve, in the near right corner beyond the white reserve.
            DeskProps.Eraser(group.transform, new Vector3(17.6f, y, 19.6f), 24);

            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Desk things placed under " + GroupName + ".");
        }

        // 30 cm at 1 unit ~ 1.35 cm.
        const float RulerLength = 22.2f;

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

        // ---- 2b. Floorboards under the table -------------------------------------------------------

        const string FloorPath = "Assets/PhysicsReversi/WalkAssets/Toon/Floorboards.png";
        // One repeat of the floor texture: four boards across (12 cm each) and one board's run along.
        const float FloorTileWorld = 35.6f;

        // Takes away the rug under the table and gives the room's floor real floorboards: 12 cm wide,
        // about 90 cm long with staggered end joints, a little lighter or darker board by board, with
        // grain along them. The texture only multiplies the palette's floor colour (2026-12-01).
        [MenuItem("Physics Reversi/Walk/Add Floorboards (Trial)")]
        public static void AddFloorboards()
        {
            if (!Ready(out var scene)) return;
            var floor = GameObject.Find("Toy Room/Room Floor");
            if (floor == null) { Debug.LogError("The toy room's floor is missing (Build Toy Room)."); return; }
            var rug = GameObject.Find("Toy Room/Rug");
            if (rug != null) Undo.DestroyObjectImmediate(rug);
            WriteFloorTexture();
            var material = floor.GetComponent<Renderer>().sharedMaterial;
            Undo.RecordObject(material, "Add floorboards");
            var size = floor.GetComponent<Renderer>().bounds.size;
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FloorPath));
            material.SetTextureScale("_BaseMap", new Vector2(size.x / FloorTileWorld, size.z / FloorTileWorld));
            EditorUtility.SetDirty(material);
            // The floor, 12 units below the table, softens about two thirds of the way (into the wide blur a
            // little) instead of all the way, so the boards still read as floorboards, out of focus.
            var lens = Object.FindAnyObjectByType<MiniatureLens>();
            if (lens != null) { Undo.RecordObject(lens, "Add floorboards"); lens.belowFalloff = 18f; }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Floorboards on " + material.name + "; the rug is gone.");
        }

        static void WriteFloorTexture()
        {
            const int size = 1024, boards = 4;
            var random = new System.Random(7);
            // Each board: a shade, and where its end joint falls along v (staggered from its neighbours).
            var shade = new float[boards]; var joint = new float[boards];
            for (int i = 0; i < boards; i++) { shade[i] = .93f + (float)random.NextDouble() * .07f; joint[i] = (i * .37f + .11f) % 1f; }
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float u = px / (float)size, v = py / (float)size;
                    int board = Mathf.Min(boards - 1, (int)(u * boards));
                    float across = u * boards - board; // 0..1 across this board
                    float along = Mathf.Repeat(v - joint[board], 1f);
                    // Grain: fine wavy lines along the board, each board with its own pattern.
                    float wander = Mathf.Sin(v * Mathf.PI * 2 * 3 + board * 2.1f) * .06f + Mathf.Sin(v * Mathf.PI * 2 * 11 + board) * .015f;
                    float g = Mathf.Repeat((across + wander) * 9 + board * .31f, 1f);
                    float grain = Mathf.Pow(Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(g - .5f) * 2), 5) * .07f;
                    float c = shade[board] * (1 - grain);
                    // Seams between boards (long sides) and the end joints, a pixel or two of shadow.
                    float sideDist = Mathf.Min(across, 1 - across) * size / boards;
                    float endDist = Mathf.Min(along, 1 - along) * size;
                    if (sideDist < 2.5f) c *= .72f; else if (sideDist < 4f) c *= .9f;
                    if (endDist < 2f) c *= .74f;
                    byte b = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(c));
                    pixels[py * size + px] = new Color32(b, b, b, 255);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(FloorPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(FloorPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(FloorPath);
            importer.wrapMode = TextureWrapMode.Repeat; importer.mipmapEnabled = true; importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        // ---- 3. A steeper, wider camera -----------------------------------------------------------

        // Before (2026-12-01): position (27.7, 37.4, 0), looking 56 degrees down, field of view 40.
        public static float CameraPitch = 66f, CameraFov = 50f, CameraDistance = 40f;
        // Where the camera aims: a little nearer than the board's centre so the table's front edge shows.
        public static Vector3 CameraAim = new Vector3(1.5f, -.5f, 0);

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
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"Miniature camera: pitch {CameraPitch}, fov {CameraFov}, distance {CameraDistance}, at {camera.transform.position}.");
        }
    }
}
