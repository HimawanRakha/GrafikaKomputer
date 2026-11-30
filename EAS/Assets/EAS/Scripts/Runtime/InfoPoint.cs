using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Interaksi 3 — menampilkan informasi objek. Tekan E untuk membuka panel info di HUD
    /// (tekan lagi atau menjauh untuk menutup). Jika ada renderer layar, emission-nya
    /// dinaikkan selama panel terbuka sebagai feedback visual.
    /// </summary>
    public class InfoPoint : Interactable
    {
        [SerializeField] string title = "Info";
        [SerializeField, TextArea(3, 10)] string body = "";
        [SerializeField] Renderer highlightRenderer;
        [SerializeField, Range(1f, 4f)] float highlightBoost = 2.2f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;
        Color baseEmission;

        public override string Prompt => HUD.IsShowingInfo(this) ? "Tutup info" : "Lihat info";
        public string Title => title;
        public string Body => body;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (highlightRenderer != null && highlightRenderer.sharedMaterial != null && highlightRenderer.sharedMaterial.HasProperty(EmissionId))
                baseEmission = highlightRenderer.sharedMaterial.GetColor(EmissionId);
        }

        public override void Interact(PlayerInteractor player)
        {
            if (HUD.IsShowingInfo(this)) HUD.HideInfo();
            else HUD.ShowInfo(this);
        }

        /// <summary>Dipanggil HUD saat panel info objek ini dibuka/ditutup.</summary>
        public void OnInfoVisible(bool visible)
        {
            if (highlightRenderer == null) return;
            highlightRenderer.GetPropertyBlock(block);
            block.SetColor(EmissionId, baseEmission * (visible ? highlightBoost : 1f));
            highlightRenderer.SetPropertyBlock(block);
        }
    }
}
