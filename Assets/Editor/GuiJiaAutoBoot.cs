using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 编辑器加载脚本后自动生成《归家》场景：用户不需要做任何额外操作
[InitializeOnLoad]
public static class GuiJiaAutoBoot
{
    const string ScenePath = "Assets/Scenes/归家.unity";

    static GuiJiaAutoBoot()
    {
        EditorApplication.delayCall += TryBuild;
    }

    static void TryBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        // 已经生成过就不重复生成
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;

            Debug.Log("[归家] 检测到场景不存在，开始自动生成...");
            GuiJiaSceneBuilder.AutoBuild();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                EditorSceneManager.OpenScene(ScenePath);
        };
    }
}
