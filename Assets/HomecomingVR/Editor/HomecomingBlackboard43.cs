using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 黑板整体换成素材43的样子：
    // 板面 = h.jpg（4446×1056 粉笔手写板书贴图），边框 = iron_004（旧金属、带锈迹）。
    // 同时删掉我们自己用 TMP 文字摆的板书和日期。
    public static class HomecomingBlackboard43
    {
        private const string SrcBoard = "Assets/Source/房间模型/教室/教室01/material/Materials/h.mat";
        private const string SrcFrame = "Assets/Source/房间模型/教室走廊/Materials/corridor/iron_004.mat";
        private const string DstBoard = "Assets/HomecomingVR/Materials/黑板面43字.mat";
        private const string DstFrame = "Assets/HomecomingVR/Materials/黑板框43金属.mat";

        private static readonly string[] RemoveNames =
        {
            "未擦净的板书", "黑板上的日期"
        };

        [MenuItem("归家VR/黑板换成43真实材质（手写板面+金属框）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            Material board = EnsureCopy(SrcBoard, DstBoard);
            Material frame = EnsureCopy(SrcFrame, DstFrame);
            if (board == null || frame == null)
            {
                Debug.LogError("[归家VR] 复制黑板材质失败");
                return;
            }

            Transform boardObj = FindByName(scene, "墨绿黑板");
            Transform frameObj = FindByName(scene, "黑板木边框", "黑板金属边框");
            Transform trayObj = FindByName(scene, "粉笔槽");

            // 黑板 mesh 的正面 UV 是镜像的，横向翻转贴图，否则粉笔字是反的
            board.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
            board.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            board.SetTextureScale("_MainTex", new Vector2(-1f, 1f));
            board.SetTextureOffset("_MainTex", new Vector2(1f, 0f));

            int n1 = AssignAll(boardObj, board);
            int n2 = AssignAll(frameObj, frame);
            int n3 = AssignAll(trayObj, frame);

            // 去掉我们自己用文字摆的板书/日期，避免和贴图上的手写字重叠
            int removed = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    foreach (string n in RemoveNames)
                    {
                        if (tr.name == n)
                        {
                            Object.DestroyImmediate(tr.gameObject);
                            removed++;
                            break;
                        }
                    }
                }
            }

            // 边框改叫金属框，名字同步一下
            if (frameObj != null) frameObj.name = "黑板金属边框";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 黑板已换：板面 " + n1 + " 个，边框 " + n2 + " 个，粉笔槽 " + n3 +
                      " 个，删除文字对象 " + removed + " 个");
        }

        private static Material EnsureCopy(string src, string dst)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(dst);
            if (existing != null) AssetDatabase.DeleteAsset(dst);
            if (!AssetDatabase.CopyAsset(src, dst)) return null;
            return AssetDatabase.LoadAssetAtPath<Material>(dst);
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
            if (root == null)
            {
                Debug.LogWarning("[归家VR] 没找到目标物体");
                return 0;
            }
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
