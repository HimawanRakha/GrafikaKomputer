using UnityEngine;

namespace EAS
{
    /// <summary>
    /// HUD sederhana berbasis IMGUI (tanpa dependensi UI package): crosshair, prompt interaksi,
    /// petunjuk kontrol (H), status scene (suasana, post-processing, AO, kamera, FPS),
    /// panel info objek, panel eksperimen, dan toast feedback setelah interaksi.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] AmbienceSwitcher ambience;
        [SerializeField] PostFxToggle postFx;
        [SerializeField] CameraShots cameraShots;
        [SerializeField] ExperimentBench experiments;
        [SerializeField] string projectTitle = "OUTPOST-13 WORKSHOP — EAS Grafika Komputer, Kelompok 1";
        [SerializeField, Range(0.75f, 2f)] float uiScale = 1f;
        [SerializeField, Range(1f, 10f)] float infoAutoCloseDistance = 4f;

        static HUD instance;
        string toast;
        float toastTime;
        InfoPoint info;
        float fps, fpsTimer;
        int fpsFrames;

        GUIStyle panel, text, small, title, prompt, toastStyle, key;
        Texture2D panelTex, whiteTex;

        static readonly string[,] Controls =
        {
            { "W A S D", "bergerak" }, { "Mouse", "arah pandang" }, { "Shift", "lari" }, { "Space", "lompat" },
            { "E", "interaksi" }, { "N", "ganti Day / Night" }, { "P", "post-processing ON/OFF" },
            { "O", "ambient occlusion ON/OFF" }, { "C", "ganti sudut kamera" }, { "1-4 / 0", "eksperimen A/B / reset" },
            { "H", "sembunyikan petunjuk" }, { "K", "optimasi before / after" }, { "Esc", "lepas kursor (klik = kunci)" },
        };

        void Awake()
        {
            instance = this;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (panelTex != null) Destroy(panelTex); // whiteTex milik Unity, jangan di-destroy
        }

        // -------------------------------------------------------------------- API statis
        public static void Toast(string message)
        {
            if (instance == null) { Debug.Log($"[EAS] {message}"); return; }
            instance.toast = message;
            instance.toastTime = Time.unscaledTime;
        }

        public static bool IsShowingInfo(InfoPoint point) => instance != null && instance.info == point && point != null;

        public static void ShowInfo(InfoPoint point)
        {
            if (instance == null) return;
            if (instance.info != null) instance.info.OnInfoVisible(false);
            instance.info = point;
            point.OnInfoVisible(true);
        }

        public static void HideInfo()
        {
            if (instance == null || instance.info == null) return;
            instance.info.OnInfoVisible(false);
            instance.info = null;
        }

        // -------------------------------------------------------------------- update
        void Update()
        {
            if (InputBridge.Down(GameKey.ToggleHelp)) SessionState.ShowHelp = !SessionState.ShowHelp;

            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f) { fps = fpsFrames / fpsTimer; fpsFrames = 0; fpsTimer = 0f; }

            if (info != null && interactor != null &&
                Vector3.Distance(interactor.transform.position, info.transform.position) > infoAutoCloseDistance)
                HideInfo();
        }

        void BuildStyles()
        {
            if (panel != null) return;
            panelTex = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            panelTex.SetPixel(0, 0, new Color(0.02f, 0.04f, 0.07f, 0.78f));
            panelTex.Apply();
            whiteTex = Texture2D.whiteTexture;

            panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 10, 12) };
            panel.normal.background = panelTex;
            text = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = true };
            text.normal.textColor = new Color(0.88f, 0.93f, 0.97f);
            small = new GUIStyle(text) { fontSize = 12 };
            small.normal.textColor = new Color(0.65f, 0.75f, 0.82f);
            title = new GUIStyle(text) { fontSize = 16, fontStyle = FontStyle.Bold };
            title.normal.textColor = new Color(1f, 0.62f, 0.2f);
            prompt = new GUIStyle(text) { fontSize = 18, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            toastStyle = new GUIStyle(prompt) { fontSize = 16 };
            toastStyle.normal.textColor = new Color(0.4f, 0.9f, 1f);
            key = new GUIStyle(text) { fontStyle = FontStyle.Bold };
            key.normal.textColor = new Color(0.4f, 0.9f, 1f);
        }

        // -------------------------------------------------------------------- gambar
        void OnGUI()
        {
            BuildStyles();
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            float w = Screen.width / uiScale, h = Screen.height / uiScale;

            bool fpsView = cameraShots == null || cameraShots.CurrentName.StartsWith("Player");
            if (fpsView) DrawCrosshair(w, h);
            DrawStatus(w);
            if (SessionState.ShowHelp) DrawHelp();
            if (info != null) DrawInfo(w, h);
            DrawPrompt(w, h, fpsView);
            DrawToast(w, h);
            if (Cursor.lockState != CursorLockMode.Locked && fpsView)
                GUI.Label(new Rect(0, h * 0.5f + 40, w, 30), "Klik kiri untuk mengunci kursor", prompt);

            GUI.matrix = old;
        }

        void DrawCrosshair(float w, float h)
        {
            bool focus = interactor != null && interactor.Current != null;
            float s = focus ? 10f : 4f;
            Color c = focus ? new Color(1f, 0.65f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.8f);
            Color prev = GUI.color;
            GUI.color = c;
            if (focus)
            {
                GUI.DrawTexture(new Rect(w / 2 - s, h / 2 - s, 2 * s, 2), whiteTex);
                GUI.DrawTexture(new Rect(w / 2 - s, h / 2 + s - 2, 2 * s, 2), whiteTex);
                GUI.DrawTexture(new Rect(w / 2 - s, h / 2 - s, 2, 2 * s), whiteTex);
                GUI.DrawTexture(new Rect(w / 2 + s - 2, h / 2 - s, 2, 2 * s), whiteTex);
            }
            else GUI.DrawTexture(new Rect(w / 2 - s / 2, h / 2 - s / 2, s, s), whiteTex);
            GUI.color = prev;
        }

        void DrawStatus(float w)
        {
            string amb = ambience != null ? ambience.Label : "-";
            string pp = postFx != null ? (postFx.PostFxOn ? "<color=#7CFC9A>ON</color>" : "<color=#FF7A6A>OFF</color>") : "-";
            string ao = postFx != null && postFx.HasAO ? (postFx.AOOn ? "ON" : "OFF") : "n/a";
            string cam = cameraShots != null ? cameraShots.CurrentName + (cameraShots.CurrentUsesDof ? " + DoF" : "") : "Player";
            string opt = SessionState.Optimized ? "After" : "Before";
            string body = $"<b>{amb}</b>   Post-FX {pp}   AO {ao}\nKamera: {cam}\n{fps:0} FPS   Optimasi: {opt}";
            float pw = 330f;
            GUILayout.BeginArea(new Rect(w - pw - 12, 12, pw, 90), panel);
            GUILayout.Label(body, small);
            GUILayout.EndArea();
        }

        void DrawHelp()
        {
            float pw = 330f;
            float ph = 64f + Controls.GetLength(0) * 20f + (experiments != null ? 30f + experiments.Count * 34f : 0f);
            GUILayout.BeginArea(new Rect(12, 12, pw + (experiments != null ? 140 : 0), ph), panel);
            GUILayout.Label(projectTitle, title);
            for (int i = 0; i < Controls.GetLength(0); i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Controls[i, 0], key, GUILayout.Width(80));
                GUILayout.Label(Controls[i, 1], text);
                GUILayout.EndHorizontal();
            }
            if (experiments != null)
            {
                GUILayout.Space(6);
                GUILayout.Label("Eksperimen parameter (satu parameter per tombol)", key);
                for (int i = 0; i < experiments.Count; i++) GUILayout.Label(experiments.Line(i), small);
            }
            GUILayout.EndArea();
        }

        void DrawInfo(float w, float h)
        {
            float pw = Mathf.Min(420f, w * 0.4f);
            GUILayout.BeginArea(new Rect(w - pw - 12, 112, pw, h * 0.6f));
            GUILayout.BeginVertical(panel);
            GUILayout.Label(info.Title, title);
            GUILayout.Space(4);
            GUILayout.Label(info.Body, text);
            GUILayout.Space(6);
            GUILayout.Label("[E] tutup  —  menjauh untuk menutup otomatis", small);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        void DrawPrompt(float w, float h, bool fpsView)
        {
            if (!fpsView || interactor == null || interactor.Current == null) return;
            var it = interactor.Current;
            string s = $"<color=#66E6FF>[E]</color>  {it.Prompt}  <color=#9FB3C2>— {it.DisplayName}</color>";
            GUI.Label(new Rect(0, h * 0.5f + 28, w, 32), s, prompt);
        }

        void DrawToast(float w, float h)
        {
            if (string.IsNullOrEmpty(toast)) return;
            float age = Time.unscaledTime - toastTime;
            if (age > 2.5f) return;
            Color prev = GUI.color;
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01(2.5f - age));
            GUI.Box(new Rect(w / 2 - 260, h - 90, 520, 40), GUIContent.none, panel);
            GUI.Label(new Rect(w / 2 - 260, h - 90, 520, 40), toast, toastStyle);
            GUI.color = prev;
        }
    }
}
