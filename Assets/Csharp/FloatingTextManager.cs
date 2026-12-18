using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 场景里放一个这个脚本，所有浮字都由它生成
public class FloatingTextManager : MonoBehaviour
{
    public static FloatingTextManager Instance { get; private set; }

    [Header("文字外观")]
    public float charsPerSecond = 25f;   // 每秒显示几个字（打字机速度）
    public float staySeconds = 1f;       // 全部显示完后停留几秒
    public float fontSize = 36f;
    public Color textColor = Color.white;
    [Range(0.002f, 0.05f)]
    public float worldScale = 0.01f;     // 文字在3D世界里的整体大小
    public Vector2 boxSize = new Vector2(700f, 260f); // 文本框宽高（像素）

    [Header("字体")]
    public TMP_FontAsset fontOverride;   // 留空则用 Project Settings 里的默认 TMP 字体

    [Header("消散颗粒")]
    public int particlesPerCharacter = 3; // 每个字碎成几颗
    public float particleLifetime = 1.1f; // 颗粒存活时间
    public float particleSize = 0.012f;   // 颗粒大小（米）
    public float riseSpeed = 0.35f;       // 颗粒上升速度
    public float driftSpeed = 0.25f;      // 颗粒向四周飘散速度
    public Material particleMaterial;     // 可留空，自动用默认材质

    private GameObject template;

    void Awake()
    {
        Instance = this;
        template = BuildTemplate();
    }

    // 任何脚本都可以这样调用：FloatingTextManager.Show("文字", 世界坐标);
    public static void Show(string content, Vector3 worldPosition)
    {
        FloatingTextManager mgr = Instance;
        if (mgr == null) mgr = FindObjectOfType<FloatingTextManager>();
        if (mgr == null)
        {
            Debug.LogError("场景里缺少 FloatingTextManager（建个空物体挂上它）");
            return;
        }
        mgr.ShowText(content, worldPosition);
    }

    public void ShowText(string content, Vector3 worldPosition)
    {
        GameObject go = Instantiate(template);
        go.name = "FloatingText";
        go.transform.position = worldPosition;
        go.SetActive(true);

        var runner = go.AddComponent<FloatingTextInstance>();
        runner.Init(this,
                    go.GetComponentInChildren<TextMeshProUGUI>(),
                    go.GetComponentInChildren<ParticleSystem>());
        runner.Play(content);
    }

    // 运行时自动拼好"画布+文字+粒子"，不需要你手动做预制体
    GameObject BuildTemplate()
    {
        GameObject root = new GameObject("FloatingText_Template", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        root.AddComponent<CanvasScaler>();

        RectTransform rt = (RectTransform)root.transform;
        rt.sizeDelta = boxSize;
        rt.localScale = Vector3.one * worldScale;

        // 文字
        GameObject textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(root.transform, false);
        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.font = fontOverride != null ? fontOverride : TMP_Settings.defaultFontAsset;
        tmp.fontSize = fontSize;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = true;

        RectTransform trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        // 颗粒
        GameObject psGo = new GameObject("Particles");
        psGo.transform.SetParent(root.transform, false);
        ParticleSystem ps = psGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = false;

        ParticleSystemRenderer renderer = psGo.GetComponent<ParticleSystemRenderer>();
        renderer.material = particleMaterial != null
            ? particleMaterial
            : new Material(Shader.Find("Sprites/Default"));

        root.SetActive(false);
        return root;
    }
}

// 一条浮字的完整生命周期（打字 -> 停留 -> 碎成颗粒）
public class FloatingTextInstance : MonoBehaviour
{
    private FloatingTextManager mgr;
    private TextMeshProUGUI tmp;
    private ParticleSystem ps;
    private Transform cam;

    public void Init(FloatingTextManager manager, TextMeshProUGUI text, ParticleSystem particles)
    {
        mgr = manager;
        tmp = text;
        ps = particles;
        if (Camera.main != null) cam = Camera.main.transform;
    }

    public void Play(string content)
    {
        StartCoroutine(Run(content));
    }

    void Update()
    {
        // 始终正面对着玩家
        if (cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - cam.position, Vector3.up);
    }

    IEnumerator Run(string content)
    {
        tmp.text = content;
        tmp.ForceMeshUpdate();
        int total = tmp.textInfo.characterCount;
        tmp.maxVisibleCharacters = 0;

        // ---- 打字机阶段 ----
        float interval = 1f / Mathf.Max(1f, mgr.charsPerSecond);
        int shown = 0;
        while (shown < total)
        {
            yield return new WaitForSeconds(interval);
            shown++;
            tmp.maxVisibleCharacters = shown;
        }

        // ---- 停留阶段 ----
        yield return new WaitForSeconds(mgr.staySeconds);

        // ---- 颗粒消散阶段 ----
        DissolveToParticles();
        tmp.maxVisibleCharacters = 0; // 原文字瞬间隐藏，只剩颗粒

        yield return new WaitForSeconds(mgr.particleLifetime + 0.3f);
        Destroy(gameObject);
    }

    void DissolveToParticles()
    {
        TMP_TextInfo info = tmp.textInfo;
        List<ParticleSystem.Particle> particles = new List<ParticleSystem.Particle>();
        Color col = tmp.color;

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];
            if (!c.isVisible) continue; // 跳过空格

            // 这个字在3D世界里的四个角
            Vector3 bl = tmp.transform.TransformPoint(c.bottomLeft);
            Vector3 tl = tmp.transform.TransformPoint(c.topLeft);
            Vector3 tr = tmp.transform.TransformPoint(c.topRight);
            Vector3 br = bl + (tr - tl);

            for (int k = 0; k < mgr.particlesPerCharacter; k++)
            {
                if (particles.Count >= 400) break; // 上限，防止长文本爆卡

                float u = Random.value;
                float v = Random.value;
                Vector3 p = bl + (br - bl) * u + (tl - bl) * v; // 字形区域内随机一点

                float life = mgr.particleLifetime * Random.Range(0.7f, 1.15f);

                ParticleSystem.Particle pr = new ParticleSystem.Particle
                {
                    position = p,
                    velocity = Vector3.up * Random.Range(mgr.riseSpeed * 0.5f, mgr.riseSpeed)
                             + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * mgr.driftSpeed,
                    startSize = mgr.particleSize * Random.Range(0.7f, 1.4f),
                    startColor = col,
                    startLifetime = life,
                    remainingLifetime = life
                };
                particles.Add(pr);
            }
        }

        ParticleSystem.Particle[] arr = particles.ToArray();
        ps.SetParticles(arr, arr.Length); // 一次性写入所有自定义粒子
        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = false;                // 确保不会自动生成额外粒子
        ps.Play();
    }
}