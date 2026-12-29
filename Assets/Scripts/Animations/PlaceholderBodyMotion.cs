using UnityEngine;

namespace SafeGestures.Animations
{
    /// <summary>
    /// Animation procédurale des personnages de remplacement (générés quand aucun personnage Mixamo n'est importé) :
    /// respiration au repos, buste penché et tremblant pendant l'étouffement, allongé si inconscient.
    /// </summary>
    public sealed class PlaceholderBodyMotion : MonoBehaviour
    {
        [SerializeField] private Transform spine;
        [SerializeField] private Transform head;

        private ChokeReactionDriver driver;
        private Quaternion spineRest, headRest, rootRest;
        private float lean;

        private void Awake()
        {
            driver = GetComponent<ChokeReactionDriver>();
            if (spine) spineRest = spine.localRotation;
            if (head) headRest = head.localRotation;
            rootRest = transform.localRotation;
        }

        private void Update()
        {
            bool choking = driver != null && driver.IsChoking;
            bool down = driver != null && (driver.IsUnconscious || driver.IsInRecoveryPosition);
            float t = Time.time;

            lean = Mathf.MoveTowards(lean, choking ? 1f : 0f, Time.deltaTime * 2.5f);
            if (spine)
            {
                float breath = Mathf.Sin(t * 1.6f) * 1.2f;
                float tremble = choking ? Mathf.Sin(t * 23f) * 2.5f : 0f;
                spine.localRotation = spineRest * Quaternion.Euler(18f * lean + breath + tremble, tremble * 0.5f, 0f);
            }
            if (head) head.localRotation = headRest * Quaternion.Euler(choking ? -10f + Mathf.Sin(t * 9f) * 4f : Mathf.Sin(t * 0.7f) * 3f, Mathf.Sin(t * 0.5f) * 6f, 0f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, down ? rootRest * Quaternion.Euler(-90f, 0f, 0f) : rootRest, Time.deltaTime * 3f);
        }
    }
}
