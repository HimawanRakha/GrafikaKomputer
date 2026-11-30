using System.Collections;
using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Interaksi 1 — menyalakan/mematikan lampu. Mengubah sekaligus:
    /// Light (fade intensitas lalu enabled), emission material lampu (via MaterialPropertyBlock),
    /// posisi tuas saklar, dan warna LED indikator.
    ///
    /// Catatan: hanya light Realtime yang efeknya hilang total. Light Mixed/Baked tetap
    /// meninggalkan cahaya yang sudah tersimpan di lightmap sampai di-bake ulang.
    /// Intensitas tiap Light dibaca dari komponen Light itu sendiri, jadi silakan ubah
    /// Intensity/Color/Range di Inspector Light — saklar tidak menimpanya.
    /// </summary>
    public class LightSwitch : Interactable
    {
        [SerializeField] bool isOn = true;
        [SerializeField] Light[] lights;
        [Tooltip("Renderer bagian lampu yang memakai material emission.")]
        [SerializeField] Renderer[] emissiveRenderers;
        [SerializeField] Transform lever;
        [SerializeField, Range(0f, 80f)] float leverAngle = 35f;
        [SerializeField] Renderer indicator;
        [SerializeField, ColorUsage(false, true)] Color indicatorOn = new Color(0.2f, 3f, 0.4f);
        [SerializeField, ColorUsage(false, true)] Color indicatorOff = new Color(3f, 0.15f, 0.1f);
        [SerializeField, Range(0f, 2f)] float fadeTime = 0.25f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        float[] onIntensity;
        Color[] onEmission;
        MaterialPropertyBlock block;
        Coroutine fade;

        public bool IsOn => isOn;
        public override string Prompt => isOn ? "Matikan lampu" : "Nyalakan lampu";

        void Awake()
        {
            block = new MaterialPropertyBlock();
            onIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) onIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
            onEmission = new Color[emissiveRenderers.Length];
            for (int i = 0; i < emissiveRenderers.Length; i++)
            {
                var r = emissiveRenderers[i];
                onEmission[i] = r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionId)
                    ? r.sharedMaterial.GetColor(EmissionId) : Color.black;
            }
            ApplyInstant();
        }

        public override void Interact(PlayerInteractor player)
        {
            SetOn(!isOn);
            HUD.Toast($"{displayName}: {(isOn ? "ON" : "OFF")}");
        }

        public void SetOn(bool on)
        {
            if (on == isOn) return;
            // simpan intensitas terkini (mungkin baru diubah di Inspector) sebelum dimatikan
            if (!on)
                for (int i = 0; i < lights.Length; i++)
                    if (lights[i] != null && lights[i].enabled) onIntensity[i] = lights[i].intensity;
            isOn = on;
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Fade(on));
            UpdateSwitchVisual();
        }

        IEnumerator Fade(bool on)
        {
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null && on) { lights[i].enabled = true; lights[i].intensity = 0f; }
            float t = 0f;
            while (t < fadeTime)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.0001f, fadeTime)));
                float level = on ? k : 1f - k;
                for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].intensity = onIntensity[i] * level;
                SetEmission(level);
                yield return null;
            }
            ApplyInstant();
            fade = null;
        }

        void ApplyInstant()
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].enabled = isOn;
                if (isOn) lights[i].intensity = onIntensity[i];
            }
            SetEmission(isOn ? 1f : 0f);
            UpdateSwitchVisual();
        }

        void SetEmission(float level)
        {
            for (int i = 0; i < emissiveRenderers.Length; i++)
            {
                var r = emissiveRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, onEmission[i] * level);
                r.SetPropertyBlock(block);
            }
        }

        void UpdateSwitchVisual()
        {
            if (lever != null) lever.localRotation = Quaternion.Euler(isOn ? -leverAngle : leverAngle, 0f, 0f);
            if (indicator != null)
            {
                indicator.GetPropertyBlock(block);
                block.SetColor(EmissionId, isOn ? indicatorOn : indicatorOff);
                indicator.SetPropertyBlock(block);
            }
        }
    }
}
