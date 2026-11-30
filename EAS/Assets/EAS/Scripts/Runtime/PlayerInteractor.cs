using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Raycast dari tengah kamera sejauh <see cref="interactDistance"/>. Objek Interactable
    /// yang kena menjadi <see cref="Current"/> (HUD menampilkan prompt), dan tombol E
    /// menjalankan interaksinya.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [Tooltip("Jarak maksimum interaksi (m). Eksperimen: 1.5 vs 4.")]
        [SerializeField, Range(0.5f, 8f)] float interactDistance = 2.6f;
        [SerializeField] LayerMask interactMask = ~0;

        public Interactable Current { get; private set; }
        public float InteractDistance { get => interactDistance; set => interactDistance = value; }
        public Camera ViewCamera => viewCamera;

        FirstPersonController controller;

        void Awake()
        {
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            controller = GetComponent<FirstPersonController>();
        }

        void Update()
        {
            bool canAct = Cursor.lockState == CursorLockMode.Locked && (controller == null || controller.InputEnabled);
            Interactable hitTarget = null;
            if (canAct && viewCamera != null)
            {
                Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, interactMask, QueryTriggerInteraction.Ignore))
                    hitTarget = hit.collider.GetComponentInParent<Interactable>();
            }

            if (hitTarget != Current)
            {
                if (Current != null) Current.SetFocused(false);
                Current = hitTarget;
                if (Current != null) Current.SetFocused(true);
            }

            if (Current != null && InputBridge.Down(GameKey.Interact))
                Current.Interact(this);
        }

        void OnDrawGizmosSelected()
        {
            Camera cam = viewCamera != null ? viewCamera : GetComponentInChildren<Camera>();
            if (cam == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(cam.transform.position, cam.transform.forward * interactDistance);
        }
    }
}
