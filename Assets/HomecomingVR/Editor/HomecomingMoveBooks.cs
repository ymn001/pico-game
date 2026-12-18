using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 把过道上的"堆起的复习资料"整摞挪到最近课桌的桌面上，保持堆叠结构。
    public static class HomecomingMoveBooks
    {
        [MenuItem("归家VR/把地上复习资料挪到最近课桌")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            // 收集复习资料（_0~_5）
            List<Transform> books = new List<Transform>();
            List<Transform> desks = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name.StartsWith("堆起的复习资料")) books.Add(tr);
                    else if (tr.name.StartsWith("真实课桌_")) desks.Add(tr);
                }
            }
            books = books.GroupBy(t => t.name).Select(g => g.First()).ToList();
            desks = desks.GroupBy(t => t.name).Select(g => g.First()).ToList();

            if (books.Count == 0)
            {
                Debug.LogWarning("[归家VR] 没找到堆起的复习资料");
                return;
            }

            // 整摞书的包围盒
            Bounds stack = WorldBounds(books[0].gameObject);
            foreach (Transform b in books) stack.Encapsulate(WorldBounds(b.gameObject));
            Vector3 refPoint = new Vector3(stack.center.x, stack.min.y, stack.center.z);

            // 找最近的课桌
            Transform best = null;
            float bestDist = float.MaxValue;
            Bounds bestTop = new Bounds();
            foreach (Transform desk in desks)
            {
                Renderer top = desk.GetComponent<Renderer>();
                if (top == null || !top.enabled) continue;
                Bounds dt = top.bounds;
                float dist = Vector2.Distance(
                    new Vector2(dt.center.x, dt.center.z),
                    new Vector2(refPoint.x, refPoint.z));
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = desk;
                    bestTop = dt;
                }
            }
            if (best == null)
            {
                Debug.LogWarning("[归家VR] 没找到课桌");
                return;
            }

            // 目标：桌面中心，底部贴桌面
            Vector3 target = new Vector3(bestTop.center.x, bestTop.max.y + 0.005f, bestTop.center.z);
            Vector3 offset = target - refPoint;

            foreach (Transform b in books) b.position += offset;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 把 " + books.Count + " 本复习资料挪到 " + best.name +
                      "，偏移=" + offset.ToString("F3") + "，桌面Y=" + bestTop.max.y.ToString("F3"));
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
