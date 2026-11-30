using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EAS
{
    /// <summary>
    /// Alat bantu eksperimen parameter Inspector (bagian 6 tugas). Empat parameter mewakili
    /// script interaksi, material, lighting, dan post-processing. Nilai A/B diisi di Inspector,
    /// lalu tombol 1-4 menukar satu parameter saja antara A dan B (kondisi pengamatan lain
    /// tetap sama). Tombol 0 mengembalikan nilai awal.
    ///
    /// Material asset dan light diubah langsung (agar terlihat juga di Inspector masing-masing),
    /// lalu dikembalikan otomatis saat keluar Play Mode. Bloom diubah pada salinan runtime
    /// profile. Nilai akhir yang dipilih tetap harus dimasukkan ulang di Edit Mode.
    /// </summary>
    public class ExperimentBench : MonoBehaviour
    {
        [Header("1. Script interaksi — FirstPersonController.moveSpeed")]
        [SerializeField] FirstPersonController player;
        [SerializeField] float speedA = 3f;
        [SerializeField] float speedB = 6f;

        [Header("2. Material — Smoothness (URP Lit _Smoothness)")]
        [SerializeField] Material material;
        [SerializeField, Range(0f, 1f)] float smoothnessA = 0.2f;
        [SerializeField, Range(0f, 1f)] float smoothnessB = 0.8f;

        [Header("3. Lighting — Light.intensity")]
        [SerializeField] Light targetLight;
        [SerializeField] float intensityA = 3f;
        [SerializeField] float intensityB = 12f;

        [Header("4. Post-processing — Bloom.intensity")]
        [SerializeField] Volume volume;
        [SerializeField] float bloomA = 0.2f;
        [SerializeField] float bloomB = 1.5f;

        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        float speed0, smooth0, intensity0, bloom0;
        readonly int[] state = { 0, 0, 0, 0 }; // 0 = awal, 1 = A, 2 = B
        Bloom bloom;
        bool captured;

        void Start()
        {
            if (player != null) speed0 = player.MoveSpeed;
            if (material != null && material.HasProperty(SmoothnessId)) smooth0 = material.GetFloat(SmoothnessId);
            if (targetLight != null) intensity0 = targetLight.intensity;
            if (volume != null && volume.profile.TryGet(out bloom)) bloom0 = bloom.intensity.value;
            captured = true;
        }

        void Update()
        {
            if (InputBridge.Down(GameKey.Exp1)) Step(0);
            if (InputBridge.Down(GameKey.Exp2)) Step(1);
            if (InputBridge.Down(GameKey.Exp3)) Step(2);
            if (InputBridge.Down(GameKey.Exp4)) Step(3);
            if (InputBridge.Down(GameKey.ExpReset)) { RestoreAll(); HUD.Toast("Eksperimen: nilai awal dikembalikan"); }
        }

        void Step(int i)
        {
            state[i] = state[i] == 1 ? 2 : 1;
            bool a = state[i] == 1;
            switch (i)
            {
                case 0: if (player != null) player.MoveSpeed = a ? speedA : speedB; break;
                case 1: if (material != null) material.SetFloat(SmoothnessId, a ? smoothnessA : smoothnessB); break;
                case 2: if (targetLight != null) targetLight.intensity = a ? intensityA : intensityB; break;
                case 3: if (bloom != null) { bloom.intensity.overrideState = true; bloom.intensity.value = a ? bloomA : bloomB; } break;
            }
            HUD.Toast(Line(i));
        }

        public int Count => 4;

        public string Line(int i)
        {
            string tag = state[i] == 0 ? "awal" : state[i] == 1 ? "A" : "B";
            switch (i)
            {
                case 0: return $"[1] Kecepatan player  A={speedA} / B={speedB}  -> {(player != null ? player.MoveSpeed : 0f):0.##} ({tag})";
                case 1: return $"[2] Smoothness {(material != null ? material.name : "-")}  A={smoothnessA} / B={smoothnessB}  -> {(material != null && material.HasProperty(SmoothnessId) ? material.GetFloat(SmoothnessId) : 0f):0.##} ({tag})";
                case 2: return $"[3] Intensity {(targetLight != null ? targetLight.name : "-")}  A={intensityA} / B={intensityB}  -> {(targetLight != null ? targetLight.intensity : 0f):0.##} ({tag})";
                default: return $"[4] Bloom Intensity  A={bloomA} / B={bloomB}  -> {(bloom != null ? bloom.intensity.value : 0f):0.##} ({tag})";
            }
        }

        void RestoreAll()
        {
            if (!captured) return;
            if (player != null) player.MoveSpeed = speed0;
            if (material != null && material.HasProperty(SmoothnessId)) material.SetFloat(SmoothnessId, smooth0);
            if (targetLight != null) targetLight.intensity = intensity0;
            if (bloom != null) bloom.intensity.value = bloom0;
            for (int i = 0; i < state.Length; i++) state[i] = 0;
        }

        // material adalah asset: kembalikan supaya eksperimen tidak tersimpan tanpa sengaja
        void OnDestroy()
        {
            if (captured && material != null && material.HasProperty(SmoothnessId)) material.SetFloat(SmoothnessId, smooth0);
        }
    }
}
