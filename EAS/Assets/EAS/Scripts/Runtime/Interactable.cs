using UnityEngine;

namespace EAS
{
    /// <summary>
    /// Kelas dasar objek yang bisa diinteraksi dengan tombol E. PlayerInteractor menembakkan
    /// raycast dari tengah layar, mencari komponen turunan kelas ini pada collider yang kena,
    /// menampilkan prompt, lalu memanggil <see cref="Interact"/>.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        [SerializeField] protected string displayName = "Objek";

        public string DisplayName => displayName;

        /// <summary>Kata kerja pada prompt, mis. "Nyalakan lampu".</summary>
        public abstract string Prompt { get; }

        public abstract void Interact(PlayerInteractor player);

        /// <summary>Dipanggil saat crosshair mulai/berhenti mengarah ke objek ini.</summary>
        public virtual void SetFocused(bool focused) { }
    }
}
