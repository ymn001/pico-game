using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 以当前选中的“真实课桌_*”为尺寸标准：
    // 每个座位只保留一张（优先保留与该标准同批次的那张），
    // 其余全部删除，并把保留的桌子统一成选中桌的缩放和桌面高度。
    public static class HomecomingDeskUnify
    {
        private const string OutPrefab = "Assets/HomecomingVR/Prefabs/旧课桌椅.prefab";
        private const string ScenePath = "Assets/Scenes/归家VR/01_空教室.unity";
        private const float DeskTopY = 0.7765f;

        [MenuItem("归家VR/课桌椅：删除重复批次并统一尺寸（保留朝向）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            List<Transform> all = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr.name.StartsWith("真实课桌")) all.Add(tr);
            }

            Transform refRoot = FindReferenceRoot();
            Vector3 refScale;
            float refTopY;
            if (refRoot != null && refRoot.gameObject.scene == scene)
            {
                refScale = refRoot.lossyScale;
                refTopY = TopMaxY(refRoot);
            }
            else
            {
                refScale = CanonicalScale();
                refTopY = DeskTopY;
                Debug.LogWarning("[归家VR] 没有选中课桌，使用默认尺寸 " + refScale.ToString("F3"));
            }
            Debug.Log("[归家VR] 基准课桌=" + (refRoot != null ? refRoot.name : "默认") +
                      " 缩放=" + refScale.ToString("F3") + " 桌面Y=" + refTopY.ToString("F3"));

            int removed = 0, kept = 0;
            foreach (var group in all.GroupBy(t => t.name))
            {
                Transform keep = group.OrderBy(t => Mathf.Abs(t.lossyScale.x - refScale.x)).First();
                foreach (Transform t in group)
                {
                    if (t == keep) continue;
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                }

                keep.localScale = refScale;
                Renderer top = keep.GetComponent<Renderer>();
                if (top != null)
                {
                    Bounds b = top.bounds;
                    keep.position += new Vector3(0f, refTopY - b.max.y, 0f);
                }

                if (keep.name.Contains("_0_1"))
                {
                    foreach (Transform c in keep.GetComponentsInChildren<Transform>(true))
                    {
                        if (c.name.Trim().StartsWith("椅面"))
                        {
                            Object.DestroyImmediate(c.gameObject);
                            break;
                        }
                    }
                }
                kept++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 保留 " + kept + " 张，删除重复 " + removed + " 张，已统一为基准尺寸");
        }

        private static Transform FindReferenceRoot()
        {
            GameObject sel = Selection.activeGameObject;
            if (sel == null) return null;
            Transform t = sel.transform;
            while (t != null && !t.name.StartsWith("真实课桌")) t = t.parent;
            return t;
        }

        private static float TopMaxY(Transform root)
        {
            Renderer r = root.GetComponent<Renderer>();
            return r != null ? r.bounds.max.y : DeskTopY;
        }

        private static Vector3 CanonicalScale()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab);
            if (prefab == null) return Vector3.one * 32.75f;
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Vector3 origin = temp.transform.position;
            Renderer top = temp.GetComponent<Renderer>();
            float minY = float.MaxValue;
            foreach (Renderer r in temp.GetComponentsInChildren<Renderer>(true))
            {
                if (IsUnderChair(r.transform, temp.transform)) continue;
                minY = Mathf.Min(minY, r.bounds.min.y - origin.y);
            }
            float h = Mathf.Max(0.1f, (top.bounds.max.y - origin.y) - minY);
            Vector3 scale = temp.transform.localScale * (DeskTopY / h);
            Object.DestroyImmediate(temp);
            return scale;
        }

        private static bool IsUnderChair(Transform t, Transform root)
        {
            while (t != null && t != root)
            {
                if (t.name.Trim().StartsWith("椅面")) return true;
                t = t.parent;
            }
            return false;
        }
    }
}
