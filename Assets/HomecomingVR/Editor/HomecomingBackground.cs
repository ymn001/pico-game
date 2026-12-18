using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HomecomingVR.Editor
{
    // File-command bridge. Does not use windows, keyboard, mouse or UI automation.
    [InitializeOnLoad]
    public static class HomecomingBackground
    {
        static double next;
        public static string ReportDir => Path.GetFullPath("HomecomingReports");
        static HomecomingBackground() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (Application.isBatchMode || EditorApplication.timeSinceStartup < next || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            next = EditorApplication.timeSinceStartup + 1;
            string path = "Homecoming.command";
            if (!File.Exists(path)) return;
            string command = File.ReadAllText(path).Trim();
            File.Delete(path);
            try
            {
                if (command == "inspect") Inspect();
                else if (command == "build") Invoke("HomecomingVR.Editor.HomecomingSceneBuilder", "Build");
                else if (command == "artswap") Invoke("HomecomingVR.EditorTools.HomecomingArtSwap", "Apply");
                else if (command == "preview") Invoke("HomecomingVR.Editor.HomecomingSceneBuilder", "RenderPreviews");
                else if (command == "deskswap") Invoke("HomecomingVR.EditorTools.HomecomingDeskSwap", "Apply");
                else if (command == "deskunify") Invoke("HomecomingVR.EditorTools.HomecomingDeskUnify", "Apply");
                else if (command == "deskbooks") Invoke("HomecomingVR.EditorTools.HomecomingDeskBooks", "Apply");
                else if (command == "bookstack") Invoke("HomecomingVR.EditorTools.HomecomingBookStack", "Apply");
                else if (command == "movebooks") Invoke("HomecomingVR.EditorTools.HomecomingMoveBooks", "Apply");
                else if (command == "bookresize") Invoke("HomecomingVR.EditorTools.HomecomingBookResize", "Apply");
                else if (command == "wall43") Invoke("HomecomingVR.EditorTools.HomecomingWall43", "Apply");
                else if (command == "walldirt") Invoke("HomecomingVR.EditorTools.HomecomingWallDirt", "Apply");
                else if (command == "wallclean") Invoke("HomecomingVR.EditorTools.HomecomingWallClean", "Apply");
                else if (command == "blackboard") Invoke("HomecomingVR.EditorTools.HomecomingBlackboard43", "Apply");
                else if (command == "boardmetal") Invoke("HomecomingVR.EditorTools.HomecomingBoardMetal", "Apply");
                else if (command == "boardmetalorig") Invoke("HomecomingVR.EditorTools.HomecomingBoardMetalOriginal", "Apply");
                else if (command == "boardinspect") Invoke("HomecomingVR.EditorTools.HomecomingBoardInspect", "Apply");
                else if (command == "boardrevert") Invoke("HomecomingVR.EditorTools.HomecomingBoardRevert", "Apply");
                else if (command == "frontwall43") Invoke("HomecomingVR.EditorTools.HomecomingFrontWall43", "Apply");
                else if (command == "deskdebug") Invoke("HomecomingVR.EditorTools.HomecomingDeskSwap", "DebugRender");
                else if (command == "open")
                {
                    PreserveOpenScenes();
                    EditorSceneManager.OpenScene("Assets/Scenes/归家VR/01_空教室.unity", OpenSceneMode.Single);
                }
                File.WriteAllText("Homecoming.command.result", "OK " + command);
            }
            catch (Exception e) { File.WriteAllText("Homecoming.command.result", e.ToString()); Debug.LogException(e); }
        }
        static void Invoke(string type, string method)
        {
            Type t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(type)).FirstOrDefault(v => v != null);
            if (t == null) throw new Exception("Build scripts not compiled yet");
            t.GetMethod(method).Invoke(null, null);
        }
        public static void PreserveOpenScenes()
        {
            string folder = "Assets/HomecomingVR/Backups";
            Directory.CreateDirectory(folder);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isDirty) continue;
                string p = folder + "/" + (string.IsNullOrEmpty(s.name) ? "Untitled" : s.name) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
                EditorSceneManager.SaveScene(s, p, true);
                Debug.Log("[HomecomingVR] Preserved unsaved scene copy: " + p);
            }
        }
        public static void Inspect()
        {
            Directory.CreateDirectory(ReportDir);
            var sb = new StringBuilder();
            string[] paths = {
                "Assets/Source/房间模型/教室/classroom_001.prefab",
                "Assets/Source/tool/model/背景教室.prefab",
                "Assets/Source/生日教室/生日教室 Variant.prefab",
                "Assets/Source/关卡/43.prefab",
                "Assets/Source/房间模型/junior school_desk.prefab",
                "Assets/Source/tool/model/桌子.prefab",
                "Assets/Source/tool/model/phone anima.prefab",
                "Assets/Source/tool/model/校卡.prefab",
                "Assets/Source/tool/model/书.prefab",
                "Assets/Source/tool/model/书1.prefab",
                "Assets/Source/房间模型/教室走廊/model/fjmx_zl01L.prefab",
            };
            foreach (string p in paths)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (!src) { sb.AppendLine("MISSING " + p); continue; }
                var o = UnityEngine.Object.Instantiate(src);
                var rs = o.GetComponentsInChildren<Renderer>();
                Bounds b = new Bounds(); bool first = true;
                foreach (var r in rs) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                sb.AppendLine(p + " bounds=" + b + " renderers=" + rs.Length);
                foreach (var t in o.GetComponentsInChildren<Transform>().Take(28)) sb.AppendLine("  " + t.name + " pos=" + t.position + " scale=" + t.lossyScale);
                UnityEngine.Object.DestroyImmediate(o);
            }
            File.WriteAllText(Path.Combine(ReportDir,"asset-inspection.txt"), sb.ToString());
            Debug.Log("[HomecomingVR] INSPECTION COMPLETE " + ReportDir);
        }
    }
}
