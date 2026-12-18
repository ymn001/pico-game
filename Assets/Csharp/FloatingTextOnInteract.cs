using UnityEngine;

// 挂在任何物体上：准星对准它、按 E，就在它上方浮出文字
public class FloatingTextOnInteract : MonoBehaviour
{
    [TextArea(2, 8)]
    public string message = "在这里输入要显示的文字"; // ← 以后改字就改这里

    public float interactDistance = 2.5f;
    public Vector3 offset = new Vector3(0f, 0.5f, 0f); // 文字相对物体的位置
    public bool onlyOnce = true;                       // true=只触发一次，false=可反复看

    private bool triggered;

    void Update()
    {
        if (onlyOnce && triggered) return;
        if (!Input.GetKeyDown(KeyCode.E)) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance)
            && hit.collider.GetComponentInParent<FloatingTextOnInteract>() == this)
        {
            FloatingTextManager.Show(message, transform.position + offset);
            triggered = true;
        }
    }
}