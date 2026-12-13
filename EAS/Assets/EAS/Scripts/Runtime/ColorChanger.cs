using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Interaksi 4 — mengubah warna material (Paint Booth). Setiap E memilih warna berikutnya
    /// dari palet dan me-lerp _BaseColor lewat MaterialPropertyBlock, sehingga material
    /// asset tidak ikut berubah. Spot light di atas booth ikut berganti warna tipis-tipis.
    /// </summary>
    public class ColorChanger : Interactable
    {
        [SerializeField] Renderer[] targets;
        [SerializeField] Color[] palette =
        {
            new Color(0.92f, 0.92f, 0.92f), new Color(0.80f, 0.10f, 0.08f), new Color(0.95f, 0.55f, 0.05f),
            new Color(0.10f, 0.45f, 0.85f), new Color(0.15f, 0.65f, 0.30f), new Color(0.08f, 0.08f, 0.09f),
        };
        [SerializeField] string[] colorNames = { "Putih", "Merah", "Oranye", "Biru", "Hijau", "Hitam" };
        [SerializeField] int index;
        [SerializeField, Range(0.01f, 2f)] float blendTime = 0.5f;
        [SerializeField] Light accentLight;
        [SerializeField, Range(0f, 1f)] float accentTint = 0.35f;
        [Tooltip("Spark burst played in the new color on every change.")]
        [SerializeField] ParticleSystem burst;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        Color from, to;
        float t = 1f;
        Color accentBase = Color.white;

        string NextName => colorNames.Length > 0 ? colorNames[(index + 1) % colorNames.Length] : "";
        public override string Prompt => $"Ganti warna -> {NextName}";

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (accentLight != null) accentBase = accentLight.color;
            index = Mathf.Clamp(index, 0, palette.Length - 1);
            from = to = palette[index];
            Apply(to);
        }

        public override void Interact(PlayerInteractor player)
        {
            from = Current();
            index = (index + 1) % palette.Length;
            to = palette[index];
            t = 0f;
            if (burst != null)
            {
                var main = burst.main;
                main.startColor = to;
                burst.Play();
            }
            string name = index < colorNames.Length ? colorNames[index] : $"#{index}";
            HUD.Toast($"{displayName}: warna {name}");
        }

        Color Current() => Color.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.deltaTime / blendTime);
            Apply(Current());
        }

        void Apply(Color c)
        {
            foreach (var r in targets)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                r.SetPropertyBlock(block);
            }
            if (accentLight != null) accentLight.color = Color.Lerp(accentBase, c, accentTint);
        }
    }
}
