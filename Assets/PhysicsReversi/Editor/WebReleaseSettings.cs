using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace PhysicsReversi.Editor
{
    // The Web (unityroom) release settings in one step. unityroom asks for Gzip with
    // Decompression Fallback off and no development build (help.unityroom.com, updated 2026-10-15);
    // the rest follows Unity's "Recommended Player settings to optimize your Web build".
    public static class WebReleaseSettings
    {
        [MenuItem("Physics Reversi/Apply Web Release Settings (unityroom)")]
        public static void Apply()
        {
            var target = NamedBuildTarget.WebGL;
            // unityroom serves the .gz files with Content-Encoding: gzip, so the browser decompresses
            // natively; the JavaScript fallback would only add loader size and stop wasm streaming.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = false;
            EditorUserBuildSettings.development = false;

            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.WebGL.wasm2023 = true;
            // Kept at Explicitly Thrown Only rather than None: a stray exception is logged and the
            // match goes on, instead of stopping the player. Wasm 2023's native exceptions keep it cheap.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            // The Made with Unity splash is optional from Unity 6 on, and its logo alone was 2.7 MB of the data file.
            // The logo texture still ships while showUnityLogo is on, even with the splash itself off.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            // Stored in Library/ (per machine), not in ProjectSettings: run this menu on each PC that builds.
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;

            // The browser gets the same look as the Editor (2026-12-01): the PC level (MSAA x4, full
            // resolution, SSAO) instead of Mobile (no MSAA, 0.8 resolution, no SSAO), whose jagged
            // outlines broke the toy look. The scene is light, and FrameRateCap holds it at 60.
            SetWebQuality(WebQualityLevel);

            // Without saving, the values live only in memory and are lost with the Editor session.
            AssetDatabase.SaveAssets();

            Debug.Log("Web release settings applied and saved (WebGL):\n"
                + $"  compressionFormat = {PlayerSettings.WebGL.compressionFormat}\n"
                + $"  decompressionFallback = {PlayerSettings.WebGL.decompressionFallback}\n"
                + $"  development = {EditorUserBuildSettings.development}\n"
                + $"  stripEngineCode = {PlayerSettings.stripEngineCode}\n"
                + $"  managedStrippingLevel = {PlayerSettings.GetManagedStrippingLevel(target)}\n"
                + $"  il2cppCodeGeneration = {PlayerSettings.GetIl2CppCodeGeneration(target)}\n"
                + $"  apiCompatibilityLevel = {PlayerSettings.GetApiCompatibilityLevel(target)}\n"
                + $"  stripUnusedMeshComponents = {PlayerSettings.stripUnusedMeshComponents}\n"
                + $"  wasm2023 = {PlayerSettings.WebGL.wasm2023}\n"
                + $"  exceptionSupport = {PlayerSettings.WebGL.exceptionSupport}\n"
                + $"  debugSymbolMode = {PlayerSettings.WebGL.debugSymbolMode}\n"
                + $"  dataCaching = {PlayerSettings.WebGL.dataCaching}\n"
                + $"  memoryGrowthMode = {PlayerSettings.WebGL.memoryGrowthMode}\n"
                + $"  splashScreen = {PlayerSettings.SplashScreen.show}, unityLogo = {PlayerSettings.SplashScreen.showUnityLogo}\n"
                + $"  codeOptimization = {UnityEditor.WebGL.UserBuildSettings.codeOptimization}\n"
                + $"  web quality = {WebQuality()}");
        }

        const string WebQualityLevel = "PC";

        // There is no public API for a platform's default quality level; it is the WebGL entry of
        // m_PerPlatformDefaultQuality in QualitySettings, written here through the Editor's serializer.
        static SerializedProperty WebEntry(SerializedObject settings)
        {
            var map = settings.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < map.arraySize; i++)
            {
                var entry = map.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("first").stringValue == "WebGL") return entry.FindPropertyRelative("second");
            }
            return null;
        }

        static SerializedObject QualityAsset() =>
            new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);

        static void SetWebQuality(string levelName)
        {
            int index = System.Array.IndexOf(QualitySettings.names, levelName);
            if (index < 0) { Debug.LogError("No quality level named " + levelName); return; }
            var settings = QualityAsset();
            var entry = WebEntry(settings);
            if (entry == null) { Debug.LogError("QualitySettings has no WebGL default entry."); return; }
            entry.intValue = index;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static string WebQuality()
        {
            var entry = WebEntry(QualityAsset());
            return entry == null ? "?" : QualitySettings.names[entry.intValue];
        }
    }
}
