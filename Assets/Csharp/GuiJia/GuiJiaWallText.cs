using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 墙面"回家"字迹：按流程阶段逐步浮现、叠加
public class GuiJiaWallText : MonoBehaviour
{
    public TMP_FontAsset font;

    [Header("分布范围（本地坐标，米）")]
    public Vector2 area = new Vector2(6.8f, 1.8f);

    public int totalCount = 48;

    [Header("各阶段显示数量：0=不显示")]
    public int[] stageCounts = new int[] { 0, 8, 24, 48 };

    public Color baseColor = new Color(0.9f, 0.9f, 0.88f, 0.55f);
    public Vector2 sizeRange = new Vector2(0.16f, 0.46f);
    public float fadeSeconds = 2.5f;
    public string[] words = new string[] { "回家" };

    private readonly List<TextMeshPro> items = new List<TextMeshPro>();
    private int stage;
    private Coroutine fadeRoutine;

    void Awake()
    {
        Build();
    }

    void Build()
    {
        if (font == null) font = TMP_Settings.defaultFontAsset;

        for (int i = 0; i < totalCount; i++)
        {
            GameObject go = new GameObject("回家_" + i.ToString("00"));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(
                Random.Range(-area.x * 0.5f, area.x * 0.5f),
                Random.Range(-area.y * 0.5f, area.y * 0.5f),
                -0.012f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.font = font;
            tmp.text = words[Random.Range(0, words.Length)];
            tmp.fontSize = 40f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);

            tmp.ForceMeshUpdate();
            float h = tmp.preferredHeight;
            float target = Random.Range(sizeRange.x, sizeRange.y);
            float k = (h > 0.0001f) ? target / h : 1f;
            go.transform.localScale = Vector3.one * k;

            go.SetActive(false);
            items.Add(tmp);
        }
    }

    public void SetStage(int s)
    {
        if (s <= stage) return;
        stage = s;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTo(StageCount(s)));
    }

    int StageCount(int s)
    {
        if (stageCounts == null || stageCounts.Length == 0) return s <= 0 ? 0 : totalCount;
        int idx = Mathf.Clamp(s, 0, stageCounts.Length - 1);
        return Mathf.Clamp(stageCounts[idx], 0, totalCount);
    }

    IEnumerator FadeTo(int count)
    {
        float[] from = new float[items.Count];
        for (int i = 0; i < items.Count; i++) from[i] = items[i].color.a;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, fadeSeconds);

            for (int i = 0; i < items.Count; i++)
            {
                float want = i < count ? baseColor.a : 0f;
                float a = Mathf.Lerp(from[i], want, Mathf.Clamp01(t));

                if (a > 0.01f && !items[i].gameObject.activeSelf) items[i].gameObject.SetActive(true);

                Color c = items[i].color;
                c.a = a;
                items[i].color = c;

                if (a <= 0.01f && want <= 0f && items[i].gameObject.activeSelf)
                    items[i].gameObject.SetActive(false);
            }
            yield return null;
        }

        fadeRoutine = null;
    }
}
