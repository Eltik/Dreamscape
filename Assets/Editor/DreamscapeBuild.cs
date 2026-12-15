using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dreamscape.EditorTools
{
    /// <summary>
    /// Dreamscape > Setup Project : import settings, base materials, the Main scene and build settings.
    /// Dreamscape > Build macOS   : Setup, then Builds/macOS/Dreamscape.app.
    /// Both also run headless:  Unity -batchmode -quit -projectPath . -executeMethod Dreamscape.EditorTools.DreamscapeBuild.BuildMac
    /// </summary>
    public static class DreamscapeBuild
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Dreamscape/Setup Project")]
        public static void Setup()
        {
            // ---- paintings from the design team ----
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Art" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            // ---- models converted from the art team's .blend files ----
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                if (mi == null) continue;
                mi.importCameras = false; mi.importLights = false; mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importBlendShapes = false;
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
            // ---- base materials (so the URP shader variants are included in builds) ----
            Directory.CreateDirectory("Assets/Resources/Materials");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null) throw new System.Exception("URP shaders not found - is the Universal RP package installed?");
            Save(new Material(lit), "Lit", m => m.SetFloat("_Smoothness", 0.1f));
            Save(new Material(lit), "LitEmissive", m =>
            {
                m.SetFloat("_Smoothness", 0.1f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", Color.white);
            });
            Save(new Material(unlit), "Unlit", m => { });
            Save(new Material(unlit), "UnlitFade", m => Transparent(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, 0));
            Save(new Material(unlit), "UnlitAdd", m => Transparent(m, BlendMode.SrcAlpha, BlendMode.One, 2));

            // ---- the one scene ----
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<GameRoot>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.productName = "Dreamscape";
            PlayerSettings.companyName = "Dreamscape Team";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.dreamscapeteam.dreamscape");
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DS] Setup complete");
        }

        static void Save(Material m, string name, System.Action<Material> setup)
        {
            setup(m);
            string path = "Assets/Resources/Materials/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) { existing.shader = m.shader; existing.CopyPropertiesFromMaterial(m); existing.renderQueue = m.renderQueue; EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(m, path);
        }

        static void Transparent(Material m, BlendMode src, BlendMode dst, float blend)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", blend);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)dst);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        [MenuItem("Dreamscape/Build macOS")]
        public static void BuildMac()
        {
            Setup();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/macOS/Dreamscape.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            });
            Debug.Log("[DS] Build result: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
