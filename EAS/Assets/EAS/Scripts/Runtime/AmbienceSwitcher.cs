using UnityEngine;
using UnityEngine.SceneManagement;

namespace EAS
{
    /// <summary>
    /// Berpindah suasana Day &lt;-&gt; Night saat runtime (tombol N atau panel di dinding).
    /// Setiap suasana adalah scene terpisah dengan lightmap/lighting settings sendiri,
    /// karena lampu yang diubah saat runtime tidak memperbarui lightmap yang sudah di-bake.
    /// Posisi dan arah pandang player dibawa ke scene berikutnya lewat <see cref="SessionState"/>.
    /// </summary>
    public class AmbienceSwitcher : MonoBehaviour
    {
        [SerializeField] string daySceneName = "EAS_Day";
        [SerializeField] string nightSceneName = "EAS_Night";
        [SerializeField] bool isNight;
        [SerializeField] FirstPersonController player;

        public bool IsNight => isNight;
        public string Label => isNight ? "Night" : "Day";

        void Update()
        {
            if (InputBridge.Down(GameKey.ToggleAmbience)) Switch();
        }

        public void Switch()
        {
            if (player != null)
            {
                SessionState.HasPose = true;
                SessionState.Position = player.transform.position;
                SessionState.Yaw = player.Yaw;
                SessionState.Pitch = player.Pitch;
            }
            string target = isNight ? daySceneName : nightSceneName;
            if (Application.CanStreamedLevelBeLoaded(target)) SceneManager.LoadScene(target);
            else HUD.Toast($"Scene '{target}' belum ada di Build Settings");
        }
    }
}
