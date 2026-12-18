using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 用素材43教室的墙面材质（qiang.jpg 抹灰 + qiangg.jpg 法线）重建教室墙面：
    // 按每块墙的实际尺寸计算贴图密度，保证上下墙、大小墙的纹理尺度一致，不再是纯色块。
    public static class HomecomingWall43
    {
        private const string AlbedoPath = "Assets/Source/房间模型/教室/教室01/texture/texture_001/qiang.jpg";
        private const string NormalPath = "Assets/Source/房间模型/教室/教室01/texture/texture_001/qiangg.jpg";
        private const string MatFolder = "Assets/HomecomingVR/Materials/Wall43";

        // 43 素材里 9m 宽墙用 2.95 次重复，3.4m 高用 1.03 次，换算成单次纹理覆盖的物理尺寸
        private const float MetersPerRepeatX = 9f / 2.95f;   // ≈3.05m
        private const float MetersPerRepeatY = 3.4f / 1.03f; // ≈3.30m

        private static readonly string[] TargetMaterials =
        {
            "旧象牙白墙", "褪色青绿墙裙"
        };

        [MenuItem("归家VR/重建43真实墙面（上半墙+墙裙）")]
        public static void Apply()
        {
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();

            Texture albedo = AssetDatabase.LoadAssetAtPath<Texture>(AlbedoPath);
            Texture normal = AssetDatabase.LoadAssetAtPath<Texture>(NormalPath);
            if (albedo == null || normal == null)
            {
                Debug.LogError("[归家VR] 找不到墙面贴图：" + AlbedoPath + " / " + NormalPath);
                return;
            }

            // 收集目标渲染器
            List<Renderer> targets = new List<Renderer>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    Material m = r.sharedMaterial;
                    if (m == null) continue;
                    if (TargetMaterials.Any(n => m.name == n || m.name.StartsWith(n)))
                        targets.Add(r);
                }
            }
            if (targets.Count == 0)
            {
                Debug.LogWarning("[归家VR] 没找到使用旧墙材质的渲染器");
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = targets[0].sharedMaterial.shader;

            if (!AssetDatabase.IsValidFolder("Assets/HomecomingVR/Materials"))
                AssetDatabase.CreateFolder("Assets/HomecomingVR", "Materials");
            if (!AssetDatabase.IsValidFolder(MatFolder))
                AssetDatabase.CreateFolder("Assets/HomecomingVR/Materials", "Wall43");

            Dictionary<string, Material> cache = new Dictionary<string, Material>();
            int changed = 0;
            foreach (Renderer r in targets)
            {
                Bounds b = r.bounds;
                float width = Mathf.Max(b.size.x, b.size.z);
                float height = Mathf.Max(b.size.y, 0.01f);

                // 贴图密度跟物理尺寸走，避免小墙纹理被压缩
                float sx = Mathf.Round(Mathf.Max(0.15f, width / MetersPerRepeatX) * 20f) / 20f;
                float sy = Mathf.Round(Mathf.Max(0.1f, height / MetersPerRepeatY) * 20f) / 20f;
                string key = sx.ToString("0.00") + "x" + sy.ToString("0.00");

                Material mat;
                if (!cache.TryGetValue(key, out mat))
                {
                    string path = MatFolder + "/墙面43_" + key + ".mat";
                    mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null)
                    {
                        mat = new Material(shader);
                        mat.SetTexture("_BaseMap", albedo);
                        mat.SetTexture("_MainTex", albedo);
                        mat.SetTexture("_BumpMap", normal);
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetFloat("_BumpScale", 1f);
                        mat.SetFloat("_Metallic", 0f);
                        mat.SetFloat("_Smoothness", 0.16f);
                        mat.SetColor("_BaseColor", Color.white);
                        mat.SetColor("_Color", Color.white);
                        mat.SetTextureScale("_BaseMap", new Vector2(sx, sy));
                        mat.SetTextureScale("_MainTex", new Vector2(sx, sy));
                        mat.SetTextureScale("_BumpMap", new Vector2(sx, sy));
                        AssetDatabase.CreateAsset(mat, path);
                    }
                    cache[key] = mat;
                }

                r.sharedMaterial = mat;
                changed++;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[归家VR] 墙面已换成43抹灰材质：渲染器 " + changed + " 个，材质变体 " +
                      cache.Count + " 个（物理密度 " + MetersPerRepeatX.ToString("F2") + "m × " +
                      MetersPerRepeatY.ToString("F2") + "m 一次重复）");
        }
    }
}
