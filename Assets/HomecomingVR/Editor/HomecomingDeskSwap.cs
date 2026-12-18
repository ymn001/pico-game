using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 从真实教室预制体里抽出一张课桌+椅子，复制到 01_空教室 的 4x4 座位上。
    // 旧课桌只关闭渲染器，保留碰撞体，避免桌面上的试卷/药瓶等掉落。
    public static class HomecomingDeskSwap
    {
        private const string SrcPrefab = "Assets/Source/房间模型/junior school_desk.prefab";
        private const string OutDir = "Assets/HomecomingVR/Prefabs";
        private const string OutPrefab = OutDir + "/旧课桌椅.prefab";
        private const string ContainerName = "03｜真实课桌椅";
        private const float OldDeskTopY = 0.7765f;

        [MenuItem("归家VR/调试：渲染课桌模型俯视图")]
        public static void DebugRender()
        {
            EditorSceneManager.SaveOpenScenes();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab);
            if (prefab == null)
            {
                Debug.LogError("[归家VR] 没有旧课桌椅.prefab，请先执行一次替换");
                return;
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = new Vector3(1000f, 1000f, 0f);

            Bounds b = new Bounds(inst.transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Debug.Log("[归家VR] 零件 " + r.name.Trim() + " size=" + r.bounds.size.ToString("F3")
                    + " center=" + (r.bounds.center - inst.transform.position).ToString("F3"));
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }

            GameObject lightGo = new GameObject("DeskDebugLight");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            light.intensity = 1.6f;

            GameObject camGo = new GameObject("DeskDebugCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.35f, 0.35f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 200f;

            Directory.CreateDirectory("HomecomingReports");

            cam.transform.position = b.center + Vector3.up * 50f;
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.z) * 1.15f;
            Capture(cam, "HomecomingReports/desk_top.png");

            cam.transform.position = b.center + new Vector3(0f, b.extents.y + 1f, -10f) + Vector3.up * 1.2f;
            cam.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
            cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.3f;
            Capture(cam, "HomecomingReports/desk_front.png");

            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);
            Object.DestroyImmediate(inst);
            Debug.Log("[归家VR] 课桌俯视图已输出");
        }

        private static void Capture(Camera cam, string path)
        {
            RenderTexture rt = new RenderTexture(1024, 1024, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(tex);
            rt.Release();
        }

        [MenuItem("归家VR/替换课桌椅为真实模型（教室）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.Refresh();

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(SrcPrefab);
            if (src == null)
            {
                Debug.LogError("[归家VR] 找不到课桌源预制体：" + SrcPrefab);
                return;
            }

            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(src);
            Transform group = FindDeskGroup(temp.transform);
            if (group == null)
            {
                Debug.LogError("[归家VR] 没找到可用的课桌分组");
                Object.DestroyImmediate(temp);
                return;
            }

            Renderer groupRenderer = group.GetComponent<Renderer>();
            Debug.Log("[归家VR] 模板课桌：name=" + group.name.Trim()
                + " worldScale=" + group.lossyScale
                + " size=" + (groupRenderer != null ? groupRenderer.bounds.size.ToString("F3") : "无渲染器"));

            GameObject template = Object.Instantiate(group.gameObject, null);
            template.name = "旧课桌椅_Template";
            template.transform.SetPositionAndRotation(group.position, group.rotation);
            template.transform.localScale = group.lossyScale;

            Directory.CreateDirectory(OutDir);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(template, OutPrefab);
            Object.DestroyImmediate(template);
            Object.DestroyImmediate(temp);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            GameObject deskPrefab = saved != null ? saved : AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab);
            if (deskPrefab == null)
            {
                Debug.LogError("[归家VR] 课桌模板保存失败");
                return;
            }

            string previous = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/归家VR/01_空教室.unity", OpenSceneMode.Single);

            GameObject oldContainer = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == ContainerName) oldContainer = root;
            if (oldContainer != null) Object.DestroyImmediate(oldContainer);

            int desks = 0, chairs = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name.StartsWith("空课桌_"))
                    {
                        PlaceDesk(scene, tr, deskPrefab);
                        foreach (Renderer r in tr.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                        desks++;
                    }
                    else if (tr.name == "空椅子")
                    {
                        foreach (Renderer r in tr.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                        chairs++;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 课桌椅替换完成：课桌 " + desks + " 张，旧椅子 " + chairs + " 把已隐藏");

            if (!string.IsNullOrEmpty(previous))
            {
                string p = previous.Replace('\\', '/');
                if (p != scene.path) EditorSceneManager.OpenScene(p, OpenSceneMode.Single);
            }
        }

        private static void PlaceDesk(Scene scene, Transform oldDesk, GameObject deskPrefab)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(deskPrefab);
            inst.name = "真实课桌_" + oldDesk.name.Replace("空课桌_", "");
            inst.transform.SetParent(null, true);

            Renderer top = inst.GetComponent<Renderer>();
            if (top == null)
            {
                Debug.LogError("[归家VR] 模板根节点没有渲染器，无法对齐：" + inst.name);
                return;
            }

            // 按真实身高缩放：桌面顶对齐 0.7765m，腿底落到地面。
            Bounds all = top.bounds;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true)) all.Encapsulate(r.bounds);
            float height = Mathf.Max(0.1f, all.max.y - all.min.y);
            inst.transform.localScale *= OldDeskTopY / height;

            // 模型正面朝模型 +X，转到世界 +Z（黑板方向）。
            inst.transform.rotation = Quaternion.Euler(0f, -90f, 0f) * inst.transform.rotation;

            Transform chair = FindDeep(inst.transform, "椅面");

            Bounds b = top.bounds;
            inst.transform.position += new Vector3(oldDesk.position.x - b.center.x, 0f, oldDesk.position.z - b.center.z);

            b = top.bounds;
            inst.transform.position += Vector3.up * (OldDeskTopY - b.max.y);

            // 学生自己的座位原本没有椅子，这里也去掉，避免和站姿视角重叠。
            if (oldDesk.name.Contains("_0_1") && chair != null)
                Object.DestroyImmediate(chair.gameObject);
        }

        private static Transform FindDeskGroup(Transform root)
        {
            Transform best = null;
            int bestScore = int.MinValue;
            int index = 0;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Trim();
                if (!n.StartsWith("桌面")) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r == null) continue;

                Vector3 size = r.bounds.size;
                bool hasChair = false;
                foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                    if (c.name.Trim().StartsWith("椅面")) hasChair = true;

                int score = 0;
                if (hasChair) score += 10;
                if (size.x > 0.85f && size.x < 1.45f) score += 5; else score -= 5;
                if (size.z > 0.35f && size.z < 0.80f) score += 10; else score -= 10;
                if (size.y < 0.12f) score += 3;

                if (index < 8)
                    Debug.Log("[归家VR] 课桌候选 " + t.name.Trim() + " size=" + size.ToString("F3") + " chair=" + hasChair + " score=" + score);
                index++;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }
            if (best != null) Debug.Log("[归家VR] 选中课桌分组：" + best.name.Trim() + " 评分=" + bestScore);
            return best;
        }

        private static Transform FindDeep(Transform root, string startsWith)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Trim().StartsWith(startsWith)) return t;
            return null;
        }
    }
}
