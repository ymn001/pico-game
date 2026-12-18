using UnityEngine;

namespace HomecomingVR
{
    [RequireComponent(typeof(Collider))]
    public sealed class HomecomingTransitionZone : MonoBehaviour
    {
        public HomecomingDirector director;
        public string nextSceneName;
        public bool requireCard = true;
        float entered;
        Collider zoneCollider;

        void Awake() { zoneCollider = GetComponent<Collider>(); }

        void Update()
        {
            if (!Ready() || zoneCollider == null || !zoneCollider.enabled) return;
            // CharacterController motion, teleportation and room-scale HMD motion do not
            // all produce the same trigger callbacks. Test the already-authored volume
            // too, so physically crossing with the headset works with a stationary Origin.
            bool originInside = Contains(director.xrOrigin.position);
            bool headInside = director.head != null && Contains(director.head.transform.position);
            if (originInside || headInside) TryActivate();
        }

        void OnTriggerEnter(Collider other) { TryEnter(other); }
        void OnTriggerStay(Collider other) { TryEnter(other); }

        void TryEnter(Collider other)
        {
            if (!Ready()) return;
            bool isPlayer = other.transform == director.xrOrigin || other.transform.IsChildOf(director.xrOrigin);
            if (!isPlayer) return;
            TryActivate();
        }

        bool Ready()
        {
            return director != null && director.xrOrigin != null && Time.timeSinceLevelLoad >= 1.5f;
        }

        bool Contains(Vector3 point)
        {
            if (!zoneCollider.bounds.Contains(point)) return false;
            // ClosestPoint also rejects the empty corners of an arbitrarily rotated box.
            return (zoneCollider.ClosestPoint(point) - point).sqrMagnitude < .000025f;
        }

        void TryActivate()
        {
            if (requireCard && !director.CardTaken)
            {
                if (Time.time > entered + 8f)
                {
                    entered = Time.time;
                    if (director.IntroComplete) director.Say("校园卡还在桌上。", 4f);
                }
                return;
            }
            director.RequestTransition(nextSceneName);
        }
    }
}
