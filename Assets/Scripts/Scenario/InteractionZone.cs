using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// Collider de zone (dos, abdomen, épaule, tête, témoin) attaché à un os du personnage.
    /// Le plan local X/Y de la boîte sert à mesurer la précision du placement de la main (centre = 1).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class InteractionZone : MonoBehaviour
    {
        [SerializeField] private ZoneType zoneType = ZoneType.Back;
        [SerializeField] private string displayName = "Dos";

        private BoxCollider box;

        public ZoneType Type => zoneType;
        public string DisplayName => displayName;

        private BoxCollider Box => box ? box : (box = GetComponent<BoxCollider>());

        private void Awake() => Box.isTrigger = true;

        /// <summary>Configuration par les outils d'éditeur (PrefabBuilder) et les tests.</summary>
        public void Configure(ZoneType type, string label)
        {
            zoneType = type;
            displayName = label;
            Box.isTrigger = true;
        }

        /// <summary>Décalage normalisé (-1..1) du point visé par rapport au centre de la zone.</summary>
        public Vector2 NormalizedOffset(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - Box.center;
            Vector3 half = Box.size * 0.5f;
            float x = half.x > 0f ? local.x / half.x : 0f;
            float y = half.y > 0f ? local.y / half.y : 0f;
            return new Vector2(Mathf.Clamp(x, -1f, 1f), Mathf.Clamp(y, -1f, 1f));
        }

        public float Placement01(Vector3 worldPoint) => 1f - Mathf.Clamp01(NormalizedOffset(worldPoint).magnitude);
    }
}
