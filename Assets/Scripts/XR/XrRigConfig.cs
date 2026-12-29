using UnityEngine;

namespace SafeGestures.XR
{
    /// <summary>
    /// Prefabs XR utilisés par le mode XR (créé par SafeGestures > 6. Configurer le mode XR, dans Resources/SafeGestures).
    /// </summary>
    [CreateAssetMenu(menuName = "SafeGestures/Configuration XR", fileName = "XrRigConfig")]
    public sealed class XrRigConfig : ScriptableObject
    {
        public const string ResourcePath = "SafeGestures/XrRigConfig";

        [Tooltip("XR Origin des échantillons XRI (« XR Origin Hands (XR Rig) » ou « XR Origin (XR Rig) »).")]
        public GameObject xrOrigin;
        [Tooltip("XR Interaction Simulator (ou XR Device Simulator) : ajouté quand aucun casque n'est actif.")]
        public GameObject simulator;
        [Tooltip("Toujours ajouter le simulateur, même si un casque est détecté.")]
        public bool alwaysSimulate;
        [Tooltip("Active la simulation XR en lançant S03 directement dans Unity Editor.")]
        public bool previewScenarioInEditor = true;
        [Tooltip("Modèles riggés de remplacement quand les manettes sont suivies plutôt que les mains.")]
        public GameObject leftControllerHand;
        public GameObject rightControllerHand;
    }
}
