using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Unity.XR.CoreUtils;

namespace HomecomingVR.Editor
{
    /// <summary>Read-only saved-scene validation and an isolated, repeatable Play Mode smoke test.</summary>
    [InitializeOnLoad]
    public static class HomecomingValidation
    {
        public const string ScenePath = "Assets/Scenes/归家VR/01_空教室.unity";
        public static readonly string[] ScenePaths = {
            ScenePath, "Assets/Scenes/归家VR/02_回家走廊.unity", "Assets/Scenes/归家VR/03_母亲来电.unity"
        };
        const string RigGuid = "f6336ac4ac8b4d34bc5072418cdc62a0";
        const string SmokeKey = "HomecomingVR.Validation.Smoke";
        const string SmokeStarted = "HomecomingVR.Validation.Started";
        const string SmokeStage = "HomecomingVR.Validation.Stage";
        const string SmokePriorScene = "HomecomingVR.Validation.PriorScene";
        const string SmokeSetup = "HomecomingVR.Validation.Setup";
        static SceneSetup[] previousSetup;
        static Report liveReport;
        static int smokeObjectCount;
        static XRBaseInteractor smokeInteractor;
        static int smokeGateSteps;
        static Vector3 smokeGateDirection;
        static double smokeGateStarted;
        static int smokeGateLastFrame = -1;
        static Vector3 smokeGateTarget;
        static float smokeReleasedAt;

        [Serializable]
        public class Report
        {
            public string scene = ScenePath;
            public string utc;
            public bool passed;
            public string hardware = "PICO headset and physical controller tracking not verified by automated checks.";
            public int objects, renderers, missingScripts, activeCameras, activeListeners, observations, teleportAreas, xrInternalObjects;
            public List<string> checks = new List<string>();
            public List<string> failures = new List<string>();
            public List<string> diagnostics = new List<string>();
        }

        [Serializable] public class SuiteReport
        {
            public string utc;
            public bool passed;
            public string hardware = "PICO headset and physical controller tracking not verified by automated checks.";
            public List<Report> scenes = new List<Report>();
        }
        [Serializable] public class SceneSetupRecord { public SceneSetup[] scenes; }
        [Serializable] public class PaperAudit
        {
            public string utc;
            public List<PaperSurface> pages = new List<PaperSurface>();
        }
        [Serializable] public class PaperSurface
        {
            public string name, hierarchy, font, shader;
            public float fontSize, faceAlpha, frontDotUp, meshMinHeightAbovePage;
            public int characters, visibleCharacters, vertices, triangles, fontCharacters, atlasWidth, atlasHeight;
            public Vector3 worldPosition, lossyScale, localEuler, frontNormal, worldMeshSize, worldMeshCenter, pageTop;
        }

        static HomecomingValidation()
        {
            EditorApplication.update += SmokeUpdate;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            Application.logMessageReceived += CaptureSmokeException;
        }

        [MenuItem("归家 VR/验证保存的场景")]
        public static void Validate()
        {
            var suite = new SuiteReport { utc = DateTime.UtcNow.ToString("O") };
            for (int index = 0; index < ScenePaths.Length; index++) suite.scenes.Add(ValidateOne(ScenePaths[index], index));
            suite.passed = suite.scenes.All(s => s.passed);
            string[] runtimeSources = Directory.Exists("Assets/HomecomingVR/Scripts") ? Directory.GetFiles("Assets/HomecomingVR/Scripts", "*.cs", SearchOption.AllDirectories) : Array.Empty<string>();
            foreach (string source in runtimeSources)
            {
                string text = File.ReadAllText(source);
                if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\bnew\s+GameObject\b|\bInstantiate\s*\(|\bAddComponent\s*[<(]"))
                {
                    suite.passed = false;
                    suite.scenes[0].failures.Add("Runtime content creation forbidden; found object/component construction in " + source);
                    suite.scenes[0].passed = false;
                }
            }
            Directory.CreateDirectory("HomecomingReports");
            File.WriteAllText("HomecomingReports/validation.json", JsonUtility.ToJson(suite, true));
            if (!suite.passed) throw new InvalidOperationException("Homecoming scene validation failed: " + string.Join("; ", suite.scenes.SelectMany(s => s.failures.Select(f => s.scene + ": " + f))));
            Debug.Log("[HomecomingVR] All three saved scenes PASSED: HomecomingReports/validation.json");
        }

        static Report ValidateOne(string path, int index)
        {
            Report report = new Report { scene = path };
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (!File.Exists(path)) throw new FileNotFoundException("Homecoming scene was not generated", path);
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var objects = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                var behaviours = objects.SelectMany(g => g.GetComponents<MonoBehaviour>()).Where(b => b != null).ToArray();
                report.objects = objects.Length;
                report.renderers = objects.Sum(g => g.GetComponents<Renderer>().Length);
                report.missingScripts = objects.Sum(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount);
                Check(report, report.missingScripts == 0, "No missing MonoBehaviour scripts");

                var rigs = objects.SelectMany(g => g.GetComponents<XROrigin>()).Where(v => v.gameObject.activeInHierarchy).ToArray();
                Check(report, rigs.Length == 1, "Exactly one active XR Origin");
                if (rigs.Length == 1)
                {
                    string prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(rigs[0].gameObject);
                    Check(report, AssetDatabase.AssetPathToGUID(prefab) == RigGuid, "XR Origin remains connected to requested Starter Assets prefab");
                    Check(report, rigs[0].Camera != null, "XR Origin references a camera");
                }

                report.activeCameras = objects.SelectMany(g => g.GetComponents<Camera>()).Count(c => c.isActiveAndEnabled);
                report.activeListeners = objects.SelectMany(g => g.GetComponents<AudioListener>()).Count(a => a.isActiveAndEnabled);
                Check(report, report.activeCameras == 1, "Exactly one active Camera");
                Check(report, report.activeListeners == 1, "Exactly one active AudioListener");
                Check(report, !behaviours.Any(b => b.GetType().Name == "PlayerMovement" || b.GetType().Name.StartsWith("GuiJia", StringComparison.Ordinal)), "No legacy desktop GuiJia or PlayerMovement components");

                var grabs = objects.SelectMany(g => g.GetComponents<XRGrabInteractable>()).ToArray();
                var narrative = behaviours.FirstOrDefault(b => b.GetType().Name == "HomecomingDirector");
                string[] requiredGrabNames = index == 0 ? new[] { "card" } : index == 2 ? new[] { "card", "handset" } : Array.Empty<string>();
                foreach (string token in requiredGrabNames)
                {
                    var field = narrative != null ? narrative.GetType().GetField(token) : null;
                    XRGrabInteractable grab = field != null ? field.GetValue(narrative) as XRGrabInteractable : null;
                    Check(report, grab != null, token + " has XRGrabInteractable");
                    if (grab != null)
                    {
                        Check(report, grab.GetComponent<Rigidbody>() != null, token + " has Rigidbody");
                        Check(report, grab.GetComponentsInChildren<Collider>(true).Any(c => c.enabled && !c.isTrigger), token + " has enabled non-trigger grab collider");
                    }
                }

                report.teleportAreas = objects.SelectMany(g => g.GetComponents<TeleportationArea>()).Count(t => t.isActiveAndEnabled);
                Check(report, report.teleportAreas >= 1, "Authored floor teleportation area exists");
                foreach (var area in objects.SelectMany(g => g.GetComponents<TeleportationArea>()).Where(t => t.isActiveAndEnabled))
                    Check(report, area.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), "Teleportation surface has collider: " + area.name);
                var wallWords = objects.SelectMany(g => g.GetComponents<TMP_Text>()).Where(t => t.text != null && t.text.Contains("回家")).ToArray();
                if (index > 0) Check(report, wallWords.Length >= 6, "Layered 回家 wall writing exists");

                foreach (Renderer renderer in objects.SelectMany(g => g.GetComponents<Renderer>()))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null || material.shader == null || material.shader.name == "Hidden/InternalErrorShader")
                            report.failures.Add("Missing/error material on " + Hierarchy(renderer.transform));
                    }
                }
                Check(report, !report.failures.Any(f => f.StartsWith("Missing/error material")), "No missing or magenta-error shader materials");

                ValidateDirector(report, behaviours, index);
                if (index == 0) ValidatePaperPrint(report, objects);
                if (report.renderers < 25) report.failures.Add("Scene has unexpectedly few renderers: " + report.renderers);
            }
            catch (Exception e) { report.failures.Add(e.ToString()); }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                Write(report, "validation-" + (index + 1) + ".json");
            }
            return report;
        }

        static void ValidateDirector(Report report, MonoBehaviour[] behaviours, int index)
        {
            var directors = behaviours.Where(b => b.GetType().Name == "HomecomingDirector").ToArray();
            Check(report, directors.Length == 1, "Exactly one narrative director");
            report.observations = behaviours.Count(b => b.GetType().Name == "HomecomingObservation");
            if (index == 0) Check(report, report.observations == 3, "Exactly three desktop observation subjects");
            if (directors.Length != 1) return;
            var serialized = new SerializedObject(directors[0]);
            var required = new List<string> { "head", "xrOrigin", "font", "subtitle", "fadeGroup", "roomAudio", "bodyAudio", "desktopHold" };
            if (index == 0) required.Add("card");
            if (index == 2) required.AddRange(new[] { "card", "handset", "cardReader", "cradle", "phonePoint", "readerIndicator", "phoneLight", "phoneAudio", "dialClip", "hangupClip", "pickupClip", "dialogueScript" });
            foreach (string field in required)
            {
                var property = serialized.FindProperty(field);
                Check(report, property != null && property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null, "Director reference: " + field);
            }
            var fade = serialized.FindProperty("fadeGroup");
            if (fade != null && fade.objectReferenceValue is CanvasGroup group)
            {
                var canvas = group.GetComponent<Canvas>();
                Check(report, canvas != null && canvas.renderMode == RenderMode.WorldSpace, "Authored fade is world-space for binocular VR");
            }
        }

        static string Hierarchy(Transform t)
        {
            string result = t.name;
            while (t.parent != null) { t = t.parent; result = t.name + "/" + result; }
            return result;
        }

        static void ValidatePaperPrint(Report report, GameObject[] objects)
        {
            foreach (string name in new[] { "试卷印刷", "红笔批注", "错题本封面" })
            {
                var text = objects.SelectMany(g => g.GetComponents<TextMeshPro>()).FirstOrDefault(t => t.name == name);
                Check(report, text != null, "Authored paper text exists: " + name);
                if (text == null) continue;
                text.ForceMeshUpdate(true, true);
                var page = text.transform.parent;
                var box = page != null ? page.GetComponent<BoxCollider>() : null;
                Check(report, box != null, "Paper text parent has physical page surface: " + name);
                if (box == null) continue;
                Vector3 top = page.TransformPoint(box.center + Vector3.up * box.size.y * .5f);
                float height = Vector3.Dot(text.transform.position - top, page.up);
                Vector3 local = page.InverseTransformPoint(text.transform.position);
                Check(report, height > .0001f && height < .02f && Mathf.Abs(local.x) < box.size.x * .6f && Mathf.Abs(local.z) < box.size.z * .6f,
                    "Paper text lies above its actual page: " + name + " (height=" + height.ToString("F4") + ")");
                Check(report, Vector3.Dot(text.transform.TransformDirection(Vector3.back), page.up) > .9f, "Paper glyph face points upward: " + name);
                Check(report, text.textInfo.characterInfo.Take(text.textInfo.characterCount).Any(c => c.isVisible), "Paper font produces visible glyph geometry: " + name);
            }
        }

        static void Check(Report report, bool condition, string message)
        {
            if (condition) report.checks.Add(message);
            else report.failures.Add(message);
        }

        static void Write(Report report, string name)
        {
            report.passed = report.failures.Count == 0;
            report.utc = DateTime.UtcNow.ToString("O");
            Directory.CreateDirectory("HomecomingReports");
            File.WriteAllText(Path.Combine("HomecomingReports", name), JsonUtility.ToJson(report, true));
            if (!report.passed) Debug.LogError("[HomecomingVR] " + name + " FAILED: " + string.Join("; ", report.failures));
        }

        [MenuItem("归家 VR/检查桌面印刷表面")]
        public static void AuditPaperSurface()
        {
            EditorSceneManager.OpenScene(ScenePaths[0]);
            var audit = new PaperAudit { utc = DateTime.UtcNow.ToString("O") };
            var texts = UnityEngine.Object.FindObjectsOfType<TextMeshPro>(true).Where(t => t.name == "试卷印刷" || t.name == "红笔批注" || t.name == "错题本封面").ToArray();
            foreach (var text in texts)
            {
                text.ForceMeshUpdate(true, true);
                var page = text.transform.parent;
                var box = page.GetComponent<BoxCollider>();
                Vector3 pageTop = box != null ? page.TransformPoint(box.center + Vector3.up * box.size.y * .5f) : page.position;
                Bounds bounds = new Bounds(text.transform.position, Vector3.zero);
                bool first = true;
                int vertices = 0, triangles = 0;
                float min = float.PositiveInfinity;
                for (int m = 0; m < text.textInfo.meshInfo.Length; m++)
                {
                    var info = text.textInfo.meshInfo[m];
                    vertices += info.vertexCount;
                    if (info.mesh != null) triangles += info.mesh.triangles.Length / 3;
                    for (int i = 0; i < info.vertexCount; i++)
                    {
                        Vector3 point = text.transform.TransformPoint(info.vertices[i]);
                        if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                        min = Mathf.Min(min, Vector3.Dot(point - pageTop, page.up));
                    }
                }
                var material = text.fontSharedMaterial;
                Vector3 front = text.transform.TransformDirection(Vector3.back);
                audit.pages.Add(new PaperSurface {
                    name = text.name, hierarchy = Hierarchy(text.transform),
                    font = text.font != null ? text.font.name : "NULL", shader = material != null && material.shader != null ? material.shader.name : "NULL",
                    fontSize = text.fontSize, faceAlpha = material != null && material.HasProperty("_FaceColor") ? material.GetColor("_FaceColor").a : -1,
                    characters = text.textInfo.characterCount, visibleCharacters = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Count(c => c.isVisible),
                    vertices = vertices, triangles = triangles, fontCharacters = text.font != null ? text.font.characterTable.Count : 0,
                    atlasWidth = text.font != null && text.font.atlasTexture != null ? text.font.atlasTexture.width : 0,
                    atlasHeight = text.font != null && text.font.atlasTexture != null ? text.font.atlasTexture.height : 0,
                    worldPosition = text.transform.position, lossyScale = text.transform.lossyScale, localEuler = text.transform.localEulerAngles,
                    frontNormal = front, frontDotUp = Vector3.Dot(front, page.up), worldMeshSize = bounds.size, worldMeshCenter = bounds.center, pageTop = pageTop,
                    meshMinHeightAbovePage = min
                });
            }
            Directory.CreateDirectory("HomecomingReports");
            File.WriteAllText("HomecomingReports/paper-surface-audit.json", JsonUtility.ToJson(audit, true));
            RenderPaperAudit("paper-top-authored.png", texts);
            // Editor-only alternate orientation, never saved, to distinguish winding from glyph or font issues.
            foreach (var text in texts) { text.transform.localRotation = Quaternion.Euler(-90, 0, 0); text.ForceMeshUpdate(true, true); }
            RenderPaperAudit("paper-top-flipped.png", texts);
            EditorSceneManager.OpenScene(ScenePaths[0]);
            Debug.Log("[HomecomingVR] Paper surface audit COMPLETE: HomecomingReports/paper-surface-audit.json");
        }

        static void RenderPaperAudit(string file, TextMeshPro[] texts)
        {
            var go = new GameObject("EDITOR ONLY paper audit camera");
            var camera = go.AddComponent<Camera>(); camera.enabled = false;
            camera.orthographic = true; camera.orthographicSize = .47f; camera.aspect = 4f / 3f;
            camera.nearClipPlane = .03f; camera.farClipPlane = 4f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.gray;
            camera.transform.position = new Vector3(-.9f, 2.15f, 2.77f);
            camera.transform.rotation = Quaternion.Euler(90, 0, 0);
            var target = new RenderTexture(1600, 1200, 24); var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                var image = new Texture2D(1600, 1200, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1600, 1200), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine("HomecomingReports", file), image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
            }
            finally { RenderTexture.active = previous; camera.targetTexture = null; target.Release(); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(go); }
        }

        // The asynchronous smoke driver survives the normal Play Mode domain reload using SessionState.
        [MenuItem("归家 VR/运行后台流程冒烟验证")]
        public static void BeginPlaySmoke()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run smoke from Edit Mode.");
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Run the smoke in the isolated validation project, or save current editing scenes first.");
            Validate();
            previousSetup = EditorSceneManager.GetSceneManagerSetup();
            SessionState.SetString(SmokeSetup, JsonUtility.ToJson(new SceneSetupRecord { scenes = previousSetup }));
            SessionState.SetString(SmokePriorScene, SceneManager.GetActiveScene().path);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            liveReport = null; smokeInteractor = null; smokeGateSteps = 0; smokeGateStarted = 0; smokeGateLastFrame = -1;
            SessionState.SetInt(SmokeStage, 0);
            SessionState.SetFloat(SmokeStarted, (float)EditorApplication.timeSinceStartup);
            SessionState.SetBool(SmokeKey, true);
            EditorApplication.isPlaying = true;
        }

        static void SmokeUpdate()
        {
            if (!SessionState.GetBool(SmokeKey, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(SmokeStarted, 0) > 100)
            {
                FailSmoke("Play smoke timed out after 100 seconds.");
                return;
            }
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isPaused) return;
            try { RunSmokeStep(); }
            catch (Exception e) { FailSmoke(e.ToString()); }
        }

        static void RunSmokeStep()
        {
            var director = UnityEngine.Object.FindObjectOfType<HomecomingDirector>();
            if (director == null || director.Elapsed < .15f) return;
            string path = SceneManager.GetActiveScene().path;
            int stage = SessionState.GetInt(SmokeStage, 0);
            if (stage == 0)
            {
                if (path != ScenePaths[0]) return;
                if (liveReport == null) liveReport = new Report();
                liveReport.scene = "Play Mode: 01 → 02 → 03";
                director.desktopPreview = false;
                director.quietIntroSeconds = 30f;
                director.Observe(HomecomingObservation.Kind.Exam);
                SmokeCheck(director.ObservedCount == 0, "Quiet introduction suppresses early narrative reveals");
                director.quietIntroSeconds = 0f;
                director.Observe(HomecomingObservation.Kind.Exam);
                director.Observe(HomecomingObservation.Kind.Notebook);
                director.Observe(HomecomingObservation.Kind.Medicine);
                SmokeCheck(director.ObservedCount == 3, "All three observations progress after quiet introduction");
                director.LiftHandset();
                SmokeCheck(!director.PhoneConnected, "Phone cannot connect before card authorization");
                director.SwipeCard();
                SmokeCheck(!director.CardAuthorized, "Swipe without discovering the campus card is rejected");
                smokeInteractor = SelectAuthored(director, director.card);
                SmokeCheck(director.card.isSelected && director.CardTaken && !director.CardAuthorized, "Authored XRI selection fires card-grab callback without authorizing phone");
                smokeInteractor.EndManualInteraction(); smokeInteractor = null;
                smokeGateSteps = 0; smokeGateStarted = 0;
                SessionState.SetInt(SmokeStage, 1);
            }
            else if (stage == 1)
            {
                if (path == ScenePaths[0]) { DriveAuthoredGate(director); return; }
                if (path != ScenePaths[1]) return;
                SmokeCheck(director.CardTaken && !director.CardAuthorized, "CharacterController entered classroom gate and scene02 preserved card state");
                smokeGateSteps = 0; smokeGateStarted = 0;
                SessionState.SetInt(SmokeStage, 2);
            }
            else if (stage == 2)
            {
                if (path == ScenePaths[1]) { DriveAuthoredGate(director); return; }
                if (path != ScenePaths[2]) return;
                SmokeCheck(director.CardTaken && !director.CardAuthorized, "CharacterController entered corridor gate and scene03 preserved progression");
                SessionState.SetInt(SmokeStage, 3);
            }
            else if (stage == 3)
            {
                if (path != ScenePaths[2] || Time.timeSinceLevelLoad < 1f) return;
                director.desktopPreview = false;
                director.dialoguePace = .01f;
                director.contemplationSeconds = 1f;
                smokeInteractor = SelectAuthored(director, director.handset);
                SmokeCheck(director.handset.isSelected && !director.PhoneConnected, "Authored receiver grab callback denies connection before card swipe");
                smokeInteractor.EndManualInteraction(); smokeInteractor = null;
                smokeInteractor = SelectAuthored(director, director.card);
                SmokeCheck(director.card.isSelected && !director.CardAuthorized, "Holding campus card away from reader does not authorize phone");
                director.card.transform.position = director.cardReader.position;
                var cardBody = director.card.GetComponent<Rigidbody>();
                if (cardBody != null) cardBody.position = director.cardReader.position;
                Physics.SyncTransforms();
                // Tick the same spatial/held-state Update path deterministically; no hardware input or direct SwipeCard call is fabricated.
                typeof(HomecomingDirector).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(director, null);
                SmokeCheck(director.CardAuthorized, "Held card within authored reader radius triggers spatial swipe path");
                smokeInteractor.EndManualInteraction(); smokeInteractor = null;
                smokeInteractor = SelectAuthored(director, director.handset);
                SmokeCheck(director.handset.isSelected && director.PhoneConnected, "Authorized XRI receiver selection starts actual conversation callback");
                smokeObjectCount = NarrativeObjects(director).Length;
                SessionState.SetInt(SmokeStage, 4);
            }
            else if (stage == 4)
            {
                if (!director.CallComplete) return;
                SmokeCheck(!director.PhoneConnected, "Recorded conversation completes and disconnects");
                director.handset.transform.SetPositionAndRotation(director.cradle.position, director.cradle.rotation);
                smokeInteractor.EndManualInteraction(); smokeInteractor = null;
                smokeReleasedAt = Time.time;
                SessionState.SetInt(SmokeStage, 5);
            }
            else if (stage == 5)
            {
                if (Time.time - smokeReleasedAt < .7f) return;
                SmokeCheck(director.handset != null && director.cradle != null && Vector3.Distance(director.handset.transform.position, director.cradle.position) < .02f,
                    "Actual XRI select-exit callback returns handset to authored cradle");
                SessionState.SetInt(SmokeStage, 6);
            }
            else if (stage == 6)
            {
                if (!director.Ended) return;
                SmokeCheck(director.fadeGroup != null && director.fadeGroup.alpha > .99f, "Afterglow completes a binocular fade to black");
                SmokeCheck(NarrativeObjects(director).Length == smokeObjectCount, "Narrative content/UI count remains stable, excluding XRI attachment helpers");
                liveReport.objects = smokeObjectCount;
                liveReport.xrInternalObjects = SceneObjects(director.gameObject.scene).Length - smokeObjectCount;
                FinishSmoke();
            }
        }

        static GameObject[] SceneObjects(Scene scene) => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();

        static GameObject[] NarrativeObjects(HomecomingDirector director)
        {
            Transform ui = director.subtitle != null ? director.subtitle.transform.parent : null;
            return SceneObjects(director.gameObject.scene).Where(g =>
                !g.name.EndsWith("Dynamic Attach", StringComparison.Ordinal) && !g.name.EndsWith("Visual Attach", StringComparison.Ordinal) &&
                (!g.transform.IsChildOf(director.xrOrigin) || (ui != null && g.transform.IsChildOf(ui)))).ToArray();
        }

        static XRBaseInteractor SelectAuthored(HomecomingDirector director, XRGrabInteractable item)
        {
            if (item == null) throw new InvalidOperationException("Missing authored grab target.");
            foreach (var behaviour in director.xrOrigin.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null && behaviour.GetType().Name == "XRInputModalityManager") behaviour.enabled = false;
            var manager = UnityEngine.Object.FindObjectOfType<XRInteractionManager>();
            var interactor = director.xrOrigin.GetComponentsInChildren<XRBaseInteractor>(true)
                .OrderBy(i => i.GetType().Name.Contains("NearFar") ? 0 : i is XRRayInteractor ? 1 : 2).FirstOrDefault();
            if (interactor == null || manager == null) throw new InvalidOperationException("Authored XR interactor/manager not found.");
            for (Transform t = interactor.transform; t != null && t != director.xrOrigin; t = t.parent) t.gameObject.SetActive(true);
            interactor.enabled = true;
            interactor.interactionManager = manager;
            interactor.interactionLayers = item.interactionLayers;
            interactor.StartManualInteraction((IXRSelectInteractable)item);
            if (!item.isSelected) throw new InvalidOperationException("Authored XRI selection was rejected: " + item.name);
            return interactor;
        }

        static void DriveAuthoredGate(HomecomingDirector director)
        {
            if (Time.timeSinceLevelLoad < 1.6f) return;
            // EditorApplication.update may run several times between game frames. Movement is paced by Play frames,
            // and stops inside the volume so physics and room-scale/teleport overlap checks can both observe entry.
            if (Time.frameCount == smokeGateLastFrame) return;
            smokeGateLastFrame = Time.frameCount;
            director.desktopPreview = false;
            var gate = UnityEngine.Object.FindObjectsOfType<HomecomingTransitionZone>().FirstOrDefault(z => z.gameObject.scene == director.gameObject.scene);
            var controller = director.xrOrigin.GetComponent<CharacterController>();
            if (gate == null || controller == null || !controller.enabled) throw new InvalidOperationException("Authored gate or active character controller missing.");
            if (smokeGateSteps == 0)
            {
                var collider = gate.GetComponent<Collider>();
                smokeGateDirection = collider.bounds.size.x < collider.bounds.size.z ? Vector3.right : Vector3.forward;
                float half = collider.bounds.size.x < collider.bounds.size.z ? collider.bounds.extents.x : collider.bounds.extents.z;
                Vector3 start = collider.bounds.center - smokeGateDirection * (half + .55f); start.y = .03f;
                controller.enabled = false; director.xrOrigin.position = start; controller.enabled = true; Physics.SyncTransforms();
                smokeGateTarget = collider.bounds.center; smokeGateTarget.y = .03f;
                smokeGateStarted = EditorApplication.timeSinceStartup;
                liveReport.diagnostics.Add("Gate start " + gate.name + " gameTime=" + Time.timeSinceLevelLoad.ToString("F3") + " frame=" + Time.frameCount +
                    " player=" + director.xrOrigin.position.ToString("F3") + " trigger=" + collider.bounds + " controller=" + controller.bounds);
            }
            float remaining = Vector3.Dot(smokeGateTarget - director.xrOrigin.position, smokeGateDirection);
            float step = Mathf.Min(Mathf.Max(.006f, 1.2f * Time.deltaTime), Mathf.Max(0f, remaining));
            var flags = controller.Move(smokeGateDirection * step + Vector3.down * .002f);
            Physics.SyncTransforms();
            smokeGateSteps++;
            if (smokeGateSteps % 20 == 0)
            {
                var trigger = gate.GetComponent<Collider>();
                liveReport.diagnostics.Add("Gate motion " + gate.name + " gameTime=" + Time.timeSinceLevelLoad.ToString("F3") + " frame=" + Time.frameCount +
                    " player=" + director.xrOrigin.position.ToString("F3") + " head=" + director.head.transform.position.ToString("F3") +
                    " overlap=" + trigger.bounds.Intersects(controller.bounds) + " collision=" + flags + " remaining=" + remaining.ToString("F3"));
            }
            if (EditorApplication.timeSinceStartup - smokeGateStarted > 8)
                throw new InvalidOperationException("Authored gate did not transition after paced CharacterController movement/hold: " + gate.name +
                    "; player=" + director.xrOrigin.position.ToString("F3") + "; remaining=" + remaining.ToString("F3") +
                    "; overlap=" + gate.GetComponent<Collider>().bounds.Intersects(controller.bounds));
        }

        static void SmokeCheck(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            liveReport.checks.Add(message);
        }

        static void CaptureSmokeException(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(SmokeKey, false) || type != LogType.Exception) return;
            if (liveReport == null) liveReport = new Report();
            liveReport.failures.Add(condition + "\n" + stackTrace);
        }

        static void FailSmoke(string reason)
        {
            if (liveReport == null) liveReport = new Report();
            liveReport.failures.Add(reason);
            FinishSmoke();
        }

        static void FinishSmoke()
        {
            if (liveReport == null) liveReport = new Report();
            Write(liveReport, "play-smoke.json");
            SessionState.SetBool(SmokeKey, false);
            SessionState.SetInt(SmokeStage, liveReport.passed ? 100 : -1);
            EditorApplication.isPlaying = false;
        }

        static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            int result = SessionState.GetInt(SmokeStage, 0);
            if (result != 100 && result != -1) return;
            SessionState.SetInt(SmokeStage, 0);
            if (Application.isBatchMode) { EditorApplication.Exit(result == 100 ? 0 : 1); return; }
            if (previousSetup == null)
            {
                string stored = SessionState.GetString(SmokeSetup, "");
                if (!string.IsNullOrEmpty(stored)) previousSetup = JsonUtility.FromJson<SceneSetupRecord>(stored).scenes;
            }
            if (previousSetup != null) EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
            else
            {
                string prior = SessionState.GetString(SmokePriorScene, "");
                if (!string.IsNullOrEmpty(prior) && File.Exists(prior)) EditorSceneManager.OpenScene(prior);
            }
        }
    }
}
