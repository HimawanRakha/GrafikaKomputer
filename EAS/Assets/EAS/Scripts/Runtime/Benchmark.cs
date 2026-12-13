using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EAS
{
    /// <summary>
    /// Automated before/after measurement. Run a development build with
    /// "-benchmark -benchmarkOut &lt;folder&gt;": it walks every scene, camera shot and
    /// optimization mode, writes benchmark.csv plus one screenshot each, then quits.
    /// Without that argument this class does nothing.
    /// </summary>
    public class Benchmark : MonoBehaviour
    {
        const float Warmup = 1.5f, Measure = 3f;
        const int Repeats = 2; // before/after alternate, so clock or load drift hits both equally
        static readonly string[] Scenes = { "EAS_Day", "EAS_Night" };
        static readonly string[] Counters = { "Batches Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count" };

        string outDir;

        // Spawn the runner only when the command line asks for it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Contains("-benchmark")) return;
            var go = new GameObject("Benchmark");
            DontDestroyOnLoad(go);
            int i = Array.IndexOf(args, "-benchmarkOut");
            go.AddComponent<Benchmark>().outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(outDir);
            QualitySettings.vSyncCount = 0; // uncapped, otherwise every result equals the refresh rate
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            SessionState.ShowHelp = false;

            var csv = new StringBuilder($"# GPU: {SystemInfo.graphicsDeviceName}, API: {SystemInfo.graphicsDeviceType}, CPU: {SystemInfo.processorType}\n");
            csv.AppendLine("scene,mode,shot,fps,frame_ms,batches,setpass,triangles,shadow_casters");

            var recorders = Counters.Select(c => ProfilerRecorder.StartNew(ProfilerCategory.Render, c)).ToArray();
            foreach (var scene in Scenes)
            {
                SessionState.HasPose = false;
                SceneManager.LoadScene(scene);
                yield return null;
                yield return null;
                var shots = FindFirstObjectByType<CameraShots>();
                var optimization = FindFirstObjectByType<OptimizationToggle>();

                yield return new WaitForSecondsRealtime(5f); // let shaders and particles warm up
                for (int shot = -1; shot < shots.Count; shot++)
                {
                    var frames = new int[2];
                    var time = new float[2];
                    var sums = new double[2, 4];
                    for (int run = 0; run < Repeats * 2; run++)
                    {
                        int m = run % 2; // 0 = before, 1 = after
                        optimization.Set(m == 1);
                        shots.Show(shot);
                        yield return new WaitForSecondsRealtime(Warmup);

                        for (float t = 0f; t < Measure; t += Time.unscaledDeltaTime)
                        {
                            yield return null;
                            frames[m]++;
                            time[m] += Time.unscaledDeltaTime;
                            for (int i = 0; i < recorders.Length; i++) sums[m, i] += recorders[i].LastValue;
                        }
                        if (run < 2) yield return Capture($"{scene}_{(m == 1 ? "after" : "before")}_shot{shot + 1}");
                    }
                    for (int m = 0; m < 2; m++)
                        csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:0.0},{4:0.00},{5}",
                            scene, m == 1 ? "after" : "before", shot + 1, frames[m] / time[m], 1000f * time[m] / frames[m],
                            string.Join(",", Enumerable.Range(0, recorders.Length)
                                .Select(i => Math.Round(sums[m, i] / frames[m]).ToString(CultureInfo.InvariantCulture)))));
                }
                yield return Interactions(scene, shots);
            }
            File.WriteAllText(Path.Combine(outDir, "benchmark.csv"), csv.ToString());
            foreach (var r in recorders) r.Dispose();
            Application.Quit();
        }

        // Trigger the hologram and the spark burst so they can be checked in screenshots.
        IEnumerator Interactions(string scene, CameraShots shots)
        {
            var interactor = FindFirstObjectByType<PlayerInteractor>();
            var terminal = FindObjectsByType<InfoPoint>(FindObjectsSortMode.None).First(p => p.name.Contains("Terminal"));
            var body = interactor.GetComponent<CharacterController>();
            body.enabled = false; // the info panel closes itself when the player is far away
            interactor.transform.position = terminal.transform.position + new Vector3(0f, 0f, -2f);
            body.enabled = true;

            shots.Show(shots.Count - 1); // last shot looks at the terminal
            terminal.Interact(interactor);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Capture($"{scene}_hologram");
            HUD.HideInfo();

            shots.Show(3); // hover pod close-up
            yield return new WaitForSecondsRealtime(0.5f);
            FindFirstObjectByType<ColorChanger>().Interact(interactor);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture($"{scene}_sparks");
        }

        IEnumerator Capture(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}
