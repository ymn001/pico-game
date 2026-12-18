using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 黑板恢复素面（不含手写贴图），边框和粉笔槽换成细腻的灰色拉丝金属。
    public static class HomecomingBoardMetal
    {
        private const string PlainBoard = "Assets/HomecomingVR/Materials/旧黑板面.mat";
        private const string SrcMetal = "Assets/Source/房间模型/教室走廊/Materials/corridor/iron_004.mat";
        private const string MetalMat = "Assets/HomecomingVR/Materials/黑板金属框.mat";

        [MenuItem("归家VR/黑板恢复素面+细腻金属边框")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            Material board = AssetDatabase.LoadAssetAtPath<Material>(PlainBoard);
            if (board == null)
            {
                Debug.LogError("[归家VR] 找不到 " + PlainBoard);
                return;
            }

            Material metal = BuildMetal();
            if (metal == null) return;

            Transform boardObj = FindByName(scene, "墨绿黑板");
            Transform frameObj = FindByName(scene, "黑板金属边框", "黑板木边框");
            Transform trayObj = FindByName(scene, "粉笔槽");

            int n1 = AssignAll(boardObj, board);
            int n2 = AssignAll(frameObj, metal);
            int n3 = AssignAll(trayObj, metal);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 黑板素面恢复，金属框：板面 " + n1 + "，边框 " + n2 + "，粉笔槽 " + n3);
        }

        private static Material BuildMetal()
        {
            // 直接用 43 的黑板边框原材质 iron_004（灰底+锈斑+法线），只调整重复次数和金属度
            Material src = AssetDatabase.LoadAssetAtPath<Material>(SrcMetal);
            if (src == null)
            {
                Debug.LogError("[归家VR] 找不到 " + SrcMetal);
                return null;
            }

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(MetalMat);
            if (existing != null) AssetDatabase.DeleteAsset(MetalMat);
            if (!AssetDatabase.CopyAsset(SrcMetal, MetalMat)) return null;

            Material m = AssetDatabase.LoadAssetAtPath<Material>(MetalMat);
            if (m == null) return null;

            // 长条边框上多重复几次，锈斑变细，接近截图里的镀锌铁
            m.SetTextureScale("_BaseMap", new Vector2(4f, 1f));
            m.SetTextureScale("_MainTex", new Vector2(4f, 1f));
            m.SetTextureScale("_BumpMap", new Vector2(4f, 1f));
            // 教室环境反射很暗，金属度高会把整条边框压成黑蓝色；压到接近 0 让灰色底子出来
            m.SetFloat("_Metallic", 0.05f);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f));
            m.SetColor("_Color", new Color(1f, 1f, 1f));
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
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
