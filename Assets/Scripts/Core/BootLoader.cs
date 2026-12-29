using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.Core
{
    /// <summary>S00_Boot : crée le GameManager, vérifie les ressources puis ouvre l'accueil (ou affiche les problèmes).</summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private float minimumDisplayTime = 1f;

        private IEnumerator Start()
        {
            Time.timeScale = 1f; // une pause restée active (Échap) bloquerait le chargement
            var root = document.rootVisualElement;
            root.AddToClassList("boot-root");
            var title = new Label("SafeGestures — Étouffement (PSC1 / SST)");
            title.AddToClassList("h1");
            var status = new Label("Vérification des ressources…");
            root.Add(title);
            root.Add(status);

            GameManager gm;
            var warnings = new List<string>();
            List<string> errors;
            try
            {
                gm = GameManager.EnsureExists();
                errors = RuntimeAssetVerifier.Verify(gm, warnings);
            }
            catch (System.Exception ex)
            {
                status.text = "Démarrage impossible : " + ex.Message;
                Debug.LogException(ex);
                yield break;
            }

            foreach (var w in warnings)
            {
                Debug.LogWarning("[Boot] " + w);
                var l = new Label("Avertissement : " + w);
                l.AddToClassList("message--warning");
                root.Add(l);
            }

            if (errors.Count == 0)
            {
                status.text = "Ressources vérifiées.";
                yield return new WaitForSecondsRealtime(minimumDisplayTime + (warnings.Count > 0 ? 2f : 0f));
                gm.LoadScene(SceneNames.Accueil);
                yield break;
            }

            status.text = $"{errors.Count} problème(s) bloquant(s) :";
            foreach (var e in errors)
            {
                Debug.LogError("[Boot] " + e);
                var l = new Label("• " + e);
                l.AddToClassList("message--error");
                root.Add(l);
            }
            var quit = new Button(Application.Quit) { text = "Quitter" };
            root.Add(quit);
        }
    }
}
