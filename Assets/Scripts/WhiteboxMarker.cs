using UnityEngine;

namespace GardenLevel
{
    public sealed class WhiteboxMarker : MonoBehaviour
    {
        public enum Kind { Area, Sign, Shrine, Hub, Action, Gate, Passage }

        public Kind kind;
        public string title;
        public string message;
        public string flag;
        public string requires;
        public Vector3 size;
        public bool canUnlock;
        public WhiteboxMarker destination;
        public GameObject encounter;

        public Vector3 Arrival => transform.position + transform.forward * 1.65f + Vector3.up * 0.12f;
    }
}
