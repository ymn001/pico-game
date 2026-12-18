using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 黑板边框恢复成用户指定的原始金属：素材43 的 iron_004。
    // 直接复制原始材质，不修改任何参数（金属度 / 粗糙度 / 底色 / 贴图重复度全部保持素材原样）。
    // 板面保持素面（旧黑板面），粉笔槽与边框统一使用该金属。
    public static class HomecomingBoardMetalOriginal
    {
        private const string SrcMetal = "Assets/Source/房间模型/教室走廊/Materials/corridor/iron_004.mat";
        private const string MetalMat = "Assets/HomecomingVR/Materials/黑板金属框.mat";

        [MenuItem("归家VR/黑板边框恢复原始金属 iron_004（不调参）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            // 删掉之前调坏参数的旧副本，重新从原始素材原样复制一份
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(MetalMat);
            if (existing != null) AssetDatabase.DeleteAsset(MetalMat);
            if (!AssetDatabase.CopyAsset(SrcMetal, MetalMat))
            {
                Debug.LogError("[归家VR] 复制失败：" + SrcMetal);
                return;
            }
            Material metal = AssetDatabase.LoadAssetAtPath<Material>(MetalMat);
            if (metal == null)
            {
                Debug.LogError("[归家VR] 找不到复制后的材质：" + MetalMat);
                return;
            }

            Transform frameObj = FindByName(scene, "黑板金属边框", "黑板木边框");
            Transform trayObj = FindByName(scene, "粉笔槽");

            int n1 = AssignAll(frameObj, metal);
            int n2 = AssignAll(trayObj, metal);
            if (frameObj != null) frameObj.name = "黑板金属边框";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 黑板边框已恢复原始金属 iron_004（未调任何参数）：边框 " + n1 + " 个，粉笔槽 " + n2 + " 个");
        }

        private static Transform FindByName(Scene scene, params string[] names)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    foreach (string n in names)
                        if (tr.name == n) return tr;
                }
            }
            return null;
        }

        private static int AssignAll(Transform root, Material mat)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                n++;
            }
            return n;
        }
    }
}
