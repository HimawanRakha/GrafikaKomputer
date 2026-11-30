using UnityEngine;

namespace EAS
{
    /// <summary>Interaksi 5 — panel di dinding untuk mengganti suasana pencahayaan.</summary>
    public class AmbienceConsole : Interactable
    {
        [SerializeField] AmbienceSwitcher switcher;

        public override string Prompt => switcher != null && switcher.IsNight ? "Ganti suasana ke Day" : "Ganti suasana ke Night";

        public override void Interact(PlayerInteractor player)
        {
            if (switcher != null) switcher.Switch();
        }
    }
}
