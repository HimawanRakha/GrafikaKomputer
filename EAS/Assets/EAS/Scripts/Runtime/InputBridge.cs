using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EAS
{
    /// <summary>Tombol logis yang dipakai scene. Pemetaan tombol fisik ada di <see cref="InputBridge"/>.</summary>
    public enum GameKey
    {
        Interact,        // E
        Jump,            // Space
        Sprint,          // Left Shift
        ToggleHelp,      // H
        ToggleAmbience,  // N  (Day <-> Night)
        TogglePostFx,    // P  (post-processing ON/OFF)
        ToggleAO,        // O  (SSAO ON/OFF)
        NextCamera,      // C  (sudut kamera)
        Exp1, Exp2, Exp3, Exp4, // 1..4 eksperimen parameter A/B
        ExpReset,        // 0
        UnlockCursor,    // Esc
        ToggleOptimization, // K (before/after optimization)
    }

    /// <summary>
    /// Lapisan tipis di atas input supaya script berjalan baik dengan Input System package
    /// maupun Input Manager lama (Project Settings > Player > Active Input Handling).
    /// </summary>
    public static class InputBridge
    {
        // Input System memberi delta mouse dalam piksel per frame, Input Manager lama
        // memberi kira-kira piksel x 0.1. Faktor ini menyamakan rasa sensitivitas keduanya.
        const float InputSystemMouseScale = 0.1f;

        public static Vector2 Move
        {
            get
            {
                float x = Axis(Held(KeyD) || Held(KeyRight), Held(KeyA) || Held(KeyLeft));
                float y = Axis(Held(KeyW) || Held(KeyUp), Held(KeyS) || Held(KeyDown));
                return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
            }
        }

        public static Vector2 Look
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var mouse = Mouse.current;
                return mouse == null ? Vector2.zero : mouse.delta.ReadValue() * InputSystemMouseScale;
#else
                return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif
            }
        }

        public static bool LeftClickDown
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(0);
#endif
            }
        }

        public static bool Down(GameKey key) => Pressed(Map(key));
        public static bool Held(GameKey key) => Held(Map(key));

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);

        // ---------------------------------------------------------------------------------
        // pemetaan tombol fisik
        // ---------------------------------------------------------------------------------
        const int KeyW = 0, KeyA = 1, KeyS = 2, KeyD = 3, KeyUp = 4, KeyDown = 5, KeyLeft = 6, KeyRight = 7;
        const int KeyE = 8, KeySpace = 9, KeyShift = 10, KeyH = 11, KeyN = 12, KeyP = 13, KeyO = 14, KeyC = 15;
        const int Key1 = 16, Key2 = 17, Key3 = 18, Key4 = 19, Key0 = 20, KeyEsc = 21, KeyK = 22;

        static int Map(GameKey key)
        {
            switch (key)
            {
                case GameKey.Interact: return KeyE;
                case GameKey.Jump: return KeySpace;
                case GameKey.Sprint: return KeyShift;
                case GameKey.ToggleHelp: return KeyH;
                case GameKey.ToggleAmbience: return KeyN;
                case GameKey.TogglePostFx: return KeyP;
                case GameKey.ToggleAO: return KeyO;
                case GameKey.NextCamera: return KeyC;
                case GameKey.Exp1: return Key1;
                case GameKey.Exp2: return Key2;
                case GameKey.Exp3: return Key3;
                case GameKey.Exp4: return Key4;
                case GameKey.ExpReset: return Key0;
                case GameKey.ToggleOptimization: return KeyK;
                default: return KeyEsc;
            }
        }

#if ENABLE_INPUT_SYSTEM
        static readonly Key[] Keys =
        {
            Key.W, Key.A, Key.S, Key.D, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow,
            Key.E, Key.Space, Key.LeftShift, Key.H, Key.N, Key.P, Key.O, Key.C,
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit0, Key.Escape, Key.K,
        };

        static bool Held(int id) => Keyboard.current != null && Keyboard.current[Keys[id]].isPressed;
        static bool Pressed(int id) => Keyboard.current != null && Keyboard.current[Keys[id]].wasPressedThisFrame;
#else
        static readonly KeyCode[] Keys =
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.E, KeyCode.Space, KeyCode.LeftShift, KeyCode.H, KeyCode.N, KeyCode.P, KeyCode.O, KeyCode.C,
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha0, KeyCode.Escape, KeyCode.K,
        };

        static bool Held(int id) => Input.GetKey(Keys[id]);
        static bool Pressed(int id) => Input.GetKeyDown(Keys[id]);
#endif
    }
}
