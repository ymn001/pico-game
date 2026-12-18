using UnityEngine;

// 环境观察点：试卷 / 药瓶 / 书堆等，按 E 浮出一句短文字
public class GuiJiaObserve : GuiJiaInteractable
{
    public override void Interact()
    {
        used = true;
        Say(interactMessage);
    }
}
