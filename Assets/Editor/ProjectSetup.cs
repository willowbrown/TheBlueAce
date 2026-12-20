#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor helpers:
///  * offers to switch the project to the Input System (needed for controller support)
///  * adds a "The Blue Ace" menu with a one-click Windows build
/// </summary>
[InitializeOnLoad]
public static class ProjectSetup
{
    const string Asked = "BlueAce.AskedInputSystem";

    static ProjectSetup() { EditorApplication.delayCall += CheckInputSystem; }

    static void CheckInputSystem()
    {
        if (Application.isBatchMode || SessionState.GetBool(Asked, false)) return;
        SessionState.SetBool(Asked, true);
#if !ENABLE_INPUT_SYSTEM
        // ENABLE_INPUT_SYSTEM is only defined when "Active Input Handling" includes the new Input System.
        if (EditorUtility.DisplayDialog("The Blue Ace - controller support",
                "Controller support needs 'Active Input Handling' set to 'Both' (or 'Input System Package').\n\n" +
                "Switch it now? Unity will restart the editor.", "Switch and restart", "Keyboard only"))
        {
            SetInputHandling(2);
        }
#endif
    }

    [MenuItem("The Blue Ace/Enable controller support (Input System)")]
    static void EnableMenu() { SetInputHandling(2); }

    static void SetInputHandling(int value)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (assets == null || assets.Length == 0) { Debug.LogError("Could not open ProjectSettings.asset"); return; }
        var so = new SerializedObject(assets[0]);
        var p = so.FindProperty("activeInputHandler");
        if (p == null) { Debug.LogError("activeInputHandler not found in ProjectSettings"); return; }
        p.intValue = value;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        EditorApplication.OpenProject(Directory.GetCurrentDirectory());
    }

    const string ScenePath = "Assets/Scenes/Main.unity";

    static void PrepareBuild()
    {
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "The Blue Ace";
        PlayerSettings.companyName = "WilBrown Creative";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 800;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        SetAppIcon();
        EnsureShaders();
    }

    /// <summary>Uses Assets/Icons/BlueAceIcon.png (made by tools/make-icon.ps1) as the game's icon instead of Unity's default.</summary>
    static void SetAppIcon()
    {
        const string path = "Assets/Icons/BlueAceIcon.png";
        if (!File.Exists(path)) return;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.isReadable = true;
            ti.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) return;
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { tex }, IconKind.Application);   // default icon for every platform
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, new[] { tex }, IconKind.Application);
    }

    /// <summary>
    /// All models use the default material of Unity's primitives, which no scene object references.
    /// Without this, its shader is stripped from the player and the whole world renders magenta.
    /// </summary>
    static void EnsureShaders()
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var prim = p.GetComponent<Renderer>().sharedMaterial.shader;
        Object.DestroyImmediate(p);
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gs == null || gs.Length == 0) return;
        var so = new SerializedObject(gs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        bool changed = false;
        foreach (var sh in new[] { prim, Shader.Find("Unlit/Color"), Shader.Find("Legacy Shaders/Particles/Additive"), Shader.Find("Legacy Shaders/Particles/Alpha Blended"), Shader.Find("Unlit/Texture") })   // primitives' default shader + the unlit one used by fire
        {
            if (sh == null) continue;
            bool have = false;
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { have = true; break; }
            if (have) continue;
            arr.arraySize++;
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            changed = true;
            Debug.Log("Added '" + sh.name + "' to Always Included Shaders");
        }
        if (changed) { so.ApplyModifiedProperties(); AssetDatabase.SaveAssets(); }
    }

    static BuildResult Build(string dir)
    {
        PrepareBuild();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(dir, "TheBlueAce.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result == BuildResult.Succeeded)
        {
            // Unity adds a crash-reporting helper with Unity's own logo; the game does not need it, so it is not shipped.
            foreach (var name in new[] { "UnityCrashHandler64.exe", "UnityCrashHandler32.exe" })
            {
                string f = Path.Combine(dir, name);
                if (File.Exists(f)) File.Delete(f);
            }
        }
        return report.summary.result;
    }

    [MenuItem("The Blue Ace/Build Windows player")]
    static void BuildWindows()
    {
        string dir = EditorUtility.SaveFolderPanel("Choose a folder for the build", "", "");
        if (string.IsNullOrEmpty(dir)) return;
        var result = Build(dir);
        if (result == BuildResult.Succeeded) EditorUtility.RevealInFinder(dir);
        else Debug.LogError("Build failed: " + result);
    }

    // ---- command line: Unity.exe -batchmode -quit -projectPath . -executeMethod ProjectSetup.BuildCli -blueOut <dir>
    static string Arg(string name)
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }

    public static void BuildCli()
    {
        string dir = Arg("-blueOut");
        if (string.IsNullOrEmpty(dir)) { Debug.LogError("Pass -blueOut <folder>"); EditorApplication.Exit(2); return; }
        var result = Build(dir);
        Debug.Log("BUILD RESULT: " + result);
        EditorApplication.Exit(result == BuildResult.Succeeded ? 0 : 1);
    }

    // ---- Android: Unity.exe -batchmode -projectPath . -executeMethod ProjectSetup.BuildAndroidCli -blueOut <folder> [-blueAbi arm64|both]
    [MenuItem("The Blue Ace/Build Android APK...")]
    static void BuildAndroidMenu()
    {
        string dir = EditorUtility.SaveFolderPanel("Choose a folder for the APK", "", "");
        if (string.IsNullOrEmpty(dir)) return;
        var result = BuildAndroid(dir, false);
        if (result == BuildResult.Succeeded) EditorUtility.RevealInFinder(dir);
    }

    public static void BuildAndroidCli()
    {
        string dir = Arg("-blueOut");
        if (string.IsNullOrEmpty(dir)) { Debug.LogError("Pass -blueOut <folder>"); EditorApplication.Exit(2); return; }
        var result = BuildAndroid(dir, Arg("-blueAbi") == "both");
        Debug.Log("BUILD RESULT: " + result);
        EditorApplication.Exit(result == BuildResult.Succeeded ? 0 : 1);
    }

    static BuildResult BuildAndroid(string dir, bool alsoX86)
    {
        PrepareBuild();
        var nbt = UnityEditor.Build.NamedBuildTarget.Android;
        PlayerSettings.SetScriptingBackend(nbt, ScriptingImplementation.IL2CPP);          // required for 64-bit ARM
        PlayerSettings.Android.targetArchitectures = alsoX86 ? (AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64) : AndroidArchitecture.ARM64;
        PlayerSettings.SetApplicationIdentifier(nbt, "net.wilbrown.theblueace");
        PlayerSettings.bundleVersion = "1.1";
        PlayerSettings.Android.bundleVersionCode = 2;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;          // landscape only, either way up
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.startInFullscreen = true;
        try { PlayerSettings.Android.renderOutsideSafeArea = false; } catch (System.Exception) { }   // keep clear of notches
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);
        EditorUserBuildSettings.buildAppBundle = false;                                   // a plain .apk that can be sideloaded
        EditorUserBuildSettings.development = false;
        Directory.CreateDirectory(dir);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(dir, "TheBlueAce.apk"),
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });
        return report.summary.result;
    }

    /// <summary>Sets Active Input Handling to Both without restarting (for command-line use).</summary>
    public static void EnableInputCli()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        var so = new SerializedObject(assets[0]);
        so.FindProperty("activeInputHandler").intValue = 2;
        so.ApplyModifiedProperties();
        PrepareBuild();
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
#endif
