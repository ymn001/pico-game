using UnityEngine;

public class CardPickup : MonoBehaviour
{
    public Transform holdPoint;           // 拿起后卡片贴在面前的挂点
    public PlayerMovement player;         // 把玩家 Capsule 拖进来
    public float interactDistance = 2.5f;

    private bool picked;

    void Update()
    {
        if (picked || !Input.GetKeyDown(KeyCode.E)) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // 准星射线：对准卡片且在距离内才能拿
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance)
            && hit.transform == transform)
        {
            PickUp();
        }
    }

    void PickUp()
    {
        picked = true;
        GetComponent<Collider>().enabled = false;
        transform.SetParent(holdPoint, false);   // 卡片飞到面前
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        player.canMove = true;                   // ★ 解锁移动
    }
}