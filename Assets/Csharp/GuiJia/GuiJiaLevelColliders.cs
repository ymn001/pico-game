using System;
using UnityEngine;

// 运行时给关卡内的静态网格补碰撞体（墙、桌、椅、文具等）。
// 选择运行时添加，避免在编辑器里大批量改写 prefab / 场景。
public class GuiJiaLevelColliders : MonoBehaviour
{
    void Awake()
    {
        string[] skipKeywords =
        {
            "trigger", "collider", "helper", "proxy", "lod",
            "invisible", "volume", "navmesh", "occluder"
        };

        int count = 0;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            if (!(r is MeshRenderer)) continue;          // 只给静态网格加，跳过骨骼/粒子/线
            if (r.GetComponent<Rigidbody>() != null) continue;

            GameObject go = r.gameObject;
            if (go.GetComponent<Collider>() != null) continue;

            string n = go.name.ToLowerInvariant();
            bool skip = false;
            foreach (string kw in skipKeywords)
            {
                if (n.IndexOf(kw, StringComparison.Ordinal) >= 0) { skip = true; break; }
            }
            if (skip) continue;

            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.sharedMesh.vertexCount == 0) continue;

            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;
            count++;
        }

        Debug.Log("[归家] 运行时已为关卡内 " + count + " 个静态网格物体添加碰撞体。");
    }
}
