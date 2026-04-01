using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class NpcSpawnPoint : MonoBehaviour
    {
        [Header("Gizmos")]
        [SerializeField]
        private Color _gizmoColor = new Color(1f, 0.35f, 0.55f, 0.9f);

        [SerializeField]
        [Min(0.05f)]
        private float _gizmoRadius = 0.28f;

        [SerializeField]
        [Min(0.1f)]
        private float _forwardLength = 1f;

        private void OnDrawGizmos()
        {
            Draw(false);
        }

        private void OnDrawGizmosSelected()
        {
            Draw(true);
        }

        private void Draw(bool selected)
        {
            var color = selected ? Color.Lerp(_gizmoColor, Color.white, 0.25f) : _gizmoColor;
            var radius = Mathf.Max(0.05f, _gizmoRadius);
            var length = Mathf.Max(0.1f, _forwardLength);
            var origin = transform.position;
            var forward = transform.forward.normalized;

            Gizmos.color = color;
            Gizmos.DrawWireSphere(origin, radius);
            Gizmos.DrawSphere(origin, radius * 0.12f);

            var tip = origin + forward * length;
            Gizmos.DrawLine(origin, tip);
            var right = Quaternion.AngleAxis(150f, Vector3.up) * forward;
            var left = Quaternion.AngleAxis(-150f, Vector3.up) * forward;
            var headSize = Mathf.Min(length * 0.25f, 0.3f);
            Gizmos.DrawLine(tip, tip + right * headSize);
            Gizmos.DrawLine(tip, tip + left * headSize);

#if UNITY_EDITOR
            UnityEditor.Handles.color = color;
            UnityEditor.Handles.Label(origin + Vector3.up * (radius + 0.2f), "NPC Spawn");
#endif
        }
    }
}
