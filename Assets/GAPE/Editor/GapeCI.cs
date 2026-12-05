using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Gape.EditorTools
{
    /// Everything a fresh checkout needs to become a Quest build, with no clicks: URP, OpenXR + Meta Quest, Android
    /// player settings, the scene, and the APK. Used by the GitHub Actions workflow; also on the menu.
    public static class GapeCI
    {
        const string PackageName = "com.rememberkid4.gape";
        const string UrpPath = "Assets/GAPE/Settings";

        [MenuItem("GAPE/Setup Project (URP, Quest, OpenXR)", priority = 10)]
        public static void SetupProject()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            SetupUrp();
            SetupAndroid();
            SetupXR();
            AssetDatabase.SaveAssets();
            Debug.Log("[GAPE] Project set up for Quest.");
        }

        /// Called by CI: -executeMethod Gape.EditorTools.GapeCI.BuildQuest [-customBuildPath path.apk]
        public static void BuildQuest()
        {
            try
            {
                SetupProject();
                GapeBuilder.BuildAll();
                FixOpenXRIssues();
                AssetDatabase.SaveAssets();
                var path = Arg("-customBuildPath") ?? "Builds/GAPE.apk";
                if (!path.EndsWith(".apk")) path = Path.Combine(path, "GAPE.apk");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = path, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
                });
                Debug.Log($"[GAPE] Build {report.summary.result}: {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors -> {path}");
                if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("[GAPE] Build failed: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        // ---------- URP tuned for Quest: no HDR, 4x MSAA, one shadowed spot light (the torch) plus a few others ----------
        static void SetupUrp()
        {
            var assetPath = UrpPath + "/GAPE_URP.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (!urp)
            {
                if (!AssetDatabase.IsValidFolder(UrpPath)) AssetDatabase.CreateFolder("Assets/GAPE", "Settings");
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                // the default post-processing resources (bloom, grain textures...): URP only exposes this internally
                var getPp = typeof(PostProcessData).GetMethod("GetDefaultPostProcessData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (getPp != null) rd.postProcessData = getPp.Invoke(null, null) as PostProcessData;
                else Debug.LogWarning("[GAPE] Could not find URP default PostProcessData; post-processing may be off.");
                AssetDatabase.CreateAsset(rd, UrpPath + "/GAPE_URP_Renderer.asset");
                urp = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            urp.supportsHDR = false; urp.msaaSampleCount = 4; urp.renderScale = 1f;
            urp.supportsCameraDepthTexture = false; urp.supportsCameraOpaqueTexture = false;
            urp.shadowDistance = 22f; urp.shadowCascadeCount = 1; urp.supportsSoftShadows = true;
            urp.additionalLightsRenderingMode = LightRenderingMode.PerPixel; urp.maxAdditionalLightsCount = 4;
            urp.supportsAdditionalLightShadows = true; urp.additionalLightsShadowmapResolution = 1024;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
            QualitySettings.SetQualityLevel(cur, false);
        }

        static void SetupAndroid()
        {
            var t = NamedBuildTarget.Android;
            PlayerSettings.companyName = "GAPE"; PlayerSettings.productName = "GAPE";
            PlayerSettings.SetApplicationIdentifier(t, PackageName);
            PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.forceInternetPermission = true;   // Relay / Sessions
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.bundleVersion = "0.1." + (Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER") ?? "0");
            int run; PlayerSettings.Android.bundleVersionCode = int.TryParse(Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER"), out run) ? run : 1;
        }

        // ---------- XR: OpenXR loader on Android, Meta Quest support, Touch controllers, single-pass instanced ----------
        static void SetupXR()
        {
            const BuildTargetGroup g = BuildTargetGroup.Android;
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (!perTarget)
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            }
            if (!perTarget.HasManagerSettingsForBuildTarget(g)) perTarget.CreateDefaultManagerSettingsForBuildTarget(g);
            var gs = perTarget.SettingsForBuildTarget(g); gs.InitManagerOnStart = true;
            if (!XRPackageMetadataStore.AssignLoader(gs.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", g))
                Debug.Log("[GAPE] OpenXR loader already assigned for Android (or could not be assigned).");
            EditorUtility.SetDirty(perTarget);

            FeatureHelpers.RefreshFeatures(g);
            var ox = OpenXRSettings.GetSettingsForBuildTargetGroup(g);
            if (!ox) { Debug.LogError("[GAPE] OpenXR settings for Android were not created."); return; }
            ox.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            var quest = ox.GetFeature<MetaQuestFeature>(); if (quest) quest.enabled = true; else Debug.LogError("[GAPE] MetaQuestFeature not found");
            var touch = ox.GetFeature<OculusTouchControllerProfile>(); if (touch) touch.enabled = true; else Debug.LogError("[GAPE] OculusTouchControllerProfile not found");
            EditorUtility.SetDirty(ox);
        }

        /// Applies the automatic fixes OpenXR's own validator offers (the "Fix All" button), so its build check passes.
        static void FixOpenXRIssues()
        {
            var issues = new List<OpenXRFeature.ValidationRule>();
            for (int pass = 0; pass < 3; pass++)
            {
                OpenXRProjectValidation.GetCurrentValidationIssues(issues, BuildTargetGroup.Android);
                bool fixedAny = false;
                foreach (var r in issues)
                {
                    if (r.fixIt != null && r.fixItAutomatic && r.error) { try { r.fixIt(); fixedAny = true; } catch (Exception e) { Debug.LogWarning("[GAPE] OpenXR fix failed: " + r.message + " / " + e.Message); } }
                }
                if (!fixedAny) break;
            }
            OpenXRProjectValidation.GetCurrentValidationIssues(issues, BuildTargetGroup.Android);
            foreach (var r in issues) (r.error ? (Action<object>)Debug.LogError : Debug.LogWarning)("[GAPE] OpenXR validation: " + r.message);
        }
    }
}
