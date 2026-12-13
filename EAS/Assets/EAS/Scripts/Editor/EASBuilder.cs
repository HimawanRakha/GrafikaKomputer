using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EAS.EditorTools
{
    /// <summary>
    /// Membangun seluruh isi Final Project pekan 13 dari aset di Assets/EAS:
    ///   menu  EAS > 1. Build Everything
    /// 1. Memastikan project memakai URP (HDR, soft shadow, additional light shadow, SSAO).
    /// 2. Membuat material URP Lit (kayu, batu, beton, logam, emission, aset PBR).
    /// 3. Membuat prefab dari model FBX Blender + collider + light + komponen interaksi.
    /// 4. Menyusun scene EAS_Day dan EAS_Night (layout identik, lighting & post-processing berbeda).
    /// Bagian yang dipakai berulang (lampu, pohon, peti, pagar, rak) adalah prefab.
    ///
    /// Builder hanya untuk setup awal. Setelah itu scene, material, dan profile boleh diubah
    /// manual di Inspector; menjalankan builder lagi akan menimpa scene (bukan material).
    /// </summary>
    public static class EASBuilder
    {
        const string Root = "Assets/EAS";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string SettingsDir = Root + "/Settings";
        const string TexDir = Root + "/Textures";
        const string ModelDir = Root + "/Models";
        const string ShaderDir = Root + "/Shaders";
        public const string DayScene = SceneDir + "/EAS_Day.unity";
        public const string NightScene = SceneDir + "/EAS_Night.unity";

        enum Ambience { Day, Night }

        // ------------------------------------------------------------------------------- menu
        [MenuItem("EAS/1. Build Everything (URP, Material, Prefab, Scene Day & Night)", false, 0)]
        public static void BuildEverything()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                Progress("Folder & import settings", 0.02f);
                EnsureFolders();
                ReimportAssets();
                Progress("URP pipeline", 0.1f);
                var ao = EnsureUrp();
                Progress("Material", 0.2f);
                var mats = BuildMaterials();
                var profiles = BuildProfiles();
                Progress("Prefab", 0.35f);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var prefabs = BuildPrefabs(mats);
                Progress("Scene Day", 0.55f);
                BuildScene(Ambience.Day, mats, prefabs, profiles, ao);
                Progress("Scene Night", 0.8f);
                BuildScene(Ambience.Night, mats, prefabs, profiles, ao);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(DayScene, true), new EditorBuildSettingsScene(NightScene, true) };
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(DayScene);
                Debug.Log("[EAS] Selesai. Scene EAS_Day & EAS_Night siap. Jalankan 'EAS > 3. Bake Lighting Day & Night' untuk baked/mixed lighting.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("EAS/2. Bake Lighting (scene aktif)", false, 20)]
        static void BakeActive()
        {
            Lightmapping.BakeAsync();
        }

        [MenuItem("EAS/3. Bake Lighting Day & Night (berurutan)", false, 21)]
        static void BakeBoth()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in new[] { DayScene, NightScene })
            {
                var scene = EditorSceneManager.OpenScene(path);
                Debug.Log($"[EAS] Bake {path} ...");
                Lightmapping.Bake();
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log("[EAS] Bake Day & Night selesai.");
        }

        [MenuItem("EAS/4. Hapus hasil bake (scene aktif)", false, 22)]
        static void ClearBake()
        {
            Lightmapping.Clear();
            Lightmapping.ClearDiskCache();
        }

        [MenuItem("EAS/Buka Scene Day", false, 40)]
        static void OpenDay() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(DayScene); }

        [MenuItem("EAS/Buka Scene Night", false, 41)]
        static void OpenNight() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(NightScene); }

        static void Progress(string info, float t) => EditorUtility.DisplayProgressBar("EAS Builder", info, t);

        static void EnsureFolders()
        {
            foreach (var dir in new[] { MatDir, PrefabDir, SceneDir, SettingsDir })
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                string parent = dir.Substring(0, dir.LastIndexOf('/'));
                AssetDatabase.CreateFolder(parent, dir.Substring(dir.LastIndexOf('/') + 1));
            }
        }

        static void ReimportAssets()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(p) is TextureImporter ti && EASImportRules.ApplyTexture(ti, p)) ti.SaveAndReimport();
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(p) is ModelImporter mi && EASImportRules.ApplyModel(mi)) mi.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------------------- URP
        static ScriptableRendererFeature EnsureUrp()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear; // PBR and HDR lighting assume linear space
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
            {
                string rdPath = SettingsDir + "/EAS_UniversalRenderer.asset";
                var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rdPath);
                if (rd == null)
                {
                    rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rd, rdPath);
                }
                var rdSo = new SerializedObject(rd);
                var ppd = rdSo.FindProperty("postProcessData");
                if (ppd != null && ppd.objectReferenceValue == null)
                {
                    ppd.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                    rdSo.ApplyModifiedPropertiesWithoutUndo();
                }
                string aPath = SettingsDir + "/EAS_URP.asset";
                asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(aPath);
                if (asset == null)
                {
                    asset = UniversalRenderPipelineAsset.Create(rd);
                    AssetDatabase.CreateAsset(asset, aPath);
                }
                GraphicsSettings.defaultRenderPipeline = asset;
                Debug.Log("[EAS] URP asset dibuat dan dipasang di Graphics Settings.");
            }

            // semua quality level memakai asset yang sama supaya hasil konsisten
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);

            var so = new SerializedObject(asset);
            SetBool(so, "m_SupportsHDR", true);
            SetInt(so, "m_MSAA", 4);
            SetFloat(so, "m_ShadowDistance", 70f);
            SetInt(so, "m_ShadowCascadeCount", 4);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetInt(so, "m_MainLightShadowmapResolution", 4096);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetInt(so, "m_AdditionalLightsRenderingMode", 1); // per pixel
            SetInt(so, "m_AdditionalLightsPerObjectLimit", 8);
            SetBool(so, "m_AdditionalLightShadowsSupported", true);
            SetInt(so, "m_AdditionalLightsShadowmapResolution", 4096);
            SetBool(so, "m_MixedLightingSupported", true);
            SetBool(so, "m_RequireDepthTexture", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            var list = new SerializedObject(asset).FindProperty("m_RendererDataList");
            var rendererData = list != null && list.arraySize > 0 ? list.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData : null;
            return rendererData != null ? EnsureSsao(rendererData) : null;
        }

        static ScriptableRendererFeature EnsureSsao(ScriptableRendererData rd)
        {
            var existing = rd.rendererFeatures.FirstOrDefault(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            ScriptableRendererFeature feature = existing;
            if (feature == null)
            {
                var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (type == null) { Debug.LogWarning("[EAS] Tipe SSAO tidak ditemukan, tambahkan manual di Renderer asset."); return null; }
                feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                feature.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(feature, rd);
                AssetDatabase.SaveAssets();
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                var so = new SerializedObject(rd);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                if (map != null)
                {
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[EAS] Renderer feature Screen Space Ambient Occlusion ditambahkan.");
            }
            feature.SetActive(true);
            var fso = new SerializedObject(feature);
            SetFloat(fso, "m_Settings.Intensity", 1.8f);
            SetFloat(fso, "m_Settings.Radius", 0.3f);
            SetFloat(fso, "m_Settings.DirectLightingStrength", 0.35f);
            fso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rd);
            AssetDatabase.SaveAssets();
            return feature;
        }

        // ------------------------------------------------------------------------------- material
        class MatSet
        {
            public readonly Dictionary<string, Material> ByKey = new Dictionary<string, Material>();
            public Material Grass, Stone, Concrete, MetalPlate, LampGlowOff, SkyDay, SkyNight;
            public Material Hologram, Dust, Firefly, Spark;
            public Material this[string key] => ByKey[key];
        }

        static MatSet BuildMaterials()
        {
            var m = new MatSet();
            // tiga karakter utama: kayu (dielektrik, agak kasar), batu (sangat kasar), logam (metallic, halus)
            m.ByKey["wood"] = Lit("M_Wood", Color.white, 0f, 1f, "Wood", 1f, 1f);
            m.Stone = Lit("M_Stone", Color.white, 0f, 1f, "Stone", 1f, 1.2f);
            m.Concrete = Lit("M_Concrete", Color.white, 0f, 1f, "Concrete", 1f, 1f);
            m.MetalPlate = Lit("M_MetalPlate", Color.white, 1f, 1f, "MetalPlate", 1f, 0.8f);
            m.Grass = Lit("M_Grass", Color.white, 0f, 1f, "Grass", 0.5f, 0.8f);

            m.ByKey["metal"] = Lit("M_Metal_Steel", new Color(0.78f, 0.79f, 0.8f), 1f, 0.72f);
            m.ByKey["metal_dark"] = Lit("M_Metal_Dark", new Color(0.09f, 0.1f, 0.11f), 0.8f, 0.5f);
            m.ByKey["paint"] = Lit("M_Paint_Orange", new Color(0.9f, 0.42f, 0.07f), 0.15f, 0.55f);
            m.ByKey["door"] = Lit("M_Paint_Door", new Color(0.17f, 0.29f, 0.37f), 0.3f, 0.5f);
            m.ByKey["barrel"] = Lit("M_Paint_Barrel", new Color(0.5f, 0.09f, 0.06f), 0.35f, 0.45f);
            m.ByKey["pod"] = Lit("M_Pod_Paint", new Color(0.92f, 0.92f, 0.92f), 0.5f, 0.8f);
            m.ByKey["switch"] = Lit("M_Plastic_Red", new Color(0.65f, 0.08f, 0.06f), 0f, 0.6f);
            m.ByKey["bark"] = Lit("M_Bark", new Color(0.24f, 0.15f, 0.09f), 0f, 0.15f);
            m.ByKey["leaves"] = Lit("M_Leaves", new Color(0.13f, 0.33f, 0.1f), 0f, 0.25f);

            // emission (warna HDR: intensitas > 1 supaya kena Bloom)
            m.ByKey["glow"] = Lit("M_Emission_LampWarm", new Color(1f, 0.92f, 0.8f), 0f, 0.5f, emission: new Color(1f, 0.78f, 0.5f) * 5f);
            m.LampGlowOff = Lit("M_Emission_LampOff", new Color(0.75f, 0.72f, 0.66f), 0f, 0.6f);
            m.ByKey["glow_cyan"] = Graph("M_Emission_Cyan", "SG_EmissionPulse");
            m.ByKey["glow_cyan"].SetColor("_EmissionColor", new Color(0.2f, 0.85f, 1f) * 3f);
            m.ByKey["glow_cyan"].SetFloat("_PulseSpeed", 2.5f);
            m.ByKey["glow_cyan"].SetFloat("_PulseMin", 0.25f);
            m.Hologram = Graph("M_Hologram", "SG_Hologram");
            m.Hologram.SetColor("_Color", new Color(0.2f, 0.85f, 1f) * 0.8f);
            m.Hologram.SetFloat("_ScanDensity", 120f);
            m.Hologram.SetFloat("_ScanSpeed", 3f);
            m.Hologram.SetFloat("_Dissolve", 0f);
            m.Dust = Particle("M_Particle_Dust", new Color(1f, 0.95f, 0.85f, 0.35f));
            m.Firefly = Particle("M_Particle_Firefly", new Color(3f, 4f, 1f, 1f));
            m.Spark = Particle("M_Particle_Spark", new Color(4f, 4f, 4f, 1f));
            m.ByKey["led"] = Lit("M_Emission_LED", new Color(0.1f, 0.6f, 0.15f), 0f, 0.6f, emission: new Color(0.2f, 3f, 0.4f));
            m.ByKey["screen"] = Lit("M_Emission_Screen", Color.black, 0f, 0.9f, emission: Color.white * 2.2f, emissionTex: "T_Screen_Emission");
            m.ByKey["sign"] = Lit("M_Emission_Sign", Color.black, 0f, 0.6f, emission: Color.white * 3f, emissionTex: "T_Sign_Emission", bakedEmissive: true);

            // aset PBR dari pertemuan sebelumnya
            m.ByKey["crate"] = Lit("M_SciFiCrate", Color.white, 1f, 1f, "SciFiCrate", 1f, 1f, emission: Color.white * 2.5f, emissionTex: "T_SciFiCrate_Emission", keepUv: true);
            m.ByKey["toolbox"] = Lit("M_MetalToolbox", Color.white, 1f, 1f, "Toolbox", 1f, 1f, occlusion: "T_Toolbox_AO", keepUv: true);

            m.SkyDay = Sky("M_Sky_Day", 1.25f, new Color(0.5f, 0.55f, 0.65f), new Color(0.37f, 0.35f, 0.32f), 0.95f);
            m.SkyNight = Sky("M_Sky_Night", 0.09f, new Color(0.2f, 0.25f, 0.45f), new Color(0.03f, 0.03f, 0.04f), 0.45f);
            return m;
        }

        static Material Lit(string name, Color baseColor, float metallic, float smoothness, string texSet = null, float tiling = 1f,
            float normalScale = 1f, Color? emission = null, string emissionTex = null, bool bakedEmissive = false, string occlusion = null, bool keepUv = false)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;

            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness); // dengan MetallicSmoothness map, nilai ini menjadi pengali alpha map
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetFloat("_WorkflowMode", 1f);

            Texture2D baseMap = null, normal = null, mask = null;
            if (texSet != null)
            {
                baseMap = Tex($"T_{texSet}_BaseColor");
                normal = Tex($"T_{texSet}_Normal");
                mask = Tex($"T_{texSet}_MetallicSmoothness");
            }
            m.SetTexture("_BaseMap", baseMap);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", normalScale);
            Keyword(m, "_NORMALMAP", normal != null);
            m.SetTexture("_MetallicGlossMap", mask);
            Keyword(m, "_METALLICSPECGLOSSMAP", mask != null);
            var ao = occlusion != null ? Tex(occlusion) : null;
            m.SetTexture("_OcclusionMap", ao);
            m.SetFloat("_OcclusionStrength", 1f);
            Keyword(m, "_OCCLUSIONMAP", ao != null);
            m.SetTextureScale("_BaseMap", Vector2.one * (keepUv ? 1f : tiling));

            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.SetTexture("_EmissionMap", emissionTex != null ? Tex(emissionTex) : null);
                Keyword(m, "_EMISSION", true);
                // URP keeps _EMISSION only for Realtime/Baked emissive; realtime GI is off, so Realtime adds no light
                m.globalIlluminationFlags = bakedEmissive ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.SetTexture("_EmissionMap", null);
                Keyword(m, "_EMISSION", false);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // Material that uses one of the two Shader Graph files.
        static Material Graph(string name, string graph)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{ShaderDir}/{graph}.shadergraph");
            if (shader == null) throw new System.Exception($"[EAS] {ShaderDir}/{graph}.shadergraph belum ter-import");
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Additive URP particle material using Unity's built-in soft dot texture.
        static Material Particle(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f); // transparent
            m.SetFloat("_Blend", 2f);   // additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Sky(string name, float exposure, Color tint, Color ground, float thickness)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Skybox/Procedural");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Exposure", exposure);
            m.SetColor("_SkyTint", tint);
            m.SetColor("_GroundColor", ground);
            m.SetFloat("_AtmosphereThickness", thickness);
            m.SetFloat("_SunSize", 0.04f);
            m.SetFloat("_SunSizeConvergence", 5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        static void Keyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }

        // ------------------------------------------------------------------------------- volume profile
        class Profiles { public VolumeProfile Day, Night, Dof; }

        static Profiles BuildProfiles()
        {
            var p = new Profiles { Day = Profile("VP_Day"), Night = Profile("VP_Night"), Dof = Profile("VP_DepthOfField") };

            Comp<Tonemapping>(p.Day).mode.Override(TonemappingMode.ACES);
            var caD = Comp<ColorAdjustments>(p.Day);
            caD.postExposure.Override(0.15f);
            caD.contrast.Override(10f);
            caD.saturation.Override(10f);
            caD.colorFilter.Override(Color.white);
            var bD = Comp<Bloom>(p.Day);
            bD.intensity.Override(0.35f);
            bD.threshold.Override(1.1f);
            bD.scatter.Override(0.65f);
            var vD = Comp<Vignette>(p.Day);
            vD.intensity.Override(0.18f);
            vD.smoothness.Override(0.4f);
            Comp<WhiteBalance>(p.Day).temperature.Override(4f);

            Comp<Tonemapping>(p.Night).mode.Override(TonemappingMode.ACES);
            var caN = Comp<ColorAdjustments>(p.Night);
            caN.postExposure.Override(0.5f);
            caN.contrast.Override(14f);
            caN.saturation.Override(-8f);
            caN.colorFilter.Override(new Color(0.92f, 0.96f, 1.06f));
            var bN = Comp<Bloom>(p.Night);
            bN.intensity.Override(0.9f);
            bN.threshold.Override(0.95f);
            bN.scatter.Override(0.72f);
            bN.tint.Override(new Color(1f, 0.93f, 0.84f));
            var vN = Comp<Vignette>(p.Night);
            vN.intensity.Override(0.3f);
            vN.smoothness.Override(0.45f);
            Comp<WhiteBalance>(p.Night).temperature.Override(-8f);

            var dof = Comp<DepthOfField>(p.Dof);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(2.5f);
            dof.focalLength.Override(55f);
            dof.aperture.Override(2.8f);

            foreach (var vp in new[] { p.Day, p.Night, p.Dof }) EditorUtility.SetDirty(vp);
            AssetDatabase.SaveAssets();
            return p;
        }

        static VolumeProfile Profile(string name)
        {
            string path = $"{SettingsDir}/{name}.asset";
            var vp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (vp == null)
            {
                vp = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(vp, path);
            }
            return vp;
        }

        static T Comp<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T c))
            {
                c = profile.Add<T>(false);
                c.name = typeof(T).Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            c.active = true;
            EditorUtility.SetDirty(c);
            return c;
        }

        // ------------------------------------------------------------------------------- prefab
        class PrefabSet
        {
            public GameObject Workbench, LampPost, CeilingLamp, Terminal, Shelf, Barrel, WoodCrate, Tree, Fence,
                Signboard, HoverPod, Door, WallSwitch, SciFiCrate, Toolbox, Player;
        }

        static PrefabSet BuildPrefabs(MatSet mats)
        {
            var p = new PrefabSet();
            p.Workbench = MakePrefab("Workbench", mats, FitBox);
            p.Shelf = MakePrefab("Shelf", mats, FitBox);
            p.Barrel = MakePrefab("Barrel", mats, go =>
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.center = new Vector3(0, 0.45f, 0); c.radius = 0.31f; c.height = 0.9f;
            });
            p.WoodCrate = MakePrefab("WoodCrate", mats, FitBox);
            p.Fence = MakePrefab("FencePanel", mats, FitBox);
            p.Tree = MakePrefab("Tree", mats, go =>
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.center = new Vector3(0, 1.2f, 0); c.radius = 0.2f; c.height = 2.4f;
            });

            p.LampPost = MakePrefab("LampPost", mats, go =>
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = new Vector3(0, 1.7f, 0); c.size = new Vector3(0.4f, 3.4f, 0.4f);
                var light = AddLight(go, "Spot Light", LightType.Spot, LocalOf(go, Find(go, "LightAnchor")), Quaternion.Euler(90, 0, 0));
                light.range = 11f; light.spotAngle = 100f; light.innerSpotAngle = 55f; light.intensity = 10f;
                light.color = new Color(1f, 0.76f, 0.48f); light.shadows = LightShadows.Soft;
                light.lightmapBakeType = LightmapBakeType.Mixed;
            });

            p.CeilingLamp = MakePrefab("CeilingLamp", mats, go =>
            {
                var light = AddLight(go, "Point Light", LightType.Point, LocalOf(go, Find(go, "LightAnchor")), Quaternion.identity);
                light.range = 8f; light.intensity = 8f; light.color = new Color(1f, 0.9f, 0.78f);
                light.shadows = LightShadows.Soft;
                light.lightmapBakeType = LightmapBakeType.Realtime; // realtime: bisa dimatikan penuh lewat saklar
            });

            p.Terminal = MakePrefab("Terminal", mats, go =>
            {
                FitBox(go);
                var screen = RendererByKey(go, "screen");
                Vector3 front = FrontLocal(go, "_Front");
                Vector3 screenCenter = screen != null ? go.transform.InverseTransformPoint(screen.bounds.center) : new Vector3(0, 1.5f, 0);
                var light = AddLight(go, "Screen Fill Light (Baked)", LightType.Point, screenCenter + front * 0.45f, Quaternion.identity);
                light.range = 3f; light.intensity = 1.5f; light.color = new Color(0.3f, 0.85f, 1f);
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Baked; // contoh light Baked: hanya terlihat setelah bake
                var info = go.AddComponent<InfoPoint>();
                SetString(info, "displayName", "Terminal Kontrol");
                SetString(info, "title", "Terminal Kontrol Outpost-13");
                SetString(info, "body",
                    "Layar memakai material emission M_Emission_Screen (texture T_Screen_Emission, intensitas HDR 2.2) sehingga ikut terkena Bloom.\n\n" +
                    "Emission hanya membuat permukaan tampak bercahaya, tidak menerangi objek lain. Karena itu ditambahkan Point Light cyan (mode Baked) di depan layar agar meja terminal ikut terang setelah lighting di-bake.\n\n" +
                    "Tekan N atau gunakan panel di dinding belakang untuk berpindah suasana Day / Night.");
                SetRef(info, "highlightRenderer", screen);
            });

            p.SciFiCrate = MakePrefab("SciFiCrate", mats, go =>
            {
                FitBox(go);
                var info = go.AddComponent<InfoPoint>();
                SetString(info, "displayName", "Sci-Fi Crate");
                SetString(info, "title", "Sci-Fi Crate — model buatan Kelompok 1");
                SetString(info, "body",
                    "Dimodelkan di Blender pada Pertemuan 9 (hard-surface) lalu diberi UV dan material PBR pada Pertemuan 10.\n\n" +
                    "Ukuran asli 4 m diperkecil 0,3x saat ekspor FBX agar proporsional dengan player setinggi 1,8 m; pivot dipindah ke tengah-bawah.\n\n" +
                    "Material URP Lit: Base Map, Normal Map, MetallicSmoothness (metallic di R, 1 - roughness di A), dan Emission untuk garis cyan.");
                SetRef(info, "highlightRenderer", RendererByKey(go, "crate"));
            });

            p.Toolbox = MakePrefab("MetalToolbox", mats, go =>
            {
                FitBox(go);
                var info = go.AddComponent<InfoPoint>();
                SetString(info, "displayName", "Metal Toolbox");
                SetString(info, "title", "Metal Toolbox — aset eksternal Poly Haven (CC0)");
                SetString(info, "body",
                    "Sumber: polyhaven.com, lisensi CC0. Map asli: diffuse, roughness, metal, normal (OpenGL), AO.\n\n" +
                    "Untuk URP Lit, roughness dibalik menjadi smoothness lalu dipaket bersama metallic ke satu texture (R = metallic, A = smoothness). Normal map OpenGL langsung cocok dengan Unity; AO dipasang di Occlusion Map.");
            });

            p.Signboard = MakePrefab("Signboard", mats, go =>
            {
                foreach (float x in new[] { -1.1f, 1.1f })
                {
                    var c = go.AddComponent<BoxCollider>();
                    c.center = new Vector3(x, 1.3f, 0); c.size = new Vector3(0.16f, 2.6f, 0.16f);
                }
                var top = go.AddComponent<BoxCollider>();
                top.center = new Vector3(0, 2.25f, 0); top.size = new Vector3(2.5f, 0.72f, 0.12f);
                var light = AddLight(go, "Sign Light", LightType.Point, LocalOf(go, Find(go, "LightAnchor")), Quaternion.identity);
                light.range = 5f; light.intensity = 2.5f; light.color = new Color(1f, 0.6f, 0.25f);
                light.shadows = LightShadows.None; light.lightmapBakeType = LightmapBakeType.Mixed;
            });

            p.HoverPod = MakePrefab("HoverPod", mats, go =>
            {
                FitBox(go);
                var cc = go.AddComponent<ColorChanger>();
                SetString(cc, "displayName", "Paint Booth — Hover Pod");
                SetRefs(cc, "targets", go.GetComponentsInChildren<Renderer>().Where(r => KeyOf(r) == "pod").Cast<Object>().ToArray());
                go.AddComponent<Rotator>();
            });

            p.Door = MakePrefab("Door", mats, go =>
            {
                FitBox(go);
                var door = go.AddComponent<Door>();
                SetString(door, "displayName", "Pintu Workshop");
                SetRef(door, "hinge", go.transform);
                SetRef(door, "statusStrip", RendererByKey(go, "glow_cyan"));
            });

            p.WallSwitch = MakePrefab("WallSwitch", mats, go => FitBox(go, 0.04f));
            p.Player = BuildPlayerPrefab();
            AssetDatabase.SaveAssets();
            return p;
        }

        static GameObject MakePrefab(string model, MatSet mats, System.Action<GameObject> extra)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{model}.fbx");
            if (src == null) throw new System.Exception($"[EAS] {ModelDir}/{model}.fbx tidak ditemukan. Jalankan EAS/blender/build_eas_props.py dulu.");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            go.name = "P_" + model;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                string key = KeyOf(r);
                if (key != null && mats.ByKey.TryGetValue(key, out var mat)) r.sharedMaterial = mat;
                else Debug.LogWarning($"[EAS] Tidak ada material untuk '{r.name}'");
            }
            extra?.Invoke(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/P_{model}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject BuildPlayerPrefab()
        {
            var player = new GameObject("P_Player");
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 45f; cc.skinWidth = 0.04f;
            player.AddComponent<AudioListener>();

            var pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(player.transform, false);
            pivot.transform.localPosition = new Vector3(0, 1.62f, 0);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(pivot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f;
            ConfigureUrpCamera(cam);

            var fpc = player.AddComponent<FirstPersonController>();
            SetRef(fpc, "cameraPivot", pivot.transform);
            var interactor = player.AddComponent<PlayerInteractor>();
            SetRef(interactor, "viewCamera", cam);

            var prefab = PrefabUtility.SaveAsPrefabAsset(player, $"{PrefabDir}/P_Player.prefab");
            Object.DestroyImmediate(player);
            return prefab;
        }

        static void ConfigureUrpCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
        }

        static Light AddLight(GameObject parent, string name, LightType type, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var light = go.AddComponent<Light>();
            light.type = type;
            return light;
        }

        // ------------------------------------------------------------------------------- scene
        static void BuildScene(Ambience amb, MatSet mats, PrefabSet pf, Profiles profiles, ScriptableRendererFeature ao)
        {
            bool night = amb == Ambience.Night;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var env = Group("Environment");
            var props = Group("Props");
            var inter = Group("Interactables");
            var lighting = Group("Lighting");
            var post = Group("PostProcessing");
            var cams = Group("Cameras");
            var systems = Group("Systems");

            BuildEnvironment(env, mats);

            // ---------------- props eksterior (prefab dipakai berulang)
            var gate = Place(pf.Signboard, Sub(props, "Gate & Sign"), new Vector3(0, 0.03f, -11.5f), Vector3.back);
            var lampParent = Sub(props, "Lamp Posts");
            var lampPosts = new List<GameObject>();
            foreach (var pos in new[] { new Vector3(-1.9f, 0, -14.5f), new Vector3(1.9f, 0, -8.5f), new Vector3(-1.9f, 0, -2.5f), new Vector3(3.6f, 0, 2.2f), new Vector3(-3.6f, 0, 2.2f) })
                lampPosts.Add(Place(pf.LampPost, lampParent, pos, new Vector3(-Mathf.Sign(pos.x), 0, 0), anchor: "LightAnchor"));

            var trees = Sub(props, "Trees");
            var rng = new System.Random(13);
            foreach (var t in new[] { new Vector2(-6.5f, -10f), new Vector2(7f, -12.5f), new Vector2(-9.5f, -3f), new Vector2(11f, 1.5f), new Vector2(-12f, 9f),
                         new Vector2(12.5f, 12f), new Vector2(-5f, -19.5f), new Vector2(11f, -20.5f), new Vector2(14.5f, -5f), new Vector2(0.5f, 21f),
                         new Vector2(-8.5f, 20.5f), new Vector2(9.5f, 20f), new Vector2(-15f, -12f), new Vector2(17f, 6f), new Vector2(-17f, 2f) })
            {
                var tree = Place(pf.Tree, trees, new Vector3(t.x, 0, t.y), Quaternion.Euler(0, rng.Next(0, 360), 0) * Vector3.forward);
                tree.transform.localScale = Vector3.one * (0.85f + (float)rng.NextDouble() * 0.45f);
            }

            var fences = Sub(props, "Fence");
            foreach (float x in new[] { -3f, -1f, 1f, 3f })
                Place(pf.Fence, fences, new Vector3(x, 0, -19f), Vector3.forward);
            foreach (float side in new[] { -1f, 1f })
                foreach (float z in new[] { -17.5f, -15.5f, -13.5f })
                    Place(pf.Fence, fences, new Vector3(side * 4.2f, 0, z), new Vector3(-side, 0, 0));

            var yard = Sub(props, "Yard Storage");
            Place(pf.Barrel, yard, new Vector3(-2.4f, 0.03f, 3.1f), Vector3.back);
            Place(pf.Barrel, yard, new Vector3(-2.9f, 0.03f, 2.5f), Vector3.left);
            Place(pf.WoodCrate, yard, new Vector3(9.4f, 0, 5.2f), Vector3.left);
            Place(pf.WoodCrate, yard, new Vector3(9.4f, 0, 6.1f), Quaternion.Euler(0, 12, 0) * Vector3.left);
            Place(pf.WoodCrate, yard, new Vector3(9.4f, 0.8f, 5.6f), Quaternion.Euler(0, -8, 0) * Vector3.left);
            Place(pf.SciFiCrate, yard, new Vector3(9.6f, 0, 8.6f), Vector3.left);

            // ---------------- props interior
            const float floorY = 0.05f;
            var shop = Sub(props, "Workshop Interior");
            Place(pf.Workbench, shop, new Vector3(-5.6f, floorY, 15.35f), Vector3.back);
            Place(pf.Workbench, shop, new Vector3(-3.2f, floorY, 15.35f), Vector3.back);
            foreach (float z in new[] { 5.2f, 10f, 14.8f })
                Place(pf.Shelf, shop, new Vector3(7.55f, floorY, z), Vector3.left);
            Place(pf.SciFiCrate, shop, new Vector3(-7.2f, floorY, 7.5f), Vector3.right);
            Place(pf.SciFiCrate, shop, new Vector3(-7.2f, floorY, 12.5f), Vector3.right);
            Place(pf.WoodCrate, shop, new Vector3(-7.35f, floorY, 15.3f), Vector3.right);
            Place(pf.WoodCrate, shop, new Vector3(-7.35f, floorY + 0.8f, 15.3f), Quaternion.Euler(0, 10, 0) * Vector3.right);
            Place(pf.Barrel, shop, new Vector3(-7.3f, floorY, 4.8f), Vector3.right);
            Place(pf.Barrel, shop, new Vector3(-6.6f, floorY, 4.7f), Vector3.right);
            Place(pf.Toolbox, shop, new Vector3(-5.2f, floorY + 0.92f, 15.25f), Quaternion.Euler(0, 8, 0) * Vector3.back);
            Place(pf.Toolbox, shop, new Vector3(7.55f, floorY + 0.715f, 10f), Vector3.left);

            // ---------------- interactables
            var doorGo = PlaceCentered(pf.Door, inter, new Vector3(0, floorY, 4f), Vector3.back);
            var terminal = Place(pf.Terminal, inter, new Vector3(2.6f, floorY, 15.3f), Vector3.back);
            var pod = Place(pf.HoverPod, inter, new Vector3(0, floorY, 10f), Vector3.back);
            var lampSwitchGo = Place(pf.WallSwitch, inter, new Vector3(1.3f, 1.35f, 4.17f), Vector3.forward, "Saklar Lampu Workshop");
            var ambSwitchGo = Place(pf.WallSwitch, inter, new Vector3(5f, 1.35f, 15.83f), Vector3.back, "Panel Suasana Day-Night");

            var ceiling = Sub(lighting, "Workshop Ceiling Lamps");
            var ceilingLamps = new List<GameObject>();
            foreach (var pos in new[] { new Vector3(-4, 4.2f, 7), new Vector3(4, 4.2f, 7), new Vector3(-4, 4.2f, 13), new Vector3(4, 4.2f, 13) })
                ceilingLamps.Add(Place(pf.CeilingLamp, ceiling, pos, Vector3.forward));

            var lampSwitch = lampSwitchGo.AddComponent<LightSwitch>();
            SetString(lampSwitch, "displayName", "Lampu Workshop");
            SetRefs(lampSwitch, "lights", ceilingLamps.Select(l => (Object)l.GetComponentInChildren<Light>()).ToArray());
            SetRefs(lampSwitch, "emissiveRenderers", ceilingLamps.Select(l => (Object)RendererByKey(l, "glow")).ToArray());
            SetRef(lampSwitch, "lever", FindTransform(lampSwitchGo, "Lever__switch"));
            SetRef(lampSwitch, "indicator", RendererByKey(lampSwitchGo, "led"));

            // ---------------- main / local lights
            var sunGo = new GameObject(night ? "Moon (Directional, Mixed)" : "Sun (Directional, Mixed)");
            sunGo.transform.SetParent(lighting, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.shadows = LightShadows.Soft;
            if (night)
            {
                sunGo.transform.rotation = Quaternion.Euler(38f, 160f, 0f);
                sun.color = new Color(0.55f, 0.66f, 1f); sun.intensity = 0.22f; sun.shadowStrength = 0.65f;
            }
            else
            {
                sunGo.transform.rotation = Quaternion.Euler(46f, 22f, 0f);
                sun.color = new Color(1f, 0.956f, 0.88f); sun.intensity = 1.5f; sun.shadowStrength = 0.9f;
            }

            var podSpotGo = new GameObject("Paint Booth Spot (Realtime)");
            podSpotGo.transform.SetParent(lighting, false);
            podSpotGo.transform.SetPositionAndRotation(new Vector3(0, 4.05f, 10f), Quaternion.Euler(90, 0, 0));
            var podSpot = podSpotGo.AddComponent<Light>();
            podSpot.type = LightType.Spot; podSpot.range = 7f; podSpot.spotAngle = 55f; podSpot.innerSpotAngle = 30f;
            podSpot.intensity = night ? 10f : 8f; podSpot.color = new Color(1f, 0.97f, 0.92f);
            podSpot.shadows = LightShadows.Soft; podSpot.lightmapBakeType = LightmapBakeType.Realtime;
            SetRef(pod.GetComponent<ColorChanger>(), "accentLight", podSpot);

            // lampu jalan & papan nama hanya menyala di Night
            foreach (var lp in lampPosts)
            {
                lp.GetComponentInChildren<Light>().enabled = night;
                if (!night) RendererByKey(lp, "glow").sharedMaterial = mats.LampGlowOff;
            }
            gate.GetComponentInChildren<Light>().enabled = night;

            // ---------------- environment lighting, fog, skybox
            RenderSettings.skybox = night ? mats.SkyNight : mats.SkyDay;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (night)
            {
                RenderSettings.ambientSkyColor = new Color(0.07f, 0.09f, 0.16f);
                RenderSettings.ambientEquatorColor = new Color(0.04f, 0.045f, 0.06f);
                RenderSettings.ambientGroundColor = new Color(0.015f, 0.015f, 0.02f);
                RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.07f);
                RenderSettings.fogDensity = 0.018f;
                RenderSettings.reflectionIntensity = 0.5f;
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(0.55f, 0.64f, 0.78f);
                RenderSettings.ambientEquatorColor = new Color(0.44f, 0.46f, 0.48f);
                RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.19f);
                RenderSettings.fogColor = new Color(0.68f, 0.74f, 0.8f);
                RenderSettings.fogDensity = 0.006f;
                RenderSettings.reflectionIntensity = 1f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            // light probe (untuk objek dinamis: player, pintu, hover pod) & reflection probe interior
            var probes = new GameObject("Light Probe Group");
            probes.transform.SetParent(lighting, false);
            probes.AddComponent<LightProbeGroup>().probePositions = ProbePositions();
            var rpGo = new GameObject("Reflection Probe (Interior, Baked)");
            rpGo.transform.SetParent(lighting, false);
            rpGo.transform.position = new Vector3(0, 2.1f, 10f);
            var rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked; rp.size = new Vector3(15.6f, 4.1f, 11.6f); rp.boxProjection = true;

            // ---------------- post-processing
            var gv = new GameObject($"Global Volume ({amb})");
            gv.transform.SetParent(post, false);
            var volume = gv.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 0; volume.sharedProfile = night ? profiles.Night : profiles.Day;
            var dofGo = new GameObject("DoF Volume (aktif di shot kamera DoF)");
            dofGo.transform.SetParent(post, false);
            var dofVolume = dofGo.AddComponent<Volume>();
            dofVolume.isGlobal = true; dofVolume.priority = 10; dofVolume.weight = 0f; dofVolume.sharedProfile = profiles.Dof;

            // ---------------- VFX and hologram
            BuildVfx(night, mats, pod.GetComponent<ColorChanger>());
            BuildHologram(mats, terminal);

            // ---------------- player & kamera
            var player = (GameObject)PrefabUtility.InstantiatePrefab(pf.Player);
            player.name = "Player";
            player.transform.SetPositionAndRotation(new Vector3(0, 0.06f, -16.5f), Quaternion.identity);
            var fpc = player.GetComponent<FirstPersonController>();
            var playerCam = player.GetComponentInChildren<Camera>();

            var shotCamGo = new GameObject("Shot Camera");
            shotCamGo.transform.SetParent(cams, false);
            var shotCam = shotCamGo.AddComponent<Camera>();
            shotCam.fieldOfView = 50f; shotCam.nearClipPlane = 0.05f; shotCam.farClipPlane = 300f; shotCam.enabled = false;
            ConfigureUrpCamera(shotCam);
            var points = Sub(cams, "Shot Points");
            var shotDefs = new (string name, Vector3 pos, Vector3 look, bool dof, Transform focus)[]
            {
                ("1. Wide — Gerbang & Jalur", new Vector3(7.5f, 3.2f, -19.5f), new Vector3(0, 1.6f, 1f), false, null),
                ("2. Facade — Workshop", new Vector3(-9f, 2.2f, -1.5f), new Vector3(0, 2f, 5f), false, null),
                ("3. Interior — Workshop", new Vector3(-6.8f, 2.6f, 5f), new Vector3(2f, 0.8f, 13f), false, null),
                ("4. Close-up DoF — Hover Pod", new Vector3(1.9f, 1.35f, 7.4f), new Vector3(0, 0.95f, 10f), true, pod.transform),
                ("5. Detail DoF — Workbench", new Vector3(-4.3f, 1.5f, 13.7f), new Vector3(-5.2f, 1.0f, 15.25f), true, null),
                ("6. Terminal — Hologram", new Vector3(1.1f, 1.8f, 13.3f), new Vector3(2.6f, 1.9f, 15.3f), false, null), // keep last: Benchmark relies on it
            };
            var shotPoints = new List<Transform>();
            foreach (var s in shotDefs)
            {
                var t = new GameObject(s.name).transform;
                t.SetParent(points, false);
                t.position = s.pos;
                t.rotation = Quaternion.LookRotation(s.look - s.pos);
                shotPoints.Add(t);
            }
            var focusWorkbench = new GameObject("Focus — Toolbox").transform;
            focusWorkbench.SetParent(points, false);
            focusWorkbench.position = new Vector3(-5.2f, 1.05f, 15.25f);
            var focusPod = new GameObject("Focus — Hover Pod").transform;
            focusPod.SetParent(points, false);
            focusPod.position = new Vector3(0f, 0.95f, 10f);

            // ---------------- systems (HUD, switcher, toggles, eksperimen)
            var sys = new GameObject("GameSystems");
            sys.transform.SetParent(systems, false);
            var switcher = sys.AddComponent<AmbienceSwitcher>();
            SetBool(switcher, "isNight", night);
            SetRef(switcher, "player", fpc);
            var console = ambSwitchGo.AddComponent<AmbienceConsole>();
            SetString(console, "displayName", "Panel Suasana Day / Night");
            SetRef(console, "switcher", switcher);

            sys.AddComponent<OptimizationToggle>();

            var pfx = sys.AddComponent<PostFxToggle>();
            SetRef(pfx, "ambientOcclusionFeature", ao);

            var shots = sys.AddComponent<CameraShots>();
            SetRef(shots, "player", fpc);
            SetRef(shots, "playerCamera", playerCam);
            SetRef(shots, "shotCamera", shotCam);
            SetRef(shots, "depthOfFieldVolume", dofVolume);
            var so = new SerializedObject(shots);
            var arr = so.FindProperty("shots");
            arr.arraySize = shotDefs.Length;
            for (int i = 0; i < shotDefs.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = shotDefs[i].name;
                e.FindPropertyRelative("point").objectReferenceValue = shotPoints[i];
                e.FindPropertyRelative("depthOfField").boolValue = shotDefs[i].dof;
                e.FindPropertyRelative("focusTarget").objectReferenceValue = i == 3 ? focusPod : i == 4 ? focusWorkbench : null;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var bench = sys.AddComponent<ExperimentBench>();
            SetRef(bench, "player", fpc);
            SetRef(bench, "material", mats["pod"]);
            SetRef(bench, "targetLight", podSpot);
            SetRef(bench, "volume", volume);
            SetFloat(bench, "intensityA", 4f);
            SetFloat(bench, "intensityB", 16f);

            var hud = sys.AddComponent<HUD>();
            SetRef(hud, "interactor", player.GetComponent<PlayerInteractor>());
            SetRef(hud, "ambience", switcher);
            SetRef(hud, "postFx", pfx);
            SetRef(hud, "cameraShots", shots);
            SetRef(hud, "experiments", bench);

            // ---------------- lighting settings (baked GI + mixed lighting)
            string lsPath = $"{SettingsDir}/LS_{amb}.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls == null) { ls = new LightingSettings { name = $"LS_{amb}" }; AssetDatabase.CreateAsset(ls, lsPath); }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.Shadowmask;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 10f;
            ls.lightmapPadding = 2;
            ls.lightmapMaxSize = 1024;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 256;
            ls.environmentSampleCount = 128;
            ls.maxBounces = 2;
            ls.ao = true;
            ls.aoMaxDistance = 1f;
            ls.autoGenerate = false;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;

            EditorSceneManager.SaveScene(scene, night ? NightScene : DayScene);
            StaticOcclusionCulling.Compute(); // bake occlusion data for the static geometry
            EditorSceneManager.SaveScene(scene);
        }

        // ------------------------------------------------------------------------------- VFX
        // Ambient particles (dust, night fireflies) and the spark burst used by the paint booth.
        static void BuildVfx(bool night, MatSet mats, ColorChanger booth)
        {
            var root = Group("VFX");

            var dust = NewParticles("PS_Dust (ambient)", root, new Vector3(0, 2f, 10f), mats.Dust);
            var main = dust.main;
            main.startLifetime = 8f; main.startSpeed = 0.02f; main.prewarm = true;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.maxParticles = 300;
            var emission = dust.emission; emission.rateOverTime = 30f;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(15f, 3.5f, 11f);
            var noise = dust.noise; noise.enabled = true; noise.strength = 0.06f; noise.frequency = 0.3f;
            FadeInOut(dust);

            if (night)
            {
                var flies = NewParticles("PS_Fireflies (ambient, night)", root, new Vector3(0, 1.2f, -8f), mats.Firefly);
                main = flies.main;
                main.startLifetime = 6f; main.startSpeed = 0.1f; main.prewarm = true;
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
                main.maxParticles = 80;
                emission = flies.emission; emission.rateOverTime = 8f;
                shape = flies.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(10f, 1.6f, 18f);
                noise = flies.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.4f;
                FadeInOut(flies);
            }

            var sparks = NewParticles("PS_Sparks (burst)", root, new Vector3(0, 1.1f, 10f), mats.Spark);
            main = sparks.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.gravityModifier = 0.6f;
            emission = sparks.emission; emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 120) });
            shape = sparks.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.9f;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.velocityScale = 0.06f; renderer.lengthScale = 1.5f;
            SetRef(booth, "burst", sparks);
        }

        static ParticleSystem NewParticles(string name, Transform parent, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            return ps;
        }

        // Alpha 0 -> 1 -> 0 over lifetime so particles do not pop.
        static void FadeInOut(ParticleSystem ps)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        // Holographic globe above the terminal, revealed while its info panel is open.
        static void BuildHologram(MatSet mats, GameObject terminal)
        {
            var globe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            globe.name = "Hologram (Shader Graph)";
            Object.DestroyImmediate(globe.GetComponent<Collider>());
            globe.transform.SetParent(terminal.transform.parent, false);
            globe.transform.position = new Vector3(terminal.transform.position.x, 2.35f, terminal.transform.position.z - 0.1f);
            globe.transform.localScale = Vector3.one * 0.55f;
            var renderer = globe.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mats.Hologram;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            globe.AddComponent<Rotator>();
            var reveal = terminal.AddComponent<HologramReveal>();
            SetRef(reveal, "source", terminal.GetComponent<InfoPoint>());
            SetRef(reveal, "hologram", renderer);
        }

        // ------------------------------------------------------------------------------- build & checks
        [MenuItem("EAS/5. Validasi scene & shader", false, 60)]
        public static void Validate()
        {
            var problems = new List<string>();
            foreach (var graph in new[] { "SG_EmissionPulse", "SG_Hologram" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{ShaderDir}/{graph}.shadergraph");
                if (shader == null || ShaderUtil.ShaderHasError(shader)) problems.Add($"shader {graph} gagal compile");
            }
            foreach (var name in new[] { "M_Emission_LampWarm", "M_Emission_Screen", "M_Emission_Sign", "M_Emission_LED", "M_SciFiCrate" })
                if (!AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat").IsKeywordEnabled("_EMISSION"))
                    problems.Add($"{name}: emission mati");
            foreach (var path in new[] { DayScene, NightScene })
            {
                EditorSceneManager.OpenScene(path);
                if (Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length < 2) problems.Add($"{path}: particle system < 2");
                if (Object.FindFirstObjectByType<HologramReveal>() == null) problems.Add($"{path}: hologram hilang");
                if (Object.FindFirstObjectByType<OptimizationToggle>() == null) problems.Add($"{path}: OptimizationToggle hilang");
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.sharedMaterial == null || r.sharedMaterial.shader.name.Contains("Error")) problems.Add($"{path}: material rusak di {r.name}");
                if (!EditorBuildSettings.scenes.Any(sc => sc.enabled && sc.path == path)) problems.Add($"{path} tidak ada di Build Settings");
            }
            if (problems.Count > 0) throw new System.Exception("[EAS] Validasi GAGAL:\n" + string.Join("\n", problems));
            Debug.Log("[EAS] Validasi OK");
        }

        [MenuItem("EAS/6. Build Player (Linux + Windows)", false, 61)]
        public static void BuildPlayers()
        {
            // Linux is a development build so the benchmark can read render counters.
            Build(BuildTarget.StandaloneLinux64, "Builds/Linux/Outpost13.x86_64", BuildOptions.Development);
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Outpost13.exe", BuildOptions.None);
        }

        // Linux only, for quick benchmark rebuilds.
        public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux/Outpost13.x86_64", BuildOptions.Development);

        static void Build(BuildTarget target, string path, BuildOptions options)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { DayScene, NightScene }, locationPathName = path, target = target, options = options,
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new System.Exception($"[EAS] Build {target} gagal: {report.summary.result}");
            Debug.Log($"[EAS] Build {target} selesai: {path}");
        }

        // ------------------------------------------------------------------------------- environment
        static void BuildEnvironment(Transform env, MatSet m)
        {
            var ground = Block("Ground (Grass)", env, new Vector3(0, -0.25f, 0), new Vector3(80, 0.5f, 80), m.Grass);
            var so = new SerializedObject(ground.GetComponent<MeshRenderer>());
            var scale = so.FindProperty("m_ScaleInLightmap");
            if (scale != null) { scale.floatValue = 0.25f; so.ApplyModifiedPropertiesWithoutUndo(); }

            Block("Path (Concrete Pavers)", env, new Vector3(0, 0.01f, -7.75f), new Vector3(2.6f, 0.04f, 17.5f), m.Concrete);
            Block("Entrance Plaza", env, new Vector3(0, 0.01f, 2.5f), new Vector3(8.4f, 0.04f, 3f), m.Concrete);

            var building = Sub(env, "Workshop Building");
            Block("Floor (Metal Plate)", building, new Vector3(0, 0, 10), new Vector3(16, 0.1f, 12), m.MetalPlate);
            const float H = 4.2f, T = 0.3f;
            var win1 = new Vector4(-5.5f, -3.5f, 1.0f, 2.6f);
            var win2 = new Vector4(3.5f, 5.5f, 1.0f, 2.6f);
            WallRun("Wall Front", building, true, 4f, -8.15f, 8.15f, T, H, m.Stone, m["metal"],
                new Vector4(-0.7f, 0.7f, 0f, 2.45f), win1, win2);
            WallRun("Wall Back", building, true, 16f, -8.15f, 8.15f, T, H, m.Stone, m["metal"]);
            WallRun("Wall Left", building, false, -8f, 4.15f, 15.85f, T, H, m.Stone, m["metal"],
                new Vector4(6.5f, 8.5f, 1.0f, 2.6f), new Vector4(11.5f, 13.5f, 1.0f, 2.6f));
            WallRun("Wall Right", building, false, 8f, 4.15f, 15.85f, T, H, m.Stone, m["metal"],
                new Vector4(6.5f, 8.5f, 1.0f, 2.6f), new Vector4(11.5f, 13.5f, 1.0f, 2.6f));
            Block("Roof", building, new Vector3(0, H + 0.15f, 10f), new Vector3(16.6f, 0.3f, 12.6f), m["metal_dark"]);
            Block("Roof Trim (Front)", building, new Vector3(0, H + 0.15f, 3.66f), new Vector3(16.7f, 0.22f, 0.08f), m["paint"]);
            Block("Door Frame Top", building, new Vector3(0, 2.5f, 3.8f), new Vector3(1.6f, 0.1f, 0.12f), m["paint"]);

            var bounds = Sub(env, "World Bounds (invisible)");
            foreach (var (c, s) in new[] { (new Vector3(0, 2, 30), new Vector3(60, 4, 1)), (new Vector3(0, 2, -30), new Vector3(60, 4, 1)),
                                           (new Vector3(30, 2, 0), new Vector3(1, 4, 60)), (new Vector3(-30, 2, 0), new Vector3(1, 4, 60)) })
            {
                var b = new GameObject("Bound");
                b.transform.SetParent(bounds, false);
                b.transform.position = c;
                b.AddComponent<BoxCollider>().size = s;
            }
        }

        /// <summary>Dinding lurus dengan lubang (pintu/jendela). opening = (awal, akhir, bawah, atas).</summary>
        static void WallRun(string name, Transform parent, bool alongX, float fixedCoord, float from, float to, float thick, float height,
            Material mat, Material sillMat, params Vector4[] openings)
        {
            var root = Sub(parent, name);
            float cursor = from;
            int n = 0;
            void Seg(float a, float b, float y0, float y1)
            {
                if (b - a < 0.001f || y1 - y0 < 0.001f) return;
                float mid = (a + b) * 0.5f, ym = (y0 + y1) * 0.5f;
                Vector3 c = alongX ? new Vector3(mid, ym, fixedCoord) : new Vector3(fixedCoord, ym, mid);
                Vector3 s = alongX ? new Vector3(b - a, y1 - y0, thick) : new Vector3(thick, y1 - y0, b - a);
                Block($"{name} {++n}", root, c, s, mat);
            }
            foreach (var o in openings.OrderBy(o => o.x))
            {
                Seg(cursor, o.x, 0f, height);
                Seg(o.x, o.y, 0f, o.z);
                Seg(o.x, o.y, o.w, height);
                if (o.z > 0.01f)
                {
                    float mid = (o.x + o.y) * 0.5f;
                    Vector3 c = alongX ? new Vector3(mid, o.z + 0.025f, fixedCoord) : new Vector3(fixedCoord, o.z + 0.025f, mid);
                    Vector3 s = alongX ? new Vector3(o.y - o.x, 0.05f, thick + 0.12f) : new Vector3(thick + 0.12f, 0.05f, o.y - o.x);
                    Block($"{name} Sill", root, c, s, sillMat);
                }
                cursor = o.y;
            }
            Seg(cursor, to, 0f, height);
        }

        static GameObject Block(string name, Transform parent, Vector3 center, Vector3 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(name, center, size);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<BoxCollider>().size = size;
            MarkStatic(go);
            return go;
        }

        /// <summary>
        /// Box dengan UV world-space dalam meter (1 UV = 1 m), sehingga texture tidak melar
        /// pada box yang diskalakan dan pola menyambung antar segmen dinding. UV2 (lightmap)
        /// dibuat dengan Unwrapping.GenerateSecondaryUVSet. Mesh disimpan di dalam scene.
        /// </summary>
        static Mesh BoxMesh(string name, Vector3 center, Vector3 size)
        {
            var h = size * 0.5f;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                Vector3 fc = Vector3.Scale(n, h);
                float hu = Mathf.Abs(Vector3.Dot(u, h)), hv = Mathf.Abs(Vector3.Dot(v, h));
                int start = verts.Count;
                var corners = new[] { fc - u * hu - v * hv, fc + u * hu - v * hv, fc + u * hu + v * hv, fc - u * hu + v * hv };
                foreach (var p in corners)
                {
                    verts.Add(p);
                    normals.Add(n);
                    Vector3 w = center + p;
                    uvs.Add(new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)));
                }
                bool flip = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), n) < 0f;
                if (!flip) tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                else tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                Face(n, Vector3.Cross(n, Vector3.up), Vector3.up);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);

            var mesh = new Mesh { name = $"Box_{name}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            return mesh;
        }

        static Vector3[] ProbePositions()
        {
            var list = new List<Vector3>();
            for (float x = -7f; x <= 7.01f; x += 2.33f)
                for (float z = 5f; z <= 15.01f; z += 2.5f)
                    foreach (float y in new[] { 0.5f, 2.2f, 3.8f })
                        list.Add(new Vector3(x, y, z));
            for (float z = -18f; z <= 3.01f; z += 3f)
                foreach (float x in new[] { -3.5f, 0f, 3.5f })
                    foreach (float y in new[] { 0.5f, 2.5f })
                        list.Add(new Vector3(x, y, z));
            return list.ToArray();
        }

        // ------------------------------------------------------------------------------- helpers
        static Transform Group(string name) => new GameObject(name).transform;

        static Transform Sub(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>
        /// Instansiasi prefab dengan pivot di <paramref name="pos"/> dan memutar prefab di sumbu Y
        /// sehingga arah "depan" model (empty *_Front dari Blender, atau anchor lain) menghadap
        /// <paramref name="forward"/>. Cara ini tidak bergantung pada konversi sumbu FBX.
        /// </summary>
        static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, Vector3 forward, string name = null, string anchor = "_Front")
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (name != null) go.name = name;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 local = FrontLocal(go, anchor);
            forward.y = 0f;
            float yaw = Vector3.SignedAngle(local, forward.normalized, Vector3.up);
            go.transform.SetPositionAndRotation(pos, Quaternion.AngleAxis(yaw, Vector3.up));
            bool dynamicObject = go.GetComponent<Door>() != null || go.GetComponent<Rotator>() != null || prefab.name == "P_WallSwitch";
            if (!dynamicObject) MarkStatic(go);
            if (CulledProps.Contains(prefab.name)) AddCullLod(go, 0.04f);
            return go;
        }

        static readonly string[] CulledProps = { "P_Tree", "P_FencePanel", "P_WoodCrate", "P_Barrel", "P_SciFiCrate", "P_MetalToolbox" };

        // Single-level LODGroup: hide the object once it covers less than this fraction of the screen height.
        static void AddCullLod(GameObject go, float screenHeight)
        {
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(screenHeight, go.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }

        /// <summary>Seperti Place, lalu digeser supaya pusat bounds (bukan pivot) berada di posisi target.</summary>
        static GameObject PlaceCentered(GameObject prefab, Transform parent, Vector3 pos, Vector3 forward)
        {
            var go = Place(prefab, parent, pos, forward);
            var b = WorldBounds(go);
            go.transform.position += new Vector3(pos.x - b.center.x, 0f, pos.z - b.center.z);
            return go;
        }

        static Vector3 FrontLocal(GameObject go, string anchor)
        {
            var a = FindTransform(go, anchor);
            Vector3 local = a != null ? go.transform.InverseTransformPoint(a.position) : Vector3.forward;
            local.y = 0f;
            return local.sqrMagnitude < 1e-6f ? Vector3.forward : local.normalized;
        }

        static Transform FindTransform(GameObject go, string suffix) =>
            go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t != go.transform && t.name.EndsWith(suffix));

        static Transform Find(GameObject go, string suffix) => FindTransform(go, suffix);

        static Vector3 LocalOf(GameObject go, Transform t) => t != null ? go.transform.InverseTransformPoint(t.position) : Vector3.zero;

        static string KeyOf(Renderer r)
        {
            int i = r.name.LastIndexOf("__", System.StringComparison.Ordinal);
            return i < 0 ? null : r.name.Substring(i + 2);
        }

        static Renderer RendererByKey(GameObject go, string key) =>
            go.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => KeyOf(r) == key);

        static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>BoxCollider di root yang membungkus seluruh mesh (dihitung di ruang lokal root).</summary>
        static void FitBox(GameObject go) => FitBox(go, 0f);

        static void FitBox(GameObject go, float padding)
        {
            bool init = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!init) { b = new Bounds(p, Vector3.zero); init = true; }
                    else b.Encapsulate(p);
                }
            }
            var bc = go.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = b.size + Vector3.one * padding;
        }

        static void MarkStatic(GameObject go)
        {
            const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                            StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                                            StaticEditorFlags.ReflectionProbeStatic;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.GetComponent<Light>() == null) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }

        // SerializedObject helpers: mengisi field [SerializeField] privat seperti mengisi Inspector
        static void SetRef(Object target, string field, Object value) => Edit(target, field, p => p.objectReferenceValue = value);
        static void SetString(Object target, string field, string value) => Edit(target, field, p => p.stringValue = value);
        static void SetBool(Object target, string field, bool value) => Edit(target, field, p => p.boolValue = value);
        static void SetFloat(Object target, string field, float value) => Edit(target, field, p => p.floatValue = value);

        static void SetRefs(Object target, string field, Object[] values) => Edit(target, field, p =>
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        });

        static void Edit(Object target, string field, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[EAS] Field '{field}' tidak ada di {target.GetType().Name}"); return; }
            set(p);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBool(SerializedObject so, string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
        static void SetInt(SerializedObject so, string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
        static void SetFloat(SerializedObject so, string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
    }
}
