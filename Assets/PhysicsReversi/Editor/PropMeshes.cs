using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PhysicsReversi.Editor
{
    // Small procedural shapes for the desk things (2026-12-01): prisms, cones, cups, rings and rounded
    // boxes, which Unity's primitives lack. Each mesh carries in UV3 the normal averaged over vertices at
    // the same position, as ToonLit's outline pass expects (ToonPolishSetup.SmoothOutlines), so the
    // outline does not split at hard edges. Also a tiny bitmap font for printing marks onto textures.
    // Meshes are saved under WalkAssets/Toon/Props and rebuilt when asked for again.
    public static class PropMeshes
    {
        public const string Folder = "Assets/PhysicsReversi/WalkAssets/Toon/Props";

        sealed class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            public int Add(Vector3 position, Vector3 normal, Vector2 texcoord)
            {
                v.Add(position); n.Add(normal.normalized); uv.Add(texcoord); return v.Count - 1;
            }
            // Unity draws the side where cross(b - a, c - a) points; the winding is turned to face the
            // normals given, so the shapes below need not get it right by hand.
            public void Tri(int a, int b, int c)
            {
                var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(face, n[a] + n[b] + n[c]) < 0) { int s = b; b = c; c = s; }
                t.Add(a); t.Add(b); t.Add(c);
            }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        }

        static Mesh Save(string name, Builder b)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/PhysicsReversi/WalkAssets/Toon", "Props");
            string path = Folder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetUVs(0, b.uv); mesh.SetTriangles(b.t, 0);
            // The outline's normal: the average of the normals at the same position.
            var sums = new Dictionary<Vector3Int, Vector3>();
            System.Func<Vector3, Vector3Int> key = p => Vector3Int.RoundToInt(p * 10000);
            for (int i = 0; i < b.v.Count; i++) { sums.TryGetValue(key(b.v[i]), out var s); sums[key(b.v[i])] = s + b.n[i]; }
            var smooth = new Vector3[b.v.Count];
            for (int i = 0; i < b.v.Count; i++) smooth[i] = sums[key(b.v[i])].normalized;
            mesh.SetUVs(3, smooth);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // A prism along +Y from y = 0 to length, radius to the corners. Smooth sides for many sides (a
        // crayon), flat faces for few (a hexagonal pencil). u runs around (0..1), v along the length.
        public static Mesh Prism(string name, int sides, float radius, float length, bool smooth)
        {
            var b = new Builder();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius, p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                Vector3 face = ((p0 + p1) * .5f).normalized;
                Vector3 n0 = smooth ? p0.normalized : face, n1 = smooth ? p1.normalized : face;
                float u0 = i / (float)sides, u1 = (i + 1) / (float)sides;
                int a = b.Add(p0, n0, new Vector2(u0, 0)), c = b.Add(p1, n1, new Vector2(u1, 0));
                int d = b.Add(p1 + Vector3.up * length, n1, new Vector2(u1, 1)), e = b.Add(p0 + Vector3.up * length, n0, new Vector2(u0, 1));
                b.Quad(a, e, d, c);
            }
            Cap(b, sides, radius, 0, -1); Cap(b, sides, radius, length, 1);
            return Save(name, b);
        }

        static void Cap(Builder b, int sides, float radius, float y, int facing)
        {
            int centre = b.Add(new Vector3(0, y, 0), Vector3.up * facing, new Vector2(.5f, .5f));
            int first = b.v.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                b.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius), Vector3.up * facing, new Vector2(.5f + Mathf.Cos(a) * .5f, .5f + Mathf.Sin(a) * .5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int p = first + i, q = first + (i + 1) % sides;
                if (facing > 0) b.Tri(centre, q, p); else b.Tri(centre, p, q);
            }
        }

        // A cone (or a cut cone, tipRadius > 0) along +Y from the base at y = 0, without a base cap.
        public static Mesh Cone(string name, int sides, float radius, float length, float tipRadius = 0)
        {
            var b = new Builder();
            float slope = (radius - tipRadius) / length;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var normal = new Vector3(dir.x, slope, dir.z);
                b.Add(dir * radius, normal, new Vector2(i / (float)sides, 0));
                b.Add(dir * tipRadius + Vector3.up * length, normal, new Vector2(i / (float)sides, 1));
            }
            for (int i = 0; i < sides; i++) b.Quad(i * 2, i * 2 + 1, i * 2 + 3, i * 2 + 2);
            if (tipRadius > 0) Cap(b, sides, tipRadius, length, 1);
            return Save(name, b);
        }

        // An open cup: outer wall, rim, inner wall and inner floor, closed underneath.
        public static Mesh Cup(string name, int sides, float outer, float inner, float height, float floor)
        {
            var b = new Builder();
            Wall(b, sides, outer, 0, height, 1);
            Wall(b, sides, inner, floor, height, -1);
            Ring(b, sides, inner, outer, height, 1);
            Cap(b, sides, inner, floor, 1);
            Cap(b, sides, outer, 0, -1);
            return Save(name, b);
        }

        static void Wall(Builder b, int sides, float radius, float y0, float y1, int facing)
        {
            int start = b.v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Add(dir * radius + Vector3.up * y0, dir * facing, new Vector2(i / (float)sides, 0));
                b.Add(dir * radius + Vector3.up * y1, dir * facing, new Vector2(i / (float)sides, 1));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                if (facing > 0) b.Quad(a, a + 1, a + 3, a + 2); else b.Quad(a, a + 2, a + 3, a + 1);
            }
        }

        static void Ring(Builder b, int sides, float inner, float outer, float y, int facing)
        {
            int start = b.v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Add(dir * inner + Vector3.up * y, Vector3.up * facing, new Vector2(i / (float)sides, 0));
                b.Add(dir * outer + Vector3.up * y, Vector3.up * facing, new Vector2(i / (float)sides, 1));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                if (facing > 0) b.Quad(a, a + 2, a + 3, a + 1); else b.Quad(a, a + 1, a + 3, a + 2);
            }
        }

        // A ring (torus) around +Y, or an arc of one (degrees) for a mug's handle.
        public static Mesh Torus(string name, float major, float minor, int segments, int sides, float arc = 360)
        {
            var b = new Builder();
            float span = arc * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * span / segments;
                var centre = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * major;
                var outward = centre.normalized;
                for (int j = 0; j <= sides; j++)
                {
                    float c = j * Mathf.PI * 2 / sides;
                    var normal = outward * Mathf.Cos(c) + Vector3.up * Mathf.Sin(c);
                    b.Add(centre + normal * minor, normal, new Vector2(i / (float)segments, j / (float)sides));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * row + j;
                    b.Quad(a, a + 1, a + row + 1, a + row);
                }
            return Save(name, b);
        }

        // A box with rounded edges and corners, centred on the origin. Each face's UV covers 0..1.
        public static Mesh RoundedBox(string name, Vector3 size, float radius, int steps = 4)
        {
            var b = new Builder();
            Vector3 half = size * .5f, core = half - Vector3.one * radius;
            int grid = steps * 2 + 2;
            var axes = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var normal in axes)
            {
                // Side faces: v points up, so printed marks stand upright.
                Vector3 uAxis = Mathf.Abs(normal.y) > .5f ? Vector3.right : Vector3.Cross(normal, Vector3.up).normalized;
                // Seen from outside, u runs right and v up when cross(u, v) points into the face (Unity is
                // left-handed); the other way round, printed letters come out mirrored.
                Vector3 vAxis = Vector3.Cross(uAxis, normal);
                int start = b.v.Count;
                for (int j = 0; j <= grid; j++)
                    for (int i = 0; i <= grid; i++)
                    {
                        float u = i / (float)grid * 2 - 1, w = j / (float)grid * 2 - 1;
                        Vector3 p = normal + uAxis * u + vAxis * w; // on the unit cube's face
                        Vector3 point = Vector3.Scale(p, half);
                        Vector3 inner = new Vector3(Mathf.Clamp(point.x, -core.x, core.x), Mathf.Clamp(point.y, -core.y, core.y), Mathf.Clamp(point.z, -core.z, core.z));
                        Vector3 dir = point - inner;
                        Vector3 nrm = dir.sqrMagnitude > 1e-8f ? dir.normalized : normal;
                        b.Add(inner + nrm * radius, nrm, new Vector2(i / (float)grid, j / (float)grid));
                    }
                for (int j = 0; j < grid; j++)
                    for (int i = 0; i < grid; i++)
                    {
                        int a = start + j * (grid + 1) + i;
                        b.Quad(a, a + grid + 1, a + grid + 2, a + 1);
                    }
            }
            return Save(name, b);
        }

        // ---- A tiny bitmap font (5 x 7) for marks printed on things ------------------------------

        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['0'] = new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." },
            ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['2'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" },
            ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
            ['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." },
            ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
            ['6'] = new[] { ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###." },
            ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
            ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
            ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." },
            ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
            ['C'] = new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." },
            ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." },
        };

        // Draws text with its top-left at (x, y) in a texture whose row 0 is the bottom. scale: pixels per dot.
        // rotate: when true the text runs up the texture (along v) instead of across it.
        public static void Print(Color32[] pixels, int width, int height, string text, int x, int y, int scale, Color32 ink, bool rotate = false)
        {
            int cursor = 0;
            foreach (char ch in text)
            {
                if (!Glyphs.TryGetValue(ch, out var rows)) { cursor += 6 * scale; continue; }
                for (int ry = 0; ry < 7; ry++)
                    for (int rx = 0; rx < 5; rx++)
                    {
                        if (rows[ry][rx] != '#') continue;
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px, py;
                                if (!rotate) { px = x + cursor + rx * scale + sx; py = y - ry * scale - sy; }
                                else { px = x + ry * scale + sy; py = y + cursor + rx * scale + sx; }
                                if (px >= 0 && px < width && py >= 0 && py < height) pixels[py * width + px] = ink;
                            }
                    }
                cursor += 6 * scale;
            }
        }

        // Ink that, multiplied by a material's base colour, gives the outline colour (palette discipline).
        public static Color32 InkOver(Color baseColour)
        {
            var o = PhysicsReversi.Walk.Palette.Outline;
            return new Color(Mathf.Clamp01(o.r / Mathf.Max(baseColour.r, .01f)), Mathf.Clamp01(o.g / Mathf.Max(baseColour.g, .01f)), Mathf.Clamp01(o.b / Mathf.Max(baseColour.b, .01f)));
        }

        public static Texture2D SaveTexture(string name, Color32[] pixels, int width, int height, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/PhysicsReversi/WalkAssets/Toon", "Props");
            string path = Folder + "/" + name + ".png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap; importer.mipmapEnabled = true; importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Color32[] Fill(int width, int height, Color32 colour)
        {
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour;
            return pixels;
        }
    }
}
