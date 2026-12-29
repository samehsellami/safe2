using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SafeGestures.XR
{
    /// <summary>
    /// Rend une zone du corps (dos, ventre, épaule, visage) ou le témoin utilisable en XR :
    /// <list type="bullet">
    /// <item>claque : mouvement rapide de la main (≥ 1 m/s) qui entre dans la zone, à portée de main ;</item>
    /// <item>appui : gâchette / pincement sur la zone (main ou rayon), la durée d'appui = force ;</item>
    /// <item>surbrillance jaune quand une main ou un rayon survole la zone ; vibration de la manette à chaque geste.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class XrZoneInteractable : MonoBehaviour
    {
        private const float SlapSpeed = 1.0f;
        private const float SlapReach = 0.4f;
        private const float Cooldown = 0.45f;

        private InteractionZone zone;
        private XRSimpleInteractable interactable;
        private XrScenarioRig rig;
        private GameObject highlight;
        private float selectStart, lastGesture = -10f;
        private int hoverCount;

        public void Init(XrScenarioRig owner, Material highlightMaterial)
        {
            rig = owner;
            zone = GetComponent<InteractionZone>();
            interactable = GetComponent<XRSimpleInteractable>();
            interactable.hoverEntered.AddListener(OnHoverEntered);
            interactable.hoverExited.AddListener(_ => { SetHighlight(--hoverCount > 0); if (hoverCount <= 0) rig.SetHovered(this, false); });
            interactable.selectEntered.AddListener(_ => selectStart = Time.time);
            interactable.selectExited.AddListener(OnSelectExited);

            highlight = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            highlight.name = "XR_Surbrillance";
            Destroy(highlight.GetComponent<Collider>());
            highlight.transform.SetParent(transform, false);
            float s = 0.07f / Mathf.Max(0.0001f, transform.lossyScale.x);
            highlight.transform.localScale = Vector3.one * s;
            highlight.GetComponent<Renderer>().sharedMaterial = highlightMaterial;
            highlight.SetActive(false);
        }

        private void SetHighlight(bool on)
        {
            hoverCount = Mathf.Max(0, hoverCount);
            if (highlight) highlight.SetActive(on);
        }

        private void OnHoverEntered(HoverEnterEventArgs args)
        {
            hoverCount++;
            SetHighlight(true);
            rig?.SetHovered(this, true, args.interactorObject.transform);
            if (zone == null || rig == null) return;
            if (zone.Type != ZoneType.Back && zone.Type != ZoneType.Shoulder) return;
            var t = args.interactorObject.transform;
            if (Vector3.Distance(t.position, transform.position) > SlapReach) return;
            if (rig.SpeedOf(t) < SlapSpeed) return;
            Fire(zone.Type, 0.7f, t, 0.9f, 0.08f);
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (zone == null || rig == null || args.isCanceled) return;
            float hold = Mathf.Max(0.05f, Time.time - selectStart);
            bool deep = zone.Type == ZoneType.Abdomen;
            Fire(zone.Type, hold, args.interactorObject.transform, deep ? 0.7f : 0.5f, deep ? 0.35f : 0.1f);
        }

        public ZoneType Type => zone != null ? zone.Type : ZoneType.None;

        private void Fire(ZoneType type, float hold, Transform interactor, float amplitude, float duration)
        {
            if (Time.time - lastGesture < Cooldown) return;
            lastGesture = Time.time;
            rig.Gesture(type, hold, interactor, amplitude, duration);
        }
    }
}
