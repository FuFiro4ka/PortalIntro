// Сборка сцены синематика "Забытый портал".
// Меню Unity: Cinematic -> Собрать сцену
using System.IO;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;
using UnityEngine.Timeline;
using UnityEngine.UI;

public static class SceneBuilder
{
    const string Gen = "Assets/Generated";
    const float Length = 22f;
    static readonly Vector3 Portal = new Vector3(100, 10, 120);

    [MenuItem("Cinematic/Собрать сцену")]
    public static void Build()
    {
        if (File.Exists("Assets/Scenes/Intro.unity") &&
            !EditorUtility.DisplayDialog("Пересобрать?", "Ручные изменения в сцене пропадут.", "Да", "Отмена"))
            return;

        Directory.CreateDirectory(Gen);
        Directory.CreateDirectory("Assets/Scenes");
        AssetDatabase.Refresh();
        SetupURP();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Light sun = SetupLight();
        BuildTerrain();
        BuildProps();

        // ---------- портал ----------
        Material stone = Lit("Stone", new Color(0.38f, 0.37f, 0.35f));
        var portalRoot = new GameObject("Portal");
        for (int i = 0; i < 18; i++)
        {
            float a = i * Mathf.PI * 2 / 18;
            var block = Prim(PrimitiveType.Cube, "PortalStone", stone,
                Portal + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 4.6f, new Vector3(1.7f, 1.1f, 1.3f), portalRoot.transform);
            block.transform.rotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90);
        }
        var disc = Prim(PrimitiveType.Quad, "PortalDisc", Particle("PortalMat", "portal", new Color(1.5f, 1.8f, 3f), true),
            Portal, Vector3.zero, portalRoot.transform);
        disc.AddComponent<Animator>();

        var lightGo = new GameObject("PortalLight");
        lightGo.transform.position = Portal + new Vector3(0, 0, -2);
        var portalLight = lightGo.AddComponent<Light>();
        portalLight.type = LightType.Point;
        portalLight.color = new Color(0.3f, 0.6f, 1f);
        portalLight.range = 30;
        portalLight.intensity = 0;
        lightGo.AddComponent<Animator>();

        // ---------- магический шар ----------
        var orb = Prim(PrimitiveType.Sphere, "MagicOrb", Particle("OrbMat", "soft", new Color(2f, 3f, 5f), true),
            new Vector3(86, 7.5f, 88), Vector3.one * 0.6f, null);
        orb.AddComponent<Animator>();

        // ---------- эффекты (Particle System) ----------
        var mist = Fx("FX_Mist", new Vector3(100, 5.8f, 100), Particle("MistMat", "soft", new Color(0.75f, 0.8f, 0.9f, 0.12f), false),
            9f, 8f, 0.3f, 400, new Vector3(80, 0.5f, 80));
        var fireflies = Fx("FX_Fireflies", new Vector3(100, 8, 105), Particle("FlyMat", "soft", new Color(3f, 2.4f, 0.8f), true),
            5f, 0.18f, 0.5f, 200, new Vector3(40, 5, 50));
        var trail = Fx("FX_OrbTrail", orb.transform.position, Particle("TrailMat", "soft", new Color(0.6f, 1.5f, 3f), true),
            1.2f, 0.35f, 0.3f, 90, Vector3.one * 0.3f);
        trail.transform.SetParent(orb.transform, true);

        var sparks = Fx("FX_PortalSparks", Portal + new Vector3(0, 0, -0.4f), Particle("SparkMat", "soft", new Color(1f, 2f, 5f), true),
            1.5f, 0.3f, 1.5f, 120, Vector3.one);
        var sh = sparks.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 4f;
        sh.scale = Vector3.one;
        var sm = sparks.main;
        sm.playOnAwake = false;
        sm.prewarm = false;

        var flash = Fx("FX_Flash", Portal + new Vector3(0, 0, -1), Particle("FlashMat", "soft", new Color(4f, 5f, 7f), true),
            1f, 18f, 0f, 0, Vector3.one * 0.1f);
        var fm = flash.main;
        fm.loop = false;
        fm.playOnAwake = false;
        fm.prewarm = false;
        var fe = flash.emission;
        fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

        // ---------- камеры Cinemachine ----------
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.farClipPlane = 600;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        camGo.AddComponent<AudioListener>();
        var brain = camGo.AddComponent<CinemachineBrain>();

        var target = new GameObject("PortalTarget").transform;
        target.position = Portal;

        // 1. пролёт по Dolly Track, смотрит на портал
        var cam1 = VCam("CM1_Dolly", new Vector3(65, 32, 30), 55);
        cam1.LookAt = target;
        cam1.gameObject.AddComponent<CinemachineRotationComposer>();
        var dolly1 = Dolly(cam1, "DollyTrack_1", new Vector3(65, 32, 30), new Vector3(88, 20, 55), new Vector3(104, 13, 80));

        // 2. статичная камера
        var cam2 = VCam("CM2_Static", new Vector3(120, 8, 99), 50);
        cam2.transform.LookAt(Portal + new Vector3(-2, -1, 0));

        // 3. следящая камера за шаром
        var cam3 = VCam("CM3_Follow", new Vector3(83, 10, 80), 50);
        cam3.Follow = orb.transform;
        cam3.LookAt = orb.transform;
        var follow = cam3.gameObject.AddComponent<CinemachineFollow>();
        follow.TrackerSettings.BindingMode = BindingMode.WorldSpace;
        follow.FollowOffset = new Vector3(-2.5f, 2f, -7f);
        cam3.gameObject.AddComponent<CinemachineRotationComposer>();

        // 4. приближение к порталу с тряской
        var cam4 = VCam("CM4_Shake", new Vector3(100, 8, 96), 55);
        cam4.LookAt = target;
        cam4.gameObject.AddComponent<CinemachineRotationComposer>();
        var dolly2 = Dolly(cam4, "DollyTrack_2", new Vector3(100, 8, 96), new Vector3(100, 9, 103), new Vector3(100, 10, 110));
        var shake = cam4.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
        shake.NoiseProfile = MakeNoise();
        shake.AmplitudeGain = 1f;
        shake.FrequencyGain = 1f;

        // ---------- интерфейс: вспышка, затемнение, логотип ----------
        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var white = Panel("WhiteFlash", canvas.transform, Color.white);
        var black = Panel("BlackFade", canvas.transform, Color.black);
        var logo = new GameObject("Logo");
        logo.transform.SetParent(canvas.transform, false);
        var text = logo.AddComponent<Text>();
        text.text = "ЗАБЫТЫЙ ПОРТАЛ";
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 110;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(0.75f, 0.9f, 1f);
        text.rectTransform.sizeDelta = new Vector2(1600, 300);
        logo.AddComponent<CanvasGroup>().alpha = 0;
        logo.AddComponent<Animator>();

        // ---------- пост-обработка ----------
        SetupVolume();

        // ---------- Timeline ----------
        var directorGo = new GameObject("Director");
        var director = directorGo.AddComponent<PlayableDirector>();
        var audio = directorGo.AddComponent<AudioSource>();
        audio.playOnAwake = false;

        var tl = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(tl, Gen + "/IntroTimeline.playable");
        director.playableAsset = tl;
        director.playOnAwake = true;
        director.extrapolationMode = DirectorWrapMode.Hold;

        var camTrack = tl.CreateTrack<CinemachineTrack>(null, "Cameras");
        director.SetGenericBinding(camTrack, brain);
        var s1 = Shot(director, camTrack, cam1, 0, 7);
        var s2 = Shot(director, camTrack, cam2, 6, 5.5);
        var s3 = Shot(director, camTrack, cam3, 10.5, 5);
        var s4 = Shot(director, camTrack, cam4, 14.5, Length - 14.5);
        Blend(s1, s2, 1); Blend(s2, s3, 1); Blend(s3, s4, 1);

        // движение по рельсам
        Animate(director, tl, dolly1.gameObject, "Dolly1",
            (typeof(CinemachineSplineDolly), DollyProperty(dolly1), Curve(0, 0, 7, 1)));
        Animate(director, tl, dolly2.gameObject, "Dolly2",
            (typeof(CinemachineSplineDolly), DollyProperty(dolly2), Curve(0, 0, 14.5f, 0, 19.5f, 1)));
        // полёт шара
        Animate(director, tl, orb, "Orb",
            (typeof(Transform), "m_LocalPosition.x", Curve(0, 86, 9.5f, 86, 12.5f, 95, 15.5f, 100)),
            (typeof(Transform), "m_LocalPosition.y", Curve(0, 7.5f, 9.5f, 7.5f, 12.5f, 9, 15.5f, 10)),
            (typeof(Transform), "m_LocalPosition.z", Curve(0, 88, 9.5f, 88, 12.5f, 104, 15.5f, 120.5f)));
        // портал открывается и крутится
        var open = Curve(0, 0, 15.5f, 0, 17.5f, 8, Length, 8.5f);
        Animate(director, tl, disc, "PortalOpen",
            (typeof(Transform), "m_LocalScale.x", open),
            (typeof(Transform), "m_LocalScale.y", open),
            (typeof(Transform), "m_LocalScale.z", Curve(0, 1, Length, 1)),
            (typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Linear(0, 0, Length, 1800)));
        Animate(director, tl, lightGo, "PortalLightAnim",
            (typeof(Light), "m_Intensity", Curve(0, 0, 15, 0, 18, 60, 19.3f, 300, 20.5f, 40)));
        Animate(director, tl, white, "Flash",
            (typeof(CanvasGroup), "m_Alpha", Curve(0, 0, 18.9f, 0, 19.4f, 1, 20.3f, 0, Length, 0)));
        Animate(director, tl, black, "Fade",
            (typeof(CanvasGroup), "m_Alpha", Curve(0, 1, 1.5f, 0, 19.4f, 0, 20.3f, 1, Length, 1)));
        Animate(director, tl, logo, "LogoAnim",
            (typeof(CanvasGroup), "m_Alpha", Curve(0, 0, 20.3f, 0, 21.3f, 1, Length, 1)));

        // включение объектов
        var act = tl.CreateTrack<ActivationTrack>(null, "Orb Activation");
        var actClip = act.CreateDefaultClip();
        actClip.start = 9.5;
        actClip.duration = 6;
        director.SetGenericBinding(act, orb);

        // сигналы
        var receiver = directorGo.AddComponent<SignalReceiver>();
        var signals = tl.CreateTrack<SignalTrack>(null, "Signals");
        director.SetGenericBinding(signals, receiver);
        Signal(signals, receiver, "PortalOpenSignal", 15.5, sparks.Play);
        Signal(signals, receiver, "FlashSignal", 19.2, flash.Play);

        // звук
        var audioTrack = tl.CreateTrack<AudioTrack>(null, "Ambient");
        audioTrack.CreateClip(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ambient.wav"));
        director.SetGenericBinding(audioTrack, audio);

        EditorUtility.SetDirty(tl);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Scenes/Intro.unity");
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = directorGo;
        Debug.Log("Готово! Нажми Play.");
    }

    // ================= настройка проекта =================
    static void SetupURP()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        string path = Gen + "/URP.asset";
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
        if (urp == null)
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            AssetDatabase.CreateAsset(renderer, Gen + "/URP_Renderer.asset");
            urp = UniversalRenderPipelineAsset.Create(renderer);
            urp.supportsHDR = true;
            urp.shadowDistance = 120;
            AssetDatabase.CreateAsset(urp, path);
        }
        GraphicsSettings.defaultRenderPipeline = urp;
        QualitySettings.renderPipeline = urp;
    }

    static Light SetupLight()
    {
        var go = new GameObject("Directional Light");
        var sun = go.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.72f, 0.5f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        go.transform.rotation = Quaternion.Euler(22, -35, 0);

        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetColor("_SkyTint", new Color(0.35f, 0.4f, 0.65f));
        sky.SetFloat("_AtmosphereThickness", 1.3f);
        sky.SetFloat("_Exposure", 0.9f);
        AssetDatabase.CreateAsset(sky, Gen + "/Sky.mat");
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.33f, 0.36f, 0.48f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.007f;
        RenderSettings.fogColor = new Color(0.45f, 0.48f, 0.62f);
        return sun;
    }

    // ================= террейн =================
    static void BuildTerrain()
    {
        var data = new TerrainData();
        data.heightmapResolution = 257;
        data.size = new Vector3(200, 60, 200);
        AssetDatabase.CreateAsset(data, Gen + "/Terrain.asset");

        var h = new float[257, 257];
        for (int z = 0; z < 257; z++)
            for (int x = 0; x < 257; x++)
            {
                float wx = x * 200f / 256, wz = z * 200f / 256;
                // ровная поляна в центре, горы по краям
                float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(100, 100));
                float m = Mathf.SmoothStep(0, 1, (dist - 45) / 50);
                float hills = Mathf.PerlinNoise(wx * 0.035f, wz * 0.035f);
                float small = Mathf.PerlinNoise(wx * 0.12f, wz * 0.12f);
                h[z, x] = (5f + m * (8 + hills * 30 + small * 4)) / 60f;
            }
        data.SetHeights(0, 0, h);

        data.terrainLayers = new[] { Layer("grass"), Layer("dirt"), Layer("rock") };
        data.alphamapResolution = 256;
        var map = new float[256, 256, 3];
        for (int z = 0; z < 256; z++)
            for (int x = 0; x < 256; x++)
            {
                float nx = x / 255f, nz = z / 255f;
                float rock = Mathf.Clamp01((data.GetSteepness(nx, nz) - 18) / 15);
                float path = Mathf.Clamp01(1 - (Mathf.Abs(nx * 200 - 100) - 2) / 3f) * (nz * 200 < 122 ? 1 : 0);
                float dirt = Mathf.Max(path, Mathf.Clamp01(Mathf.PerlinNoise(nx * 14, nz * 14) * 3 - 1.8f)) * (1 - rock);
                map[z, x, 0] = 1 - rock - dirt;
                map[z, x, 1] = dirt;
                map[z, x, 2] = rock;
            }
        data.SetAlphamaps(0, 0, map);

        // трава
        data.SetDetailResolution(256, 16);
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        var grass = new DetailPrototype
        {
            prototypeTexture = Tex("grassblade"),
            renderMode = DetailRenderMode.Grass,
            usePrototypeMesh = false,
            minWidth = 0.6f, maxWidth = 1.1f,
            minHeight = 0.5f, maxHeight = 1.0f,
            healthyColor = Color.white,
            dryColor = new Color(0.85f, 0.8f, 0.5f)
        };
        data.detailPrototypes = new[] { grass };
        var details = new int[256, 256];
        for (int z = 0; z < 256; z++)
            for (int x = 0; x < 256; x++)
                details[z, x] = map[z, x, 0] > 0.6f ? UnityEngine.Random.Range(0, 4) : 0;
        data.SetDetailLayer(0, 0, 0, details);

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Terrain";
        var terrain = go.GetComponent<Terrain>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
        AssetDatabase.CreateAsset(mat, Gen + "/TerrainMat.mat");
        terrain.materialTemplate = mat;
        terrain.detailObjectDistance = 120;
    }

    static TerrainLayer Layer(string name)
    {
        var l = new TerrainLayer { diffuseTexture = Tex(name), tileSize = new Vector2(8, 8), smoothness = 0 };
        AssetDatabase.CreateAsset(l, Gen + "/Layer_" + name + ".terrainlayer");
        return l;
    }

    // ================= окружение: деревья, камни, руины =================
    static void BuildProps()
    {
        UnityEngine.Random.InitState(7);
        Material bark = Lit("Bark", new Color(0.25f, 0.16f, 0.09f));
        Material leaves = Lit("Leaves", new Color(0.13f, 0.3f, 0.15f));
        Material stone = Lit("RuinStone", new Color(0.5f, 0.48f, 0.43f));
        var trees = new GameObject("Trees").transform;
        var rocks = new GameObject("Rocks").transform;
        var ruins = new GameObject("Ruins").transform;
        var terrain = Terrain.activeTerrain;

        for (int i = 0; i < 70; i++)
        {
            Vector3 p = RandomPoint();
            p.y = terrain.SampleHeight(p);
            var tree = new GameObject("Tree").transform;
            tree.SetParent(trees);
            tree.position = p;
            Prim(PrimitiveType.Cylinder, "Trunk", bark, p + Vector3.up * 1.5f, new Vector3(0.6f, 1.5f, 0.6f), tree);
            for (int k = 0; k < 3; k++)
                Prim(PrimitiveType.Sphere, "Crown", leaves, p + Vector3.up * (3.2f + k * 1.1f),
                    new Vector3(3.2f - k * 0.8f, 1.7f, 3.2f - k * 0.8f), tree);
            tree.localScale = Vector3.one * UnityEngine.Random.Range(0.8f, 1.4f);
        }

        for (int i = 0; i < 35; i++)
        {
            Vector3 p = RandomPoint();
            p.y = terrain.SampleHeight(p) + 0.2f;
            var rock = Prim(PrimitiveType.Cube, "Rock", stone, p,
                new Vector3(UnityEngine.Random.Range(0.7f, 2.5f), UnityEngine.Random.Range(0.6f, 1.6f), UnityEngine.Random.Range(0.7f, 2f)), rocks);
            rock.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-25, 25), UnityEngine.Random.Range(0, 360), UnityEngine.Random.Range(-25, 25));
        }

        // колонны вдоль дороги, часть сломана
        float[] heights = { 6f, 3.5f, 5f, 2f };
        for (int i = 0; i < 4; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                float height = heights[(i + (side > 0 ? 1 : 0)) % 4];
                var p = new Vector3(100 + side * 7, 5 + height / 2, 92 + i * 8);
                Prim(PrimitiveType.Cylinder, "Column", stone, p, new Vector3(1.3f, height / 2, 1.3f), ruins);
                Prim(PrimitiveType.Cube, "ColumnBase", stone, new Vector3(p.x, 5.2f, p.z), new Vector3(2, 0.5f, 2), ruins);
            }
        Prim(PrimitiveType.Cube, "Step1", stone, new Vector3(100, 5.1f, 119), new Vector3(10, 0.4f, 6), ruins);
        Prim(PrimitiveType.Cube, "Step2", stone, new Vector3(100, 5.4f, 120), new Vector3(8, 0.4f, 4), ruins);
    }

    static Vector3 RandomPoint()
    {
        while (true)
        {
            var p = new Vector3(UnityEngine.Random.Range(35f, 165f), 0, UnityEngine.Random.Range(45f, 165f));
            // не ставим на дорогу и там, где летают камеры
            if (Mathf.Abs(p.x - 100) > 24 || p.z > 132) return p;
        }
    }

    // ================= помощники =================
    static Texture2D Tex(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/" + name + ".png");

    static Material Lit(string name, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(m, Gen + "/" + name + ".mat");
        return m;
    }

    static Material Particle(string name, string texture, Color color, bool additive)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", Tex(texture));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", additive ? 2 : 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0);
        m.SetFloat("_Cull", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(m, Gen + "/" + name + ".mat");
        return m;
    }

    static GameObject Prim(PrimitiveType type, string name, Material mat, Vector3 pos, Vector3 scale, Transform parent)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = scale;
        if (parent != null) go.transform.SetParent(parent, true);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static ParticleSystem Fx(string name, Vector3 pos, Material mat, float life, float size, float speed, float rate, Vector3 box)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = size;
        main.startSpeed = speed;
        main.maxParticles = 4000;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;

        // плавное появление и исчезновение
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0, 1) });
        col.color = g;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    static CinemachineCamera VCam(string name, Vector3 pos, float fov)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var cam = go.AddComponent<CinemachineCamera>();
        cam.Lens.FieldOfView = fov;
        cam.Lens.FarClipPlane = 600;
        return cam;
    }

    static CinemachineSplineDolly Dolly(CinemachineCamera cam, string name, params Vector3[] points)
    {
        var container = new GameObject(name).AddComponent<SplineContainer>();
        container.Spline.Clear();
        foreach (var p in points)
            container.Spline.Add(new BezierKnot((float3)p), TangentMode.AutoSmooth);
        var dolly = cam.gameObject.AddComponent<CinemachineSplineDolly>();
        dolly.Spline = container;
        dolly.PositionUnits = PathIndexUnit.Normalized;
        dolly.CameraPosition = 0;
        return dolly;
    }

    // имя поля позиции на рельсах (для анимации)
    static string DollyProperty(CinemachineSplineDolly dolly)
    {
        var so = new SerializedObject(dolly);
        foreach (var path in new[] { "SplineSettings.Position", "m_SplineSettings.Position" })
            if (so.FindProperty(path) != null) return path;
        Debug.LogWarning("Не найдено поле позиции Spline Dolly - проверь анимацию рельсов");
        return "SplineSettings.Position";
    }

    static NoiseSettings MakeNoise()
    {
        var n = ScriptableObject.CreateInstance<NoiseSettings>();
        var x = new NoiseSettings.NoiseParams { Frequency = 9, Amplitude = 0.7f };
        var y = new NoiseSettings.NoiseParams { Frequency = 11, Amplitude = 0.7f };
        n.OrientationNoise = new[] { new NoiseSettings.TransformNoiseParams { X = x, Y = y } };
        n.PositionNoise = new NoiseSettings.TransformNoiseParams[0];
        AssetDatabase.CreateAsset(n, Gen + "/Shake.asset");
        return n;
    }

    static GameObject Panel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.AddComponent<CanvasGroup>().alpha = 0;
        go.AddComponent<Animator>();
        return go;
    }

    static void SetupVolume()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Gen + "/PostProcess.asset");

        var bloom = Add<Bloom>(profile);
        bloom.intensity.Override(1.2f);
        bloom.threshold.Override(1f);
        var color = Add<ColorAdjustments>(profile);
        color.contrast.Override(12);
        color.saturation.Override(8);
        var dof = Add<DepthOfField>(profile);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(60);
        dof.gaussianEnd.Override(150);
        var vignette = Add<Vignette>(profile);
        vignette.intensity.Override(0.3f);

        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(profile);
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    static TimelineClip Shot(PlayableDirector director, CinemachineTrack track, CinemachineCamera cam, double start, double duration)
    {
        var clip = track.CreateClip<CinemachineShot>();
        clip.start = start;
        clip.duration = duration;
        clip.displayName = cam.name;
        var shot = (CinemachineShot)clip.asset;
        shot.VirtualCamera.exposedName = GUID.Generate().ToString();
        director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
        EditorUtility.SetDirty(shot);
        return clip;
    }

    static void Blend(TimelineClip a, TimelineClip b, double time)
    {
        a.blendOutDuration = time;
        b.blendInDuration = time;
    }

    // пары (время, значение)
    static AnimationCurve Curve(params float[] v)
    {
        var c = new AnimationCurve();
        for (int i = 0; i < v.Length; i += 2) c.AddKey(v[i], v[i + 1]);
        for (int i = 0; i < c.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        return c;
    }

    static void Animate(PlayableDirector director, TimelineAsset tl, GameObject target, string name,
        params (System.Type type, string property, AnimationCurve curve)[] curves)
    {
        var anim = new AnimationClip { name = name };
        foreach (var c in curves)
        {
            // все клипы одной длины - 22 секунды
            var curve = c.curve;
            if (curve[curve.length - 1].time < Length) curve.AddKey(Length, curve[curve.length - 1].value);
            AnimationUtility.SetEditorCurve(anim, EditorCurveBinding.FloatCurve("", c.type, c.property), curve);
        }
        AssetDatabase.CreateAsset(anim, Gen + "/" + name + ".anim");

        var animator = target.GetComponent<Animator>();
        if (animator == null) animator = target.AddComponent<Animator>();
        var track = tl.CreateTrack<AnimationTrack>(null, name);
        var clip = track.CreateClip(anim);
        clip.start = 0;
        clip.duration = Length;
        ((AnimationPlayableAsset)clip.asset).removeStartOffset = false;
        director.SetGenericBinding(track, animator);
    }

    static void Signal(SignalTrack track, SignalReceiver receiver, string name, double time, UnityAction action)
    {
        var signal = ScriptableObject.CreateInstance<SignalAsset>();
        AssetDatabase.CreateAsset(signal, Gen + "/" + name + ".signal");
        var emitter = track.CreateMarker<SignalEmitter>(time);
        emitter.asset = signal;
        var evt = new UnityEvent();
        UnityEventTools.AddPersistentListener(evt, action);
        receiver.AddReaction(signal, evt);
    }
}
