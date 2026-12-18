using UnityEngine;

namespace HomecomingVR
{
    /// <summary>Only scalar narrative state crosses scenes; every visible object belongs to its saved scene.</summary>
    public static class HomecomingSession
    {
        public static bool transferPending;
        public static bool cardTaken;
        public static bool cardAuthorized;
        public static int observationsMask;
        public static int wallWordCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            transferPending = false;
            cardTaken = false;
            cardAuthorized = false;
            observationsMask = 0;
            wallWordCount = 0;
        }
    }
}
