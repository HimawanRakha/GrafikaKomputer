using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EAS
{
    /// <summary>
    /// Perbandingan post-processing ON/OFF dari sudut kamera yang sama (tombol P), dan
    /// Screen Space Ambient Occlusion ON/OFF (tombol O).
    ///
    /// ON/OFF memakai flag "Post Processing" pada kamera URP (UniversalAdditionalCameraData),
    /// persis seperti mencentang/menghapus centang di Inspector kamera, sehingga Volume
    /// profile tidak diubah. SSAO di URP adalah Renderer Feature, bukan Volume override,
    /// jadi toggle-nya mengaktifkan feature di Renderer asset dan mengembalikan kondisi
    /// awal ketika keluar dari Play Mode.
    /// </summary>
    public class PostFxToggle : MonoBehaviour
    {
        [SerializeField] ScriptableRendererFeature ambientOcclusionFeature;

        bool aoInitial;
        public bool PostFxOn { get; private set; } = true;
        public bool HasAO => ambientOcclusionFeature != null;
        public bool AOOn => ambientOcclusionFeature != null && ambientOcclusionFeature.isActive;

        void Start()
        {
            if (ambientOcclusionFeature != null) aoInitial = ambientOcclusionFeature.isActive;
            SetPostFx(SessionState.PostFxOn);
        }

        void Update()
        {
            if (InputBridge.Down(GameKey.TogglePostFx))
            {
                SetPostFx(!PostFxOn);
                HUD.Toast($"Post-processing {(PostFxOn ? "ON" : "OFF")}");
            }
            if (InputBridge.Down(GameKey.ToggleAO) && ambientOcclusionFeature != null)
            {
                ambientOcclusionFeature.SetActive(!ambientOcclusionFeature.isActive);
                HUD.Toast($"Ambient Occlusion {(AOOn ? "ON" : "OFF")}");
            }
        }

        public void SetPostFx(bool on)
        {
            PostFxOn = on;
            SessionState.PostFxOn = on;
            foreach (var cam in Camera.allCameras) Apply(cam, on);
        }

        public static void Apply(Camera cam, bool on)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = on;
        }

        void OnDestroy()
        {
            if (ambientOcclusionFeature != null) ambientOcclusionFeature.SetActive(aoInitial);
        }
    }
}
