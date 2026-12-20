using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildScript
{
    static Material Std(string name, Color c, float smoothness, float metallic)
    {
        var shader = Shader.Find("Standard");
        var m = new Material(shader);
        m.name = name;
        m.color = c;
        m.SetFloat("_Glossiness", smoothness);
        m.SetFloat("_Metallic", metallic);
        return m;
    }

    static Material[] Palette(string prefix, float smooth, params Color[] colors)
    {
        var arr = new Material[colors.Length];
        for (int i = 0; i < colors.Length; i++) arr[i] = Std(prefix + i, colors[i], smooth, 0f);
        return arr;
    }

    static void MakeScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Game");

        var ms = go.AddComponent<MaterialSet>();
        ms.ground = Std("ground", new Color(0.70f, 0.58f, 0.42f), 0.05f, 0f);
        ms.asphalt = Std("asphalt", new Color(0.24f, 0.235f, 0.23f), 0.14f, 0f);
        ms.concrete = Std("concrete", new Color(0.72f, 0.70f, 0.66f), 0.08f, 0f);
        ms.water = Std("water", new Color(0.20f, 0.33f, 0.38f), 0.92f, 0.15f);
        ms.white = Std("white", new Color(0.93f, 0.93f, 0.91f), 0.12f, 0f);
        ms.dark = Std("dark", new Color(0.10f, 0.10f, 0.11f), 0.2f, 0f);
        ms.kerbBlue = Std("kerbBlue", new Color(0.16f, 0.32f, 0.62f), 0.2f, 0f);
        ms.kerbYellow = Std("kerbYellow", new Color(0.85f, 0.72f, 0.18f), 0.2f, 0f);
        ms.metal = Std("metal", new Color(0.56f, 0.57f, 0.59f), 0.62f, 0.75f);
        ms.rubber = Std("rubber", new Color(0.07f, 0.07f, 0.08f), 0.15f, 0f);
        ms.glass = Std("glass", new Color(0.15f, 0.19f, 0.23f), 0.9f, 0.25f);
        ms.greenery = Std("greenery", new Color(0.24f, 0.37f, 0.20f), 0.1f, 0f);
        ms.paint = Std("paint", new Color(0.58f, 0.09f, 0.08f), 0.82f, 0.45f);
        ms.tailLight = Std("tailLight", new Color(0.62f, 0.05f, 0.04f), 0.9f, 0.1f);
        ms.cream = Std("cream", new Color(0.88f, 0.85f, 0.78f), 0.18f, 0f);
        ms.tealGlass = Std("tealGlass", new Color(0.13f, 0.33f, 0.40f), 0.88f, 0.35f);
        ms.glassBlue = Std("glassBlue", new Color(0.20f, 0.34f, 0.45f), 0.9f, 0.3f);
        ms.sage = Std("sage", new Color(0.55f, 0.62f, 0.53f), 0.35f, 0.2f);

        ms.walls = Palette("wall", 0.12f,
            new Color(0.87f, 0.80f, 0.66f),
            new Color(0.79f, 0.70f, 0.56f),
            new Color(0.91f, 0.86f, 0.76f),
            new Color(0.73f, 0.62f, 0.49f),
            new Color(0.67f, 0.58f, 0.47f),
            new Color(0.84f, 0.74f, 0.58f));

        ms.signs = Palette("sign", 0.3f,
            new Color(0.94f, 0.93f, 0.88f),
            new Color(0.93f, 0.86f, 0.60f),
            new Color(0.88f, 0.90f, 0.93f),
            new Color(0.90f, 0.74f, 0.55f),
            new Color(0.86f, 0.89f, 0.85f),
            new Color(0.93f, 0.90f, 0.84f));

        ms.vehicles = Palette("vehicle", 0.5f,
            new Color(0.90f, 0.90f, 0.88f),
            new Color(0.72f, 0.16f, 0.15f),
            new Color(0.14f, 0.30f, 0.58f),
            new Color(0.85f, 0.68f, 0.15f),
            new Color(0.18f, 0.42f, 0.28f),
            new Color(0.62f, 0.64f, 0.66f),
            new Color(0.80f, 0.42f, 0.12f),
            new Color(0.20f, 0.20f, 0.22f));

        var skyShader = Shader.Find("Skybox/Panoramic");
        if (skyShader != null)
        {
            var sky = new Material(skyShader);
            sky.name = "sky";
            ms.skybox = sky;
        }
        else
        {
            Debug.LogWarning("Skybox/Panoramic shader not found; falling back to solid sky colour");
        }

        var boot = go.AddComponent<GameBootstrap>();
        boot.materials = ms;

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };

        PlayerSettings.companyName = "Jasim Emad";
        PlayerSettings.productName = "Sudan Streets";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
    }

    static void Finish(UnityEditor.Build.Reporting.BuildReport report)
    {
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize +
                  " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }


    // Builds Resources/HeroPedestrian.controller from the character's own clips, with the
    // walk state first. Root motion stays off on the Animator, so the clip cannot move the
    // character; the pedestrian script does the travelling.
    static void MakePedestrianController()
    {
        const string modelPath = "Assets/Resources/City/characterMedium.fbx";
        const string outPath = "Assets/Resources/HeroPedestrian.controller";
        var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer != null && importer.animationType == ModelImporterAnimationType.Legacy)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.SaveAndReimport();
        }
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(outPath) != null) return;
        // the character model carries no animation of its own: the pack ships the clips as
        // separate FBX files, imported here as legacy so the Animation component can play them
        string[] animFiles = { "Assets/Resources/City/anim-run.fbx", "Assets/Resources/City/anim-idle.fbx" };
        AnimationClip walk = null, idle = null, any = null;
        foreach (var file in animFiles)
        {
            var ai = AssetImporter.GetAtPath(file) as ModelImporter;
            if (ai != null && ai.animationType != ModelImporterAnimationType.Legacy)
            {
                ai.animationType = ModelImporterAnimationType.Legacy;
                ai.SaveAndReimport();
            }
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(file))
            {
                var clip = a as AnimationClip;
                if (clip == null) continue;
                var n = clip.name.ToLowerInvariant() + file.ToLowerInvariant();
                if (any == null) any = clip;
                if (walk == null && (n.Contains("run") || n.Contains("walk"))) walk = clip;
                if (idle == null && n.Contains("idle")) idle = clip;
            }
        }
        var chosen = walk != null ? walk : (idle != null ? idle : any);
        if (chosen == null) { Debug.LogWarning("Hero: no animation clip found in " + modelPath); return; }
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(outPath);
        ctrl.AddMotion(chosen);
        if (idle != null && idle != chosen) ctrl.AddMotion(idle);
        Debug.Log("Hero: pedestrian controller built from clip " + chosen.name);
    }


    // StaticMerge combines meshes only when they are readable, and imported FBX meshes are
    // not by default. The kit buildings are merged, so they have to be.
    static void MakeKitModelsReadable()
    {
        var guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/City" });
        int changed = 0;
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null || imp.isReadable) continue;
            imp.isReadable = true;
            imp.SaveAndReimport();
            changed++;
        }
        Debug.Log("Hero: kit models made readable: " + changed);
    }

    public static void BuildHeroWebGL()
    {
        // the character is driven by Mecanim with root motion off, so the walk cycle plays
        // in place instead of walking the figure across the map
        MakePedestrianController();
        MakeKitModelsReadable();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Hero");
        var ms = go.AddComponent<MaterialSet>();
        ms.ground = Std("ground", new Color(0.70f, 0.58f, 0.42f), 0.05f, 0f);
        ms.asphalt = Std("asphalt", new Color(0.24f, 0.235f, 0.23f), 0.14f, 0f);
        ms.concrete = Std("concrete", new Color(0.74f, 0.72f, 0.68f), 0.08f, 0f);
        ms.water = Std("water", new Color(0.20f, 0.33f, 0.38f), 0.92f, 0.15f);
        ms.white = Std("white", new Color(0.93f, 0.93f, 0.91f), 0.12f, 0f);
        ms.dark = Std("dark", new Color(0.10f, 0.10f, 0.11f), 0.2f, 0f);
        ms.metal = Std("metal", new Color(0.56f, 0.57f, 0.59f), 0.62f, 0.75f);
        ms.rubber = Std("rubber", new Color(0.07f, 0.07f, 0.08f), 0.15f, 0f);
        ms.glass = Std("glass", new Color(0.15f, 0.19f, 0.23f), 0.9f, 0.25f);
        ms.greenery = Std("greenery", new Color(0.24f, 0.37f, 0.20f), 0.1f, 0f);
        ms.paint = Std("paint", new Color(0.58f, 0.09f, 0.08f), 0.82f, 0.45f);
        var skyShader = Shader.Find("Skybox/Panoramic");
        if (skyShader != null) { var sky = new Material(skyShader); sky.name = "sky"; ms.skybox = sky; }
        var boot = go.AddComponent<HeroBootstrap>();
        boot.materials = ms;

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Hero.unity");
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        Directory.CreateDirectory("build");
        Finish(BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Hero.unity" },
            locationPathName = "build/Hero",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        }));
    }

    public static void BuildWebGL()
    {
        // the pedestrian walk controller is generated here, not committed: without it the
        // people in the street stand in a T-pose
        MakePedestrianController();
        MakeKitModelsReadable();
        MakeScene();
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.template = "PROJECT:SudanStreets";
        PlayerSettings.WebGL.decompressionFallback = true;

        Directory.CreateDirectory("build");
        Finish(BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "build/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        }));
    }

    // A build secret read from the environment, never from the repository. Throwing
    // here fails the build loudly instead of shipping an unsigned APK.
    static string RequiredSecret(string name)
    {
        var v = System.Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrEmpty(v))
            throw new System.Exception("Missing build secret " + name + ": refusing to build an unsigned APK");
        return v;
    }

    public static void BuildAndroid()
    {
        MakePedestrianController();
        MakeKitModelsReadable();
        MakeScene();
        var nbt = UnityEditor.Build.NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(nbt, "com.jasimemad.sudanstreets");
        PlayerSettings.SetScriptingBackend(nbt, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        // Galaxy A12 (Mali-G52 / Adreno 506): OpenGL ES 3 only. Vulkan drivers on this
        // class of phone are the common source of black screens and stutter.
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        // A fixed signing key, so every later APK is signed by the same key and installs
        // over the previous one instead of failing. The key and its passwords are NOT
        // in the repository: the build writes the key from a GitHub secret and passes
        // the passwords in the environment. Missing any of them stops the build here
        // rather than producing an unsigned APK.
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = "keystore/sudan.keystore";
        if (!System.IO.File.Exists(PlayerSettings.Android.keystoreName))
            throw new System.Exception("Signing key missing: " + PlayerSettings.Android.keystoreName
                                       + " (it comes from the KEYSTORE_BASE64 secret, it is not in git)");
        PlayerSettings.Android.keystorePass = RequiredSecret("KEYSTORE_PASS");
        PlayerSettings.Android.keyaliasName = System.Environment.GetEnvironmentVariable("KEYALIAS_NAME") ?? "sudan";
        PlayerSettings.Android.keyaliasPass = RequiredSecret("KEYALIAS_PASS");
        PlayerSettings.Android.bundleVersionCode = 3;
        PlayerSettings.bundleVersion = "0.3";
        // landscape only: the game is a driving game and the previous build shipped
        // locked to portrait, which was one of his complaints. Autorotate is limited
        // to the two landscape orientations so turning the phone the wrong way cannot
        // drop the player into a portrait layout.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.useAnimatedAutorotation = false;
        PlayerSettings.SetManagedStrippingLevel(nbt, ManagedStrippingLevel.Medium);
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        Directory.CreateDirectory("build/Android");
        Finish(BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "build/Android/SudanStreets.apk",
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        }));
    }
}
