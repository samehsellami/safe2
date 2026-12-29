using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Réparation automatique des écrans UI Toolkit au chargement de chaque scène (avant les Start) :
    /// sans thème (Theme Style Sheet) les textes n'ont pas de police et l'écran reste vide ; sans PanelSettings rien
    /// ne s'affiche. On complète ce qui manque avec un thème et des réglages de secours chargés depuis Resources,
    /// et on signale le problème dans la Console.
    /// </summary>
    public static class UiBootstrap
    {
        private static readonly string[] ScreenDocuments = { "Boot", "Accueil", "HUD", "Debriefing", "PostTest", "PhoneDialog" };
        private static ThemeStyleSheet theme;
        private static PanelSettings fallbackPanel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) => RepairAll();
        }

        public static void RepairAll()
        {
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include))
                Repair(doc);
        }

        private static void Repair(UIDocument doc)
        {
            // Important : on ne recrée jamais l'arbre visuel (les contrôleurs ont déjà récupéré et masqué leurs éléments
            // dans OnEnable) ; on corrige seulement les réglages du panneau, appliqués à chaud.
            if (doc.panelSettings == null)
            {
                if (System.Array.IndexOf(ScreenDocuments, doc.name) < 0)
                {
                    // Panneau rendu dans une texture (téléphone, consignes 3D, rapport mural) : ne pas l'afficher à l'écran.
                    Debug.LogError($"[SafeGestures] {doc.name} : PanelSettings manquant. Relancez SafeGestures > Assistant > 3. Générer.");
                    doc.gameObject.SetActive(false);
                    return;
                }
                Debug.LogWarning($"[SafeGestures] {doc.name} : PanelSettings manquant, réglages de secours utilisés.");
                doc.panelSettings = FallbackPanel();
            }
            if (doc.panelSettings.themeStyleSheet == null)
            {
                Debug.LogWarning($"[SafeGestures] {doc.panelSettings.name} : aucun thème (Theme Style Sheet), les textes seraient invisibles. Thème par défaut appliqué.");
                doc.panelSettings.themeStyleSheet = Theme();
            }
            if (doc.visualTreeAsset == null)
                Debug.LogError($"[SafeGestures] {doc.name} : aucun fichier UXML assigné (Source Asset). Relancez SafeGestures > Assistant > 3. Générer.");
        }

        private static ThemeStyleSheet Theme()
        {
            if (theme == null) theme = Resources.Load<ThemeStyleSheet>("SafeGesturesUI/RuntimeTheme");
            return theme;
        }

        public static PanelSettings FallbackPanel()
        {
            if (fallbackPanel != null) return fallbackPanel;
            fallbackPanel = ScriptableObject.CreateInstance<PanelSettings>();
            fallbackPanel.name = "PS_Secours";
            fallbackPanel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            fallbackPanel.referenceResolution = new Vector2Int(1920, 1080);
            fallbackPanel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            fallbackPanel.match = 0.5f;
            fallbackPanel.themeStyleSheet = Theme();
            return fallbackPanel;
        }
    }
}
