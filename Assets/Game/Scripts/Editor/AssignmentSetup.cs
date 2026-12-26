using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public static class AssignmentSetup
{
    const string ScenePath = "Assets/Game/Art/Scenes/level1.unity";
    const string Tiles = "Assets/Game/Art/Kenney/tilemap_packed.png";
    const string Chars = "Assets/Game/Art/Kenney/tilemap-characters_packed.png";
    const string Prefabs = "Assets/Game/Prefabs";
    const string Anims = "Assets/Game/Animations";

    [MenuItem("Tools/Assignment/1 Import TMP Essentials")]
    public static void ImportTmp()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
        var pkg = System.IO.Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", System.IO.SearchOption.AllDirectories).First();
        AssetDatabase.ImportPackage(pkg, false);
    }

    [MenuItem("Tools/Assignment/2 Setup Level")]
    public static void Setup()
    {
        SetupTagsAndLayers();
        Folder(Prefabs);
        Folder(Anims);

        var scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (var name in new[] { "Player", "SpawnPoint", "GameManager", "Coins", "Enemies", "KillZone", "Goal", "Canvas", "EventSystem" })
        {
            var old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        int enemyLayer = LayerMask.NameToLayer("Enemy");

        var ground = GameObject.Find("Ground");
        ground.layer = groundLayer;
        var groundMap = ground.GetComponent<Tilemap>();
        if (ground.GetComponent<TilemapCollider2D>() == null)
        {
            var body = ground.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            ground.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            ground.AddComponent<CompositeCollider2D>();
        }
        groundMap.CompressBounds();
        var bounds = groundMap.cellBounds;

        var noFriction = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/Game/Art/NoFriction.physicsMaterial2D");
        if (noFriction == null)
        {
            noFriction = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(noFriction, "Assets/Game/Art/NoFriction.physicsMaterial2D");
        }

        var playerPrefab = PlayerPrefab(noFriction, 1 << groundLayer);
        var coinPrefab = CoinPrefab();
        var erlikPrefab = ErlikPrefab(enemyLayer, (1 << groundLayer) | (1 << enemyLayer));
        var goalPrefab = GoalPrefab();

        float startX = bounds.xMin + 3;
        var spawn = new GameObject("SpawnPoint").transform;
        spawn.position = new Vector3(startX + 0.5f, Top(groundMap, (int)startX) + 1f, 0f);

        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
        player.transform.position = spawn.position;

        var coins = new GameObject("Coins").transform;
        for (int x = bounds.xMin + 8; x < bounds.xMax - 6; x += 6)
        {
            float top = Top(groundMap, x);
            if (float.IsNaN(top)) continue;
            var c = (GameObject)PrefabUtility.InstantiatePrefab(coinPrefab, coins);
            c.transform.position = new Vector3(x + 0.5f, top + 1.5f, 0f);
        }

        var enemies = new GameObject("Enemies").transform;
        for (int x = bounds.xMin + 20; x < bounds.xMax - 10; x += 25)
        {
            float top = Top(groundMap, x);
            if (float.IsNaN(top)) continue;
            var e = (GameObject)PrefabUtility.InstantiatePrefab(erlikPrefab, enemies);
            e.transform.position = new Vector3(x + 0.5f, top + 0.7f, 0f);
        }

        int goalX = bounds.xMax - 3;
        while (float.IsNaN(Top(groundMap, goalX)) && goalX > bounds.xMin) goalX--;
        var goal = (GameObject)PrefabUtility.InstantiatePrefab(goalPrefab, scene);
        goal.transform.position = new Vector3(goalX + 0.5f, Top(groundMap, goalX) + 0.5f, 0f);

        var kill = new GameObject("KillZone");
        kill.transform.position = new Vector3(bounds.center.x, bounds.yMin - 4f, 0f);
        var killBox = kill.AddComponent<BoxCollider2D>();
        killBox.isTrigger = true;
        killBox.size = new Vector2(bounds.size.x + 40f, 2f);
        kill.AddComponent<KillZone>();

        var cam = GameObject.Find("Main Camera");
        var follow = cam.GetComponent<CameraFollow>();
        if (follow == null) follow = cam.AddComponent<CameraFollow>();
        Set(follow, "target", player.transform);
        Set(follow, "levelLeft", (float)bounds.xMin);
        Set(follow, "levelRight", (float)bounds.xMax);
        Set(follow, "levelBottom", (float)bounds.yMin - 2f);
        Set(follow, "levelTop", 22f);

        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        Set(gm, "player", player.GetComponent<Rigidbody2D>());
        Set(gm, "spawnPoint", spawn);

        BuildUI(gm);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Assignment setup done. Level width: " + bounds.size.x + " tiles");
    }

    [MenuItem("Tools/Assignment/3 Build Windows")]
    public static void BuildWindows()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Build/Windows/Dot2015_SandBox.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log("Build result: " + report.summary.result);
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    const string Bg = "Assets/Game/Art/Backgrounds";
    const string BgSheet = "Assets/Game/Art/Kenney/tilemap-backgrounds_packed.png";

    [MenuItem("Tools/Assignment/4 Add Background")]
    public static void AddBackground()
    {
        Folder(Bg);
        var sky = Texture(Bg + "/sky.png", SkyTexture());
        var mountains = Texture(Bg + "/mountains.png", MountainTexture());
        var hills = Texture(Bg + "/hills.png", StripTexture(0, 96));
        var trees = Texture(Bg + "/trees.png", StripTexture(144, 48));

        var scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (var name in new[] { "ParallaxBackground", "StaticBackground" })
        {
            var old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        var follow = GameObject.Find("Main Camera").GetComponent<CameraFollow>();
        var so = new SerializedObject(follow);
        float left = so.FindProperty("levelLeft").floatValue;
        float right = so.FindProperty("levelRight").floatValue;
        GameObject.Find("Main Camera").GetComponent<Camera>().backgroundColor = new Color32(78, 164, 232, 255);
        foreach (var icon in new[] { "CoinIcon", "HeartIcon" })
            ((RectTransform)GameObject.Find(icon).transform).sizeDelta = new Vector2(16, 16);

        var root = new GameObject("StaticBackground").transform;
        Layer(root, "Sky", sky, 4f, 10f, -100, left, right);
        Layer(root, "Mountains", mountains, 2f, 3.2f, -90, left, right);
        Layer(root, "Hills", hills, 2f, 2f, -80, left, right);
        Layer(root, "Trees", trees, 1.6f, 0.4f, -70, left, right);

        var ppc = GameObject.Find("Main Camera").GetComponents<MonoBehaviour>().First(m => m.GetType().Name == "PixelPerfectCamera");
        var pso = new SerializedObject(ppc);
        pso.FindProperty("m_GridSnapping").intValue = 2;
        pso.ApplyModifiedPropertiesWithoutUndo();

        FixSprite("Coin", null, TileTexture("coin", 151));
        FixSprite("Goal", null, TileTexture("pole", 131));
        FixSprite("Goal", "Flag", TileTexture("flag", 111));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Static background added");
    }

    static void Layer(Transform root, string name, Sprite sprite, float scale, float topY, int order, float left, float right)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        float height = sprite.bounds.size.y * scale;
        go.transform.position = new Vector3((left + right) / 2f, topY - height / 2f, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.sortingLayerName = "Background";
        sr.sortingOrder = order;
        sr.size = new Vector2((right - left + 40f) / scale, sprite.bounds.size.y);
    }

    static Sprite TileTexture(string name, int index)
    {
        var src = new Texture2D(2, 2);
        src.LoadImage(System.IO.File.ReadAllBytes(Tiles));
        int sx = index % 20 * 18, sy = src.height - (index / 20 + 1) * 18;
        var tex = new Texture2D(18, 18);
        tex.SetPixels(src.GetPixels(sx, sy, 18, 18));
        return Texture("Assets/Game/Art/" + name + ".png", tex, TextureWrapMode.Clamp);
    }

    static void FixSprite(string prefab, string child, Sprite sprite)
    {
        string path = Prefabs + "/" + prefab + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var t = child == null ? root.transform : root.transform.Find(child);
        t.GetComponent<SpriteRenderer>().sprite = sprite;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static Texture2D SkyTexture()
    {
        var top = new Color32(78, 164, 232, 255);
        var bottom = new Color32(206, 238, 255, 255);
        var tex = new Texture2D(4, 72);
        for (int y = 0; y < 72; y++)
        {
            var c = Color32.Lerp(bottom, top, Mathf.Floor(y / 6f) / 11f);
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
        }
        return tex;
    }

    static Texture2D MountainTexture()
    {
        int w = 192, h = 48;
        var tex = new Texture2D(w, h);
        var light = new Color32(150, 178, 222, 255);
        var dark = new Color32(116, 142, 196, 255);
        var snow = new Color32(240, 248, 255, 255);
        var peaks = new[] { new Vector3(20, 30, 36), new Vector3(62, 22, 24), new Vector3(100, 34, 42), new Vector3(140, 24, 28), new Vector3(172, 26, 33) };
        for (int x = 0; x < w; x++)
        {
            int top = 0;
            Vector3 best = Vector3.zero;
            float dx = 0f;
            foreach (var p in peaks)
                for (int k = -1; k <= 1; k++)
                {
                    float d = x - (p.x + k * w);
                    int ph = Mathf.RoundToInt(p.z - Mathf.Abs(d) * p.z / p.y);
                    if (ph > top) { top = ph; best = p; dx = d; }
                }
            for (int y = 0; y < h; y++)
            {
                Color32 c = new Color32(0, 0, 0, 0);
                if (y < top) c = best.z > 30 && y >= best.z - 6 ? snow : dx <= 0 ? light : dark;
                tex.SetPixel(x, y, c);
            }
        }
        return tex;
    }

    static Texture2D StripTexture(int startX, int width)
    {
        var src = new Texture2D(2, 2);
        src.LoadImage(System.IO.File.ReadAllBytes(BgSheet));
        int pad = 72;
        var tex = new Texture2D(width, src.height + pad);
        Color skyColor = src.GetPixel(startX, src.height - 1);
        for (int x = 0; x < width; x++)
            for (int y = 0; y < src.height + pad; y++)
            {
                var c = src.GetPixel(startX + x, Mathf.Max(0, y - pad));
                tex.SetPixel(x, y, c == skyColor ? Color.clear : c);
            }
        return tex;
    }

    static Sprite Texture(string path, Texture2D tex, TextureWrapMode wrap = TextureWrapMode.Repeat)
    {
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 18;
        imp.filterMode = FilterMode.Point;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.wrapMode = wrap;
        imp.mipmapEnabled = false;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static GameObject PlayerPrefab(PhysicsMaterial2D mat, int groundMask)
    {
        var idle = Sprite(Chars, 4);
        var walk = Sprite(Chars, 5);

        var go = new GameObject("Player");
        go.tag = "Player";
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = idle;
        sr.sortingLayerName = "Character";
        var rb = Body(go);
        var cap = go.AddComponent<CapsuleCollider2D>();
        cap.size = new Vector2(0.9f, 1.2f);
        cap.offset = new Vector2(0f, -0.06f);
        cap.sharedMaterial = mat;

        var check = new GameObject("GroundCheck").transform;
        check.SetParent(go.transform, false);
        check.localPosition = new Vector3(0f, -0.66f, 0f);

        var anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = PlayerAnimator(idle, walk);

        var pc = go.AddComponent<PlayerController>();
        Set(pc, "groundCheck", check);
        Set(pc, "jumpForce", 17f);
        SetMask(pc, "groundLayer", groundMask);

        return Save(go, "Player");
    }

    static GameObject CoinPrefab()
    {
        var go = new GameObject("Coin");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite(Tiles, 151);
        sr.sortingLayerName = "Character";
        go.AddComponent<CircleCollider2D>().isTrigger = true;
        go.AddComponent<Coin>();
        return Save(go, "Coin");
    }

    static GameObject ErlikPrefab(int layer, int obstacles)
    {
        var go = new GameObject("Erlik");
        go.tag = "Enemy";
        go.layer = layer;
        var sr = go.AddComponent<SpriteRenderer>();
        var a = Sprite(Chars, 18);
        var b = Sprite(Chars, 19);
        sr.sprite = a;
        sr.sortingLayerName = "Character";
        Body(go);
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.8f, 0.7f);
        box.offset = new Vector2(0f, -0.3f);
        go.AddComponent<Animator>().runtimeAnimatorController = ErlikAnimator(a, b);
        var e = go.AddComponent<Erlik>();
        SetMask(e, "obstacleLayers", obstacles);
        Set(e, "turnAtLedges", true);
        return Save(go, "Erlik");
    }

    static GameObject GoalPrefab()
    {
        var go = new GameObject("Goal");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite(Tiles, 131);
        sr.sortingLayerName = "Character";
        var flag = new GameObject("Flag");
        flag.transform.SetParent(go.transform, false);
        flag.transform.localPosition = Vector3.up;
        var fsr = flag.AddComponent<SpriteRenderer>();
        fsr.sprite = Sprite(Tiles, 111);
        fsr.sortingLayerName = "Character";
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(1f, 2f);
        box.offset = new Vector2(0f, 0.5f);
        go.AddComponent<Goal>();
        return Save(go, "Goal");
    }

    static RuntimeAnimatorController PlayerAnimator(Sprite a, Sprite b)
    {
        var idle = Clip("Player_Idle", 8f, true, a);
        var walk = Clip("Player_Walk", 8f, true, a, b, a);
        var jump = Clip("Player_Jump", 8f, false, b);

        string path = Anims + "/Player.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        var sm = ctrl.layers[0].stateMachine;
        var sIdle = sm.AddState("Player_Idle");
        sIdle.motion = idle;
        var sWalk = sm.AddState("Player_Walk");
        sWalk.motion = walk;
        var sJump = sm.AddState("Player_Jump");
        sJump.motion = jump;
        sm.defaultState = sIdle;

        Quick(sIdle.AddTransition(sWalk)).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        Quick(sWalk.AddTransition(sIdle)).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        var any = sm.AddAnyStateTransition(sJump);
        any.canTransitionToSelf = false;
        Quick(any).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
        Quick(sJump.AddTransition(sIdle)).AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
        return ctrl;
    }

    static RuntimeAnimatorController ErlikAnimator(Sprite a, Sprite b)
    {
        var walk = Clip("Erlik_Walk", 6f, true, a, b, a);
        string path = Anims + "/Erlik.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.layers[0].stateMachine.AddState("Erlik_Walk").motion = walk;
        return ctrl;
    }

    static AnimatorStateTransition Quick(AnimatorStateTransition t)
    {
        t.hasExitTime = false;
        t.duration = 0f;
        return t;
    }

    static AnimationClip Clip(string name, float fps, bool loop, params Sprite[] frames)
    {
        var clip = new AnimationClip { frameRate = fps };
        var keys = frames.Select((s, i) => new ObjectReferenceKeyframe { time = i / fps, value = s }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        string path = Anims + "/" + name + ".anim";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void BuildUI(GameManager gm)
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        canvasGo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = canvasGo.transform;

        Icon("CoinIcon", root, Sprite(Tiles, 151), new Vector2(14, -12));
        var coinText = Text("CoinText", root, "x 0", new Vector2(0, 1), new Vector2(26, -12), TextAlignmentOptions.Left);
        Icon("HeartIcon", root, Sprite(Tiles, 44), new Vector2(14, -30));
        var livesText = Text("LivesText", root, "x 3", new Vector2(0, 1), new Vector2(26, -30), TextAlignmentOptions.Left);
        var timeText = Text("TimeText", root, "TIME 120", new Vector2(1, 1), new Vector2(-8, -12), TextAlignmentOptions.Right);

        var hud = canvasGo.AddComponent<HUD>();
        Set(hud, "coinsText", coinText);
        Set(hud, "livesText", livesText);
        Set(hud, "timeText", timeText);

        Set(gm, "winPanel", Panel("WinPanel", root, "YOU WIN!", gm));
        Set(gm, "losePanel", Panel("LosePanel", root, "GAME OVER", gm));

        var es = new GameObject("EventSystem", typeof(EventSystem));
        es.AddComponent<InputSystemUIInputModule>();
    }

    static GameObject Panel(string name, Transform parent, string title, GameManager gm)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);
        var t = Text("Title", go.transform, title, new Vector2(0.5f, 0.5f), new Vector2(0, 25), TextAlignmentOptions.Center);
        t.fontSize = 24;

        var btnGo = new GameObject("PlayAgain", typeof(RectTransform));
        btnGo.transform.SetParent(go.transform, false);
        var brt = (RectTransform)btnGo.transform;
        brt.sizeDelta = new Vector2(90, 24);
        brt.anchoredPosition = new Vector2(0, -15);
        btnGo.AddComponent<Image>().color = Color.white;
        var btn = btnGo.AddComponent<Button>();
        UnityEventTools.AddPersistentListener(btn.onClick, gm.Restart);
        var bt = Text("Label", btnGo.transform, "Play again", new Vector2(0.5f, 0.5f), Vector2.zero, TextAlignmentOptions.Center);
        bt.color = Color.black;
        go.SetActive(false);
        return go;
    }

    static void Icon(string name, Transform parent, Sprite sprite, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.anchoredPosition = pos;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        rt.sizeDelta = new Vector2(16, 16);
    }

    static TMP_Text Text(string name, Transform parent, string value, Vector2 anchor, Vector2 pos, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(align == TextAlignmentOptions.Left ? 0f : align == TextAlignmentOptions.Right ? 1f : 0.5f, 0.5f);
        rt.sizeDelta = new Vector2(120, 20);
        rt.anchoredPosition = pos;
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = value;
        t.fontSize = 12;
        t.alignment = align;
        return t;
    }

    static Rigidbody2D Body(GameObject go)
    {
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 3f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        return rb;
    }

    static GameObject Save(GameObject go, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + "/" + name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static float Top(Tilemap map, int x)
    {
        for (int y = map.cellBounds.yMax; y >= map.cellBounds.yMin; y--)
            if (map.HasTile(new Vector3Int(x, y, 0))) return y + 1f;
        return float.NaN;
    }

    static Sprite Sprite(string sheet, int index)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(sheet) + "_" + index;
        return AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().First(s => s.name == name);
    }

    static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Set(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Set(Object target, string field, bool value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetMask(Object target, string field, int mask)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).intValue = mask;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Folder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
    }

    static void SetupTagsAndLayers()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tm.FindProperty("tags");
        bool hasEnemy = false;
        for (int i = 0; i < tags.arraySize; i++)
            if (tags.GetArrayElementAtIndex(i).stringValue == "Enemy") hasEnemy = true;
        if (!hasEnemy)
        {
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "Enemy";
        }
        var layers = tm.FindProperty("layers");
        if (LayerMask.NameToLayer("Enemy") < 0)
            layers.GetArrayElementAtIndex(6).stringValue = "Enemy";
        tm.ApplyModifiedPropertiesWithoutUndo();
    }
}
