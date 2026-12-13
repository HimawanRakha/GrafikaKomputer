using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EAS
{
    /// <summary>
    /// Switches between the unoptimized settings ("Before") and the optimized ones ("After")
    /// with the K key, so both can be compared from the same camera position:
    /// 1. shadow distance and cascade count, 2. shadow map resolution, 3. MSAA level,
    /// 4. distance culling of small props (LODGroup) plus baked occlusion culling.
    /// The URP asset is restored when the scene unloads, so the project files keep "Before".
    /// </summary>
    public class OptimizationToggle : MonoBehaviour
    {
        [SerializeField] float shadowDistance = 35f;
        [SerializeField] int shadowCascades = 2;
        [SerializeField] int shadowResolution = 2048;
        [SerializeField] int msaaSamples = 2;

        UniversalRenderPipelineAsset urp;
        float distance0;
        int cascades0, mainRes0, addRes0, msaa0;

        public bool Optimized => SessionState.Optimized;

        // Remember the unoptimized values, then apply the current mode.
        void Start()
        {
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                distance0 = urp.shadowDistance;
                cascades0 = urp.shadowCascadeCount;
                mainRes0 = urp.mainLightShadowmapResolution;
                addRes0 = urp.additionalLightsShadowmapResolution;
                msaa0 = urp.msaaSampleCount;
            }
            Set(SessionState.Optimized);
        }

        void Update()
        {
            if (!InputBridge.Down(GameKey.ToggleOptimization)) return;
            Set(!SessionState.Optimized);
            HUD.Toast($"Optimasi: {(SessionState.Optimized ? "After (ON)" : "Before (OFF)")}");
        }

        // Apply one of the two modes.
        public void Set(bool on)
        {
            SessionState.Optimized = on;
            if (urp != null)
            {
                urp.shadowDistance = on ? shadowDistance : distance0;
                urp.shadowCascadeCount = on ? shadowCascades : cascades0;
                urp.mainLightShadowmapResolution = on ? shadowResolution : mainRes0;
                urp.additionalLightsShadowmapResolution = on ? shadowResolution : addRes0;
                urp.msaaSampleCount = on ? msaaSamples : msaa0;
            }
            foreach (var lod in FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) lod.enabled = on;
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                cam.useOcclusionCulling = on;
        }

        // Restore the asset so Play Mode does not leave it modified.
        void OnDestroy()
        {
            if (urp == null) return;
            urp.shadowDistance = distance0;
            urp.shadowCascadeCount = cascades0;
            urp.mainLightShadowmapResolution = mainRes0;
            urp.additionalLightsShadowmapResolution = addRes0;
            urp.msaaSampleCount = msaa0;
        }
    }
}
