using System;
using SafeGestures.Core;
using SafeGestures.Evaluation;
using SafeGestures.Input;
using SafeGestures.Voice;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// Traduit les entrées (clavier/souris, manette, voix) et le rayon de visée au centre de l'écran
    /// en intentions de l'apprenant (IGestureSource). Seules les zones du layer Interactable sont visées, à portée de bras.
    /// </summary>
    public sealed class GestureRouter : MonoBehaviour, IGestureSource
    {
        [SerializeField] private Camera aimCamera;
        [Tooltip("Portée de la main (m).")]
        [SerializeField] private float reach = 1.4f;
        [SerializeField] private LayerMask interactableMask;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private SafeGesturesInputActions controls;
        private VoiceCommandRecognizer voice;

        private bool pressing;
        private float pressStart;
        private ZoneType pressZone;
        private float pressPlacement;
        private bool lockHeld;
        private bool checkHeld;
        private float checkStart;

        public event Action<GestureSample> PressReleased;
        public event Action<bool> LockChanged;
        private SafeGestures.FirstPerson.PlayerMotor motor;
        public event Action AlertRequested;
        public event Action<float> CheckReleased;
        public event Action<ZoneType> PointedAt;
        public event Action<string, bool> VoiceCommand;
        public event Action PauseToggled;
        public event Action PadToggled;

        /// <summary>Source du temps du scénario pour horodater les gestes (par défaut Time.time).</summary>
        public Func<float> TimeSource { get; set; } = () => Time.time;
        /// <summary>Bloque les gestes (dialogue ouvert, pause). La voix reste active.</summary>
        public bool InputBlocked { get; set; }

        /// <summary>
        /// Mode XR : les gestes viennent des manettes / mains (Inject…), le clavier ne déclenche plus ni geste, ni placement,
        /// ni alerte, ni vérification (la voix et Échap restent actifs).
        /// </summary>
        public bool ExternalInput { get; set; }

        public void SetAimCamera(Camera cam) => aimCamera = cam;

        public void InjectPress(ZoneType zone, float holdDuration, float placement01)
        {
            if (InputBlocked) return;
            PressReleased?.Invoke(new GestureSample(zone, holdDuration, placement01, TimeSource()));
        }

        public void InjectLock(bool locked) => LockChanged?.Invoke(locked);
        public void InjectAlert() { if (!InputBlocked) AlertRequested?.Invoke(); }

        /// <summary>Vérification de la respiration pilotée de l'extérieur (regard posé sur le visage en XR).</summary>
        public void SetExternalCheck(bool held)
        {
            if (held && !checkHeld) { checkHeld = true; checkStart = Time.time; }
            else if (!held && checkHeld) { checkHeld = false; CheckReleased?.Invoke(Time.time - checkStart); }
        }

        public InteractionZone AimedZoneObject { get; private set; }
        public ZoneType AimedZone => AimedZoneObject ? AimedZoneObject.Type : ZoneType.None;
        public Vector2 AimOffset { get; private set; }
        public float AimPlacement { get; private set; }
        public bool IsPressing => pressing;
        public ZoneType PressZone => pressing ? pressZone : ZoneType.None;
        public float PressDuration => pressing ? Time.time - pressStart : 0f;
        public bool IsCheckHeld => checkHeld;
        public float CheckHoldDuration => checkHeld ? Time.time - checkStart : 0f;

        private void Start()
        {
            var gm = GameManager.EnsureExists();
            controls = gm.Controls;
            voice = gm.Voice;
            if (voice) voice.CommandRecognized += OnVoice;
            if (!aimCamera) aimCamera = Camera.main;
            if (interactableMask.value == 0) interactableMask = LayerMask.GetMask("Interactable");
        }

        private void OnDestroy()
        {
            if (voice) voice.CommandRecognized -= OnVoice;
        }

        private void Update()
        {
            if (controls == null) return;
            if (SafeGestures.UI.GuidePrefs.XrActive)
            {
                UpdateAim(); // regard (vérification de la respiration) ; aucune entrée clavier / souris en XR
                return;
            }

            if (controls.WasPressedThisFrame(InputActionId.Pause)) PauseToggled?.Invoke();
            if (controls.WasPressedThisFrame(InputActionId.OpenPad)) PadToggled?.Invoke();

            UpdateAim();
            if (ExternalInput) return;

            if (InputBlocked)
            {
                pressing = false;
                if (checkHeld)
                {
                    checkHeld = false;
                    CheckReleased?.Invoke(0f);
                }
                return;
            }

            bool pressDown = controls.WasPressedThisFrame(InputActionId.Interact)
                             || controls.WasPressedThisFrame(InputActionId.Shortcut_BackBlow)
                             || controls.WasPressedThisFrame(InputActionId.Shortcut_Heimlich);
            bool pressHeld = controls.IsPressed(InputActionId.Interact)
                             || controls.IsPressed(InputActionId.Shortcut_BackBlow)
                             || controls.IsPressed(InputActionId.Shortcut_Heimlich);

            if (!pressing && pressDown)
            {
                pressing = true;
                pressStart = Time.time;
                pressZone = AimedZone;
                pressPlacement = AimPlacement;
            }
            else if (pressing && !pressHeld)
            {
                pressing = false;
                PressReleased?.Invoke(new GestureSample(pressZone, Time.time - pressStart, pressPlacement, TimeSource()));
            }

            // Touche C (ou LT) : un appui pour se placer derrière la victime, un autre appui pour se libérer.
            // Plus besoin de maintenir un bouton pendant les gestes au clic gauche.
            if (controls.WasPressedThisFrame(InputActionId.LockPosition))
            {
                if (motor == null) motor = FindAnyObjectByType<SafeGestures.FirstPerson.PlayerMotor>();
                bool locked = motor != null ? motor.IsLocked : lockHeld;
                lockHeld = !locked;
                LockChanged?.Invoke(lockHeld);
            }

            if (controls.WasPressedThisFrame(InputActionId.Shortcut_Alert)) AlertRequested?.Invoke();
            if (controls.WasPressedThisFrame(InputActionId.Point)) PointedAt?.Invoke(AimedZone);

            if (controls.WasPressedThisFrame(InputActionId.Shortcut_Check) && !checkHeld)
            {
                checkHeld = true;
                checkStart = Time.time;
            }
            else if (checkHeld && !controls.IsPressed(InputActionId.Shortcut_Check))
            {
                checkHeld = false;
                CheckReleased?.Invoke(Time.time - checkStart);
            }
        }

        private void UpdateAim()
        {
            AimedZoneObject = null;
            if (!aimCamera) return;
            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            int count = Physics.RaycastNonAlloc(ray, hits, reach, interactableMask, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            RaycastHit bestHit = default;
            for (int i = 0; i < count; i++)
            {
                var zone = hits[i].collider.GetComponent<InteractionZone>();
                if (zone == null || hits[i].distance >= best) continue;
                best = hits[i].distance;
                bestHit = hits[i];
                AimedZoneObject = zone;
            }
            if (AimedZoneObject)
            {
                AimOffset = AimedZoneObject.NormalizedOffset(bestHit.point);
                AimPlacement = AimedZoneObject.Placement01(bestHit.point);
            }
            else
            {
                AimOffset = Vector2.zero;
                AimPlacement = 0f;
            }
        }

        private void OnVoice(string commandId, float confidence, bool viaFallback) => VoiceCommand?.Invoke(commandId, viaFallback);
    }
}
