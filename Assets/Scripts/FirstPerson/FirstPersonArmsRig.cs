using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SafeGestures.FirstPerson
{
    /// <summary>
    /// Rendu anti-clipping de la main FPS : la main est placée sur le layer FirstPersonArms, exclu de la caméra de base
    /// et rendu par une caméra Overlay URP empilée (profondeur effacée) : elle ne traverse jamais les murs de l'hôpital.
    /// </summary>
    public sealed class FirstPersonArmsRig : MonoBehaviour
    {
        public const string LayerName = "FirstPersonArms";

        [SerializeField] private Camera baseCamera;
        [SerializeField] private Camera overlayCamera;
        [Tooltip("Pose par défaut de la main par rapport à la caméra FPS (documentée dans README.md).")]
        [SerializeField] private Vector3 defaultLocalPosition = Vector3.zero;
        [SerializeField] private Vector3 defaultLocalEuler = Vector3.zero;

        private void Awake()
        {
            int layer = LayerMask.NameToLayer(LayerName);
            if (layer < 0)
            {
                Debug.LogError($"[FirstPersonArmsRig] Layer « {LayerName} » absent : lancez SafeGestures > Configurer le projet.");
                return;
            }

            transform.localPosition = defaultLocalPosition;
            transform.localRotation = Quaternion.Euler(defaultLocalEuler);
            SetLayerRecursively(transform, layer);
            if (!baseCamera) baseCamera = Camera.main;
            if (!baseCamera || !overlayCamera) return;

            baseCamera.cullingMask &= ~(1 << layer);
            overlayCamera.cullingMask = 1 << layer;
            overlayCamera.nearClipPlane = 0.01f;
            overlayCamera.farClipPlane = 5f;

            var overlayData = overlayCamera.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderShadows = false;
            var baseData = baseCamera.GetUniversalAdditionalCameraData();
            if (!baseData.cameraStack.Contains(overlayCamera)) baseData.cameraStack.Add(overlayCamera);
        }

        private void LateUpdate()
        {
            if (baseCamera && overlayCamera) overlayCamera.fieldOfView = baseCamera.fieldOfView;
        }

        public static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root) SetLayerRecursively(child, layer);
        }
    }
}
