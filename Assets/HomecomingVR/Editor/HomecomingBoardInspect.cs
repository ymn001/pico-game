using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 导出黑板父节点下所有子物体的名字、位置、所用材质名，用于核对那条棕色横条的身份。
    public static class HomecomingBoardInspect
    {
        [MenuItem("归家VR/导出黑板区域层级")]
        public static void Apply()
        {
            Scene scene = SceneManager.GetActiveScene();
            Transform frame = FindByName(scene, "黑板金属边框", "黑板木边框");
            if (frame == null) { Debug.LogError("[归家VR] 找不到黑板边框"); return; }

            Transform parent = frame.parent;
            var sb = new StringBuilder();
            sb.AppendLine("黑板边框父节点: " + (parent ? parent.name : "<null>"));
            sb.AppendLine("--- 父节点下所有含 Renderer 的子物体（名字 / 世界位置 / 材质）---");
            if (parent != null)
            {
                foreach (Transform tr in parent.GetComponentsInChildren<Transform>(true))
                {
                    Renderer r = tr.GetComponent<Renderer>();
                    if (r == null) continue;
                    string mats = "";
                    foreach (Material m in r.sharedMaterials)
                        mats += (m == null ? "<null>" : m.name) + ", ";
                    sb.AppendLine(tr.name + "  pos=" + tr.position.ToString("F2") + "  scale=" + tr.lossyScale.ToString("F2") + "  mats=[" + mats.TrimEnd(',', ' ') + "]");
                }
            }
            string dir = Path.GetFullPath("HomecomingReports");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "board_hierarchy.txt"), sb.ToString());
            Debug.Log("[归家VR] 黑板层级已导出到 HomecomingReports/board_hierarchy.txt");
        }

        private static Transform FindByName(Scene scene, params string[] names)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    foreach (string n in names)
                        if (tr.name == n) return tr;
            return null;
        }
    }
}
