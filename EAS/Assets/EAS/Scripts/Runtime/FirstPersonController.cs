using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Kontrol player first-person: WASD/arrow untuk bergerak, mouse untuk arah pandang,
    /// Shift untuk berlari, Space untuk melompat. Collision ditangani CharacterController,
    /// sehingga player tidak menembus lantai, dinding, dan prop yang memiliki collider.
    /// Semua parameter penting terbuka di Inspector lewat [SerializeField].
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Gerak")]
        [Tooltip("Kecepatan jalan (m/s). Eksperimen: bandingkan 3 dan 6.")]
        [SerializeField, Range(1f, 10f)] float moveSpeed = 4f;
        [Tooltip("Pengali kecepatan saat Shift ditahan.")]
        [SerializeField, Range(1f, 3f)] float sprintMultiplier = 1.6f;
        [Tooltip("Seberapa cepat kecepatan mendekati target (lebih besar = lebih responsif).")]
        [SerializeField, Range(1f, 30f)] float acceleration = 12f;
        [Tooltip("Tinggi lompatan (m).")]
        [SerializeField, Range(0f, 3f)] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -19.6f;

        [Header("Kamera / mouse")]
        [SerializeField] Transform cameraPivot;
        [Tooltip("Sensitivitas mouse (derajat per unit gerak mouse).")]
        [SerializeField, Range(0.1f, 10f)] float mouseSensitivity = 2f;
        [SerializeField] bool invertY;
        [SerializeField, Range(30f, 89f)] float pitchLimit = 85f;

        [Header("Head bob")]
        [SerializeField] bool headBob = true;
        [SerializeField, Range(0f, 0.15f)] float bobAmplitude = 0.035f;
        [SerializeField, Range(0.5f, 4f)] float bobFrequency = 1.8f;

        CharacterController controller;
        Vector3 planarVelocity;
        float verticalVelocity;
        float yaw, pitch;
        float bobPhase;
        Vector3 pivotRestLocal;

        public float MoveSpeed { get => moveSpeed; set => moveSpeed = value; }
        public float MouseSensitivity { get => mouseSensitivity; set => mouseSensitivity = value; }
        public float CurrentSpeed => planarVelocity.magnitude;
        public float Pitch => pitch;
        public float Yaw => yaw;
        /// <summary>Dimatikan saat kamera sinematik aktif.</summary>
        public bool InputEnabled { get; set; } = true;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null) cameraPivot = Camera.main.transform.parent;
            if (cameraPivot != null) pivotRestLocal = cameraPivot.localPosition;
            yaw = transform.eulerAngles.y;
        }

        void Start()
        {
            if (SessionState.HasPose)
            {
                Teleport(SessionState.Position, SessionState.Yaw, SessionState.Pitch);
                SessionState.HasPose = false;
            }
            LockCursor(true);
        }

        public void Teleport(Vector3 position, float newYaw, float newPitch)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            yaw = newYaw;
            pitch = newPitch;
            planarVelocity = Vector3.zero;
            ApplyRotation();
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (InputBridge.Down(GameKey.UnlockCursor)) LockCursor(false);
            else if (InputBridge.LeftClickDown && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

            bool active = InputEnabled && Cursor.lockState == CursorLockMode.Locked;
            float dt = Time.deltaTime;

            // --- arah pandang (mouse) ---
            if (active)
            {
                Vector2 look = InputBridge.Look * mouseSensitivity;
                yaw += look.x;
                pitch += invertY ? look.y : -look.y;
                pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
            }
            ApplyRotation();

            // --- gerak horizontal (keyboard) ---
            Vector2 input = active ? InputBridge.Move : Vector2.zero;
            bool sprint = active && InputBridge.Held(GameKey.Sprint);
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * moveSpeed * (sprint ? sprintMultiplier : 1f);
            planarVelocity = Vector3.Lerp(planarVelocity, wish, 1f - Mathf.Exp(-acceleration * dt));

            // --- gravitasi & lompat ---
            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f; // tetap menempel lantai/turunan
                if (active && InputBridge.Down(GameKey.Jump)) verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }
            verticalVelocity += gravity * dt;

            Vector3 motion = planarVelocity + Vector3.up * verticalVelocity;
            CollisionFlags flags = controller.Move(motion * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

            UpdateHeadBob(dt);
        }

        void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void UpdateHeadBob(float dt)
        {
            if (cameraPivot == null) return;
            float speed01 = controller.isGrounded ? Mathf.Clamp01(planarVelocity.magnitude / Mathf.Max(0.01f, moveSpeed)) : 0f;
            Vector3 target = pivotRestLocal;
            if (headBob && speed01 > 0.05f)
            {
                bobPhase += dt * bobFrequency * Mathf.PI * 2f * Mathf.Lerp(0.6f, 1.2f, speed01);
                target += new Vector3(Mathf.Cos(bobPhase * 0.5f) * bobAmplitude * 0.5f, Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmplitude, 0f) * speed01;
            }
            cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, target, 1f - Mathf.Exp(-12f * dt));
        }
    }
}
