using System.Collections;
using UnityEngine;

// 流程总控：S0 进入教室 → 取得校园卡 → 走廊 → 电话 → 字迹 → 淡出
public class GuiJiaFlow : MonoBehaviour
{
    public static GuiJiaFlow I { get; private set; }

    public PlayerMovement player;
    public GuiJiaWallText wallText;
    public GuiJiaFade fade;
    public Transform cardAnchor;   // 校卡，用来把文字钉在玩家眼前

    public bool cardTaken { get; private set; }

    void Awake()
    {
        I = this;
        if (player != null) player.canMove = false;
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1.5f);
        FloatingTextManager.Show("放学后的教室，只剩下灯管还亮着。", NearPlayer(1.1f, 0.05f));

        yield return new WaitForSeconds(6f);
        FloatingTextManager.Show("桌上摊着没写完的试卷。", AtCard(0.4f));
    }

    // 玩家眼前（不写死世界坐标，场景摆在哪里都能对）
    // 坐姿时相机会低头，所以这里用水平朝向 + 世界上方向，文字始终浮在视线正前方
    Vector3 NearPlayer(float forward, float up)
    {
        Transform cam = player != null ? player.cameraTransform : null;
        if (cam != null)
        {
            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = cam.root.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            return cam.position + fwd * forward + Vector3.up * up;
        }
        return new Vector3(0f, 1.7f, 1f);
    }

    Vector3 AtCard(float up)
    {
        if (cardAnchor != null)
        {
            Renderer r = cardAnchor.GetComponentInChildren<Renderer>();
            if (r != null) return r.bounds.center + Vector3.up * up;
            return cardAnchor.position + Vector3.up * up;
        }
        return NearPlayer(0.9f, -0.7f);
    }

    public void OnCardTaken()
    {
        if (cardTaken) return;
        cardTaken = true;

        if (player != null)
        {
            player.canMove = true;
            player.SetEyeHeight(player.standEyeHeight);   // 起身，视角回到站姿
            player.ResetPitch();
        }
        if (wallText != null) wallText.SetStage(1);

        FloatingTextManager.Show("……去走廊，打个电话吧。", NearPlayer(1.2f, 0.05f));
    }

    public void OnPhoneConnected()
    {
        if (wallText != null) wallText.SetStage(2);
    }

    public void OnPhoneHungUp()
    {
        if (wallText != null) wallText.SetStage(3);
        StartCoroutine(EndRoutine());
    }

    IEnumerator EndRoutine()
    {
        yield return new WaitForSeconds(2.5f);
        Vector3 p = wallText != null
            ? wallText.transform.position + wallText.transform.forward * 0.7f + Vector3.up * 0.6f
            : NearPlayer(2f, 0.3f);
        FloatingTextManager.Show("墙上，越来越多同样的字。", p);

        yield return new WaitForSeconds(7f);
        if (fade != null) fade.FadeOut();
    }
}
