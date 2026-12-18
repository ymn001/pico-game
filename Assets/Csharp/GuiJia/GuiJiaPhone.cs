using System.Collections;
using UnityEngine;

// 公用电话：未拿校园卡时提示先刷卡；拿到卡后刷卡、接通、播放对话、挂断
public class GuiJiaPhone : GuiJiaInteractable
{
    [Header("音频")]
    public AudioSource audioSource;
    public AudioClip dialClip;      // 拨号 / 接通中
    public AudioClip hangupClip;    // 挂断

    [Header("对话（一条一句，后期直接改这里）")]
    [TextArea(1, 4)]
    public string[] conversation = new string[]
    {
        "母亲：身体好些了吗？药有没有按时吃。",
        "我：……嗯。",
        "母亲：快考试了，别松懈，再坚持一下。",
        "我：知道了。",
        "母亲：早点睡。",
    };

    public float lineInterval = 3.4f;

    private bool calling;
    private bool done;

    public override bool CanInteract
    {
        get { return !calling && !done; }
    }

    public override void Interact()
    {
        if (GuiJiaFlow.I != null && !GuiJiaFlow.I.cardTaken)
        {
            Say("听筒是凉的，拨不出去。也许得先用校园卡。");
            return;
        }
        StartCoroutine(CallRoutine());
    }

    IEnumerator CallRoutine()
    {
        calling = true;

        Say("刷卡……嘟——");
        if (audioSource != null && dialClip != null) audioSource.PlayOneShot(dialClip);
        yield return new WaitForSeconds(3.5f);

        if (GuiJiaFlow.I != null) GuiJiaFlow.I.OnPhoneConnected();
        yield return new WaitForSeconds(1.5f);

        for (int i = 0; i < conversation.Length; i++)
        {
            if (!string.IsNullOrEmpty(conversation[i])) Say(conversation[i]);
            yield return new WaitForSeconds(lineInterval);
        }

        if (audioSource != null && hangupClip != null) audioSource.PlayOneShot(hangupClip);
        yield return new WaitForSeconds(1.2f);

        Say("电话挂断了。走廊很安静。");
        calling = false;
        done = true;

        yield return new WaitForSeconds(3f);
        if (GuiJiaFlow.I != null) GuiJiaFlow.I.OnPhoneHungUp();
    }
}
