using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 把素材 classroom_001（用户说的“素材43”）里、黑板那面墙上的大字+国旗横幅
    // （biaoyu_004：上善若水 + 五星红旗 + 厚德载物）等比复刻到当前场景的前墙，
    // 并删掉场景里原来的 TMP 标语“勤学 · 慎思 · 笃行”。
    // 做法：实例化参考 prefab，运行时量出横幅相对黑板的位置/尺寸/朝向，按当前场景
    // 黑板的实际大小等比缩放后摆到前墙；直接复制参考横幅的网格与材质，不调任何参数。
    public static class HomecomingFrontWall43
    {
        private const string RefPrefab = "Assets/Source/房间模型/教室/classroom_001.prefab";
        private const string BannerMatPath = "Assets/Source/房间模型/教室/教室01/texture/Materials/biaoyu_004.mat";
        private const string BannerObjName = "前墙43标语";

        [MenuItem("归家VR/前墙换成43大字国旗横幅（删旧标语）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();
            var report = new StringBuilder();

            // 1. 量参考：横幅 + 黑板 的世界变换
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(RefPrefab);
            if (src == null) { Fail(report, "找不到参考 prefab: " + RefPrefab); return; }
            var inst = Object.Instantiate(src);

            Renderer refBanner = null, refBoard = null;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                string n = r.sharedMaterial.name;
                if (refBanner == null && n == "biaoyu_004") refBanner = r;
                if (refBoard == null && (n == "heiban_002" || (n.Contains("heiban") && !n.Contains("chaban")))) refBoard = r;
            }
            if (refBanner == null) { Object.DestroyImmediate(inst); Fail(report, "参考里没找到 biaoyu_004 横幅渲染器"); return; }
            if (refBoard == null) { Object.DestroyImmediate(inst); Fail(report, "参考里没找到 heiban 黑板渲染器"); return; }

            Vector3 refBoardCenter = refBoard.bounds.center;
            Vector3 refBoardSize = refBoard.bounds.size;
            Vector3 bannerCenter = refBanner.bounds.center;
            Vector3 bannerSize = refBanner.bounds.size;
            Quaternion bannerRot = refBanner.transform.rotation;
            Vector3 bannerLossy = refBanner.transform.lossyScale;
            GameObject refBannerGO = refBanner.gameObject;

            report.AppendLine("参考黑板中心: " + refBoardCenter + "  尺寸: " + refBoardSize);
            report.AppendLine("参考横幅中心: " + bannerCenter + "  尺寸: " + bannerSize);
            report.AppendLine("参考横幅世界旋转: " + bannerRot.eulerAngles + "  lossyScale: " + bannerLossy);

            // 2. 当前场景里找黑板（材质名含“黑板面”）
            Renderer curBoard = null;
            float bestArea = 0f;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == null) continue;
                    if (r.sharedMaterial.name.Contains("黑板面") || r.sharedMaterial.name.ToLower().Contains("blackboard"))
                    {
                        float a = r.bounds.size.x * r.bounds.size.y;
                        if (a > bestArea) { bestArea = a; curBoard = r; }
                    }
                }
            }
            if (curBoard == null) { Object.DestroyImmediate(inst); Fail(report, "当前场景没找到黑板（材质含“黑板面”）"); return; }

            Vector3 curBoardCenter = curBoard.bounds.center;
            Vector3 curBoardSize = curBoard.bounds.size;
            report.AppendLine("当前黑板中心: " + curBoardCenter + "  尺寸: " + curBoardSize);

            // 3. 等比系数（按黑板尺寸缩放，兼容参考与场景单位不同）
            Vector3 scale = new Vector3(
                SafeDiv(curBoardSize.x, refBoardSize.x),
                SafeDiv(curBoardSize.y, refBoardSize.y),
                SafeDiv(curBoardSize.z, refBoardSize.z));
            report.AppendLine("缩放系数: " + scale);

            // 4. 复制参考横幅对象（网格/材质/朝向完全一致），摆到当前前墙
            GameObject banner = Object.Instantiate(refBannerGO);
            Object.DestroyImmediate(inst); // 参考用完即删，避免污染场景

            // 幂等：先删掉之前生成的同名横幅
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == BannerObjName && t.gameObject != banner) Object.DestroyImmediate(t.gameObject);
            }

            banner.name = BannerObjName;
            Vector3 offset = Vector3.Scale(bannerCenter - refBoardCenter, scale);
            banner.transform.position = curBoardCenter + offset;
            banner.transform.rotation = bannerRot;
            banner.transform.localScale = Vector3.Scale(bannerLossy, scale);

            // 挂到黑板同一父节点下，保持层级整洁（保留世界变换）
            Transform boardParent = curBoard.transform.parent;
            if (boardParent != null) banner.transform.SetParent(boardParent, true);

            // 5. 删掉旧的 TMP 标语“勤学 · 慎思 · 笃行”（前墙旧标语）
            int deleted = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var tmp in root.GetComponentsInChildren<TMPro.TextMeshPro>(true))
                {
                    if (tmp.text != null && (tmp.text.Contains("勤学") || tmp.text.Contains("慎思") || tmp.text.Contains("笃行")))
                    {
                        Object.DestroyImmediate(tmp.gameObject);
                        deleted++;
                    }
                }
            }
            report.AppendLine("删除旧标语 TMP 数量: " + deleted);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Path.Combine(HomecomingVR.Editor.HomecomingBackground.ReportDir, "frontwall43.txt"), report.ToString());
            Debug.Log("[归家VR] 前墙已换成43大字国旗横幅，删除旧标语 " + deleted + " 个。横幅位置: " + banner.transform.position + " 尺寸: " + banner.GetComponent<Renderer>().bounds.size);
        }

        private static float SafeDiv(float a, float b) { return Mathf.Abs(b) < 1e-5f ? 1f : a / b; }

        private static void Fail(StringBuilder report, string msg)
        {
            File.WriteAllText(Path.Combine(HomecomingVR.Editor.HomecomingBackground.ReportDir, "frontwall43.txt"), "失败: " + msg + "\n" + report);
            Debug.LogError("[归家VR] frontwall43 失败: " + msg);
        }
    }
}
