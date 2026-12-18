using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 所有可交互物件的基类：屏幕中心射线对准 + 按 E
public abstract class GuiJiaInteractable : MonoBehaviour
{
    [Header("准星提示")]
    [TextArea(1, 3)] public string promptText = "按 E 交互";

    [Header("交互后浮出的文字")]
    [TextArea(2, 8)] public string interactMessage = "";
    public Vector3 messageOffset = new Vector3(0f, 0.6f, 0f);
    public bool oneShot = true;

    protected bool used;

    public virtual bool CanInteract
    {
        get { return !(oneShot && used); }
    }

    protected void Say(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        FloatingTextManager.Show(text, transform.position + messageOffset);
    }

    public abstract void Interact();
}

// 挂在玩家身上：一个脚本统一处理射线与 E 键，避免多个脚本抢键
public class GuiJiaInteractor : MonoBehaviour
{
    public float distance = 2.6f;
    public LayerMask mask = ~0;
    public KeyCode interactKey = KeyCode.E;
    public TMP_FontAsset promptFont;

    private TextMeshProUGUI prompt;
    private GuiJiaInteractable target;

    void Start()
    {
        BuildPrompt();
    }

    void Update()
    {
        target = FindTarget();
        bool show = target != null && target.CanInteract;
        if (prompt != null) prompt.text = show ? target.promptText : string.Empty;
        if (show && Input.GetKeyDown(interactKey)) target.Interact();
    }

    GuiJiaInteractable FindTarget()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, distance, mask, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<GuiJiaInteractable>();

        return null;
    }

    void BuildPrompt()
    {
        GameObject canvasGo = new GameObject("GuiJia_PromptCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasGo.AddComponent<GraphicRaycaster>();

        GameObject textGo = new GameObject("Prompt", typeof(RectTransform));
        textGo.transform.SetParent(canvasGo.transform, false);

        prompt = textGo.AddComponent<TextMeshProUGUI>();
        prompt.font = promptFont != null ? promptFont : TMP_Settings.defaultFontAsset;
        prompt.fontSize = 30f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.color = new Color(1f, 1f, 1f, 0.9f);

        RectTransform rt = prompt.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 140f);
        rt.sizeDelta = new Vector2(900f, 60f);
    }
}
