using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 按场景里实际摆放的 43 / 校卡 / phone anima 重新挂《归家》的脚本
// 不需要保存场景：直接在编辑器内存里的当前场景上操作
public static class GuiJiaWire
{
    const string ScenePath = "Assets/Scenes/归家.unity";
    const string DynamicFontPath = "Assets/GuiJia/MSYH_Dynamic.asset";
    const string SfxFolder = "Assets/Csharp/GameManager/Presentation/音乐音效管理/sfx/";
    const string SessionKey = "GuiJiaWire.Done.v13";

    [MenuItem("归家/3-按场景实际物体重新挂脚本（43 + 校卡 + phone anima）", false, 30)]
    public static void WireMenu()
    {
        Run(true);
    }

    // 加载脚本后自动执行一次：用户不用点任何菜单
    [InitializeOnLoad]
    static class AutoStarter
    {
        static AutoStarter()
        {
            EditorApplication.delayCall += TryAuto;
        }

        static void TryAuto()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAuto;
                return;
            }
            if (SessionState.GetBool(SessionKey, false)) return;

            Scene scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path)) return;
            if (!scene.path.Replace('\\', '/').EndsWith("归家.unity")) return;

            // 用户还没把东西摆进来，就什么都不做
            if (FindByName("校卡") == null) return;
            if (FindPhone() == null) return;

            SessionState.SetBool(SessionKey, true);
            Run(false);
        }
    }

    static void Run(bool interactive)
    {
        Scene scene = SceneManager.GetActiveScene();
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynamicFontPath);

        GameObject card = FindCard();
        GameObject phone = FindPhone();
        GameObject level = FindLevel();
        GameObject player = FindPlayer();

        Debug.Log("[归家挂线] 场景=" + scene.path +
                  " 校卡=" + Describe(card) +
                  " 电话=" + Describe(phone) +
                  " 关卡43=" + Describe(level) +
                  " 玩家=" + Describe(player));

        // ---------- 1. 关卡 43：关掉我自动生成的重复环境 ----------
        if (level != null)
        {
            Bounds lb = ComputeBounds(level);
            bool roomSized = lb.size.x > 6f && lb.size.z > 4f;
            if (roomSized) SetActiveIfExists("Environment", false);
            SetActiveIfExists("Desk", false);
            SetActiveIfExists("Card", false);
            SetActiveIfExists("Public_Phone", false);
            SetActiveIfExists("Paper_1", false);
            SetActiveIfExists("Medicine_Bottle", false);
            SetActiveIfExists("Book_Pile", false);
            SetActiveIfExists("Book_2", false);
            SetActiveIfExists("Book_3", false);
            Debug.Log("[归家挂线] 43 尺寸 " + lb.size + "，已关闭重复的自建环境。");

            // 给关卡挂一个运行时补碰撞体的组件（墙/桌/椅/文具等），避免改写 prefab
            if (level.GetComponent<GuiJiaLevelColliders>() == null)
                level.AddComponent<GuiJiaLevelColliders>();
        }

        // ---------- 2. 校卡 ----------
        if (card != null)
        {
            EnsureCollider(card);

            AudioSource audio = card.GetComponent<AudioSource>();
            if (audio == null) audio = card.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.volume = 0.8f;

            GuiJiaCard script = card.GetComponent<GuiJiaCard>();
            if (script == null) script = card.AddComponent<GuiJiaCard>();
            script.promptText = "按 E 拿起校园卡";
            script.interactMessage = "校园卡。背面写着一行小字：\n“放学别乱跑。”";
            script.messageOffset = new Vector3(0f, 0.35f, 0f);
            script.oneShot = true;
            script.audioSource = audio;
            script.pickupClip = LoadClip("UI交互");
            script.holdPoint = FindOrCreateHandHold(player);
        }

        // ---------- 3. 公用电话 ----------
        if (phone != null)
        {
            EnsureCollider(phone);

            AudioSource audio = phone.GetComponent<AudioSource>();
            if (audio == null) audio = phone.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.volume = 0.9f;

            GuiJiaPhone script = phone.GetComponent<GuiJiaPhone>();
            if (script == null) script = phone.AddComponent<GuiJiaPhone>();
            script.promptText = "按 E 使用公用电话";
            script.messageOffset = new Vector3(0f, 0.55f, 0f);
            script.oneShot = false;
            script.audioSource = audio;
            script.dialClip = LoadClip("电话拨通中");
            script.hangupClip = LoadClip("挂断电话");
        }

        // ---------- 4. 玩家：出生在校卡所在的那个座位 ----------
        if (player == null)
        {
            player = CreatePlayer(font);
            Debug.Log("[归家挂线] 场景里没有 Player，已自动创建（含 Main Camera / CharacterController / 交互器）。");
        }

        if (player != null)
        {
            EnsurePlayerRig(player, font);
            if (card != null) PlacePlayerAtSeat(player, card);
        }

        EnsureLights();

        // ---------- 5. 墙面“回家”字迹：挪到电话旁边的墙 ----------
        GuiJiaWallText wallText = FindOrCreateWallText(font);
        if (phone != null && wallText != null)
            MoveWallTextNextTo(phone, wallText, card);

        // ---------- 6. 流程总控 / 字体 ----------
        GuiJiaFade fade = FindOrCreate<GuiJiaFade>("Fade");
        FindOrCreate<FloatingTextManager>("FloatingTextManager");
        GuiJiaFlow flow = FindOrCreate<GuiJiaFlow>("Flow");

        ApplyFont(font);
        if (fade != null) fade.font = font;

        if (flow != null)
        {
            if (player != null) flow.player = player.GetComponent<PlayerMovement>();
            flow.wallText = wallText;
            flow.fade = fade;
            flow.cardAnchor = card != null ? card.transform : null;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (!string.IsNullOrEmpty(scene.path))
            EditorSceneManager.SaveScene(scene);

        AssetDatabase.SaveAssets();

        if (interactive)
        {
            string msg = "已按场景里的实际物体重新挂好脚本。\n\n"
                       + (card != null ? "校卡：" + card.name + "\n" : "校卡：未找到\n")
                       + (phone != null ? "电话：" + phone.name + "\n" : "电话：未找到\n")
                       + (level != null ? "关卡 43：" + level.name + "\n" : "关卡 43：未找到\n")
                       + "玩家出生点已设到校卡所在的座位（坐姿：视点 1.2 米、低头看桌上的文具）。\n\n直接按 Play 试玩。";
            EditorUtility.DisplayDialog("归家", msg, "好");
        }
    }

    // ================= 查找 =================

    static List<GameObject> AllObjects()
    {
        List<GameObject> list = new List<GameObject>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                list.Add(t.gameObject);
        return list;
    }

    static string SourcePath(GameObject go)
    {
        GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(go);
        return src != null ? AssetDatabase.GetAssetPath(src).Replace('\\', '/') : string.Empty;
    }

    static GameObject FindByName(string keyword)
    {
        foreach (GameObject go in AllObjects())
            if (go.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                return go;
        return null;
    }

    static GameObject FindCard()
    {
        GameObject byName = null;
        GameObject byPath = null;

        foreach (GameObject go in AllObjects())
        {
            string p = SourcePath(go);
            if (go.name.IndexOf("校卡", StringComparison.Ordinal) >= 0 && byName == null) byName = go;
            if (p.IndexOf("校卡.prefab", StringComparison.Ordinal) >= 0 && byPath == null) byPath = go;
        }

        // 优先用用户自己放的那个（名字带“校卡”），我生成的占位叫 Card
        GameObject card = byName != null ? byName : byPath;
        if (card == null)
        {
            foreach (GameObject go in AllObjects())
                if (go.name == "Card") card = go;
        }
        return card;
    }

    static GameObject FindPhone()
    {
        GameObject byName = null;
        GameObject byPath = null;

        foreach (GameObject go in AllObjects())
        {
            if (go.name == "Public_Phone" || go.name == "phone anima_old") continue;
            string p = SourcePath(go);

            if (byName == null &&
                go.name.IndexOf("phone anima", StringComparison.OrdinalIgnoreCase) >= 0 &&
                go.name.IndexOf("iphone", StringComparison.OrdinalIgnoreCase) < 0)
                byName = go;

            if (byPath == null && p.IndexOf("phone anima.prefab", StringComparison.OrdinalIgnoreCase) >= 0 &&
                p.IndexOf("iphone", StringComparison.OrdinalIgnoreCase) < 0)
                byPath = go;
        }

        GameObject phone = byName != null ? byName : byPath;
        if (phone == null)
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == "Public_Phone") phone = go;
        }
        return phone;
    }

    static GameObject FindLevel()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            string p = SourcePath(root);
            if (root.name.Trim() == "43") return root;
            if (p.IndexOf("关卡/43.prefab", StringComparison.OrdinalIgnoreCase) >= 0) return root;
        }
        return null;
    }

    static GameObject FindPlayer()
    {
        foreach (GameObject go in AllObjects())
        {
            if (go.name == "Player" || go.GetComponent<PlayerMovement>() != null) return go;
        }
        return null;
    }

    static string Describe(GameObject go)
    {
        if (go == null) return "无";
        string p = SourcePath(go);
        return go.name + (string.IsNullOrEmpty(p) ? "" : "(" + p + ")");
    }

    static T FindOrCreate<T>(string name) where T : Component
    {
        T found = UnityEngine.Object.FindObjectOfType<T>(true);
        if (found != null) return found;

        GameObject go = new GameObject(name);
        found = go.AddComponent<T>();
        return found;
    }

    static void SetActiveIfExists(string name, bool active)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == name) root.SetActive(active);
    }

    static GuiJiaWallText FindOrCreateWallText(TMP_FontAsset font)
    {
        GuiJiaWallText found = UnityEngine.Object.FindObjectOfType<GuiJiaWallText>(true);
        if (found != null)
        {
            found.font = font;
            return found;
        }

        GameObject go = new GameObject("Wall_Homeword");
        GuiJiaWallText wt = go.AddComponent<GuiJiaWallText>();
        wt.font = font;
        return wt;
    }

    // ================= 挂载 =================

    static Transform FindOrCreateHandHold(GameObject player)
    {
        Camera cam = player != null ? player.GetComponentInChildren<Camera>(true) : null;
        if (cam == null) cam = Camera.main;
        if (cam == null) return null;

        Transform hold = cam.transform.Find("HandHoldPoint");
        if (hold != null) return hold;

        GameObject go = new GameObject("HandHoldPoint");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0.16f, -0.16f, 0.32f);
        return go.transform;
    }

    // 场景里没有 Player 时自动建一个：摄像机 + 角色控制器 + 交互器 + 随身灯
    static GameObject CreatePlayer(TMP_FontAsset font)
    {
        GameObject player = new GameObject("Player");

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

        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 600f;
        cam.fieldOfView = 70f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f);

        camGo.AddComponent<AudioListener>();

        GameObject hold = new GameObject("HandHoldPoint");
        hold.transform.SetParent(camGo.transform, false);
        hold.transform.localPosition = new Vector3(0.16f, -0.16f, 0.32f);

        // 随身小灯：43 关卡如果没有任何灯光，至少能看见眼前
        GameObject lampGo = new GameObject("PlayerLamp");
        lampGo.transform.SetParent(camGo.transform, false);
        Light lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.range = 8f;
        lamp.intensity = 1.2f;
        lamp.color = new Color(1f, 0.95f, 0.86f);

        PlayerMovement pm = player.AddComponent<PlayerMovement>();
        pm.cameraTransform = camGo.transform;
        pm.canMove = false;

        GuiJiaInteractor it = player.AddComponent<GuiJiaInteractor>();
        it.promptFont = font;

        return player;
    }

    // 场景一盏灯都没有时补一盏平行光（不打阴影，室内也能照亮）
    static void EnsureLights()
    {
        foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>(true))
            if (l.type == LightType.Directional) return;

        GameObject go = new GameObject("Directional Light");
        go.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

        Light dir = go.AddComponent<Light>();
        dir.type = LightType.Directional;
        dir.color = new Color(0.78f, 0.82f, 0.9f);
        dir.intensity = 0.6f;
        dir.shadows = LightShadows.None;

        Debug.Log("[归家挂线] 场景没有平行光，已补一盏（不打阴影）。");
    }

    static void EnsurePlayerRig(GameObject player, TMP_FontAsset font)
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc == null)
        {
            cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;
        }

        Camera cam = player.GetComponentInChildren<Camera>(true);
        if (cam != null)
        {
            cam.gameObject.tag = "MainCamera";
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);
            cam.fieldOfView = 70f;
        }

        PlayerMovement pm = player.GetComponent<PlayerMovement>();
        if (pm == null) pm = player.AddComponent<PlayerMovement>();
        if (pm.cameraTransform == null && cam != null) pm.cameraTransform = cam.transform;
        pm.moveSpeed = 5f;
        pm.canMove = false;

        GuiJiaInteractor it = player.GetComponent<GuiJiaInteractor>();
        if (it == null) it = player.AddComponent<GuiJiaInteractor>();
        it.promptFont = font;
    }

    // ---------- 视点高度改成“相对桌面”算，不受地板识别偏差影响 ----------
    const float SeatEyeAboveDesk = 0.42f;    // 坐姿：眼睛比桌面高 0.42m，低头看桌上的校卡
    const float StandEyeAboveDesk = 1.05f;   // 起身：眼睛比桌面高 1.05m，明显高于桌子
    const float SeatLeanForward = 0.10f;     // 坐姿身体往桌面前倾一点，别像立在椅背后面

    static void PlacePlayerAtSeat(GameObject player, GameObject card)
    {
        Bounds cb = ComputeBounds(card);
        Vector3 cardTop = new Vector3(cb.center.x, cb.max.y, cb.center.z);

        Vector3 seatPos;
        float floorY;
        FindSeat(cardTop, card, player, out seatPos, out floorY);

        // 关键：吸附到最近的“椅面”网格正上方，别落在装书箱/椅子腿上
        Renderer seatMesh = FindSeatMesh(cardTop);
        if (seatMesh != null)
        {
            Bounds sb = seatMesh.bounds;
            seatPos = new Vector3(sb.center.x, 0f, sb.center.z);
            Debug.Log("[归家挂线] 吸附到椅面 = " + seatMesh.gameObject.name +
                      "，世界中心 " + sb.center + "，尺寸 " + sb.size +
                      "，座面顶 " + sb.max.y.ToString("0.00"));
        }
        else
        {
            Debug.LogWarning("[归家挂线] 没找到 1.2m 内的“椅面”网格，沿用旧落点 " + seatPos);
        }

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        player.transform.position = new Vector3(seatPos.x, floorY + 0.06f, seatPos.z);

        Vector3 look = new Vector3(cardTop.x - seatPos.x, 0f, cardTop.z - seatPos.z);
        if (look.sqrMagnitude > 0.001f)
            player.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

        if (cc != null) cc.enabled = true;

        // ---------- 坐姿构图：相机在椅面正上方、比桌面高 0.42m ----------
        float deskY = cb.center.y;   // 校卡平放在桌上，它的中心高度就是桌面
        float eyeLocal = (deskY + SeatEyeAboveDesk) - player.transform.position.y;
        Vector3 camLocal = new Vector3(0f, eyeLocal, SeatLeanForward);
        Vector3 camWorld = player.transform.position + player.transform.rotation * camLocal;
        Vector3 target = cb.center;   // 校卡/文具的中心
        float flat = new Vector2(target.x - camWorld.x, target.z - camWorld.z).magnitude;
        float pitch = Mathf.Atan2(camWorld.y - target.y, Mathf.Max(0.2f, flat)) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, -35f, 65f);

        PlayerMovement pm = player.GetComponent<PlayerMovement>();
        Transform cam = pm != null ? pm.cameraTransform : null;
        if (cam == null)
        {
            Camera c = player.GetComponentInChildren<Camera>(true);
            if (c != null) cam = c.transform;
        }

        if (pm != null)
        {
            pm.canMove = false;
            pm.eyeHeight = eyeLocal;                                     // 坐姿视点
            pm.standEyeHeight = (deskY + StandEyeAboveDesk) - player.transform.position.y; // 起身后明显高过桌面
            pm.startPitch = pitch;
            if (pm.cameraTransform == null) pm.cameraTransform = cam;
        }

        if (cam != null)
        {
            cam.localPosition = camLocal;
            cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        Physics.SyncTransforms();
        Debug.Log("[归家挂线] 玩家坐姿出生点 = " + player.transform.position +
                  "，相机世界位置 ≈ " + camWorld +
                  "，坐姿眼高(局部) " + eyeLocal.ToString("0.00") +
                  "，起身眼高(局部) " + pm.standEyeHeight.ToString("0.00") +
                  "，低头 " + pitch.ToString("0.0") + "°" +
                  "，校卡中心 " + cb.center + "，校卡尺寸 " + cb.size);
    }

    // 椅子在模型里是拆开的网格（椅面/椅背/椅子腿），取离校卡最近的“椅面”作为座位
    static Renderer FindSeatMesh(Vector3 near)
    {
        Renderer best = null;
        float bestD2 = 1.2f * 1.2f;   // 只接受 1.2m 内的椅面
        var log = new System.Text.StringBuilder();
        foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            string n = r.gameObject.name;
            if (!n.Contains("椅面")) continue;
            Bounds b = r.bounds;
            float dx = b.center.x - near.x;
            float dz = b.center.z - near.z;
            float d2 = dx * dx + dz * dz;
            log.Append("[归家挂线] 候选椅面: ").Append(n)
               .Append("，世界中心 ").Append(b.center)
               .Append("，距校卡 ").Append(Mathf.Sqrt(d2).ToString("0.00")).Append("m\n");
            if (d2 < bestD2) { bestD2 = d2; best = r; }
        }
        if (log.Length > 0) Debug.Log(log.ToString());
        return best;
    }

    // 在校卡周围找一个和桌子同一层、能站下人的位置（视点再压低就相当于坐着）
    static void FindSeat(Vector3 cardTop, GameObject card, GameObject player, out Vector3 seat, out float floorY)
    {
        GameObject[] ignore = ToIgnore(card, player);

        float baseFloor;
        bool haveBase = TryDeskFloor(cardTop, ignore, out baseFloor);
        if (!haveBase) baseFloor = cardTop.y - 0.75f;

        float[] angles = { 180f, 0f, 90f, 270f, 225f, 135f, 45f, 315f, 150f, 210f, 30f, 330f, 120f, 240f, 60f, 300f };
        float[] dists = { 0.62f, 0.78f, 0.95f, 1.1f, 1.3f, 1.5f };

        foreach (float d in dists)
        {
            foreach (float a in angles)
            {
                Vector3 dir = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));
                Vector3 probe = new Vector3(cardTop.x + dir.x * d, cardTop.y + 1.5f, cardTop.z + dir.z * d);

                float fy;
                if (!RaycastFloor(probe, ignore, out fy)) continue;
                if (Mathf.Abs(fy - baseFloor) > 0.3f) continue;   // 必须和桌子站在同一层楼

                Vector3 pos = new Vector3(probe.x, fy + 0.06f, probe.z);
                if (!Walkable(pos, card, player)) continue;

                seat = pos;
                floorY = fy;
                return;
            }
        }

        seat = new Vector3(cardTop.x, baseFloor + 0.06f, cardTop.z - 0.85f);
        floorY = baseFloor;
    }

    static GameObject[] ToIgnore(params GameObject[] list)
    {
        return list;
    }

    static bool Ignored(Collider c, GameObject[] ignore)
    {
        if (ignore == null) return false;
        foreach (GameObject go in ignore)
        {
            if (go != null && c.transform.IsChildOf(go.transform)) return true;
        }
        return false;
    }

    // 校卡所在那层楼的地面：桌面往下 0.35~2.2 米里最高的那个面（多楼层关卡不能取最低）
    static bool TryDeskFloor(Vector3 cardTop, GameObject[] ignore, out float floorY)
    {
        floorY = 0f;
        Physics.SyncTransforms();

        RaycastHit[] hits = Physics.RaycastAll(new Vector3(cardTop.x, cardTop.y + 2f, cardTop.z),
                                               Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);

        List<float> ys = new List<float>();
        foreach (RaycastHit h in hits)
        {
            if (Ignored(h.collider, ignore)) continue;
            if (h.point.y > cardTop.y + 0.05f) continue;
            ys.Add(h.point.y);
        }
        if (ys.Count == 0) return false;

        float deskTop = float.MinValue;
        foreach (float y in ys) if (y > deskTop) deskTop = y;

        // 如果卡片下方没有紧贴的桌面（卡片像是悬空的），直接按“桌面高 0.75m”估算地板
        if (cardTop.y - deskTop > 0.3f)
        {
            floorY = cardTop.y - 0.75f;
            return true;
        }

        float best = float.MinValue;
        foreach (float y in ys)
            if (deskTop - y >= 0.35f && deskTop - y <= 2.2f && y > best) best = y;

        // 没有“桌面 + 地板”的结构（卡直接放在地上）：最高面本身就是地板
        if (best == float.MinValue) best = deskTop;

        floorY = best;
        return true;
    }

    // 从探测点往下打到的第一个面（最高的那个命中，也就是脚最近的地面）
    static bool RaycastFloor(Vector3 from, GameObject[] ignore, out float y)
    {
        y = 0f;
        Physics.SyncTransforms();

        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
        float highest = float.MinValue;

        foreach (RaycastHit h in hits)
        {
            if (Ignored(h.collider, ignore)) continue;
            if (h.point.y > from.y) continue;
            if (h.point.y > highest) highest = h.point.y;
        }

        if (highest == float.MinValue) return false;
        y = highest;
        return true;
    }

    static bool Walkable(Vector3 footPos, GameObject card, GameObject player)
    {
        Physics.SyncTransforms();

        Vector3 bottom = footPos + Vector3.up * 0.35f;
        Vector3 top = footPos + Vector3.up * 1.68f;
        Collider[] cols = Physics.OverlapCapsule(bottom, top, 0.27f, ~0, QueryTriggerInteraction.Ignore);

        foreach (Collider c in cols)
        {
            if (!c.enabled) continue;
            if (Ignored(c, ToIgnore(card, player))) continue;
            return false;
        }
        return true;
    }

    // ================= 墙 =================

    static void MoveWallTextNextTo(GameObject phone, GuiJiaWallText wallText, GameObject card)
    {
        Bounds pb = ComputeBounds(phone);
        Vector3 from = new Vector3(pb.center.x, pb.center.y, pb.center.z);

        Vector3 point;
        Vector3 normal;
        if (!TryFindWall(from, ToIgnore(phone, card), 3.2f, out point, out normal))
        {
            Debug.LogWarning("[归家挂线] 电话附近 3.2 米内没找到竖直墙面，字迹保持原位。");
            return;
        }

        Transform t = wallText.transform;
        t.position = point + normal * 0.04f;
        t.rotation = Quaternion.LookRotation(normal, Vector3.up);

        wallText.area = new Vector2(3.8f, 1.5f);
        wallText.sizeRange = new Vector2(0.13f, 0.34f);
        Debug.Log("[归家挂线] 墙面字迹已挪到电话旁的墙：" + t.position);
    }

    static bool TryFindWall(Vector3 from, GameObject[] ignore, float maxDist, out Vector3 point, out Vector3 normal)
    {
        point = Vector3.zero;
        normal = Vector3.zero;
        Physics.SyncTransforms();

        bool ok = false;
        float best = maxDist;

        for (int i = 0; i < 16; i++)
        {
            float a = i * 22.5f;
            Vector3 dir = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));

            RaycastHit h;
            if (!Physics.Raycast(from, dir, out h, maxDist, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Ignored(h.collider, ignore)) continue;
            if (Mathf.Abs(h.normal.y) > 0.4f) continue;      // 只看竖直面
            if (h.collider.bounds.size.y < 2f) continue;      // 太矮的当不了墙（排除桌柜）
            if (h.distance >= best) continue;

            best = h.distance;
            point = h.point;
            normal = h.normal;
            ok = true;
        }

        return ok;
    }

    // ================= 字体 =================

    static void ApplyFont(TMP_FontAsset font)
    {
        if (font == null) return;

        foreach (FloatingTextManager m in UnityEngine.Object.FindObjectsOfType<FloatingTextManager>(true))
            m.fontOverride = font;

        foreach (GuiJiaInteractor i in UnityEngine.Object.FindObjectsOfType<GuiJiaInteractor>(true))
            i.promptFont = font;

        foreach (GuiJiaFade f in UnityEngine.Object.FindObjectsOfType<GuiJiaFade>(true))
            f.font = font;

        foreach (GuiJiaWallText w in UnityEngine.Object.FindObjectsOfType<GuiJiaWallText>(true))
            w.font = font;
    }

    // ================= 通用 =================

    static Bounds ComputeBounds(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }

        if (!has)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                if (!has) { b = c.bounds; has = true; }
                else b.Encapsulate(c.bounds);
            }
        }

        return b;
    }

    static void EnsureCollider(GameObject go)
    {
        Collider[] existing = go.GetComponentsInChildren<Collider>();

        if (existing.Length > 0)
        {
            // 修掉“零厚度”碰撞体：校卡这种薄片如果 size.y = 0，射线基本打不中
            foreach (Collider c in existing)
            {
                BoxCollider box = c as BoxCollider;
                if (box == null) continue;

                Vector3 s = box.size;
                float min = 0.01f;
                if (s.x < min || s.y < min || s.z < min)
                {
                    box.size = new Vector3(Mathf.Max(min, s.x), Mathf.Max(min, s.y), Mathf.Max(min, s.z));
                    Debug.Log("[归家挂线] 修正 " + go.name + " 的碰撞体厚度：" + box.size);
                }
            }
            return;
        }

        Bounds b = ComputeBounds(go);
        if (b.size == Vector3.zero)
        {
            Debug.LogWarning("[归家挂线] " + go.name + " 没有 Renderer，加不了碰撞体。");
            return;
        }

        BoxCollider bc = go.AddComponent<BoxCollider>();
        Vector3 ls = go.transform.lossyScale;

        bc.size = new Vector3(
            Mathf.Max(0.01f, b.size.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x))),
            Mathf.Max(0.01f, b.size.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y))),
            Mathf.Max(0.01f, b.size.z / Mathf.Max(0.0001f, Mathf.Abs(ls.z))));
        bc.center = go.transform.InverseTransformPoint(b.center);

        Debug.Log("[归家挂线] 给 " + go.name + " 加了 BoxCollider，尺寸 " + bc.size);
    }

    static AudioClip LoadClip(string keyword)
    {
        string[] guids = AssetDatabase.FindAssets(keyword + " t:AudioClip", new[] { SfxFolder });
        if (guids.Length == 0)
        {
            Debug.LogWarning("[归家] 找不到音效：" + keyword);
            return null;
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }
}
