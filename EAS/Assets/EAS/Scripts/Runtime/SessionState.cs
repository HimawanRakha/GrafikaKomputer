using UnityEngine;

namespace EAS
{
    /// <summary>
    /// State kecil yang dibawa saat berpindah scene Day &lt;-&gt; Night supaya player muncul di
    /// posisi dan arah pandang yang sama, dan toggle post-processing/AO tidak ter-reset.
    /// </summary>
    public static class SessionState
    {
        public static bool HasPose;
        public static Vector3 Position;
        public static float Yaw;
        public static float Pitch;

        public static bool PostFxOn = true;
        public static bool ShowHelp = true;
        public static bool Optimized = true; // K toggles the before/after comparison
    }
}
