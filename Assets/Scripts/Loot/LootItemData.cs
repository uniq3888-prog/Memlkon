using UnityEngine;

namespace MimesisClone.Loot
{
    [CreateAssetMenu(menuName = "Mimesis/Loot Item", fileName = "LootItem")]
    public class LootItemData : ScriptableObject
    {
        [Min(1)]
        [SerializeField]
        private int _itemId = 1;

        [SerializeField]
        private string _itemName = "Item";

        [Min(0)]
        [SerializeField]
        private int _value;

        [SerializeField]
        private Sprite _hudSprite;

        [Header("Spawn Constraints")]
        [Min(0.01f)]
        [SerializeField]
        private float _maxWorldSize = 1f;

        [Header("Held View")]
        [SerializeField]
        private Vector3 _heldLocalPosition = new(0f, 0f, 0f);

        [SerializeField]
        private Vector3 _heldLocalEuler = new(0f, 0f, 0f);

        [Header("Icon Preview")]
        [SerializeField, HideInInspector]
        private float _iconPreviewYaw = -35f;

        [SerializeField, HideInInspector]
        private float _iconPreviewPitch = 18f;

        [SerializeField, HideInInspector]
        private float _iconPreviewDistance = 2.3f;

        [SerializeField, HideInInspector]
        private float _iconPreviewFov = 30f;

        public int ItemId => _itemId;
        public string ItemName => _itemName;
        public int Value => _value;
        public Sprite HudSprite => _hudSprite;
        public float MaxWorldSize => _maxWorldSize;
        public Vector3 HeldLocalPosition => _heldLocalPosition;
        public Vector3 HeldLocalEuler => _heldLocalEuler;
        public float IconPreviewYaw => _iconPreviewYaw;
        public float IconPreviewPitch => _iconPreviewPitch;
        public float IconPreviewDistance => _iconPreviewDistance;
        public float IconPreviewFov => _iconPreviewFov;
    }
}
