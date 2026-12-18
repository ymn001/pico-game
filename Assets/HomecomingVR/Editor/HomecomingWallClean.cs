using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.EditorTools
{
    // 回退：把墙面材质恢复成 43 原始的干净抹灰（qiang.jpg + qiangg.jpg），去掉脏污和起皮贴图。
    public static class HomecomingWallClean
    {
        private const string AlbedoPath = "Assets/Source/房间模型/教室/教室01/texture/texture_001/qiang.jpg";
        private const string NormalPath = "Assets/Source/房间模型/教室/教室01/texture/texture_001/qiangg.jpg";
        private const string MatFolder = "Assets/HomecomingVR/Materials/Wall43";

        [MenuItem("归家VR/墙面恢复干净抹灰（回退脏污）")]
        public static void Apply()
        {
            Texture albedo = AssetDatabase.LoadAssetAtPath<Texture>(AlbedoPath);
            Texture normal = AssetDatabase.LoadAssetAtPath<Texture>(NormalPath);
            if (albedo == null || normal == null)
            {
                Debug.LogError("[归家VR] 找不到原始墙面贴图");
                return;
            }

            int mats = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MatFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1f);
                EditorUtility.SetDirty(mat);
                mats++;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[归家VR] 墙面已回退为干净抹灰，更新材质 " + mats + " 个");
        }
    }
}
