using SafeGestures.Animations;
using SafeGestures.Core;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.FirstPerson
{
    /// <summary>
    /// Alimente les blend trees de l'Animator « Apprenant » à partir de la visée et de l'appui en cours :
    /// backBlowForce (1D, 0 = main au contact, 1 = armée haut) monte pendant l'appui puis retombe vite au relâchement (frappe) ;
    /// heimlichForce (1D, 0 = poing posé, 1 = compression profonde) suit la durée d'appui ;
    /// handPositionX/Y (2D) suit le point visé dans la zone dos/abdomen.
    /// </summary>
    public sealed class HandGestureBlendTree : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private HandController hand;
        [SerializeField] private GestureRouter router;
        [SerializeField] private PlayerMotor player;
        [Tooltip("Vide = définition du GameManager.")]
        [SerializeField] private ChokeScenarioDefinition definition;
        [Tooltip("Vitesse de retombée de la force au relâchement (par seconde) : produit le mouvement descendant rapide de la claque.")]
        [SerializeField] private float releaseSpeed = 9f;
        [Tooltip("Durée pendant laquelle la pose de geste est conservée après le relâchement.")]
        [SerializeField] private float followThrough = 0.18f;
        [SerializeField] private float positionDamping = 0.08f;

        private AnimatorParameterBridge bridge;
        private float backBlowForce;
        private float heimlichForce;
        private HandPose lastGesturePose = HandPose.Idle;
        private float lastGestureEnd = -1f;

        private void Start()
        {
            bridge = new AnimatorParameterBridge(animator);
            if (!definition) definition = GameManager.EnsureExists().ChokeScenario;
        }

        private void Update()
        {
            if (router == null || hand == null || definition == null) return;
            if (bridge == null) bridge = new AnimatorParameterBridge(animator); // recompilation pendant Play

            HandPose pose;
            if (router.IsPressing && router.PressZone == ZoneType.Back)
            {
                pose = HandPose.BackBlow;
                backBlowForce = Mathf.Clamp01(router.PressDuration / definition.backBlowFirmHold);
                MarkGesture(pose);
            }
            else if (router.IsPressing && router.PressZone == ZoneType.Abdomen)
            {
                pose = HandPose.HeimlichThrust;
                heimlichForce = Mathf.Clamp01(router.PressDuration / definition.thrustDeepHold);
                MarkGesture(pose);
            }
            else
            {
                backBlowForce = Mathf.MoveTowards(backBlowForce, 0f, releaseSpeed * Time.deltaTime);
                heimlichForce = Mathf.MoveTowards(heimlichForce, 0f, releaseSpeed * 0.6f * Time.deltaTime);

                if (Time.time - lastGestureEnd < followThrough) pose = lastGesturePose;
                else if (router.AimedZone == ZoneType.Back && player.IsLocked) pose = HandPose.BehindVictim;
                else if (router.AimedZone == ZoneType.Abdomen && player.IsLocked) pose = HandPose.HeimlichPosition;
                else pose = HandPose.Idle;
            }

            hand.SetAutoPose(pose);
            bridge.SetFloat(AnimParams.BackBlowForce, backBlowForce);
            bridge.SetFloat(AnimParams.HeimlichForce, heimlichForce);
            bridge.SetFloat(AnimParams.HandPositionX, router.AimOffset.x, positionDamping, Time.deltaTime);
            bridge.SetFloat(AnimParams.HandPositionY, router.AimOffset.y, positionDamping, Time.deltaTime);
        }

        private void MarkGesture(HandPose pose)
        {
            lastGesturePose = pose;
            lastGestureEnd = Time.time;
        }
    }
}
