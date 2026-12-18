using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 回退：黑板边框和粉笔槽恢复成原来的旧课桌木纹，边框名字改回"黑板木边框"。
    public static class HomecomingBoardRevert
    {
        private const string Wood = "Assets/HomecomingVR/Materials/旧课桌木纹.mat";

        [MenuItem("归家VR/黑板边框回退成木纹")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            Material wood = AssetDatabase.LoadAssetAtPath<Material>(Wood);
            if (wood == null)
            {
                Debug.LogError("[归家VR] 找不到 " + Wood);
                return;
            }

            Transform frameObj = FindByName(scene, "黑板金属边框", "黑板木边框");
            Transform trayObj = FindByName(scene, "粉笔槽");

            int n1 = AssignAll(frameObj, wood);
            int n2 = AssignAll(trayObj, wood);
            if (frameObj != null) frameObj.name = "黑板木边框";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 黑板边框已回退木纹：边框 " + n1 + "，粉笔槽 " + n2);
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
