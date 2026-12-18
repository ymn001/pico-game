using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// 临时工具：把候选美术 prefab 的真实尺寸/内容打印到 Console / batchmode 日志
public static class GuiJiaInspect
{
    static readonly string[] Paths =
    {
        "Assets/Source/房间模型/教室/classroom_001.prefab",
        "Assets/Source/tool/model/背景教室.prefab",
        "Assets/Source/生日教室/生日教室 Variant.prefab",
        "Assets/Source/房间模型/教室走廊/model/fjmx_clas01L.prefab",
        "Assets/Source/房间模型/教室走廊/model/fjmx_clas03L.prefab",
        "Assets/Source/房间模型/教室走廊/model/fjmx_cs01L.prefab",
        "Assets/Source/房间模型/教室走廊/model/fjmx_zl01L.prefab",
        "Assets/Source/房间模型/教室走廊/model/fjmx_zl01.prefab",
        "Assets/Source/房间模型/junior school_desk.prefab",
        "Assets/Source/tool/model/桌子.prefab",
        "Assets/Source/tool/Perfab/可移动课桌.prefab",
        "Assets/Source/tool/model/校卡.prefab",
        "Assets/Source/tool/model/phone anima.prefab",
        "Assets/Source/tool/model/书.prefab",
        "Assets/Source/tool/model/书1.prefab",
        "Assets/Source/tool/model/书柜.prefab",
        "Assets/Source/关卡/43.prefab",
        "Assets/Source/tool/Perfab/普通门.prefab",
        "Assets/Source/tool/model/窗.prefab",
        "Assets/Source/tool/model/风扇.prefab",
    };

    [MenuItem("归家/0-体检美术素材")]
    public static void Inspect()
    {
        foreach (string path in Paths)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (src == null)
            {
                Debug.Log("[GUIJIA][MISSING] " + path);
                continue;
            }

            GameObject inst = Object.Instantiate(src);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;

            Renderer[] rs = inst.GetComponentsInChildren<Renderer>(true);
            Collider[] cs = inst.GetComponentsInChildren<Collider>(true);
            Animator[] ans = inst.GetComponentsInChildren<Animator>(true);
            Light[] ls = inst.GetComponentsInChildren<Light>(true);

            Bounds b = default;
            bool has = false;
            int meshR = 0;
            foreach (Renderer r in rs)
            {
                if (r is MeshRenderer || r is SkinnedMeshRenderer) meshR++;
                if (!r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[GUIJIA] " + path);
            sb.AppendLine("   name=" + inst.name);
            sb.AppendLine("   renderer=" + rs.Length + " meshRenderer=" + meshR +
                          " collider=" + cs.Length + " animator=" + ans.Length + " light=" + ls.Length);
            if (has)
            {
                sb.AppendLine("   bounds center=" + b.center.ToString("F2") +
                              " size=" + b.size.ToString("F2") +
                              " minY=" + b.min.y.ToString("F2") +
                              " maxY=" + b.max.y.ToString("F2"));
            }
            else sb.AppendLine("   bounds=NONE");

            int n = 0;
            foreach (Transform t in EnumerateAll(inst.transform))
            {
                if (n >= 40) { sb.AppendLine("   ...(more children)"); break; }
                sb.AppendLine("   - " + HierarchyPath(t, inst.transform));
                n++;
            }

            Debug.Log(sb.ToString());
            Object.DestroyImmediate(inst);
        }

        Debug.Log("[GUIJIA][INSPECT DONE]");
    }

    static IEnumerable<Transform> EnumerateAll(Transform root)
    {
        foreach (Transform c in root)
        {
            yield return c;
            foreach (Transform d in EnumerateAll(c)) yield return d;
        }
    }

    static string HierarchyPath(Transform t, Transform root)
    {
        string p = t.name;
        Transform cur = t.parent;
        while (cur != null && cur != root)
        {
            p = cur.name + "/" + p;
            cur = cur.parent;
        }
        return p;
    }
}
