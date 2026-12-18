using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 以用户手工摆放的书为尺寸基准，把"书本堆（复制）"里的书放大到同一尺寸，
    // 并按新厚度重新堆叠，保证每本都压在下一本顶面，不穿插、不浮空。
    public static class HomecomingBookResize
    {
        private const string ContainerName = "书本堆（复制）";

        [MenuItem("归家VR/按手摆书本的尺寸放大复制的书")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            GameObject container = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ContainerName);
            if (container == null)
            {
                Debug.LogWarning("[归家VR] 场景里没有 " + ContainerName);
                return;
            }

            // 1. 手摆的书：名字以 书本_ 开头且不含 _堆
            List<Transform> manual = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == container) continue;
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!tr.name.StartsWith("书本_")) continue;
                    if (tr.name.Contains("_堆")) continue;
                    if (tr.GetComponentInChildren<Renderer>(true) == null) continue;
                    manual.Add(tr);
                }
            }
            if (manual.Count == 0)
            {
                Debug.LogWarning("[归家VR] 没找到手摆的书，无法确定目标尺寸");
                return;
            }

            float targetEdge = manual.Average(t => MeasureLongEdge(t));
            Debug.Log("[归家VR] 手摆书本 " + manual.Count + " 本，平均长边=" + targetEdge.ToString("F3") + "m");

            // 2. 复制的书：按 堆N 分组
            List<Transform> copies = container.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("书本_"))
                .ToList();
            var piles = new Dictionary<int, List<Transform>>();
            foreach (Transform t in copies)
            {
                int deskIdx, order;
                if (!TryParse(t.name, out deskIdx, out order)) continue;
                List<Transform> list;
                if (!piles.TryGetValue(deskIdx, out list))
                {
                    list = new List<Transform>();
                    piles[deskIdx] = list;
                }
                list.Add(t);
            }
            if (piles.Count == 0)
            {
                Debug.LogWarning("[归家VR] 复制容器里没找到可识别的书");
                return;
            }

            int resized = 0;
            float minFactor = float.MaxValue, maxFactor = 0f;
            foreach (var kv in piles.OrderBy(k => k.Key))
            {
                List<Transform> pile = kv.Value
                    .OrderBy(t => { int d, o; TryParse(t.name, out d, out o); return o; })
                    .ToList();

                // 放大前先记下这张桌的桌面高度（原摆放时最低书底 = 桌面 + 0.005）
                float deskY = pile.Min(t => WorldBounds(t.gameObject).min.y) - 0.005f;

                // 3. 逐本放大到目标长边
                foreach (Transform t in pile)
                {
                    float edge = MeasureLongEdge(t);
                    if (edge < 0.001f) continue;
                    float factor = targetEdge / edge;
                    t.localScale *= factor;
                    resized++;
                    minFactor = Mathf.Min(minFactor, factor);
                    maxFactor = Mathf.Max(maxFactor, factor);
                }

                // 4. 按新厚度重新堆叠：第一本贴桌面，后面每本压在前一本顶面
                float y = deskY + 0.005f;
                foreach (Transform t in pile)
                {
                    Bounds b = WorldBounds(t.gameObject);
                    t.position += new Vector3(0f, y - b.min.y, 0f);
                    y += b.size.y + 0.002f;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 放大完成：" + resized + " 本，目标长边=" + targetEdge.ToString("F3") +
                      "m，放大倍率 " + minFactor.ToString("F2") + "~" + maxFactor.ToString("F2"));
        }

        private static bool TryParse(string name, out int deskIdx, out int order)
        {
            deskIdx = -1;
            order = -1;
            int pi = name.IndexOf("_堆", System.StringComparison.Ordinal);
            if (pi < 0) return false;
            string tail = name.Substring(pi + 2);
            int sep = tail.IndexOf('_');
            if (sep <= 0) return false;
            return int.TryParse(tail.Substring(0, sep), NumberStyles.Integer, CultureInfo.InvariantCulture, out deskIdx)
                && int.TryParse(tail.Substring(sep + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out order);
        }

        // 临时转正后再量，避免书的朝向让包围盒变大，得到真实长边
        private static float MeasureLongEdge(Transform t)
        {
            Quaternion saved = t.rotation;
            t.rotation = Quaternion.identity;
            Bounds b = WorldBounds(t.gameObject);
            t.rotation = saved;
            return Mathf.Max(b.size.x, b.size.z);
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}
