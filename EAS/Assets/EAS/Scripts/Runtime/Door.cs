using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Interaksi 2 — membuka/menutup pintu. Pintu berputar pada engsel (pivot model Blender
    /// diletakkan di tepi engsel) dan selalu membuka menjauhi player. Collider ikut berputar,
    /// jadi pintu tertutup benar-benar menghalangi jalan.
    /// </summary>
    public class Door : Interactable
    {
        [SerializeField] Transform hinge;
        [SerializeField, Range(30f, 170f)] float openAngle = 100f;
        [Tooltip("Kecepatan ayun (lebih besar = lebih cepat).")]
        [SerializeField, Range(0.5f, 12f)] float swingSpeed = 4f;
        [SerializeField] bool isOpen;
        [SerializeField] Renderer statusStrip;
        [SerializeField, ColorUsage(false, true)] Color openColor = new Color(0.3f, 3f, 0.6f);
        [SerializeField, ColorUsage(false, true)] Color closedColor = new Color(0.2f, 1.6f, 3f);

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        Quaternion closedRotation;
        float openSign = 1f;
        MaterialPropertyBlock block;

        public override string Prompt => isOpen ? "Tutup pintu" : "Buka pintu";

        void Awake()
        {
            if (hinge == null) hinge = transform;
            closedRotation = hinge.localRotation;
            block = new MaterialPropertyBlock();
            if (isOpen) hinge.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * openSign, 0f);
            UpdateStrip();
        }

        public override void Interact(PlayerInteractor player)
        {
            if (!isOpen)
            {
                // buka ke arah menjauhi player. Rotasi +Y menggerakkan tepi bebas pintu ke arah cross(up, engsel->tepi);
                // pilih tanda yang membuat daun pintu bergerak menjauhi player.
                Vector3 toPlayer = player.transform.position - hinge.position;
                Vector3 toEdge = DoorCenter() - hinge.position;
                toPlayer.y = toEdge.y = 0f;
                Vector3 swing = Vector3.Cross(Vector3.up, toEdge);
                openSign = Vector3.Dot(swing, toPlayer) > 0f ? -1f : 1f;
            }
            isOpen = !isOpen;
            UpdateStrip();
            HUD.Toast($"{displayName}: {(isOpen ? "terbuka" : "tertutup")}");
        }

        Vector3 DoorCenter()
        {
            var renderers = hinge.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return hinge.position + hinge.right;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b.center;
        }

        void Update()
        {
            Quaternion target = closedRotation * Quaternion.Euler(0f, isOpen ? openAngle * openSign : 0f, 0f);
            hinge.localRotation = Quaternion.Slerp(hinge.localRotation, target, 1f - Mathf.Exp(-swingSpeed * Time.deltaTime));
        }

        void UpdateStrip()
        {
            if (statusStrip == null) return;
            statusStrip.GetPropertyBlock(block);
            block.SetColor(EmissionId, isOpen ? openColor : closedColor);
            statusStrip.SetPropertyBlock(block);
        }
    }
}
