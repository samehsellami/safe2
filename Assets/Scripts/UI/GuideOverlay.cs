using SafeGestures.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SafeGestures.UI
{
    /// <summary>
    /// Couche d'interface toujours présente, créée automatiquement (aucune régénération nécessaire), dessinée en IMGUI avec
    /// la charte <see cref="UiTheme"/> :
    /// <list type="bullet">
    /// <item>Play depuis n'importe quelle scène SafeGestures : redirection vers S00_Boot (parcours complet) ;</item>
    /// <item>S00 : écran de chargement ;</item>
    /// <item>S01 : rien (l'écran « Bienvenue » est en UI Toolkit : Accueil.uxml / Accueil.uss, AccueilUI) ;</item>
    /// <item>S02/S03 : carte de l'étape en cours et aide des commandes (H) ;</item>
    /// <item>S04/S05 : rappel de ce qu'il faut faire.</item>
    /// </list>
    /// </summary>
    public sealed class GuideOverlay : MonoBehaviour
    {
        private static GuideOverlay instance;
        private static bool firstSceneChecked;
        private static string instructionTitle, instructionBody;
        private static float instructionTime = -1f;

        private bool showCommands;
        private float sceneStart, bootStart;
        private string sceneName;
        private Scenario.ScenarioController scenario;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            // Lancement depuis une autre scène SafeGestures (ex. S03 ouverte dans l'éditeur) : on repart de l'écran d'accueil.
            if (!firstSceneChecked)
            {
                firstSceneChecked = true;
                string first = SceneManager.GetActiveScene().name;
                if (first != SceneNames.Boot && System.Array.IndexOf(SceneNames.All, first) >= 0)
                {
                    SceneManager.LoadScene(SceneNames.Boot);
                }
            }
            if (instance) return;
            var go = new GameObject("GuideOverlay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GuideOverlay>();
        }

        private static string errorText;
        private static GUIStyle errorStyle;
        private static float errorUntil;

        /// <summary>Affiche une erreur bloquante bien visible (ex. scène manquante) pendant 15 s.</summary>
        public static void ShowError(string message)
        {
            errorText = message;
            errorUntil = Time.unscaledTime + 15f;
        }

        /// <summary>Appelé par FeedbackController à chaque nouvelle consigne de phase.</summary>
        public static void SetInstruction(string titleText, string body)
        {
            instructionTitle = titleText;
            instructionBody = body;
            instructionTime = Time.time;
        }

        /// <summary>Conservé pour FeedbackController ; le dernier retour est affiché par le HUD et le guide contextuel.</summary>
        public static void SetFeedback(string message) { }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        private void Start() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            sceneName = scene.name;
            sceneStart = Time.time;
            bootStart = Time.unscaledTime;
            instructionTitle = instructionBody = null;
            instructionTime = -1f;
            scenario = null;
            TextScaler.ApplyAll();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || GuidePrefs.XrActive) return; // XR : manettes uniquement
            if (kb.hKey.wasPressedThisFrame && (sceneName == SceneNames.Tutoriel || sceneName == SceneNames.Scenario)) showCommands = !showCommands;
            var gm = GameManager.Instance;
            if (sceneName == SceneNames.Boot && Time.unscaledTime - bootStart > 2f && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                GameManager.EnsureExists().LoadScene(SceneNames.Accueil);
            else if ((sceneName == SceneNames.Debriefing || sceneName == SceneNames.PostTest) && kb.backspaceKey.wasPressedThisFrame && gm != null)
                gm.LoadScene(SceneNames.Accueil);
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            UiTheme.Ensure();
            if (errorText != null && Time.unscaledTime < errorUntil)
            {
                GUI.depth = -100;
                float w = Mathf.Min(Screen.width * 0.7f, UiTheme.Base * 50f);
                if (errorStyle == null || errorStyle.fontSize != UiTheme.Prompt.fontSize)
                    errorStyle = new GUIStyle(UiTheme.Prompt) { wordWrap = true, clipping = TextClipping.Overflow, alignment = TextAnchor.MiddleLeft,
                        normal = { background = UiTheme.Rounded(UiTheme.Red, 14), textColor = Color.white } };
                var style = errorStyle;
                GUI.Box(new Rect((Screen.width - w) / 2f, Screen.height * 0.4f, w, style.CalcHeight(new GUIContent(errorText), w) + 8), errorText, style);
            }
            if (sceneName == SceneNames.Boot) DrawBoot();
            else if (sceneName == SceneNames.Accueil) DrawAccueilFallback();
            else if (sceneName == SceneNames.Tutoriel || sceneName == SceneNames.Scenario) DrawInGame();
            else if (GuidePrefs.XrActive) return; // XR : tout est sur le panneau 3D, pas de bulle clavier par-dessus
            else if (sceneName == SceneNames.Debriefing) Corner("Débriefing", "Lisez votre score par compétence et vos erreurs, puis passez au post-test.  •  Retour arrière : accueil");
            else if (sceneName == SceneNames.PostTest) Corner("Post-test", "Répondez aux questions avec la souris.  •  Retour arrière : accueil");
        }

        private void DrawBoot()
        {
            UiTheme.Background();
            // Problèmes détectés par le chargement (BootLoader) : affichés ici, sinon le fond les cacherait.
            var problems = new System.Collections.Generic.List<string>();
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>())
                if (doc.rootVisualElement != null)
                    UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(doc.rootVisualElement, null, "message--error")
                        .ForEach(l => problems.Add(l.text));
            if (problems.Count > 0)
            {
                int b0 = UiTheme.Base;
                float w0 = Mathf.Min(Screen.width * 0.8f, b0 * 50f);
                GUILayout.BeginArea(new Rect((Screen.width - w0) / 2f, Screen.height * 0.15f, w0, Screen.height * 0.75f));
                GUILayout.BeginVertical(UiTheme.CardStyle);
                GUILayout.Label("Le chargement a trouvé un problème", UiTheme.H1);
                foreach (var p in problems) GUILayout.Label(p, UiTheme.Body);
                GUILayout.Space(b0);
                GUILayout.Label("Entrée : continuer quand même  •  Le détail est dans la Console (lignes [Boot]).", UiTheme.H2);
                GUILayout.EndVertical();
                GUILayout.EndArea();
                return;
            }
            float s = UiTheme.Base * 4f;
            UiTheme.Cross(new Rect((Screen.width - s) / 2f, Screen.height * 0.3f, s, s));
            GUI.Label(new Rect(0, Screen.height * 0.3f + s + 20, Screen.width, UiTheme.Base * 4), "SafeGestures", UiTheme.Hero);
            int dots = (int)(Time.unscaledTime * 2f) % 4;
            GUI.Label(new Rect(0, Screen.height * 0.3f + s + 20 + UiTheme.Base * 4, Screen.width, UiTheme.Base * 2),
                "Chargement" + new string('.', dots) + (Time.unscaledTime - bootStart > 2f ? "   (Entrée pour continuer)" : string.Empty),
                new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleCenter });
        }

        /// <summary>Si l'écran d'accueil UI Toolkit ne s'affiche pas, on le dit et on garde un moyen d'avancer.</summary>
        private void DrawAccueilFallback()
        {
            if (Time.time - sceneStart < 1.5f) return;
            var doc = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>();
            bool ok = doc != null && doc.visualTreeAsset != null && doc.panelSettings != null && doc.rootVisualElement != null &&
                      doc.rootVisualElement.childCount > 0 && doc.rootVisualElement.panel != null;
            if (ok) return;
            UiTheme.Background();
            Corner("L'écran d'accueil ne s'est pas chargé",
                "Ouvrez l'onglet Console (en bas) et envoyez la première ligne rouge ou jaune.\nEntrée : commencer quand même la mise en situation.");
            var kb = Keyboard.current;
            if (kb != null && kb.enterKey.wasPressedThisFrame) GameManager.EnsureExists().LoadScene(SceneNames.Scenario);
        }

        private void DrawInGame()
        {
            if (sceneName == SceneNames.Scenario)
            {
                if (scenario == null) scenario = FindAnyObjectByType<Scenario.ScenarioController>();
                if (scenario != null && scenario.BriefingOpen)
                {
                    sceneStart = Time.time; // le délai « n'a pas démarré » compte après l'écran de mission
                    return;
                }
            }

            int b = UiTheme.Base;
            if (instructionTime < 0f && Time.time - sceneStart > 5f)
            {
                Corner("La mise en situation n'a pas démarré", "Ouvrez la Console (Window > General > Console) et envoyez la première erreur rouge.");
                return;
            }

            // Écran épuré : une seule petite pastille d'aide ; le détail des commandes s'ouvre avec H.
            if (GuidePrefs.XrActive) return; // en XR : pas de raccourcis clavier, aide sur le panneau 3D
            var chip = new GUIContent(sceneName == SceneNames.Scenario ? "H  Aide   ·   R  Répéter la consigne" : "H  Aide");
            var size = UiTheme.Pill.CalcSize(chip);
            GUI.Label(new Rect(16, Screen.height - size.y - 16, size.x, size.y), chip, UiTheme.Pill);
            if (!showCommands) return;

            float w = Mathf.Min(Screen.width * 0.32f, b * 22f);
            GUILayout.BeginArea(new Rect(16, Screen.height * 0.25f, w, Screen.height * 0.6f));
            GUILayout.BeginVertical(UiTheme.CardStyle);
            GUILayout.Label("COMMANDES", UiTheme.H2);
            GUILayout.Label($"{K(Key.W)} {K(Key.A)} {K(Key.S)} {K(Key.D)}  se déplacer\nSouris  regarder\nClic gauche  agir sur ce que vise le viseur\n" +
                            $"C  se placer derrière / se libérer\n{K(Key.E)} maintenu  vérifier la respiration\n{K(Key.Q)}  téléphone\n" +
                            $"{K(Key.V)} maintenu  commande vocale\nR  répéter la consigne\n{K(Key.Escape)}  pause", UiTheme.Body);
            if (instructionTime >= 0f)
            {
                GUILayout.Space(b * 0.5f);
                GUILayout.Label("ÉTAPE EN COURS : " + instructionTitle, UiTheme.H2);
                GUILayout.Label(instructionBody, UiTheme.Small);
            }
            GUILayout.Label("H  fermer", UiTheme.Small);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private static void Corner(string title, string text)
        {
            int b = UiTheme.Base;
            float w = Mathf.Min(Screen.width * 0.32f, b * 26f);
            GUILayout.BeginArea(new Rect(16, 16, w, b * 8f));
            GUILayout.BeginVertical(UiTheme.CardStyle);
            GUILayout.Label(title, UiTheme.H2);
            GUILayout.Label(text, UiTheme.Body);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        /// <summary>Nom de la touche selon la disposition du clavier (AZERTY : W s'affiche Z, A s'affiche Q…).</summary>
        public static string K(Key key)
        {
            var kb = Keyboard.current;
            string name = kb != null ? kb[key].displayName : key.ToString();
            return string.IsNullOrEmpty(name) ? key.ToString() : name.ToUpperInvariant();
        }
    }
}
