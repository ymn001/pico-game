using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float mouseSensitivity = 2f;
    public float gravity = -9.8f;

    public Transform cameraTransform;

    // 解锁开关：默认 false（不能动），拿到卡片后由卡片脚本改成 true
    public bool canMove = false;

    [Header("视点（坐姿/站姿）")]
    public float eyeHeight = 1.65f;   // 摄像机相对脚底的高度
    public float standEyeHeight = 1.65f;  // 起身后的视点高度
    public float startPitch = 0f;     // 初始俯仰角，正=低头，负=抬头

    private CharacterController controller;
    private Vector3 velocity;
    private float pitch;
    private float yaw;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        pitch = startPitch;
        yaw = 0f;
        ApplyEyeHeight();
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    // 站起来 / 坐下时改视点高度
    public void SetEyeHeight(float h)
    {
        eyeHeight = h;
        ApplyEyeHeight();
    }

    public void ResetPitch()
    {
        pitch = 0f;
        yaw = 0f;
        if (cameraTransform != null)
        {
            // 坐姿时相机是往前探的，起身后回到头顶正中
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraTransform.localRotation = Quaternion.identity;
        }
    }

    void ApplyEyeHeight()
    {
        if (cameraTransform == null) return;
        Vector3 p = cameraTransform.localPosition;
        cameraTransform.localPosition = new Vector3(p.x, eyeHeight, p.z);
    }

    void Update()
    {
        // ---- 鼠标转视角：相机自己转（第一人称），不带动角色绕圈 ----
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        yaw += mouseX;
        pitch -= mouseY;
        pitch = Mathf.Clamp(pitch, -80f, 80f);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        // ---- WASD：只有 canMove 为 true 时才读输入 ----
        float x = 0f;
        float z = 0f;
        if (canMove)
        {
            x = Input.GetAxisRaw("Horizontal");
            z = Input.GetAxisRaw("Vertical");
        }

        // 移动方向跟着相机的朝向（相机可能相对角色有偏移）
        Vector3 fwd = cameraTransform != null ? cameraTransform.forward : transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) fwd = transform.forward;
        fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

        Vector3 move = (right * x + fwd * z).normalized;

        // ---- 坐姿（未解锁）时完全不推动胶囊，避免被椅子/桌子的碰撞体挤开 ----
        if (!canMove) return;

        // ---- 重力一直生效，保证贴地站着 ----
        if (controller.isGrounded && velocity.y < 0)
            velocity.y = -2f;
        velocity.y += gravity * Time.deltaTime;

        controller.Move((move * moveSpeed + velocity) * Time.deltaTime);
    }
}