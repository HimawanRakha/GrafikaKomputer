using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EAS
{
    /// <summary>
    /// Beberapa sudut kamera tetap untuk memperlihatkan komposisi scene (tombol C).
    /// Urutan: kamera player -> shot 1 -> shot 2 -> ... -> kembali ke player.
    /// Shot dengan <see cref="Shot.depthOfField"/> menyalakan Volume Depth of Field dan
    /// mengatur Focus Distance ke jarak objek fokus.
    /// </summary>
    public class CameraShots : MonoBehaviour
    {
        [Serializable]
        public class Shot
        {
            public string name = "Shot";
            public Transform point;
            public bool depthOfField;
            public Transform focusTarget;
        }

        [SerializeField] FirstPersonController player;
        [SerializeField] Camera playerCamera;
        [SerializeField] Camera shotCamera;
        [SerializeField] Volume depthOfFieldVolume;
        [SerializeField] Shot[] shots = Array.Empty<Shot>();

        int current = -1;

        public string CurrentName => current < 0 ? "Player (first-person)" : shots[current].name;
        public bool CurrentUsesDof => current >= 0 && shots[current].depthOfField;

        void Start() => Apply();

        public int Count => shots.Length;

        /// <summary>Jumps to a shot by index; -1 is the player camera.</summary>
        public void Show(int index)
        {
            current = Mathf.Clamp(index, -1, shots.Length - 1);
            Apply();
        }

        void Update()
        {
            if (InputBridge.Down(GameKey.NextCamera))
            {
                current = current + 1 >= shots.Length ? -1 : current + 1;
                Apply();
                HUD.Toast($"Kamera: {CurrentName}");
            }
        }

        void Apply()
        {
            bool fps = current < 0;
            if (player != null) player.InputEnabled = fps;
            if (playerCamera != null) playerCamera.enabled = fps;
            if (shotCamera != null)
            {
                shotCamera.enabled = !fps;
                if (!fps && shots[current].point != null)
                    shotCamera.transform.SetPositionAndRotation(shots[current].point.position, shots[current].point.rotation);
                PostFxToggle.Apply(shotCamera, SessionState.PostFxOn);
            }

            if (depthOfFieldVolume != null)
            {
                bool dof = !fps && shots[current].depthOfField;
                depthOfFieldVolume.weight = dof ? 1f : 0f;
                // .profile (bukan sharedProfile) = salinan runtime, asset profile tidak berubah
                if (dof && shots[current].focusTarget != null && depthOfFieldVolume.profile.TryGet(out DepthOfField d))
                    d.focusDistance.value = Vector3.Distance(shots[current].point.position, shots[current].focusTarget.position);
            }
        }
    }
}
