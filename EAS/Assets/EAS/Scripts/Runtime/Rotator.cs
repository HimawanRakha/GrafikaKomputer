using UnityEngine;

namespace EAS
{
    /// <summary>Memutar objek pelan (turntable Paint Booth).</summary>
    public class Rotator : MonoBehaviour
    {
        [SerializeField] Vector3 axis = Vector3.up;
        [SerializeField, Range(-180f, 180f)] float degreesPerSecond = 12f;

        void Update() => transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.World);
    }
}
