using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PhysicsReversi.Walk;

namespace PhysicsReversi.Editor
{
    // Gives the trial scene the toon look in ART.md: toon materials from the palette, a warm key
    // light, a gradient ambient, a plain sky colour and one global post-processing volume.
    // Safe to run again: it reuses the assets it made and re-applies the palette to them.
    public static class ToonLookSetup
    {
        const string SceneName = "PhysicsReversiToon";
        public const string Folder = "Assets/PhysicsReversi/WalkAssets/Toon";
        public const string ShaderName = "PhysicsReversi/ToonLit";
        // Screen pixels. Thick enough that a stone reads as an object at the game camera's distance.
        public const float StoneOutline = 3f;

        [MenuItem("Physics Reversi/Walk/Apply Toon Look (Trial)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != SceneName) { Debug.LogWarning("Open " + SceneName + " first."); return; }
            var shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogError("Shader " + ShaderName + " is missing or does not compile."); return; }

            // Old material name -> toon material. Outline widths are in screen pixels; flat
            // surfaces get none, because a hull outline on a plane only draws its rim.
            var swap = new Dictionary<string, Material>
            {
                { "BlackStone", Toon(shader, "ToonStoneBlack", Palette.StoneBlack, StoneOutline) },
                { "WhiteStone", Toon(shader, "ToonStoneWhite", Palette.StoneWhite, StoneOutline) },
                { "BoardLight", Toon(shader, "ToonBoardLight", Palette.BoardLight, 0f) },
                { "BoardTeal", Toon(shader, "ToonBoardDark", Palette.BoardDark, 0f) },
                { "Ground", Toon(shader, "ToonTable", Palette.Table, 0f) },
                { "Player", Toon(shader, "ToonPlayerBlack", Palette.PlayerBlack, 2.5f) },
                { "Player2", Toon(shader, "ToonPlayerWhite", Palette.PlayerWhite, 2.5f) },
            };
            int swapped = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = renderer.sharedMaterials; bool changed = false;
                    for (int i = 0; i < materials.Length; i++)
                        if (materials[i] != null && swap.TryGetValue(materials[i].name, out var toon)) { materials[i] = toon; changed = true; }
                    if (!changed) continue;
                    Undo.RecordObject(renderer, "Apply toon look");
                    renderer.sharedMaterials = materials; swapped++;
                    // Stones are prefab instances; the swap stays in this scene, the prefab is untouched.
                    if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }

            // A warm sun from the far side of the board, so shadows fall toward the camera and
            // peek out from under the thin stones (ART.md "光"). The stones' shadow is drawn by
            // ContactShadows, and so are the figures' since they lost theirs; at 32 degrees their shadows
            // ran long and started away from the feet, so the figures looked afloat (2026-11-25).
            foreach (var light in Object.FindObjectsByType<Light>())
            {
                if (light.type != LightType.Directional) continue;
                Undo.RecordObject(light, "Apply toon look"); Undo.RecordObject(light.transform, "Apply toon look");
                light.color = Palette.Sun; light.intensity = 1.2f; light.shadows = LightShadows.Soft;
                light.transform.rotation = Quaternion.Euler(52, 60, 0);
            }
            // Shadow sides take a cool sky above and a warm floor below instead of flat grey.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.SkyTop;
            RenderSettings.ambientEquatorColor = Palette.SkyHorizon;
            RenderSettings.ambientGroundColor = Palette.GroundAmbient;
            RenderSettings.skybox = null;
            // No haze since 2026-12-01 (the miniature look): colours that fade with distance mean a thick layer
            // of air, so a large place; without it the table reads as small. The miniature blur pushes the room
            // back instead. The haze it had: linear from 80 (the table's far corner is 76) to 230, Palette.Haze.
            RemoveHaze();

            foreach (var camera in Object.FindObjectsByType<Camera>())
            {
                Undo.RecordObject(camera, "Apply toon look");
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Palette.Haze;
                var data = camera.GetUniversalAdditionalCameraData();
                Undo.RecordObject(data, "Apply toon look"); data.renderPostProcessing = true;
            }
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                // Tight enough for the 0.36-thick stones to keep a shadow; measured in Play on 2026-11-25.
                Undo.RecordObject(pipeline, "Apply toon look");
                pipeline.shadowDistance = 75; pipeline.shadowCascadeCount = 2;
                pipeline.shadowDepthBias = .2f; pipeline.shadowNormalBias = .2f;
                pipeline.msaaSampleCount = 4; // the hull outlines alias badly without it
                EditorUtility.SetDirty(pipeline);
            }

            AddVolume(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Toon look applied: " + swapped + " renderers now use " + ShaderName + ".");
        }

        // Creates or refreshes one toon material under WalkAssets/Toon. Shared with the other toon menus.
        public static Material Toon(Shader shader, string name, Color color, float outline)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/PhysicsReversi/WalkAssets", "Toon");
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetColor("_ShadowTint", Palette.Shadow);
            material.SetColor("_OutlineColor", Palette.Outline);
            material.SetFloat("_OutlineWidth", outline);
            material.SetFloat("_ReceiveAmbient", .25f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // Neutral tonemapping keeps the flat palette colours true. On top: bloom only for what
        // goes past white (the flashes), a plum vignette to frame the board, and a far-only blur
        // so the room sits behind the table like a photo of a toy (the table itself stays sharp).
        // A lower bloom threshold and split toning were tried on 2026-11-25: the cream table
        // glowed and the black stones turned purple, so both were dropped.
        public const float PostExposure = .3f, VignetteIntensity = .18f, Saturation = 20f;
        // A little less blue (2026-12-01, the miniature look), as with the haze, so the picture holds no sign of
        // a thick layer of air. Only blue is taken out: a warmer white balance also added red (the user picked
        // this from the two, compared on the same frame).
        public static readonly Color ColorFilter = new Color(1f, 1f, .95f);

        public static void RemoveHaze()
        {
            RenderSettings.fog = false;
            RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Palette.Haze;
            RenderSettings.fogStartDistance = 80; RenderSettings.fogEndDistance = 230;
        }

        // Rewrites only the post-processing profile, without the rest of Apply Toon Look (which would
        // turn the sun's shadows back on). Open the toon scene first.
        [MenuItem("Physics Reversi/Walk/Refresh Toon Post Processing")]
        public static void RefreshVolume()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "PhysicsReversiToon") { Debug.LogWarning("Open PhysicsReversiToon first."); return; }
            AddVolume(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"Toon post processing refreshed: exposure {PostExposure}, vignette {VignetteIntensity}.");
        }

        static void AddVolume(UnityEngine.SceneManagement.Scene scene)
        {
            string path = Folder + "/ToonVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            var tone = Get<Tonemapping>(profile); tone.mode.Override(TonemappingMode.Neutral);
            var bloom = Get<Bloom>(profile); bloom.intensity.Override(.35f); bloom.threshold.Override(1.1f); bloom.scatter.Override(.6f);
            bloom.tint.Override(Palette.Sun);
            // 2026-12-01: the game read as dark. Neutral tonemapping pulled the cream table about 8% under
            // its palette colour, and the plum vignette sank the corners and the room into a dull purple.
            // A little exposure brings the lit table back to the palette; the vignette only frames now.
            var vignette = Get<Vignette>(profile); vignette.intensity.Override(VignetteIntensity); vignette.smoothness.Override(.45f);
            vignette.color.Override(Palette.Outline);
            // Saturation 14 -> 20 on 2026-12-01 with the miniature look: painted models read as small.
            var adjust = Get<ColorAdjustments>(profile); adjust.saturation.Override(Saturation); adjust.contrast.Override(12f);
            adjust.postExposure.Override(PostExposure);
            adjust.colorFilter.Override(ColorFilter);
            if (profile.TryGet(out WhiteBalance balance)) { profile.Remove<WhiteBalance>(); Object.DestroyImmediate(balance, true); }
            if (profile.TryGet(out SplitToning split)) { profile.Remove<SplitToning>(); Object.DestroyImmediate(split, true); }
            // Off since 2026-12-01: the miniature look (MiniatureLens and MiniatureBlurFeature) blurs the far
            // room too, along with the near side and the floor under the table. Values kept for going back.
            var focus = Get<DepthOfField>(profile);
            focus.mode.Override(DepthOfFieldMode.Off);
            focus.gaussianStart.Override(84f); focus.gaussianEnd.Override(135f); focus.gaussianMaxRadius.Override(1.2f);
            focus.highQualitySampling.Override(true);
            EditorUtility.SetDirty(profile);

            Volume volume = null;
            foreach (var root in scene.GetRootGameObjects()) if (volume == null) volume = root.GetComponentInChildren<Volume>(true);
            if (volume == null)
            {
                var obj = new GameObject("Toon Volume", typeof(Volume));
                Undo.RegisterCreatedObjectUndo(obj, "Apply toon look");
                volume = obj.GetComponent<Volume>();
            }
            Undo.RecordObject(volume, "Apply toon look");
            volume.isGlobal = true; volume.sharedProfile = profile;
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>(true);
                component.name = typeof(T).Name; component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            return component;
        }
    }
}
