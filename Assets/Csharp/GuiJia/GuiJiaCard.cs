using UnityEngine;

// 校园卡：拿起后解锁移动，并推进流程
public class GuiJiaCard : GuiJiaInteractable
{
    public Transform holdPoint;
    public AudioSource audioSource;
    public AudioClip pickupClip;

    public override void Interact()
    {
        if (used) return;
        used = true;

        Say(interactMessage);

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        if (holdPoint != null)
        {
            transform.SetParent(holdPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        if (audioSource != null && pickupClip != null)
            audioSource.PlayOneShot(pickupClip);

        if (GuiJiaFlow.I != null) GuiJiaFlow.I.OnCardTaken();
    }
}
