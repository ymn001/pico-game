using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 按用户手动摆放的"一摞3本、逐本叠高0.02、XZ微错开"的感觉，
    // 在还没有书的空桌面上复制书摞。已手动摆好书的桌子不动。
    public static class HomecomingBookStack
    {
        private const string ModelPath = "Assets/Source/房间模型/教室走廊/model/fjmx_cs01.fbx";
        private const string ContainerName = "书本堆（复制）";

        private static readonly string[] Subjects =
        {
            "chinese", "math", "english", "physics", "history", "geography", "politics"
        };

        [MenuItem("归家VR/在空桌面复制书摞（不动已摆好的）")]
        public static void Apply()
        {
            // 保存当前所有场景，保护用户未保存的手动修改
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();
            Debug.Log("[归家VR] 当前场景=" + scene.name);

            // 先删掉上一次复制生成的容器。必须放在收集书本之前，
            // 否则列表里会留着已销毁的 Transform，后面一访问就抛 MissingReferenceException。
            GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ContainerName);
            if (old != null) Object.DestroyImmediate(old);

            // 收集已有书本对象（用户手动摆的，此时容器已删，不会拿到失效引用）
            List<Transform> existingBooks = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr.name.StartsWith("书本_")) existingBooks.Add(tr);
            }
            Debug.Log("[归家VR] 已有书本 " + existingBooks.Count + " 本");

            // 加载模型提取干净的书本节点（实例化到当前场景，用完销毁）
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null)
            {
                Debug.LogError("[归家VR] 找不到模型 " + ModelPath);
                return;
            }
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            Transform[] all = model.GetComponentsInChildren<Transform>(true);

            Dictionary<string, Transform> sources = new Dictionary<string, Transform>();
            Dictionary<string, Quaternion> rotations = new Dictionary<string, Quaternion>();
            Dictionary<string, Vector3> scales = new Dictionary<string, Vector3>();
            foreach (string subject in Subjects)
            {
                Transform src = all.FirstOrDefault(t => t.name == subject);
                if (src == null) src = all.FirstOrDefault(t => t.name.ToLower() == subject);
                if (src == null) continue;
                Renderer r = src.GetComponentInChildren<Renderer>(true);
                if (r == null) continue;
                sources[subject] = src;
                rotations[subject] = src.rotation;
                scales[subject] = src.lossyScale;
            }
            List<string> available = Subjects.Where(s => sources.ContainsKey(s)).ToList();
            if (available.Count == 0)
            {
                Debug.LogError("[归家VR] 模型里没有可用书本");
                Object.DestroyImmediate(model);
                return;
            }

            GameObject container = new GameObject(ContainerName);

            // 收集课桌
            List<Transform> desks = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr.name.StartsWith("真实课桌_")) desks.Add(tr);
            }
            desks = desks.GroupBy(t => t.name).Select(g => g.First()).OrderBy(t => t.name).ToList();

            int stackedDesks = 0, skipped = 0;
            try
            {
                foreach (Transform desk in desks)
                {
                    Renderer top = desk.GetComponent<Renderer>();
                    if (top == null || !top.enabled) continue;
                    Bounds deskTop = top.bounds;
                    Vector3 center = deskTop.center;
                    float deskY = deskTop.max.y;

                    // 判断这张桌子是否已有书（XZ 距离近 + Y 在桌面附近及以上）
                    bool hasBook = existingBooks.Any(b =>
                        b != null &&
                        Mathf.Abs(b.position.x - center.x) < 0.45f &&
                        Mathf.Abs(b.position.z - center.z) < 0.45f &&
                        b.position.y > deskY - 0.1f);
                    if (hasBook)
                    {
                        skipped++;
                        continue;
                    }

                    // 在这张空桌上生成一摞 3 本书，模仿用户手感
                    int baseIndex = stackedDesks * 3;
                    for (int i = 0; i < 3; i++)
                    {
                        string subject = available[(baseIndex + i) % available.Count];
                        GameObject clone = Object.Instantiate(sources[subject].gameObject);
                        clone.name = "书本_" + subject + "_堆" + stackedDesks + "_" + i;
                        clone.SetActive(true);
                        Transform tr = clone.transform;
                        tr.SetParent(container.transform, false);
                        tr.rotation = rotations[subject];
                        tr.localScale = scales[subject];

                        // 统一长边 0.26m
                        Bounds b = GetBounds(clone);
                        float maxH = Mathf.Max(b.size.x, b.size.z);
                        if (maxH > 0.001f) tr.localScale *= (0.26f / maxH);

                        // 每本微微旋转（Y 轴 ±10°），XZ 微微错开，Y 逐本 +0.02
                        float yaw = Random.Range(-10f, 10f);
                        tr.rotation = Quaternion.Euler(0f, yaw, 0f) * tr.rotation;

                        b = GetBounds(clone);
                        float offX = Random.Range(-0.02f, 0.02f) + 0.03f;
                        float offZ = Random.Range(-0.02f, 0.02f) + 0.05f;
                        float targetY = deskY + 0.005f + i * 0.02f;
                        tr.position += new Vector3(
                            center.x + offX - b.center.x,
                            targetY - b.min.y,
                            center.z + offZ - b.center.z);
                    }
                    stackedDesks++;
                }
            }
            finally
            {
                // 无论成功还是抛异常，都必须清掉临时模型，避免把整个 43 模型残留在场景里
                if (model != null) Object.DestroyImmediate(model);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 复制书摞完成：新增 " + stackedDesks + " 摞（每摞3本），跳过已摆书的桌子 " + skipped + " 张");
        }

        private static Bounds GetBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}
