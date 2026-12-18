using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 结尾淡出
public class GuiJiaFade : MonoBehaviour
{
    public float fadeSeconds = 4f;
    public string endText = "谢谢体验\n《归家》";
    public TMP_FontAsset font;

    private CanvasGroup group;
    private TextMeshProUGUI label;

    void Awake()
    {
        Build();
    }

    void Build()
    {
        GameObject canvasGo = new GameObject("GuiJia_FadeCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        GameObject imgGo = new GameObject("Black", typeof(RectTransform));
        imgGo.transform.SetParent(canvasGo.transform, false);
        Image img = imgGo.AddComponent<Image>();
        img.color = Color.black;
        RectTransform irt = img.rectTransform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = Vector2.zero;
        irt.offsetMax = Vector2.zero;

        GameObject textGo = new GameObject("EndText", typeof(RectTransform));
        textGo.transform.SetParent(canvasGo.transform, false);
        label = textGo.AddComponent<TextMeshProUGUI>();
        label.font = font != null ? font : TMP_Settings.defaultFontAsset;
        label.text = endText;
        label.fontSize = 44f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 1f, 1f, 0f);

        RectTransform trt = label.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
    }

    public void FadeOut()
    {
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, fadeSeconds);
            group.alpha = Mathf.Clamp01(t);
            yield return null;
        }
        group.alpha = 1f;

        yield return new WaitForSeconds(1f);

        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 2f;
            Color c = label.color;
            c.a = Mathf.Clamp01(t);
            label.color = c;
            yield return null;
        }

        yield return new WaitForSeconds(4f);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
