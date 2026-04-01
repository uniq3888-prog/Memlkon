using UnityEngine;
using UnityEngine.Serialization;

namespace MimesisClone.Loot
{
    [DisallowMultipleComponent]
    public class LootSpawnPoint : MonoBehaviour
    {
        [Header("Spawn")]
        [SerializeField]
        [FormerlySerializedAs("_gizmoRadius")]
        [Min(0.05f)]
        private float _maxSize = 0.5f;

        [Header("Gizmos")]
        [SerializeField]
        private Color _gizmoColor = new Color(1f, 0.75f, 0.2f, 0.85f);

        [SerializeField]
        [Min(0.1f)]
        private float _forwardLength = 0.75f;

        public float MaxSize => _maxSize;

        private void OnDrawGizmos()
        {
            DrawSpawnGizmo(false);
        }

        private void OnDrawGizmosSelected()
        {
            DrawSpawnGizmo(true);
        }

        private void DrawSpawnGizmo(bool selected)
        {
            var baseColor = selected ? Color.Lerp(_gizmoColor, Color.white, 0.25f) : _gizmoColor;
            var pivot = transform.position;
            var forward = transform.forward.normalized;
            var radius = Mathf.Max(0.05f, _maxSize * 0.5f);
            var length = Mathf.Max(0.1f, _forwardLength);
            var position = pivot + Vector3.up * radius;

            Gizmos.color = baseColor;
            Gizmos.DrawWireCube(position, Vector3.one * radius * 2f);
            Gizmos.DrawCube(position, Vector3.one * radius * 0.3f);
            Gizmos.DrawLine(pivot, position);

            var tip = position + forward * length;
            Gizmos.DrawLine(position, tip);

            var right = Quaternion.AngleAxis(150f, Vector3.up) * forward;
            var left = Quaternion.AngleAxis(-150f, Vector3.up) * forward;
            var headSize = Mathf.Min(length * 0.25f, 0.25f);
            Gizmos.DrawLine(tip, tip + right * headSize);
            Gizmos.DrawLine(tip, tip + left * headSize);

#if UNITY_EDITOR
            UnityEditor.Handles.color = baseColor;
            UnityEditor.Handles.Label(position + Vector3.up * (radius + 0.2f), $"Loot Spawn (MaxSize: {_maxSize:0.##})");
#endif
        }
    }
}
