using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 在 43 抹灰墙贴图的基础上叠加旧教室的脏污、泛黄和起皮，
    // 同时生成法线图，让起皮边缘有真实高光和阴影。
    public static class HomecomingWallDirt
    {
        private const string SrcAlbedo = "Assets/Source/房间模型/教室/教室01/texture/texture_001/qiang.jpg";
        private const string OutAlbedo = "Assets/HomecomingVR/Textures/wall43_dirty_albedo.png";
        private const string OutNormal = "Assets/HomecomingVR/Textures/wall43_dirty_normal.png";
        private const string MatFolder = "Assets/HomecomingVR/Materials/Wall43";
        private const int Size = 1024;

        [MenuItem("归家VR/墙面加脏污与起皮")]
        public static void Apply()
        {
            Texture2D src = AssetDatabase.LoadAssetAtPath<Texture2D>(SrcAlbedo);
            if (src == null)
            {
                Debug.LogError("[归家VR] 找不到源墙面贴图 " + SrcAlbedo);
                return;
            }
            if (!src.isReadable)
            {
                TextureImporter ti = AssetImporter.GetAtPath(SrcAlbedo) as TextureImporter;
                if (ti != null)
                {
                    ti.isReadable = true;
                    ti.SaveAndReimport();
                }
                src = AssetDatabase.LoadAssetAtPath<Texture2D>(SrcAlbedo);
            }

            Color[] sp = src.GetPixels();
            int sw = src.width, sh = src.height;

            Color[] albedo = new Color[Size * Size];
            float[] height = new float[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int sx = Mathf.Clamp(x * sw / Size, 0, sw - 1);
                    int sy = Mathf.Clamp(y * sh / Size, 0, sh - 1);
                    Color baseC = sp[sy * sw + sx];

                    float u = (float)x / Size;
                    float v = (float)y / Size;

                    // 大面积泛黄（低频）
                    float patch = Fbm(u, v, 2, 3, 5);
                    // 局部深污（斑驳，不铺满整面墙）
                    float grime = SmoothStep(0.52f, 0.84f, Fbm(u, v, 3, 4, 11));
                    // 宽幅纵向水渍（低频、低强度，避免出现规律竖条）
                    float wash = SmoothStep(0.54f, 0.92f, Fbm(u, v * 0.35f, 3, 3, 23));
                    // 细颗粒
                    float grain = ValueNoise(u * 256f, v * 256f, 256, 99) - 0.5f;
                    // 起皮斑块（硬边）
                    float peelRaw = Fbm(u, v, 3, 4, 37);
                    float peel = SmoothStep(0.625f, 0.637f, peelRaw);
                    // 翘起的漆边（贴着起皮外侧的一圈）
                    float lip = Mathf.Clamp01(SmoothStep(0.588f, 0.625f, peelRaw) - peel);

                    // 旧漆底色：压低亮度、偏暖黄
                    Color paint = baseC;
                    paint *= 0.96f + 0.08f * patch + 0.05f * grain;
                    paint.r *= 1f - 0.06f * grime;
                    paint.g *= 1f - 0.11f * grime;
                    paint.b *= 1f - 0.18f * grime;
                    paint *= 1f - 0.10f * wash;

                    // 起皮后露出的水泥底（带麻点）
                    float pit = ValueNoise(u * 200f, v * 200f, 200, 71);
                    Color cement = new Color(0.58f, 0.56f, 0.52f) * (0.80f + 0.35f * pit);

                    Color c = Color.Lerp(paint, cement, peel);
                    // 翘边高光 + 边缘暗缝
                    c *= 1f + 0.18f * lip;
                    c *= 1f - 0.22f * (lip * (1f - peel));

                    albedo[y * Size + x] = new Color(
                        Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);

                    // 高度：完整漆面高，起皮处凹陷，翘边略凸
                    height[y * Size + x] = 1f - 0.55f * peel + 0.12f * lip + 0.02f * grain;
                }
            }

            Color[] normal = BuildNormal(height, 1.6f);

            WritePng(OutAlbedo, albedo, false);
            WritePng(OutNormal, normal, true);
            AssetDatabase.ImportAsset(OutAlbedo, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(OutNormal, ImportAssetOptions.ForceUpdate);

            Texture2D albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(OutAlbedo);
            Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(OutNormal);

            int mats = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MatFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                mat.SetTexture("_BaseMap", albedoTex);
                mat.SetTexture("_MainTex", albedoTex);
                mat.SetTexture("_BumpMap", normalTex);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.0f);
                EditorUtility.SetDirty(mat);
                mats++;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[归家VR] 墙面脏污+起皮完成：贴图 " + Size + "px，更新材质 " + mats + " 个");
        }

        private static void WritePng(string assetPath, Color[] pixels, bool isNormal)
        {
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            string abs = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            File.WriteAllBytes(abs, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            AssetImporter importer = AssetImporter.GetAtPath(assetPath);
            if (importer == null) return;
            TextureImporter ti = importer as TextureImporter;
            if (ti == null) return;
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !isNormal;
            ti.maxTextureSize = 2048;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.SaveAndReimport();
        }

        private static Color[] BuildNormal(float[] h, float strength)
        {
            Color[] n = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float hL = h[y * Size + Wrap(x - 1)];
                    float hR = h[y * Size + Wrap(x + 1)];
                    float hD = h[Wrap(y - 1) * Size + x];
                    float hU = h[Wrap(y + 1) * Size + x];
                    Vector3 v = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    n[y * Size + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
                }
            }
            return n;
        }

        private static int Wrap(int v)
        {
            return ((v % Size) + Size) % Size;
        }

        private static float SmoothStep(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // 周期值噪声，保证平铺无接缝
        private static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            int xa = Mod(x0, period), xb = Mod(x0 + 1, period);
            int ya = Mod(y0, period), yb = Mod(y0 + 1, period);

            float v00 = Hash(xa, ya, seed);
            float v10 = Hash(xb, ya, seed);
            float v01 = Hash(xa, yb, seed);
            float v11 = Hash(xb, yb, seed);

            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        private static int Mod(int a, int m)
        {
            return ((a % m) + m) % m;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(seed * 83492791);
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoise(u * period, v * period, period, seed + i * 17);
                period *= 2;
                amp *= 0.5f;
            }
            return sum;
        }
    }
}
