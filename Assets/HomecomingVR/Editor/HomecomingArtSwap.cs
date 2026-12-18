using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 把归家VR里用纯色方盒拼出来的黑板、窗框、门框、电话、纸张，
    // 换成项目素材库里的真实贴图。只替换材质，不改尺寸与交互。
    public static class HomecomingArtSwap
    {
        private const string MatDir = "Assets/HomecomingVR/Materials";
        private const string TexDir = "Assets/HomecomingVR/Textures";
        private const string FrameTexPath = "Assets/Source/房间模型/教室走廊/texture/huashi/textures/painted_metal03_diffuse.jpg";
        private const string DoorTexPath = "Assets/Source/客厅/材质/WoodFloor064_2K-JPG/WoodFloor064_2K-JPG_Color.jpg";
        private const string PlasticNormalPath = "Assets/Material/魔方相关/suliao.jpg";

        [MenuItem("归家VR/应用新美术素材（黑板·门窗·电话·纸张）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            Texture2D boardTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/blackboard_chalk.png");
            Texture2D paperTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/aged_paper.png");
            Texture2D frameTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FrameTexPath);
            Texture2D doorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DoorTexPath);
            Texture2D plasticNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(PlasticNormalPath);

            if (boardTex == null || paperTex == null || frameTex == null || doorTex == null || plasticNormal == null)
            {
                Debug.LogError("[归家VR] 贴图缺失，请等 Unity 导入完成后再执行一次。");
                return;
            }

            Material board = Ensure("旧黑板面.mat", new Color(0.95f, 0.97f, 0.94f), boardTex, 0.12f, 0f, Vector2.one, null);
            Material frame = Ensure("旧绿漆窗框.mat", new Color(0.90f, 0.93f, 0.90f), frameTex, 0.32f, 0.2f, new Vector2(2f, 1f), null);
            Material door = Ensure("旧门框木纹.mat", new Color(0.72f, 0.66f, 0.58f), doorTex, 0.28f, 0f, Vector2.one, null);
            Material handset = Ensure("旧听筒塑料.mat", new Color(0.14f, 0.145f, 0.15f), null, 0.45f, 0f, Vector2.one, plasticNormal);
            Material phoneBody = Ensure("旧电话机身.mat", new Color(0.70f, 0.66f, 0.55f), null, 0.40f, 0f, Vector2.one, plasticNormal);

            Material paper = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/泛黄纸页.mat");
            if (paper != null)
            {
                paper.SetTexture("_BaseMap", paperTex);
                paper.SetTexture("_MainTex", paperTex);
                paper.SetTextureScale("_BaseMap", Vector2.one);
                paper.SetTextureScale("_MainTex", Vector2.one);
                if (paper.HasProperty("_BaseColor")) paper.SetColor("_BaseColor", new Color(0.97f, 0.95f, 0.89f, 1f));
                if (paper.HasProperty("_Color")) paper.SetColor("_Color", new Color(0.97f, 0.95f, 0.89f, 1f));
                EditorUtility.SetDirty(paper);
            }

            string previous = SceneManager.GetActiveScene().path;
            foreach (string path in Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories))
            {
                string file = Path.GetFileName(path);
                if (!file.StartsWith("01_") && !file.StartsWith("02_") && !file.StartsWith("03_")) continue;

                Scene scene = EditorSceneManager.OpenScene(path.Replace('\\', '/'), OpenSceneMode.Single);
                int n = 0;
                n += Assign(scene, "墨绿黑板", board);
                n += Assign(scene, "铝窗竖框", frame);
                n += Assign(scene, "铝窗横框", frame);
                n += Assign(scene, "窗竖框", frame);
                n += Assign(scene, "窗横框", frame);
                n += Assign(scene, "门框", door);
                n += Assign(scene, "门框上沿", door);
                n += Assign(scene, "听筒握柄", handset);
                n += Assign(scene, "听筒耳端", handset);
                n += Assign(scene, "听筒话筒端", handset);
                n += Assign(scene, "听筒挂钩", handset);
                n += Assign(scene, "电话机机身", phoneBody);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[归家VR] " + file + " 已更新 " + n + " 个渲染器");
            }

            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            Debug.Log("[归家VR] 新美术素材已应用完成。");
        }

        private static Material Ensure(string fileName, Color color, Texture tex, float smoothness, float metallic, Vector2 tiling, Texture normal)
        {
            string path = MatDir + "/" + fileName;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null)
                {
                    Debug.LogError("[归家VR] 找不到 Lit 着色器，已跳过 " + fileName);
                    return null;
                }
                m = new Material(shader) { name = Path.GetFileNameWithoutExtension(fileName) };
                AssetDatabase.CreateAsset(m, path);
            }

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_BaseMap", tiling);
                m.SetTextureScale("_MainTex", tiling);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.6f);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static int Assign(Scene scene, string objectName, Material material)
        {
            if (material == null) return 0;
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != objectName) continue;
                    Renderer r = t.GetComponent<Renderer>();
                    if (r == null) continue;
                    Material[] mats = r.sharedMaterials;
                    if (mats.Length == 0) mats = new Material[1];
                    for (int i = 0; i < mats.Length; i++) mats[i] = material;
                    r.sharedMaterials = mats;
                    count++;
                }
            }
            return count;
        }
    }
}
