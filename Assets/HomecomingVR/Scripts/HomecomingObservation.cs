using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HomecomingVR
{
    /// <summary>A quiet, repeatable point of attention; looking and taking are equivalent discoveries.</summary>
    public sealed class HomecomingObservation : MonoBehaviour
    {
        public enum Kind { Exam, Notebook, Medicine }
        public HomecomingDirector director;
        public Kind kind;
        [TextArea] public string revealText;
        public float hoverSeconds = 1.6f;
        public bool discovered;
        XRBaseInteractable interaction;
        bool hovered;
        float attention;

        void OnEnable()
        {
            interaction = GetComponent<XRBaseInteractable>();
            if (interaction == null) return;
            interaction.hoverEntered.AddListener(OnHover);
            interaction.hoverExited.AddListener(OnExit);
            interaction.selectEntered.AddListener(OnSelect);
        }

        void OnDisable()
        {
            if (interaction == null) return;
            interaction.hoverEntered.RemoveListener(OnHover);
            interaction.hoverExited.RemoveListener(OnExit);
            interaction.selectEntered.RemoveListener(OnSelect);
        }

        void OnHover(HoverEnterEventArgs _) { hovered = true; }
        void OnExit(HoverExitEventArgs _) { hovered = interaction != null && interaction.isHovered; }
        void OnSelect(SelectEnterEventArgs _) { Discover(); }

        void Update()
        {
            if (director == null || discovered || !director.IntroComplete) return;
            bool looking = false;
            if (director.head != null)
            {
                Vector3 point = transform.position;
                var collider = GetComponent<Collider>();
                if (collider != null) point = collider.bounds.center;
                Vector3 delta = point - director.head.transform.position;
                looking = delta.magnitude < 2.4f && Vector3.Angle(director.head.transform.forward, delta) < 10f;
                if (looking && Physics.Raycast(director.head.transform.position, delta.normalized,
                    out RaycastHit hit, delta.magnitude + .1f, ~0, QueryTriggerInteraction.Ignore))
                    looking = hit.collider.GetComponentInParent<HomecomingObservation>() == this;
            }
            attention = hovered || looking ? attention + Time.deltaTime : Mathf.Max(0f, attention - Time.deltaTime);
            if (attention >= hoverSeconds) Discover();
        }

        public void Discover()
        {
            if (director == null) return;
            // An early grab can be revisited after the quiet opening; it never consumes the clue.
            if (!director.IntroComplete) return;
            discovered = true;
            director.Observe(kind);
        }
    }
}
