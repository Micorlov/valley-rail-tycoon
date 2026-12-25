#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

/// <summary>
/// App Store build: exports the Xcode project for an iPhone-only, iOS 15+ release with automatic signing.
/// Unity -batchmode -quit -buildTarget iOS -executeMethod IosStoreBuild.Build, configured by environment variables:
/// IOS_BUNDLE_ID, IOS_BUILD_NUMBER, IOS_OUT, IOS_ICON (asset path, 1024 px, no alpha), IOS_ORIENTATION (portrait|landscape),
/// optional IOS_VERSION, IOS_PRODUCT_NAME, IOS_PRE (Namespace.Type.Method run first, e.g. the project's own Configure).
/// </summary>
public static class IosStoreBuild
{
    const string Team = "YK6GLGKDVR";

    static string Env(string k, string fallback = null)
    {
        var v = Environment.GetEnvironmentVariable(k);
        if (string.IsNullOrEmpty(v) && fallback == null) throw new Exception("Missing env " + k);
        return string.IsNullOrEmpty(v) ? fallback : v;
    }

    public static void Build()
    {
        try
        {
            foreach (var pre in Env("IOS_PRE", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var i = pre.LastIndexOf('.');
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(pre.Substring(0, i))).First(t => t != null);
                type.GetMethod(pre.Substring(i + 1)).Invoke(null, null);
            }
            var ios = NamedBuildTarget.iOS;
            PlayerSettings.SetApplicationIdentifier(ios, Env("IOS_BUNDLE_ID"));
            PlayerSettings.iOS.buildNumber = Env("IOS_BUILD_NUMBER");
            PlayerSettings.bundleVersion = Env("IOS_VERSION", PlayerSettings.bundleVersion);
            PlayerSettings.productName = Env("IOS_PRODUCT_NAME", PlayerSettings.productName);
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(ios, 1); // arm64
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            // IOS_SIM=1 exports a simulator build for store screenshots; never uploaded.
            PlayerSettings.iOS.sdkVersion = Env("IOS_SIM", "") == "1" ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.appleDeveloperTeamID = Team;
            PlayerSettings.iOS.hideHomeButton = false;
            PlayerSettings.statusBarHidden = true;

            // Unity's notifications package asks for permission at launch by default; these iOS builds schedule nothing.
            var notif = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Notifications.NotificationSettings")).FirstOrDefault(t => t != null);
            var iosNotif = notif?.GetNestedType("iOSSettings");
            iosNotif?.GetProperty("RequestAuthorizationOnAppLaunch")?.SetValue(null, false);
            if (iosNotif != null) Debug.Log("IosStoreBuild: notification permission at launch off");

            var portrait = Env("IOS_ORIENTATION") == "portrait";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = portrait;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = !portrait;
            PlayerSettings.allowedAutorotateToLandscapeRight = !portrait;
            if (portrait) PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            var iconPath = Env("IOS_ICON", ""); // dev install: empty keeps Unity's default icon
            if (iconPath != "") {
            var importer = (TextureImporter)AssetImporter.GetAtPath(iconPath);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            var sizes = PlayerSettings.GetIconSizes(ios, IconKind.Any);
            PlayerSettings.SetIcons(ios, Enumerable.Repeat(icon, sizes.Length).ToArray(), IconKind.Any);
            foreach (var kind in new[] { IconKind.Application, IconKind.Spotlight, IconKind.Settings, IconKind.Notification, IconKind.Store })
                PlayerSettings.SetIcons(ios, Enumerable.Repeat(icon, PlayerSettings.GetIconSizes(ios, kind).Length).ToArray(), kind);
            }
            AssetDatabase.SaveAssets();

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = Env("IOS_OUT"), target = BuildTarget.iOS, options = BuildOptions.None,
            });
            Debug.Log($"IosStoreBuild {report.summary.result} scenes={string.Join(",", scenes)} -> {Env("IOS_OUT")}");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception e)
        {
            Debug.LogError("IosStoreBuild failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    [PostProcessBuild(999)]
    public static void Post(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        var plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        plist.WriteToFile(plistPath);

        var projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        foreach (var guid in new[] { proj.GetUnityMainTargetGuid(), proj.GetUnityFrameworkTargetGuid() })
        {
            proj.SetBuildProperty(guid, "DEVELOPMENT_TEAM", Team);
            proj.SetBuildProperty(guid, "CODE_SIGN_STYLE", "Automatic");
        }
        proj.WriteToFile(projPath);
    }
}
#endif
