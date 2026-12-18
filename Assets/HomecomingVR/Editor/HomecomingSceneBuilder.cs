using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.SceneManagement;

namespace HomecomingVR.Editor
{
    public static class HomecomingSceneBuilder
    {
        const string Root = "Assets/HomecomingVR";
        const string Rig = "Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        public static readonly string[] ScenePaths = {
            "Assets/Scenes/归家VR/01_空教室.unity",
            "Assets/Scenes/归家VR/02_回家走廊.unity",
            "Assets/Scenes/归家VR/03_母亲来电.unity" };
        static TMP_FontAsset font;
        static Material plaster, teal, floor, ceiling, wood, steel, paper, red, blue, glass, dark, brass, emission, ink;
        static Transform env;
        static HomecomingDirector director;

        [MenuItem("归家VR/重新制作三个独立场景")]
        public static void Build()
        {
            HomecomingBackground.PreserveOpenScenes();
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Textures");
            Directory.CreateDirectory("Assets/Scenes/归家VR");
            Directory.CreateDirectory(HomecomingBackground.ReportDir);
            AssetDatabase.Refresh();
            PrepareMaterials();
            PrepareFont();
            for (int chapter = 0; chapter < 3; chapter++) BuildChapter(chapter);
            font.atlasPopulationMode=AtlasPopulationMode.Static;EditorUtility.SetDirty(font);
            var old = EditorBuildSettings.scenes.Where(s => !ScenePaths.Contains(s.path));
            EditorBuildSettings.scenes = ScenePaths.Select(s => new EditorBuildSettingsScene(s,true)).Concat(old).ToArray();
            ConfigureXR();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePaths[0]);
            File.WriteAllText(Path.Combine(HomecomingBackground.ReportDir,"build.txt"),"Built " + DateTime.Now.ToString("s") + "\n" + string.Join("\n",ScenePaths) + "\nAll geometry, interactions, audio sources, subtitle and fade UI are serialized in each scene.");
            Debug.Log("[HomecomingVR] BUILD COMPLETE — 3 authored scenes");
        }

        static void BuildChapter(int chapter)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            env = new GameObject("01｜校园空间 · 已内置").transform;
            director = new GameObject("00｜归家叙事总控").AddComponent<HomecomingDirector>();
            director.font = font;
            director.observations = Array.Empty<HomecomingObservation>();
            director.wallTexts = Array.Empty<TextMeshPro>();
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Rig));
            rig.name = "XR Origin (XR Rig)";
            rig.transform.position = chapter == 0 ? new Vector3(-.9f, .02f, 1.9f) : new Vector3(0,.02f,chapter == 1 ? 1f : 10.5f);
            director.xrOrigin = rig.transform;
            director.head = rig.GetComponentInChildren<Camera>(true);
            director.head.nearClipPlane = .06f;
            director.head.farClipPlane = 90;
            director.head.clearFlags = CameraClearFlags.SolidColor;
            director.head.backgroundColor = new Color(.095f,.14f,.18f);
            foreach (var move in rig.GetComponentsInChildren<ContinuousMoveProvider>(true)) { move.moveSpeed = .75f; move.enableFly = false; }
            foreach (var turn in rig.GetComponentsInChildren<ContinuousTurnProvider>(true)) turn.enabled = false;
            foreach (var snap in rig.GetComponentsInChildren<SnapTurnProvider>(true)) snap.turnAmount = 30;
            foreach (var b in rig.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && (b.GetType().Name.Contains("ClimbProvider") || b.GetType().Name.Contains("GrabMoveProvider"))) b.enabled = false;
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
            new GameObject("EventSystem",typeof(EventSystem),typeof(XRUIInputModule));
            PrebuildUI(rig.transform, chapter);
            AudioAndState(chapter);
            Lighting(chapter);
            if (chapter == 0) Classroom(); else Corridor(chapter);
            if (chapter == 0)
            {
                SetField(director,"entryStage",HomecomingDirector.ExperienceStage.Classroom);
                SetField(director,"nextSceneName",Path.GetFileNameWithoutExtension(ScenePaths[1]));
                Gate(new Vector3(4.25f,1.1f,7.6f),new Vector3(.6f,2.2f,1.6f),ScenePaths[1]);
            }
            else if (chapter == 1)
            {
                SetField(director,"entryStage",HomecomingDirector.ExperienceStage.Corridor);
                SetField(director,"nextSceneName",Path.GetFileNameWithoutExtension(ScenePaths[2]));
                Gate(new Vector3(0,1.1f,11.8f),new Vector3(2.9f,2.2f,.9f),ScenePaths[2]);
            }
            else SetField(director,"entryStage",HomecomingDirector.ExperienceStage.Corridor);
            foreach(var label in UnityEngine.Object.FindObjectsOfType<TextMeshPro>(true)) {font.TryAddCharacters(label.text);label.ForceMeshUpdate(true,true);}
            EditorSceneManager.SaveScene(scene, ScenePaths[chapter]);
        }

        static void Classroom()
        {
            Floor("教室地砖 · 可传送",new Vector3(0,-.09f,5.3f),new Vector3(9,.18f,10.8f));
            Box("顶棚",new Vector3(0,3.48f,5.3f),new Vector3(9,.14f,10.8f),ceiling);
            Wall("前墙",new Vector3(0,1.7f,10.72f),new Vector3(9,3.4f,.16f));
            Wall("后墙",new Vector3(0,1.7f,-.12f),new Vector3(9,3.4f,.16f));
            // Door aperture is authored, with a clear 1.5m route from the student's desk.
            Wall("门边墙A",new Vector3(4.48f,1.7f,3.2f),new Vector3(.16f,3.4f,6.6f));
            Wall("门边墙B",new Vector3(4.48f,1.7f,9.8f),new Vector3(.16f,3.4f,1.8f));
            Box("门楣",new Vector3(4.48f,2.95f,7.6f),new Vector3(.16f,.9f,2.4f),plaster);
            Box("门框上沿",new Vector3(4.39f,2.42f,7.6f),new Vector3(.16f,.08f,1.8f),wood);
            for(int k=0;k<2;k++) Box("门框",new Vector3(4.39f,1.2f,6.7f+k*1.8f),new Vector3(.16f,2.4f,.07f),wood);
            // A short corridor beyond the door makes the scene boundary feel like school architecture.
            Floor("门外过渡地面",new Vector3(5.7f,-.09f,7.6f),new Vector3(2.4f,.18f,2.4f));
            Wall("门外走廊远墙",new Vector3(6.85f,1.7f,7.6f),new Vector3(.16f,3.4f,2.6f));
            Text("走廊方向标", "公用电话  →",new Vector3(6.74f,1.8f,7.6f),Quaternion.Euler(0,90,0),.13f,new Vector2(1.7f,.3f),ink);
            WindowWall();
            Box("黑板木边框",new Vector3(0,2.0f,10.57f),new Vector3(5.7f,1.45f,.1f),wood);
            Box("墨绿黑板",new Vector3(0,2.0f,10.5f),new Vector3(5.5f,1.27f,.035f),teal);
            Text("黑板上的日期", "星期五     值日生：林  澈",new Vector3(-1.9f,2.39f,10.47f),Quaternion.identity,.12f,new Vector2(2.5f,.3f),null,new Color(.7f,.77f,.68f));
            Text("未擦净的板书", "已知函数 f(x) = x² − 2ax + 1\n求函数的单调区间……\n\n作业：订正试卷 / 周一交",new Vector3(-.3f,1.98f,10.46f),Quaternion.identity,.17f,new Vector2(4.5f,1f),null,new Color(.65f,.71f,.62f));
            Box("粉笔槽",new Vector3(0,1.32f,10.41f),new Vector3(5.7f,.05f,.18f),wood);
            Text("前墙旧标语", "勤学 · 慎思 · 笃行",new Vector3(0,3.02f,10.57f),Quaternion.identity,.25f,new Vector2(5.6f,.5f),null,new Color(.41f,.16f,.13f));
            Desk(new Vector3(0,0,9.35f),1.6f,.7f,"讲台");
            for(int row=0;row<4;row++) for(int col=0;col<4;col++)
            {
                float x=-2.75f+col*1.85f,z=2.85f+row*1.65f;
                Desk(new Vector3(x,0,z),1.28f,.60f,"空课桌_"+row+"_"+col);
                if (!(row==0 && col==1))
                {
                    Chair(new Vector3(x,0,z-.66f));
                    if ((row+col)%2==0) Book(new Vector3(x+.17f,.783f,z),new Vector3(.21f,.024f,.28f),"合起的课本",col%2==0?blue:teal);
                }
            }
            Text("后墙教室牌", "高三（2）班",new Vector3(2.8f,2.6f,.0f),Quaternion.Euler(0,180,0),.19f,new Vector2(2,.4f),ink);
            // A quiet clock with fixed hands: the school day has stopped here.
            Clock(new Vector3(3.1f,2.75f,10.49f));
            foreach(float x in new[]{-2.4f,2.4f}) foreach(float z in new[]{2.5f,6.9f}) Fixture(new Vector3(x,3.30f,z));
            StudentDesk();
            director.corridorEntry=Marker("教室出口",new Vector3(4.3f,0,7.6f));
        }

        static void StudentDesk()
        {
            Transform props=new GameObject("02｜学生桌面 · 实体交互").transform;
            // Pages are actual serialized meshes/text, and can be lifted and inspected on both sides.
            GameObject exam=Book(new Vector3(-1.12f,.785f,2.72f),new Vector3(.32f,.004f,.43f),"试卷 · 可抓取翻看",paper,props);
            var eg=Grab(exam,.03f); eg.throwOnDetach=false;
            TextOnPage(exam.transform,"试卷印刷","数学 · 综合练习\n\n班级：高三（2）   姓名：林澈\n\n一、选择题（每题5分）\n1. 已知集合 A……\n2. 函数的定义域为……\n\n二、解答题\n17. 求证：当 x > 0 时……",.016f,new Color(.02f,.025f,.028f));
            var mark=TextOnPage(exam.transform,"红笔批注","<align=right>62</align>\n\n×     ×\n\n这一步为什么又错？\n\n把过程写完整。",.021f,new Color(.40f,.035f,.025f)); mark.rectTransform.anchoredPosition3D+=Vector3.up*.001f;
            var a=exam.AddComponent<HomecomingObservation>();a.kind=HomecomingObservation.Kind.Exam;a.revealText="红笔在同一道题旁边停了很久。";
            GameObject notebook=Book(new Vector3(-.64f,.798f,2.84f),new Vector3(.24f,.025f,.34f),"错题本 · 可抓取翻看",blue,props);
            Grab(notebook,.12f).throwOnDetach=false;
            TextOnPage(notebook.transform,"错题本封面","错 题 本\n\n数学 / 第三册\n\n还没订正完",.019f,new Color(.77f,.80f,.73f));
            var back=TextOnPage(notebook.transform,"翻看后的订正痕迹","第17题 · 订正\n\nf′(x) = 2x − 2a\nx = a ？\n\n第二次：临界点……×\n第三次：符号又写反了\n\n明天再重写一遍。",.014f,new Color(.77f,.80f,.73f));
            back.rectTransform.anchoredPosition3D=new Vector3(0,-.0145f,0);back.rectTransform.localRotation=Quaternion.Euler(270,0,0);
            var b=notebook.AddComponent<HomecomingObservation>(); b.kind=HomecomingObservation.Kind.Notebook;b.revealText="这一页，已经改过三次。";
            for(int i=0;i<6;i++)Book(new Vector3(-1.31f,.79f+i*.035f,3.03f),new Vector3(.27f,.03f,.30f),"堆起的复习资料_"+i,i%2==0?teal:blue,props);
            var bottle=new GameObject("药瓶 · 近看标签");bottle.transform.SetParent(props);bottle.transform.position=new Vector3(-.43f,.785f,3.00f);
            Cylinder("棕色药瓶",new Vector3(0,.055f,0),new Vector3(.052f,.055f,.052f),brass,bottle.transform,true);
            Cylinder("白色瓶盖",new Vector3(0,.116f,0),new Vector3(.057f,.011f,.057f),paper,bottle.transform,true);
            var bc=bottle.AddComponent<BoxCollider>();bc.size=new Vector3(.07f,.14f,.07f);bc.center=new Vector3(0,.07f,0);
            bottle.AddComponent<XRSimpleInteractable>();
            Text("瓶身标签","校 医 室\n饭 后 服 用",bottle.transform.position+new Vector3(0,.07f,-.028f),Quaternion.identity,.009f,new Vector2(.045f,.045f),null,new Color(.25f,.29f,.27f),bottle.transform);
            var c=bottle.AddComponent<HomecomingObservation>();c.kind=HomecomingObservation.Kind.Medicine;c.revealText="药还剩大半瓶。瓶盖已经磨白了。";
            director.observations=new[]{a,b,c};foreach(var o in director.observations)o.director=director;
            director.card=CampusCard(new Vector3(-.83f,.81f,2.53f),props);
            Box("铅笔",new Vector3(-.98f,.795f,2.47f),new Vector3(.16f,.007f,.007f),wood,props).transform.Rotate(0,-8,0);
        }

        static void Corridor(int chapter)
        {
            Floor("走廊地面 · 可传送",new Vector3(0,-.09f,7),new Vector3(3.8f,.18f,14.4f));
            Box("走廊顶棚",new Vector3(0,3.48f,7),new Vector3(4.0f,.14f,14.4f),ceiling);
            Wall("回家字迹的墙",new Vector3(1.93f,1.7f,7),new Vector3(.18f,3.4f,14.4f));
            Wall("走廊尽头",new Vector3(0,1.7f,14.17f),new Vector3(4,3.4f,.18f));
            Wall("教室一侧矮墙",new Vector3(-1.93f,.54f,7),new Vector3(.18f,1.08f,14.4f));
            for(int i=0;i<5;i++)
            {
                float z=1.3f+i*2.8f;
                Box("走廊立柱",new Vector3(-1.93f,2.2f,z),new Vector3(.20f,2.25f,.16f),plaster);
                Box("窗台",new Vector3(-1.91f,1.10f,z+1.35f),new Vector3(.30f,.09f,2.65f),wood);
                Box("窗上梁",new Vector3(-1.93f,3.22f,z+1.35f),new Vector3(.18f,.35f,2.65f),plaster);
                Box("暮色窗外",new Vector3(-2.16f,2.12f,z+1.35f),new Vector3(.03f,2.05f,2.65f),glass);
                Box("窗竖框",new Vector3(-1.92f,2.1f,z+1.35f),new Vector3(.06f,2.05f,.04f),steel);
                Box("窗横框",new Vector3(-1.92f,2.1f,z+1.35f),new Vector3(.06f,.035f,2.65f),steel);
                Box("外楼轮廓",new Vector3(-2.12f,1.55f,z+.8f),new Vector3(.04f,.9f,.8f),dark);
            }
            for(int i=0;i<4;i++)Fixture(new Vector3(0,3.3f,1.2f+i*3.6f));
            Text("教室指示牌","高三年级  /  东侧走廊",new Vector3(.2f,2.75f,.01f),Quaternion.Euler(0,180,0),.15f,new Vector2(2.8f,.4f),ink);
            var words=new List<TextMeshPro>();
            var rng=new System.Random(721);
            for(int i=0;i<54;i++)
            {
                float z=2.6f+(float)rng.NextDouble()*10.9f,y=.95f+(float)rng.NextDouble()*1.65f;
                float h=.10f+(float)rng.NextDouble()*.18f;
                var t=Text("回家字迹_"+i.ToString("00"),i%7==0?"想回家":"回家",new Vector3(1.825f,y,z),Quaternion.Euler(0,90,-7+(float)rng.NextDouble()*14),h,new Vector2(1.2f,.5f),null,new Color(.24f,.26f,.24f,.17f));
                words.Add(t);
            }
            director.wallTexts=words.ToArray();
            director.corridorEntry=Marker("走廊情绪过渡起点",new Vector3(0,0,2.3f));
            director.phonePoint=Marker("电话视线目标",new Vector3(.45f,1.4f,13.45f));
            // Both corridor and phone are real scenes; the distant telephone silhouette is static in chapter 2.
            Phone(chapter==2);
            if(chapter==1)director.card=CarryCard();
            Text("电话区牌","校园公用电话",new Vector3(.15f,2.98f,14.045f),Quaternion.identity,.2f,new Vector2(2.7f,.4f),ink);
            if(chapter==1) Text("远处电话小字","IC  PHONE",new Vector3(.15f,2.43f,14.04f),Quaternion.identity,.10f,new Vector2(2.4f,.3f),ink);
        }

        static void Phone(bool interactive)
        {
            var p=new GameObject(interactive?"03｜校园公用电话 · 刷卡 / 听筒":"远景电话 · 可编辑实体").transform;p.SetParent(env);p.position=new Vector3(.40f,0,13.73f);
            BoxLocal("电话背板",new Vector3(0,1.65f,0),new Vector3(1.18f,1.55f,.10f),teal,p);
            BoxLocal("局部遮棚",new Vector3(0,2.45f,-.18f),new Vector3(1.3f,.08f,.5f),wood,p);
            BoxLocal("电话机机身",new Vector3(.07f,1.49f,-.16f),new Vector3(.58f,.65f,.25f),brass,p);
            BoxLocal("键盘面板",new Vector3(.1f,1.45f,-.295f),new Vector3(.36f,.29f,.025f),steel,p);
            BoxLocal("旧显示屏",new Vector3(.1f,1.84f,-.298f),new Vector3(.34f,.13f,.022f),dark,p);
            Text("电话屏幕","请 刷 卡",p.position+new Vector3(.1f,1.84f,-.315f),Quaternion.identity,.034f,new Vector2(.29f,.1f),null,new Color(.66f,.77f,.56f),p);
            for(int row=0;row<4;row++)for(int col=0;col<3;col++)
            {
                var pos=new Vector3(.005f+col*.095f,1.54f-row*.067f,-.32f);
                BoxLocal("拨号按键",pos,new Vector3(.071f,.046f,.032f),paper,p);
                string number=row==3?(col==0?"*":col==1?"0":"#"):(row*3+col+1).ToString();
                Text("键盘数字_"+number,number,p.position+pos+Vector3.back*.019f,Quaternion.identity,.023f,new Vector2(.06f,.04f),ink,null,p);
            }
            var reader=BoxLocal("校园卡刷卡区",new Vector3(.09f,1.14f,-.32f),new Vector3(.39f,.12f,.08f),dark,p);
            BoxLocal("读卡槽",new Vector3(.09f,1.145f,-.365f),new Vector3(.31f,.014f,.012f),steel,p);
            Text("刷卡提示","校园卡  ·  靠近感应",p.position+new Vector3(.10f,1.02f,-.345f),Quaternion.identity,.032f,new Vector2(.55f,.09f),ink,null,p);
            var indicator=BoxLocal("刷卡指示灯",new Vector3(.32f,1.16f,-.365f),new Vector3(.035f,.026f,.015f),emission,p);
            var cradle=Marker("听筒归位点",p.position+new Vector3(-.38f,1.63f,-.23f));cradle.SetParent(p,true);
            BoxLocal("听筒挂钩",new Vector3(-.38f,1.66f,-.13f),new Vector3(.18f,.29f,.15f),dark,p);
            var handset=new GameObject("听筒 · 实体抓取与挂回");handset.transform.SetParent(p);handset.transform.position=cradle.position;
            BoxLocal("听筒握柄",Vector3.zero,new Vector3(.063f,.30f,.066f),dark,handset.transform);
            BoxLocal("听筒耳端",new Vector3(0,.16f,-.012f),new Vector3(.10f,.085f,.09f),dark,handset.transform);
            BoxLocal("听筒话筒端",new Vector3(0,-.16f,-.012f),new Vector3(.10f,.085f,.09f),dark,handset.transform);
            var hc=handset.AddComponent<BoxCollider>();hc.size=new Vector3(.13f,.43f,.13f);
            // Cord is a prebuilt serialized line, with no runtime geometry generation.
            var cord=new GameObject("电话螺旋线 · 已内置").AddComponent<LineRenderer>();cord.transform.SetParent(p,false);cord.sharedMaterial=dark;cord.useWorldSpace=false;cord.widthMultiplier=.009f;
            cord.positionCount=65;for(int i=0;i<65;i++){float t=i/64f;cord.SetPosition(i,new Vector3(-.38f+.13f*t+.018f*Mathf.Sin(t*90),1.46f-.7f*Mathf.Sin(t*Mathf.PI),-.18f+.018f*Mathf.Cos(t*90)));}
            var lamp=new GameObject("电话区暖光").AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(1,.76f,.49f);lamp.intensity=1.7f;lamp.range=3.8f;lamp.transform.position=p.position+new Vector3(0,2.2f,-.6f);
            if(interactive)
            {
                director.card=CarryCard();
                director.handset=Grab(handset,.22f);director.handset.throwOnDetach=false;
                director.cardReader=reader.transform;director.cradle=cradle;director.readerIndicator=indicator.GetComponent<Renderer>();director.phoneLight=lamp;
            }
        }

        static XRGrabInteractable CampusCard(Vector3 position,Transform parent)
        {
            // Reuse the supplied campus-card mesh and material, normalized to real card dimensions.
            var root=new GameObject("校园卡 · 可抓取 / 可刷卡");root.transform.SetParent(parent);root.transform.position=position;
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Source/tool/model/校卡.prefab");
            if(source)
            {
                var model=(GameObject)PrefabUtility.InstantiatePrefab(source);model.name="现有素材 · 校卡";model.transform.SetParent(root.transform,false);
                foreach(var c in model.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
                Bounds b=BoundsOf(model);model.transform.localScale*=.10f/Mathf.Max(.001f,b.size.x);b=BoundsOf(model);model.transform.position+=position-b.center;
            }
            else BoxLocal("校园卡实体",Vector3.zero,new Vector3(.10f,.004f,.068f),paper,root.transform);
            var bc=root.AddComponent<BoxCollider>();bc.size=new Vector3(.11f,.016f,.075f);
            return Grab(root,.025f);
        }

        static XRGrabInteractable CarryCard()
        {
            var tray=new GameObject("随身校园卡夹 · 编辑器已内置").transform;tray.SetParent(director.xrOrigin,false);tray.localPosition=new Vector3(-.25f,.96f,.20f);
            BoxLocal("卡夹底托",Vector3.zero,new Vector3(.13f,.012f,.09f),teal,tray);
            BoxLocal("卡夹前沿",new Vector3(0,.009f,.043f),new Vector3(.13f,.022f,.005f),steel,tray);
            return CampusCard(tray.position+Vector3.up*.016f,tray);
        }

        static void PrebuildUI(Transform rig,int chapter)
        {
            var ui=new GameObject("04｜VR 字幕与双眼淡出 UI · 已内置").transform;ui.SetParent(director.head.transform,false);
            var sub=Text("VR世界空间字幕","",Vector3.zero,Quaternion.identity,.040f,new Vector2(1.65f,.3f),null,new Color(.88f,.88f,.81f),ui);
            sub.transform.localPosition=new Vector3(0,-.34f,1.8f);sub.transform.localRotation=Quaternion.identity;sub.enableWordWrapping=true;sub.alignment=TextAlignmentOptions.Center;
            director.subtitle=sub;
            var fadeGO=new GameObject("双眼淡出面板",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));fadeGO.transform.SetParent(ui,false);
            var canvas=fadeGO.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=director.head;canvas.sortingOrder=500;
            var rect=fadeGO.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(6,6);rect.localPosition=new Vector3(0,0,.12f);rect.localRotation=Quaternion.identity;
            var img=new GameObject("预置黑幕",typeof(RectTransform),typeof(Image));img.transform.SetParent(fadeGO.transform,false);var ir=img.GetComponent<RectTransform>();ir.anchorMin=Vector2.zero;ir.anchorMax=Vector2.one;ir.offsetMin=ir.offsetMax=Vector2.zero;img.GetComponent<Image>().color=Color.black;img.GetComponent<Image>().raycastTarget=false;
            var group=fadeGO.GetComponent<CanvasGroup>();group.alpha=0;group.blocksRaycasts=false;group.interactable=false;
            SetField(director,"fadeGroup",group);
            var hold=new GameObject("桌面预览持物点 · 已内置").transform;hold.SetParent(director.head.transform,false);hold.localPosition=new Vector3(.19f,-.17f,.44f);SetField(director,"desktopHold",hold);
        }

        static void AudioAndState(int chapter)
        {
            director.ambientClip=Clip("ambience_room");director.sniffClip=Clip("breath_sniff");director.pickupClip=Clip("card_beep");director.dialClip=Clip("phone_dial");director.hangupClip=Clip("phone_end");
            director.dialogueScript=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Audio/Dialogue.json");director.dialogueClips=Enumerable.Range(0,12).Select(i=>Clip("voice_"+i.ToString("00"))).ToArray();
            SetField(director,"roomAudio",Audio("教室环境声 · 预置声源",director.transform,.28f,0));SetField(director,"bodyAudio",Audio("近身鼻息 · 预置声源",director.head.transform,.7f,0));
            var phoneAudio=Audio("电话对白 · 预置声源",director.transform,.9f,.65f);phoneAudio.transform.position=new Vector3(.4f,1.65f,13.3f);SetField(director,"phoneAudio",phoneAudio);
        }

        static void Lighting(int chapter)
        {
            RenderSettings.skybox=null;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.35f,.40f,.46f);RenderSettings.ambientIntensity=1;
            RenderSettings.fog=true;RenderSettings.fogColor=new Color(.16f,.21f,.25f);RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.012f;
            var light=new GameObject("窗外暮光").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(35,-65,0);light.color=new Color(.65f,.77f,.93f);light.intensity=.7f;light.shadows=LightShadows.Soft;
            if(chapter==0){Point("教室冷光A",new Vector3(0,2.7f,3.3f),1.4f,8,new Color(.79f,.87f,1));Point("教室冷光B",new Vector3(0,2.7f,8),1.4f,8,new Color(.79f,.87f,1));}
            else{Point("走廊冷光",new Vector3(0,2.7f,4),.9f,8,new Color(.72f,.82f,1));Point("走廊冷光远端",new Vector3(0,2.7f,9),.7f,6,new Color(.72f,.82f,1));}
        }

        static void WindowWall()
        {
            Wall("窗下墙",new Vector3(-4.48f,.55f,5.3f),new Vector3(.16f,1.1f,10.8f));
            for(int i=0;i<4;i++)
            {
                float z=1.3f+i*2.7f;
                Box("窗柱",new Vector3(-4.48f,2.22f,z-1.28f),new Vector3(.18f,2.25f,.16f),plaster);
                Box("窗台",new Vector3(-4.45f,1.12f,z),new Vector3(.28f,.09f,2.5f),wood);
                Box("窗玻璃后的天空",new Vector3(-4.59f,2.13f,z),new Vector3(.02f,1.96f,2.46f),glass);
                Box("上梁",new Vector3(-4.48f,3.25f,z),new Vector3(.18f,.4f,2.6f),plaster);
                for(int c=0;c<3;c++)Box("铝窗竖框",new Vector3(-4.44f,2.1f,z-.83f+c*.83f),new Vector3(.05f,1.97f,.035f),steel);
                Box("铝窗横框",new Vector3(-4.44f,2.16f,z),new Vector3(.05f,.035f,2.49f),steel);
                // Authored silhouettes give depth without an expensive outdoor set.
                Box("窗外远楼",new Vector3(-4.55f,1.45f,z+.3f),new Vector3(.025f,.6f,1.1f),dark);
            }
        }
        static void Desk(Vector3 pos,float w,float d,string name)
        {
            var p=new GameObject(name).transform;p.SetParent(env);p.position=pos;
            BoxLocal("磨损木质桌面",new Vector3(0,.754f,0),new Vector3(w,.045f,d),wood,p);
            BoxLocal("桌沿包边",new Vector3(0,.721f,0),new Vector3(w-.02f,.022f,d-.02f),brass,p);
            BoxLocal("桌斗",new Vector3(0,.61f,.04f),new Vector3(w-.12f,.17f,d-.10f),teal,p);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)BoxLocal("灰钢桌腿",new Vector3(x*(w/2-.075f),.35f,z*(d/2-.075f)),new Vector3(.035f,.7f,.035f),steel,p);
            BoxLocal("桌脚横撑",new Vector3(0,.14f,.18f),new Vector3(w-.12f,.025f,.025f),steel,p);
        }
        static void Chair(Vector3 pos)
        {
            var p=new GameObject("空椅子").transform;p.SetParent(env);p.position=pos;
            BoxLocal("椅面",new Vector3(0,.43f,0),new Vector3(.42f,.035f,.40f),wood,p);
            BoxLocal("椅背",new Vector3(0,.70f,-.17f),new Vector3(.42f,.23f,.035f),wood,p);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)BoxLocal("椅腿",new Vector3(x*.17f,.21f,z*.15f),new Vector3(.025f,.42f,.025f),steel,p);
            for(int x=-1;x<=1;x+=2)BoxLocal("靠背支架",new Vector3(x*.17f,.65f,-.17f),new Vector3(.023f,.47f,.023f),steel,p);
        }
        static GameObject Book(Vector3 pos,Vector3 size,string name,Material cover,Transform parent=null)
        {
            var o=new GameObject(name);o.transform.SetParent(parent?parent:env);o.transform.position=pos;
            BoxLocal("书封实体",Vector3.zero,size,cover,o.transform);
            BoxLocal("内页",new Vector3(0,.001f,-.003f),new Vector3(size.x-.012f,size.y*.7f,size.z-.009f),paper,o.transform);
            var c=o.AddComponent<BoxCollider>();c.size=size;return o;
        }
        static void Clock(Vector3 p)
        {
            var o=Cylinder("放学后的钟",p,new Vector3(.48f,.025f,.48f),paper,env,false);o.transform.rotation=Quaternion.Euler(90,0,0);
            Text("钟面","12\n9       3\n6",p+Vector3.back*.03f,Quaternion.identity,.07f,new Vector2(.4f,.4f),ink);
            Box("时针",p+new Vector3(.04f,0,-.055f),new Vector3(.09f,.012f,.01f),dark).transform.Rotate(0,0,-20);
            Box("分针",p+new Vector3(-.04f,.07f,-.057f),new Vector3(.012f,.17f,.01f),dark).transform.Rotate(0,0,24);
        }
        static void Fixture(Vector3 p){Box("日光灯底座",p,new Vector3(1.12f,.07f,.17f),steel);Box("磨砂灯管",p+Vector3.down*.045f,new Vector3(1.04f,.027f,.10f),emission);}
        static void Wall(string n,Vector3 p,Vector3 s){Box(n,p,s,plaster);var low=s;low.y=1.05f;if(s.x<s.z)low.x+=.018f;else low.z+=.018f;Box(n+" · 墙裙",new Vector3(p.x,.525f,p.z),low,teal);var sk=low;sk.y=.07f;if(s.x<s.z)sk.x+=.018f;else sk.z+=.018f;Box(n+" · 踢脚线",new Vector3(p.x,.035f,p.z),sk,steel);}
        static GameObject Floor(string n,Vector3 p,Vector3 s){var o=Box(n,p,s,floor);var t=o.AddComponent<TeleportationArea>();t.interactionLayers=InteractionLayerMask.GetMask("Teleport");if(t.interactionLayers.value==0)t.interactionLayers=~0;return o;}
        static GameObject Box(string n,Vector3 p,Vector3 s,Material m,Transform parent=null){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(parent?parent:env,true);o.transform.position=p;o.transform.localScale=s;o.GetComponent<Renderer>().sharedMaterial=m;return o;}
        static GameObject BoxLocal(string n,Vector3 p,Vector3 s,Material m,Transform parent){var o=Box(n,Vector3.zero,s,m,parent);o.transform.localPosition=p;o.transform.localRotation=Quaternion.identity;return o;}
        static GameObject Cylinder(string n,Vector3 p,Vector3 s,Material m,Transform parent,bool local){var o=GameObject.CreatePrimitive(PrimitiveType.Cylinder);o.name=n;o.transform.SetParent(parent,false);o.transform.localScale=s;if(local)o.transform.localPosition=p;else o.transform.position=p;o.GetComponent<Renderer>().sharedMaterial=m;UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());return o;}
        static Transform Marker(string name,Vector3 p){var o=new GameObject(name).transform;o.SetParent(env);o.position=p;return o;}
        static XRGrabInteractable Grab(GameObject o,float mass)
        {
            foreach(var collider in o.GetComponentsInChildren<Collider>())if(collider.gameObject!=o)UnityEngine.Object.DestroyImmediate(collider);
            var rb=o.GetComponent<Rigidbody>();if(!rb)rb=o.AddComponent<Rigidbody>();rb.mass=mass;rb.isKinematic=true;rb.useGravity=false;
            var grab=o.AddComponent<XRGrabInteractable>();grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.useDynamicAttach=true;grab.throwOnDetach=false;
            var transformer=o.AddComponent<XRGeneralGrabTransformer>();grab.addDefaultGrabTransformers=false;grab.startingSingleGrabTransformers.Add(transformer);grab.startingMultipleGrabTransformers.Add(transformer);return grab;
        }
        static TextMeshPro Text(string n,string text,Vector3 p,Quaternion rot,float height,Vector2 size,Material unused=null,Color? color=null,Transform parent=null)
        {
            var o=new GameObject(n,typeof(RectTransform));o.transform.SetParent(parent?parent:env,true);o.transform.position=p;o.transform.rotation=rot;
            var t=o.AddComponent<TextMeshPro>();t.font=font;t.text=text;t.fontSize=height*10;t.color=color??new Color(.2f,.25f,.25f);t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=size;t.enableWordWrapping=false;t.overflowMode=TextOverflowModes.Overflow;return t;
        }
        static TextMeshPro TextOnPage(Transform page,string n,string text,float height,Color color)
        {
            var c=page.GetComponent<BoxCollider>();float top=c?c.size.y*.5f:.005f;
            Vector2 size=c?new Vector2(c.size.x-.02f,c.size.z-.02f):new Vector2(.29f,.39f);
            var t=Text(n,text,Vector3.zero,Quaternion.identity,height,size,null,color,page);t.rectTransform.anchoredPosition3D=new Vector3(0,top+.002f,0);t.rectTransform.localRotation=Quaternion.Euler(90,0,0);t.alignment=TextAlignmentOptions.TopLeft;return t;
        }
        static void Gate(Vector3 p,Vector3 size,string path)
        {
            var o=new GameObject("场景过渡区 · "+Path.GetFileNameWithoutExtension(path));o.transform.position=p;var c=o.AddComponent<BoxCollider>();c.isTrigger=true;c.size=size;
            var body=o.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            var type=typeof(HomecomingDirector).Assembly.GetType("HomecomingVR.HomecomingTransitionZone");if(type==null)return;var component=o.AddComponent(type);SetField(component,"director",director);SetField(component,"nextSceneName",Path.GetFileNameWithoutExtension(path));SetField(component,"requireCard",true);
        }
        static AudioSource Audio(string n,Transform parent,float volume,float spatial){var o=new GameObject(n);o.transform.SetParent(parent,false);var a=o.AddComponent<AudioSource>();a.playOnAwake=false;a.volume=volume;a.spatialBlend=spatial;a.minDistance=.5f;a.maxDistance=9;return a;}
        static AudioClip Clip(string n)=>AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Audio/"+n+".wav");
        static void Point(string n,Vector3 p,float intensity,float range,Color c){var l=new GameObject(n).AddComponent<Light>();l.transform.position=p;l.type=LightType.Point;l.intensity=intensity;l.range=range;l.color=c;l.shadows=LightShadows.None;}
        static void SetField(object o,string name,object value){var f=o.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);if(f!=null)f.SetValue(o,value);}
        static Bounds BoundsOf(GameObject o){var rs=o.GetComponentsInChildren<Renderer>();var b=new Bounds(o.transform.position,Vector3.zero);bool first=true;foreach(var r in rs){if(first){b=r.bounds;first=false;}else b.Encapsulate(r.bounds);}return b;}

        static void PrepareMaterials()
        {
            plaster=Mat("旧象牙白墙",new Color(.63f,.65f,.61f),0,.15f,"plaster_smooth");teal=Mat("褪色青绿墙裙",new Color(.22f,.36f,.34f),0,.2f,"plaster_smooth");floor=Mat("旧水磨石地砖",new Color(.46f,.5f,.48f),0,.22f,"tile");ceiling=Mat("灰白顶棚",new Color(.62f,.65f,.64f),0,.12f,"plaster_smooth");wood=Mat("旧课桌木纹",new Color(.42f,.28f,.14f),0,.26f,"wood");steel=Mat("灰钢与铝窗框",new Color(.27f,.33f,.34f),.35f,.42f);paper=Mat("泛黄纸页",new Color(.80f,.79f,.70f),0,.16f);red=Mat("暗红",new Color(.39f,.14f,.1f),0,.18f);blue=Mat("旧蓝色书皮",new Color(.13f,.25f,.34f),0,.2f);dark=Mat("听筒深灰塑料",new Color(.065f,.08f,.075f),0,.31f);brass=Mat("旧电话米黄色",new Color(.53f,.49f,.35f),.15f,.3f);ink=dark;
            glass=Mat("窗外蓝灰暮色",new Color(.26f,.37f,.45f),0,.25f);glass.EnableKeyword("_EMISSION");glass.SetColor("_EmissionColor",new Color(.18f,.26f,.34f));
            emission=Mat("日光灯漫射罩",new Color(.77f,.86f,.90f),0,.18f);emission.EnableKeyword("_EMISSION");emission.SetColor("_EmissionColor",new Color(.65f,.76f,.9f)*1.4f);
        }
        static Material Mat(string n,Color color,float metal,float smooth,string texture=null)
        {
            string path=Root+"/Materials/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.color=color;m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);m.enableInstancing=true;
            if(texture!=null){m.mainTexture=Texture(texture);m.mainTextureScale=texture=="tile"?new Vector2(6,6):new Vector2(2,2);}EditorUtility.SetDirty(m);return m;
        }
        static Texture2D Texture(string kind)
        {
            string path=Root+"/Textures/"+kind+".png";if(!File.Exists(path))
            {
                var tex=new Texture2D(512,512,TextureFormat.RGB24,false);var pixels=new Color[512*512];var r=new System.Random(32);
                for(int y=0;y<512;y++)for(int x=0;x<512;x++){float n=(float)r.NextDouble();float v=.86f+n*.12f;if(kind=="tile"){if(x%128<2||y%128<2)v=.53f;else if(n<.03f)v=.65f;}else if(kind=="wood")v=.67f+.19f*Mathf.PerlinNoise(x*.022f,y*.32f)+n*.08f;else v=.93f+.04f*Mathf.PerlinNoise(x*.11f,y*.11f)+n*.03f;pixels[y*512+x]=new Color(v,v,v);}
                tex.SetPixels(pixels);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);
                var imp=(TextureImporter)AssetImporter.GetAtPath(path);imp.wrapMode=TextureWrapMode.Repeat;imp.textureCompression=TextureImporterCompression.Compressed;imp.SaveAndReimport();
            }return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void PrepareFont()
        {
            string path=Root+"/HomecomingChinese.asset";font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if(!font)
            {
                var src=AssetDatabase.LoadAssetAtPath<Font>("Assets/MSYH.TTC");font=TMP_FontAsset.CreateFontAsset(src,64,7,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);font.name="归家 · 中文字体";AssetDatabase.CreateAsset(font,path);AssetDatabase.AddObjectToAsset(font.material,font);foreach(var t in font.atlasTextures)AssetDatabase.AddObjectToAsset(t,font);
            }
            font.atlasPopulationMode=AtlasPopulationMode.Dynamic;
            string chars="归家校园公用电话请刷卡感应高三教室走廊回家数学综合练习班级姓名林澈选择题每题分已知集合函数定义域解答题求证当时这一步为什么又错把过程写完整错本第册还没订正完校医饭后服星期五值日生作业周一交勤慎思笃行还剩大半瓶瓶盖磨白了红笔同道旁边停很久页经改过次";
            var script=File.ReadAllText(Root+"/Audio/Dialogue.json")+string.Join("",Directory.GetFiles(Root+"/Scripts","*.cs").Select(File.ReadAllText));font.TryAddCharacters(chars+script+"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz，。？！：；、“”……（）/+-=²→·",out string missing);EditorUtility.SetDirty(font);AssetDatabase.SaveAssets();
        }
        static void ConfigureXR()
        {
            PlayerSettings.runInBackground=true;
            foreach(var obj in AssetDatabase.LoadAllAssetsAtPath("Assets/XR/XRGeneralSettingsPerBuildTarget.asset"))
            {
                var so=new SerializedObject(obj);var loading=so.FindProperty("m_AutomaticLoading");var running=so.FindProperty("m_AutomaticRunning");if(loading!=null)loading.boolValue=true;if(running!=null)running.boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static void RenderPreviews()
        {
            Directory.CreateDirectory(HomecomingBackground.ReportDir);
            for(int i=0;i<3;i++)
            {
                EditorSceneManager.OpenScene(ScenePaths[i]);
                var go=new GameObject("EDITOR ONLY review camera");var cam=go.AddComponent<Camera>();cam.enabled=false;cam.fieldOfView=70;cam.nearClipPlane=.06f;cam.farClipPlane=90;cam.backgroundColor=new Color(.15f,.2f,.25f);cam.clearFlags=CameraClearFlags.SolidColor;
                go.transform.position=i==0?new Vector3(-.9f,1.4f,1.85f):i==1?new Vector3(-.5f,1.6f,2):new Vector3(-.55f,1.65f,11.25f);
                go.transform.LookAt(i==0?new Vector3(-.3f,1.0f,4.3f):i==1?new Vector3(.55f,1.6f,11):new Vector3(.4f,1.6f,13.7f));
                var rt=new RenderTexture(1600,900,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(HomecomingBackground.ReportDir,"0"+(i+1)+"_preview.png"),image.EncodeToPNG());RenderTexture.active=null;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(go);
            }
            EditorSceneManager.OpenScene(ScenePaths[0]);Debug.Log("[HomecomingVR] PREVIEWS COMPLETE");
        }
        public static void BuildAndReview(){Build();RenderPreviews();HomecomingValidation.AuditPaperSurface();HomecomingValidation.Validate();}
    }
}


