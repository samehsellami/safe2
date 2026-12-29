using System.Collections.Generic;
using SafeGestures.Animations;
using SafeGestures.Scenario;
using Unity.Cinemachine;
using UnityEngine;

namespace SafeGestures.FirstPerson
{
    /// <summary>
    /// Main de l'apprenant (modèle CGTrader) en vue FPS. Résout la pose à afficher
    /// (pose ponctuelle &gt; pose maintenue par une phase &gt; pose automatique du HandGestureBlendTree),
    /// écrit handState dans l'Animator « Apprenant », plie les doigts si le modèle est riggé,
    /// fait trembler la main (force insuffisante / mauvais placement) et déclenche les impulsions Cinemachine.
    /// </summary>
    public sealed class HandController : MonoBehaviour, IHandPresenter
    {
        [SerializeField] private Animator animator;
        [Tooltip("Pivot additif du tremblement (enfant de HandRoot, parent du modèle).")]
        [SerializeField] private Transform tremblePivot;
        [SerializeField] private GameObject phoneProp;
        [SerializeField] private CinemachineImpulseSource impulseSource;

        [Header("Doigts (si le modèle possède des os)")]
        [Tooltip("Racine de recherche des os de doigts (le modèle de main).")]
        [SerializeField] private Transform fingerSearchRoot;
        [SerializeField] private Vector3 curlAxis = Vector3.right;
        [SerializeField] private float maxCurlDegrees = 70f;
        [SerializeField] private float curlSpeed = 10f;

        private static readonly string[] FingerKeywords = { "thumb", "index", "middle", "ring", "pinky", "little", "finger", "pouce", "doigt" };

        private readonly List<Transform> fingerBones = new List<Transform>();
        private readonly List<Quaternion> fingerRest = new List<Quaternion>();
        private readonly List<bool> isIndex = new List<bool>();
        private AnimatorParameterBridge bridge;

        private HandPose overridePose;
        private float overrideUntil = -1f;
        private HandPose heldPose;
        private bool hasHeldPose;
        private HandPose autoPose = HandPose.Idle;
        private float curl;
        private float tremble;
        private float trembleUntil;

        public HandPose CurrentPose { get; private set; } = HandPose.Idle;

        private void Awake()
        {
            bridge = new AnimatorParameterBridge(animator);
            if (fingerSearchRoot) CollectFingers(fingerSearchRoot);
        }

        /// <summary>Pose calculée chaque image par HandGestureBlendTree (visée, appui).</summary>
        public void SetAutoPose(HandPose pose) => autoPose = pose;

        public void PlayOverride(HandPose pose, float duration)
        {
            overridePose = pose;
            overrideUntil = Time.time + duration;
        }

        public void SetHeldPose(HandPose pose, bool active)
        {
            if (active)
            {
                heldPose = pose;
                hasHeldPose = true;
            }
            else if (hasHeldPose && heldPose == pose)
            {
                hasHeldPose = false;
            }
        }

        public void Tremble(float intensity, float duration)
        {
            tremble = Mathf.Max(tremble, Mathf.Clamp01(intensity));
            trembleUntil = Mathf.Max(trembleUntil, Time.time + duration);
        }

        public void Impulse(Vector3 velocity)
        {
            if (impulseSource) impulseSource.GenerateImpulseWithVelocity(velocity);
        }

        private void Update()
        {
            // Après une recompilation pendant Play, les champs privés sont perdus : on recrée le pont au besoin.
            if (bridge == null) bridge = new AnimatorParameterBridge(animator);
            // Une pose maintenue (téléphone, respiration…) prime sur la pose automatique, sauf pendant un geste en cours.
            bool gestureActive = autoPose == HandPose.BackBlow || autoPose == HandPose.HeimlichThrust;
            HandPose pose = Time.time < overrideUntil ? overridePose
                : hasHeldPose && !gestureActive ? heldPose
                : autoPose;
            CurrentPose = pose;
            bridge.SetInteger(AnimParams.HandState, (int)pose);
            if (phoneProp) phoneProp.SetActive(pose == HandPose.CallingHelp);
            curl = Mathf.MoveTowards(curl, CurlFor(pose), curlSpeed * Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (tremblePivot)
            {
                float k = Time.time < trembleUntil ? tremble : 0f;
                if (Time.time >= trembleUntil) tremble = 0f;
                float t = Time.time * 38f;
                tremblePivot.localPosition = new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, t) - 0.5f, 0f) * (0.012f * k);
                tremblePivot.localRotation = Quaternion.Euler((Mathf.PerlinNoise(t, 0.7f) - 0.5f) * 6f * k, 0f, (Mathf.PerlinNoise(0.9f, t) - 0.5f) * 6f * k);
            }

            for (int i = 0; i < fingerBones.Count; i++)
            {
                // Pointage : index tendu, autres doigts repliés.
                float c = CurrentPose == HandPose.Pointing ? (isIndex[i] ? 0f : 1f) : curl;
                fingerBones[i].localRotation = fingerRest[i] * Quaternion.AngleAxis(c * maxCurlDegrees, curlAxis);
            }
        }

        private static float CurlFor(HandPose pose)
        {
            switch (pose)
            {
                case HandPose.HeimlichPosition:
                case HandPose.HeimlichThrust: return 1f;    // poing fermé
                case HandPose.CallingHelp: return 0.65f;    // tient le téléphone
                case HandPose.Idle: return 0.25f;
                case HandPose.Reach: return 0.1f;
                default: return 0f;                         // paume ouverte (claque, respiration)
            }
        }

        private void CollectFingers(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                bool match = false;
                foreach (var k in FingerKeywords) if (n.Contains(k)) { match = true; break; }
                if (!match || t.GetComponent<Renderer>() != null) continue;
                fingerBones.Add(t);
                fingerRest.Add(t.localRotation);
                isIndex.Add(n.Contains("index"));
            }
        }
    }
}
