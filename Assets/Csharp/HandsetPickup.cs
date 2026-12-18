using UnityEngine;

public class HandsetPickup : MonoBehaviour
{
    public Transform holdPoint;
    public float interactDistance = 2.5f;

    // ★ 加在这里：类的字段区（和 holdPoint 并排）
    [TextArea(2, 8)]
    public string pickupMessage = "话筒里传来一阵忙音……";

    private Transform originalParent;
    private Vector3 originalLocalPos;
    private Quaternion originalLocalRot;
    private AudioSource audioSrc;
    private bool held;

    void Start()
    {
        originalParent = transform.parent;
        originalLocalPos = transform.localPosition;
        originalLocalRot = transform.localRotation;
        audioSrc = GetComponent<AudioSource>();
    }

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.E)) return;

        if (held)
        {
            PutBack();
        }
        else
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance)
                && hit.transform == transform)
            {
                PickUp();
            }
        }
    }

    void PickUp()
    {
        held = true;
        GetComponent<Collider>().enabled = false;

        // ★ 加在这里：必须在 SetParent 之前，字才会弹在话筒原来的位置
        FloatingTextManager.Show(pickupMessage, transform.position + new Vector3(0f, 0.3f, 0f));

        transform.SetParent(holdPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        if (audioSrc != null) audioSrc.Play();
    }

    void PutBack()
    {
        held = false;
        GetComponent<Collider>().enabled = true;
        transform.SetParent(originalParent, false);
        transform.localPosition = originalLocalPos;
        transform.localRotation = originalLocalRot;
        if (audioSrc != null) audioSrc.Stop();
    }
}