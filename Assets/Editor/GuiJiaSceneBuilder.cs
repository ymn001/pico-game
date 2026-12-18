using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 《归家》Demo 一键搭建：从现有美术素材自动生成可玩场景
public static class GuiJiaSceneBuilder
{
    const string ScenePath = "Assets/Scenes/归家.unity";
    const string GuiJiaFolder = "Assets/GuiJia";
    const string MatFolder = "Assets/GuiJia/Materials";
    const string FontFolder = "Assets/GuiJia";
    const string DynamicFontPath = "Assets/GuiJia/MSYH_Dynamic.asset";
    const string CardPrefab = "Assets/Source/tool/model/校卡.prefab";
    const string PhonePrefab = "Assets/Source/tool/model/phone anima.prefab";
    const string DeskPrefab = "Assets/Source/tool/model/桌子.prefab";
    const string Book0 = "Assets/Source/tool/model/书.prefab";
    const string Book1 = "Assets/Source/tool/model/书1.prefab";
    const string Book2 = "Assets/Source/tool/model/书2.prefab";
    const string Book3 = "Assets/Source/tool/model/书3.prefab";
    const string SfxFolder = "Assets/Csharp/GameManager/Presentation/音乐音效管理/sfx/";

    [MenuItem("归家/1-一键生成Demo场景")]
    public static void Build()
    {
        BuildInternal(true);
    }

    // 由 GuiJiaAutoBoot 在编辑器加载时自动调用，用户不需要做任何操作
    public static void AutoBuild()
    {
        BuildInternal(false);
    }

    static void BuildInternal(bool interactive)
    {
        TMP_FontAsset font = EnsureDynamicFont();

        if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolders();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Material matFloor = MakeMat("M_Floor", new Color(0.28f, 0.29f, 0.31f));
        Material matWall = MakeMat("M_Wall", new Color(0.52f, 0.53f, 0.55f));
        Material matCeil = MakeMat("M_Ceiling", new Color(0.40f, 0.41f, 0.43f));
        Material matPaper = MakeMat("M_Paper", new Color(0.86f, 0.85f, 0.80f));
        Material matBottle = MakeMat("M_Bottle", new Color(0.85f, 0.45f, 0.20f));

        GameObject env = new GameObject("Environment");

        // ---------- 教室：x[-4,4] z[-3.5,3.5] 高 3.2 ----------
        Box("Floor_Classroom", new Vector3(0f, -0.05f, 0f), new Vector3(8.4f, 0.1f, 7.4f), matFloor, env.transform);
        Box("Ceiling_Classroom", new Vector3(0f, 3.25f, 0f), new Vector3(8.4f, 0.1f, 7.4f), matCeil, env.transform);
        Box("Wall_West", new Vector3(-4.1f, 1.6f, 0f), new Vector3(0.2f, 3.2f, 7.4f), matWall, env.transform);
        Box("Wall_North", new Vector3(0f, 1.6f, 3.6f), new Vector3(8.4f, 3.2f, 0.2f), matWall, env.transform);
        Box("Wall_South", new Vector3(0f, 1.6f, -3.6f), new Vector3(8.4f, 3.2f, 0.2f), matWall, env.transform);

        // 东墙中间留门洞（宽 1.2，高 2.0）
        Box("Wall_East_A", new Vector3(4.1f, 1.6f, -2.1f), new Vector3(0.2f, 3.2f, 3.0f), matWall, env.transform);
        Box("Wall_East_B", new Vector3(4.1f, 1.6f, 2.1f), new Vector3(0.2f, 3.2f, 3.0f), matWall, env.transform);
        Box("Wall_East_Lintel", new Vector3(4.1f, 2.6f, 0f), new Vector3(0.2f, 1.2f, 1.2f), matWall, env.transform);

        // ---------- 走廊：x[4.1,12] z[-1.5,1.5] ----------
        Box("Floor_Corridor", new Vector3(8f, -0.05f, 0f), new Vector3(8.2f, 0.1f, 3.2f), matFloor, env.transform);
        Box("Ceiling_Corridor", new Vector3(8f, 3.25f, 0f), new Vector3(8.2f, 0.1f, 3.2f), matCeil, env.transform);
        Box("Corridor_North", new Vector3(8f, 1.6f, 1.6f), new Vector3(8.2f, 3.2f, 0.2f), matWall, env.transform);
        Box("Corridor_South", new Vector3(8f, 1.6f, -1.6f), new Vector3(8.2f, 3.2f, 0.2f), matWall, env.transform);
        Box("Corridor_End", new Vector3(12.1f, 1.6f, 0f), new Vector3(0.2f, 3.2f, 3.2f), matWall, env.transform);

        // ---------- 灯光 ----------
        GameObject dirGo = new GameObject("Directional Light");
        Light dir = dirGo.AddComponent<Light>();
        dir.type = LightType.Directional;
        dir.color = new Color(0.72f, 0.80f, 1f);
        dir.intensity = 0.45f;
        dirGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        PointLight("Light_Classroom", new Vector3(0f, 2.9f, 0f), new Color(0.85f, 0.90f, 1f), 2.2f, 12f);
        PointLight("Light_Corridor_A", new Vector3(6.5f, 2.9f, 0f), new Color(0.95f, 0.92f, 0.85f), 1.8f, 9f);
        PointLight("Light_Corridor_B", new Vector3(10.5f, 2.9f, 0f), new Color(0.95f, 0.90f, 0.82f), 2.2f, 8f);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.18f, 0.22f);
        RenderSettings.skybox = null;

        // ---------- 课桌与道具 ----------
        GameObject desk = PlacePrefab(DeskPrefab, new Vector3(0f, 0f, 0.6f), 180f, 0.75f, null, "Desk");
        float deskTop = 0.78f;

        // 试卷（薄板）+ 观察点
        GameObject paper1 = Box("Paper_1", new Vector3(-0.05f, deskTop, 0.55f), new Vector3(0.21f, 0.004f, 0.30f), matPaper, null);
        paper1.transform.rotation = Quaternion.Euler(0f, 12f, 0f);
        GuiJiaObserve obsPaper = paper1.AddComponent<GuiJiaObserve>();
        obsPaper.promptText = "按 E 看试卷";
        obsPaper.interactMessage = "红色的批注比答案还多。\n“不许松懈”“再坚持一下”。";
        obsPaper.messageOffset = new Vector3(0f, 0.25f, 0f);

        // 错题本 / 书堆
        GameObject book = PlacePrefab(Book0, new Vector3(0.42f, deskTop, 0.42f), 25f, 0.22f, null, "Book_Pile");
        if (book == null) book = Box("Book_Pile", new Vector3(0.42f, deskTop + 0.11f, 0.42f), new Vector3(0.22f, 0.22f, 0.16f), matPaper, null);
        EnsureCollider(book);
        GuiJiaObserve obsBook = book.AddComponent<GuiJiaObserve>();
        obsBook.promptText = "按 E 看错题本";
        obsBook.interactMessage = "同一道题被反复改了很多遍。";
        obsBook.messageOffset = new Vector3(0f, 0.35f, 0f);

        PlacePrefab(Book1, new Vector3(-0.30f, deskTop + 0.02f, 0.72f), -15f, 0.14f, null, "Book_2");
        PlacePrefab(Book2, new Vector3(0.30f, deskTop + 0.02f, 0.80f), 40f, 0.12f, null, "Book_3");

        // 药瓶
        GameObject bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bottle.name = "Medicine_Bottle";
        bottle.transform.position = new Vector3(0.36f, deskTop + 0.05f, 0.72f);
        bottle.transform.localScale = new Vector3(0.07f, 0.05f, 0.07f);
        bottle.GetComponent<MeshRenderer>().sharedMaterial = matBottle;
        GuiJiaObserve obsBottle = bottle.AddComponent<GuiJiaObserve>();
        obsBottle.promptText = "按 E 看药瓶";
        obsBottle.interactMessage = "校医室开的药，还剩大半瓶。";
        obsBottle.messageOffset = new Vector3(0f, 0.25f, 0f);

        // ---------- 校园卡 ----------
        GameObject card = PlacePrefab(CardPrefab, new Vector3(-0.22f, deskTop + 0.01f, 0.48f), -25f, null, 0.14f, "Card");
        if (card == null)
        {
            card = Box("Card", new Vector3(-0.22f, deskTop + 0.01f, 0.48f), new Vector3(0.14f, 0.004f, 0.09f), matPaper, null);
        }
        EnsureCollider(card);
        AudioSource cardAudio = card.AddComponent<AudioSource>();
        cardAudio.playOnAwake = false;
        cardAudio.spatialBlend = 1f;
        cardAudio.volume = 0.8f;

        GuiJiaCard cardScript = card.AddComponent<GuiJiaCard>();
        cardScript.promptText = "按 E 拿起校园卡";
        cardScript.interactMessage = "校园卡。背面写着一行小字：\n“放学别乱跑。”";
        cardScript.messageOffset = new Vector3(0f, 0.35f, 0f);
        cardScript.audioSource = cardAudio;
        cardScript.pickupClip = LoadClip("UI交互");

        // ---------- 走廊墙面字迹 ----------
        GameObject wallTextGo = new GameObject("Wall_Homeword");
        wallTextGo.transform.position = new Vector3(8f, 1.5f, 1.44f);
        wallTextGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        GuiJiaWallText wallText = wallTextGo.AddComponent<GuiJiaWallText>();
        wallText.font = font;

        // ---------- 公用电话 ----------
        GameObject phone = PlacePrefab(PhonePrefab, new Vector3(12.0f, 1.15f, 0f), -90f, 0.55f, null, "Public_Phone");
        if (phone == null)
        {
            phone = Box("Public_Phone", new Vector3(12.0f, 1.35f, 0f), new Vector3(0.18f, 0.5f, 0.3f), matWall, null);
        }
        EnsureCollider(phone);

        AudioSource phoneAudio = phone.AddComponent<AudioSource>();
        phoneAudio.playOnAwake = false;
        phoneAudio.spatialBlend = 1f;
        phoneAudio.volume = 0.9f;

        GuiJiaPhone phoneScript = phone.AddComponent<GuiJiaPhone>();
        phoneScript.promptText = "按 E 使用公用电话";
        phoneScript.messageOffset = new Vector3(0f, 0.55f, 0f);
        phoneScript.audioSource = phoneAudio;
        phoneScript.dialClip = LoadClip("电话拨通中");
        phoneScript.hangupClip = LoadClip("挂断电话");

        // ---------- 玩家 ----------
        GameObject player = CreatePlayer(font, new Vector3(0f, 0f, 2.3f), 180f);
        Transform handHold = player.transform.Find("Main Camera/HandHoldPoint");

        // ---------- 系统 ----------
        GameObject mgrGo = new GameObject("FloatingTextManager");
        FloatingTextManager mgr = mgrGo.AddComponent<FloatingTextManager>();
        mgr.fontOverride = font;

        GameObject fadeGo = new GameObject("Fade");
        GuiJiaFade fade = fadeGo.AddComponent<GuiJiaFade>();
        fade.font = font;

        GameObject flowGo = new GameObject("Flow");
        GuiJiaFlow flow = flowGo.AddComponent<GuiJiaFlow>();
        flow.player = player.GetComponent<PlayerMovement>();
        flow.wallText = wallText;
        flow.fade = fade;

        cardScript.holdPoint = handHold;

        // ---------- 保存 ----------
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();

        Debug.Log("[归家] 场景已生成：" + ScenePath);
        if (interactive)
            EditorUtility.DisplayDialog("归家", "Demo 场景已生成：\n" + ScenePath + "\n\n按 Play 即可体验。", "好");
    }

    // ================= 工具方法 =================

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(GuiJiaFolder))
            AssetDatabase.CreateFolder("Assets", "GuiJia");
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder(GuiJiaFolder, "Materials");
    }

    static TMP_FontAsset EnsureDynamicFont()
    {
        EnsureFolders();

        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynamicFontPath);
        if (existing != null) return existing;

        Font srcFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/MSYH.TTC");
        if (srcFont == null)
        {
            Debug.LogError("[归家] 找不到 Assets/MSYH.TTC，无法生成中文字体。");
            return null;
        }

        TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(srcFont);
        if (fa == null)
        {
            Debug.LogError("[归家] 创建 TMP 字体资产失败。");
            return null;
        }

        fa.name = "MSYH_Dynamic";
        AssetDatabase.CreateAsset(fa, DynamicFontPath);

        if (fa.atlasTexture != null)
        {
            fa.atlasTexture.name = "MSYH_Dynamic Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        }
        if (fa.material != null)
        {
            fa.material.name = "MSYH_Dynamic Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }

        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(DynamicFontPath, ImportAssetOptions.ForceUpdate);

        Debug.Log("[归家] 已生成动态中文字体：" + DynamicFontPath);
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynamicFontPath);
    }

    static Material MakeMat(string name, Color c)
    {
        string path = MatFolder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }

        m.color = c;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(string name, Vector3 center, Vector3 size, Material mat, Transform parent, bool keepCollider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;

        if (!keepCollider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }
        return go;
    }

    static void PointLight(string name, Vector3 pos, Color c, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
    }

    static Bounds ComputeBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        bool has = false;
        Bounds b = new Bounds(go.transform.position, Vector3.zero);

        foreach (Renderer r in rs)
        {
            if (!r.enabled) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        b.size = has ? b.size : Vector3.zero;
        return b;
    }

    static GameObject PlacePrefab(string path, Vector3 pos, float rotY, float? targetHeight, float? targetWidth, string name)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[归家] 缺少美术素材：" + path);
            return null;
        }

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

        Bounds b0 = ComputeBounds(go);
        float k = 1f;
        if (targetHeight.HasValue && b0.size.y > 0.001f) k = targetHeight.Value / b0.size.y;
        if (targetWidth.HasValue && b0.size.x > 0.001f) k = targetWidth.Value / b0.size.x;
        if (Mathf.Abs(k - 1f) > 0.0001f) go.transform.localScale *= k;

        Bounds b1 = ComputeBounds(go);
        go.transform.position += new Vector3(pos.x - b1.center.x, pos.y - b1.min.y, pos.z - b1.center.z);

        return go;
    }

    static void EnsureCollider(GameObject go)
    {
        if (go.GetComponentsInChildren<Collider>().Length > 0) return;

        Bounds b = ComputeBounds(go);
        if (b.size == Vector3.zero) return;

        BoxCollider bc = go.AddComponent<BoxCollider>();
        Vector3 ls = go.transform.lossyScale;
        bc.size = new Vector3(
            b.size.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
            b.size.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
            b.size.z / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
        bc.center = go.transform.InverseTransformPoint(b.center);
    }

    static AudioClip LoadClip(string keyword)
    {
        string[] guids = AssetDatabase.FindAssets(keyword + " t:AudioClip", new[] { SfxFolder });
        if (guids.Length == 0)
        {
            Debug.LogWarning("[归家] 找不到音效：" + keyword);
            return null;
        }
        string p = AssetDatabase.GUIDToAssetPath(guids[0]);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
    }

    static GameObject CreatePlayer(TMP_FontAsset font, Vector3 pos, float yaw)
    {
        GameObject player = new GameObject("Player");
        player.transform.position = pos;
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 50f;
        cc.stepOffset = 0.4f;

        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        camGo.transform.localRotation = Quaternion.identity;

        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        cam.fieldOfView = 70f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f);

        camGo.AddComponent<AudioListener>();

        GameObject hold = new GameObject("HandHoldPoint");
        hold.transform.SetParent(camGo.transform, false);
        hold.transform.localPosition = new Vector3(0.16f, -0.16f, 0.32f);
        hold.transform.localScale = Vector3.one;

        PlayerMovement pm = player.AddComponent<PlayerMovement>();
        pm.cameraTransform = camGo.transform;
        pm.canMove = false;

        GuiJiaInteractor it = player.AddComponent<GuiJiaInteractor>();
        it.promptFont = font;

        return player;
    }

    static void AddToBuildSettings()
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            bool exists = false;
            foreach (EditorBuildSettingsScene s in list)
                if (s.path == ScenePath) exists = true;

            if (!exists) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }

    [MenuItem("归家/2-只做中文字体修复")]
    public static void FontOnly()
    {
        TMP_FontAsset fa = EnsureDynamicFont();
        if (fa != null) EditorUtility.DisplayDialog("归家", "中文字体已就绪：\n" + DynamicFontPath, "好");
    }
}
