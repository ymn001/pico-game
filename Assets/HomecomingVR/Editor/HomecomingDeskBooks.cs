using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 从 43 关卡的教室模型 fjmx_cs01.fbx 中提取现成的学科书本节点，
    // 复制到当前教室每张课桌桌面上。
    public static class HomecomingDeskBooks
    {
        private const string ScenePath = "Assets/Scenes/归家VR/01_空教室.unity";
        private const string ModelPath = "Assets/Source/房间模型/教室走廊/model/fjmx_cs01.fbx";
        private const string ContainerName = "桌面书本（43素材）";

        private static readonly string[] Subjects =
        {
            "chinese", "math", "english", "physics", "chemistry",
            "biology", "history", "geography", "politics"
        };

        [MenuItem("归家VR/在课桌上摆放学科书本（43素材）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null)
            {
                Debug.LogError("[归家VR] 找不到模型 " + ModelPath);
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ContainerName);
            if (old != null) Object.DestroyImmediate(old);
            GameObject container = new GameObject(ContainerName);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            Transform[] all = model.GetComponentsInChildren<Transform>(true);

            Dictionary<string, Transform> sources = new Dictionary<string, Transform>();
            foreach (string subject in Subjects)
            {
                Transform src = all.FirstOrDefault(t => t.name == subject);
                if (src == null)
                    src = all.FirstOrDefault(t => t.name.ToLower() == subject);
                if (src == null)
                {
                    Debug.LogWarning("[归家VR] 模型里没有找到书本节点：" + subject);
                    continue;
                }
                Renderer r = src.GetComponentInChildren<Renderer>(true);
                if (r == null)
                {
                    Debug.LogWarning("[归家VR] " + subject + " 没有渲染器，跳过");
                    continue;
                }
                sources[subject] = src;
                Debug.Log("[归家VR] 找到书本 " + subject + " 网格=" + (r is MeshRenderer ? "Mesh" : r.GetType().Name) +
                          " 尺寸=" + r.bounds.size.ToString("F3") +
                          " 材质=" + string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name)));
            }

            // 记录世界旋转和缩放，克隆前先保存
            Dictionary<string, Quaternion> rotations = new Dictionary<string, Quaternion>();
            Dictionary<string, Vector3> scales = new Dictionary<string, Vector3>();
            foreach (var kv in sources)
            {
                rotations[kv.Key] = kv.Value.rotation;
                scales[kv.Key] = kv.Value.lossyScale;
            }

            List<string> available = Subjects.Where(s => sources.ContainsKey(s)).ToList();
            if (available.Count == 0)
            {
                Debug.LogError("[归家VR] 没有可用的书本节点");
                Object.DestroyImmediate(model);
                return;
            }

            List<Transform> desks = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr.name.StartsWith("真实课桌_")) desks.Add(tr);
            }
            desks = desks.GroupBy(t => t.name).Select(g => g.First()).OrderBy(t => t.name).ToList();

            int index = 0;
            foreach (Transform desk in desks)
            {
                Renderer top = desk.GetComponent<Renderer>();
                if (top == null || !top.enabled) continue;
                Bounds deskTop = top.bounds;

                string subject = available[index % available.Count];
                index++;
                if (!sources.ContainsKey(subject)) continue;

                GameObject clone = Object.Instantiate(sources[subject].gameObject);
                clone.name = "书本_" + subject;
                clone.SetActive(true);
                Transform tr = clone.transform;
                tr.SetParent(container.transform, false);
                tr.rotation = rotations[subject];
                tr.localScale = scales[subject];

                float yaw = Random.Range(-7f, 7f) + (index % 2 == 0 ? 4f : -4f);
                tr.rotation = Quaternion.Euler(0f, yaw, 0f) * tr.rotation;

                Bounds b = GetBounds(clone);
                float maxHorizontal = Mathf.Max(b.size.x, b.size.z);
                if (maxHorizontal > 0.001f)
                {
                    float f = 0.26f / maxHorizontal;
                    tr.localScale *= f;
                }

                b = GetBounds(clone);
                float offX = (index % 2 == 0 ? 0.055f : -0.055f);
                float offZ = 0.075f;
                tr.position += new Vector3(
                    deskTop.center.x + offX - b.center.x,
                    deskTop.max.y + 0.002f - b.min.y,
                    deskTop.center.z + offZ - b.center.z);

                Debug.Log("[归家VR] 摆放 " + subject + " 到 " + desk.name +
                          " 尺寸=" + GetBounds(clone).size.ToString("F3") +
                          " 桌面Y=" + deskTop.max.y.ToString("F3") +
                          " 书本Y=" + GetBounds(clone).min.y.ToString("F3") + "~" + GetBounds(clone).max.y.ToString("F3"));
            }

            Object.DestroyImmediate(model);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 书本摆放完成，共 " + index + " 张桌子");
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
