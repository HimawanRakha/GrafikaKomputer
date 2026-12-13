using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Links the hologram shader to a user interaction: while the info panel of
    /// <see cref="source"/> is open the hologram dissolves in, otherwise it dissolves out.
    /// </summary>
    public class HologramReveal : MonoBehaviour
    {
        [SerializeField] InfoPoint source;
        [SerializeField] Renderer hologram;
        [SerializeField, Range(0.1f, 3f)] float revealTime = 0.8f;

        static readonly int DissolveId = Shader.PropertyToID("_Dissolve"); // 0 = solid, 1 = gone
        MaterialPropertyBlock block;
        float reveal;

        // Start hidden.
        void Start()
        {
            block = new MaterialPropertyBlock();
            Apply();
        }

        // Move the reveal amount towards the target every frame.
        void Update()
        {
            float target = HUD.IsShowingInfo(source) ? 1f : 0f;
            if (Mathf.Approximately(reveal, target)) return;
            reveal = Mathf.MoveTowards(reveal, target, Time.deltaTime / revealTime);
            Apply();
        }

        // Push the dissolve value through a property block so the material asset stays untouched.
        void Apply()
        {
            if (hologram == null) return;
            hologram.enabled = reveal > 0f;
            hologram.GetPropertyBlock(block);
            block.SetFloat(DissolveId, 1f - reveal);
            hologram.SetPropertyBlock(block);
        }
    }
}
