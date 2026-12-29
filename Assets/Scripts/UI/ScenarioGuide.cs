using System.Collections.Generic;
using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SafeGestures.UI
{
    /// <summary>
    /// Guide contextuel pendant le scénario, créé automatiquement dès qu'un ScenarioController est présent :
    /// <list type="bullet">
    /// <item>selon la phase, la distance à la victime, la position (derrière / verrouillé) et la zone visée, il dit
    /// exactement quoi faire et sur quoi cliquer (« [Clic gauche] Claque ferme entre les omoplates (2/5) ») ;</item>
    /// <item>la consigne est affichée sous le viseur et lue à voix haute quand elle change ;</item>
    /// <item>une flèche jaune flotte au-dessus de la cible du moment (victime, témoin, DAE, horloge, porte, gel) ;</item>
    /// <item>tâches complémentaires (non notées, tracées dans le journal) : prendre le DAE, noter l'heure de l'expulsion,
    /// accueillir les secours à la porte, se désinfecter les mains.</item>
    /// </list>
    /// </summary>
    public sealed class ScenarioGuide : MonoBehaviour
    {
        private const float NearVictim = 2.2f;
        private const float ReachDistance = 3f;
        private static readonly Vector3 DoorPoint = new Vector3(0f, 0f, 0.4f);

        private sealed class ExtraTask
        {
            public string id, label, objectName, action, voice;
            public int fromPhase, toPhase;
            public bool byProximity, done, announced;
            public Transform target;
        }

        private ScenarioController controller;
        private GestureRouter router;
        private AlertDialogController alert;
        private FeedbackController feedback;
        private Camera cam;
        private InteractionZone witnessZone;
        private readonly List<ExtraTask> tasks = new List<ExtraTask>();

        private string hint, hintVoice, spokenHint;
        private float hintSince, lastSpoken = -99f;
        private Vector3? markerTarget;
        private Transform marker;
        private GUIStyle promptStyle, listStyle, listTitle, bigTitle, bodyStyle, buttonStyle, stepOn, stepOff, stepDone;
        private readonly Dictionary<ZoneType, InteractionZone> victimZones = new Dictionary<ZoneType, InteractionZone>();
        private static readonly string[] PhaseNames = { "1 Évaluer", "2 Reconnaître", "3 Désobstruer", "4 Alerter", "5 Surveiller", "Rapport" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => Attach();
            Attach();
        }

        private static void Attach()
        {
            var c = FindAnyObjectByType<ScenarioController>();
            if (c != null && c.GetComponent<ScenarioGuide>() == null) c.gameObject.AddComponent<ScenarioGuide>();
        }

        /// <summary>Guide de la scène en cours (lu par le mode XR pour afficher la consigne dans le casque).</summary>
        public static ScenarioGuide Instance { get; private set; }
        /// <summary>Consigne d'action affichée sous le viseur.</summary>
        public string CurrentHint => hint;

        /// <summary>Valide une tâche complémentaire (dae, heure, porte, gel) depuis une autre interaction (saisie XR…).</summary>
        public void CompleteTask(string id) => TryCompleteTask(id);

        public bool TryCompleteTask(string id)
        {
            var ctx = controller != null ? controller.Context : null;
            if (ctx == null || controller.Runner == null) return false;
            int phase = controller.Runner.PhaseIndex;
            var task = tasks.Find(t => t.id == id);
            if (task == null) return false;
            if (task.done) return true;
            if (phase < task.fromPhase || phase > task.toPhase) return false;
            Complete(ctx, task, phase);
            return true;
        }

        private void Awake() => Instance = this;

        /// <summary>Relit la consigne à voix haute (touche R, ou clic d'un joystick en XR).</summary>
        public void RepeatHint()
        {
            if (hintVoice != null && feedback != null) feedback.PlayVoice(null, hintVoice, interrupt: true);
        }

        private void Start()
        {
            controller = GetComponent<ScenarioController>();
            router = FindAnyObjectByType<GestureRouter>();
            feedback = FindAnyObjectByType<FeedbackController>();
            var hud = FindAnyObjectByType<HudController>();
            if (hud != null) hud.SetCompact(GuidePrefs.Guided);
            // Mode guidé : le panneau 3D au-dessus de la victime (vu de dessous, illisible) est masqué ; tout passe par la bulle.
            var world = FindAnyObjectByType<WorldSpaceCanvasController>();
            if (world != null && (GuidePrefs.Guided || GuidePrefs.XrActive)) world.gameObject.SetActive(false);
            foreach (var z in FindObjectsByType<InteractionZone>())
                if (z.Type == ZoneType.Witness) witnessZone = z;

            Add("dae", "Prendre le défibrillateur (DAE) par précaution", "Boitier_DAE", "Prendre le DAE", 3, 5,
                "Par précaution, allez chercher le défibrillateur, le boîtier vert près de l'entrée, et cliquez dessus.");
            Add("heure", "Noter l'heure de l'expulsion pour les secours", "Horloge", "Noter l'heure", 3, 5,
                "Regardez l'horloge sur le mur de l'entrée et cliquez dessus pour noter l'heure de l'expulsion.");
            Add("porte", "Accueillir les secours à la porte", null, null, 4, 5,
                "Quand la respiration est vérifiée, allez à la porte pour accueillir les secours.", byProximity: true);
            if (GuidePrefs.XrActive)
                Add("gel", "Se désinfecter les mains", "XR_Gel", "Se désinfecter les mains", 0, 5,
                    "Prenez le flacon. Présentez votre paume libre sous la pompe, versez le gel, reposez le flacon, puis frottez vos deux mains.");
            else
                Add("gel", "Se désinfecter les mains après l'intervention", "Gel_Hydroalcoolique", "Se désinfecter les mains", 4, 5,
                    "Pour finir, désinfectez-vous les mains au distributeur de gel près de la porte.");

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Guide_Fleche";
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(0.16f, 0.16f, 0.16f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.1f));
            go.GetComponent<Renderer>().sharedMaterial = mat;
            marker = go.transform;
        }

        private void Add(string id, string label, string objectName, string action, int from, int to, string voice, bool byProximity = false)
        {
            var task = new ExtraTask { id = id, label = label, objectName = objectName, action = action, fromPhase = from, toPhase = to, voice = voice, byProximity = byProximity };
            if (objectName != null)
            {
                var go = GameObject.Find(objectName);
                if (go == null)
                {
                    if (id != "gel" || !GuidePrefs.XrActive) return;
                }
                else
                {
                    if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
                    task.target = go.transform;
                }
            }
            tasks.Add(task);
        }

        private void Update()
        {
            var ctx = controller != null ? controller.Context : null;
            if (ctx == null || controller.Runner == null)
            {
                if (marker != null) marker.gameObject.SetActive(false);
                return;
            }
            if (cam == null) cam = Camera.main;
            if (victimZones.Count == 0)
                foreach (var z in FindObjectsByType<InteractionZone>())
                    if (z.Type != ZoneType.Witness && z.transform.IsChildOf(ctx.Target.Root)) victimZones[z.Type] = z;
            // R : répéter la consigne à voix haute.
            if (!GuidePrefs.XrActive && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && hintVoice != null && feedback != null)
                feedback.PlayVoice(null, hintVoice, interrupt: true);
            int phase = controller.Runner.PhaseIndex;

            markerTarget = null;
            string newHint, newVoice;
            if (GuidePrefs.Guided) MainHint(ctx, phase, out newHint, out newVoice);
            else newHint = newVoice = null; // mode évaluation : pas de consigne pas à pas
            ExtraTasks(ctx, phase, ref newHint, ref newVoice);
            if (!GuidePrefs.Guided || GuidePrefs.XrActive) markerTarget = null;

            if (newHint != hint)
            {
                hint = newHint;
                hintVoice = newVoice;
                hintSince = Time.time;
            }
            // Lecture à voix haute : consigne stable 1,2 s, voix libre, pas plus d'une fois toutes les 6 s.
            if (hint != null && hint != spokenHint && Time.time - hintSince > 1.2f && Time.time - lastSpoken > 6f && feedback != null && feedback.IsVoiceIdle)
            {
                spokenHint = hint;
                lastSpoken = Time.time;
                feedback.PlayVoice(null, hintVoice);
            }

            if (marker != null)
            {
                // En XR, un repère tout près des yeux masquerait la victime : on le cache à moins de 1,3 m.
                bool tooClose = GuidePrefs.XrActive && cam != null && markerTarget.HasValue &&
                                Vector3.Distance(cam.transform.position, markerTarget.Value) < 1.3f;
                marker.gameObject.SetActive(markerTarget.HasValue && !tooClose);
                marker.localScale = Vector3.one * (GuidePrefs.XrActive ? 0.07f : 0.16f);
                if (markerTarget.HasValue)
                {
                    marker.position = markerTarget.Value + Vector3.up * (0.12f * Mathf.Sin(Time.time * 4f));
                    marker.rotation = Quaternion.Euler(45f, Time.time * 120f, 45f);
                }
            }
        }

        private void MainHint(ScenarioContext ctx, int phase, out string text, out string voice)
        {
            var pose = ctx.Pose;
            var victim = ctx.Target.Root;
            Vector3 head = victim.position + Vector3.up * 2.0f;
            Vector3 d = victim.position - pose.Position;
            d.y = 0f;
            bool near = d.magnitude < NearVictim;
            var aimed = router != null ? router.AimedZone : ZoneType.None;
            var log = ctx.Log;

            text = voice = null;
            switch (phase)
            {
                case 0: // Obstruction partielle
                    if (!log.Any(ScenarioEventType.ObstructionAssessed))
                    {
                        if (!near) { Say(out text, out voice, "Approchez-vous de la personne qui tousse (déplacement : touches " + Move() + ")", "Approchez-vous de la personne qui tousse."); markerTarget = head; }
                        else if (aimed == ZoneType.Shoulder || aimed == ZoneType.Head) Say(out text, out voice, "[Clic gauche] Parlez-lui : « Vous vous étouffez ? » puis choisissez votre analyse", "Cliquez pour lui parler et évaluer la situation.");
                        else { Say(out text, out voice, "Visez son épaule (la flèche jaune) puis [Clic gauche]", "Visez son épaule, là où se trouve la flèche jaune, puis cliquez."); Mark(ctx, ZoneType.Shoulder, head); }
                    }
                    else if (aimed == ZoneType.Back || aimed == ZoneType.Abdomen)
                        Say(out text, out voice, "NE FRAPPEZ PAS : elle tousse encore, la toux est efficace", "Ne frappez pas, elle tousse encore.");
                    else if (!log.Any(ScenarioEventType.WitnessInstructed) && witnessZone != null)
                    {
                        Say(out text, out voice, "Visez le témoin puis [Clic gauche] : donnez-lui une consigne", "Donnez une consigne au témoin : visez-le et cliquez.");
                        markerTarget = witnessZone.transform.position + Vector3.up * 0.5f;
                    }
                    else if (!log.Any(ScenarioEventType.CoughEncouraged))
                        Say(out text, out voice, "Encouragez-la à tousser : [Clic gauche] sur l'épaule ou [V] « Toussez fort »", "Encouragez-la à tousser.");
                    else Say(out text, out voice, "Restez près d'elle et surveillez : si la toux s'arrête, agissez vite", "Restez près d'elle et surveillez sa toux.");
                    break;

                case 1: // Obstruction totale
                    if (!near) { Say(out text, out voice, "Elle ne tousse plus ! Approchez-vous vite", "Elle ne tousse plus, approchez-vous vite !"); markerTarget = head; }
                    else if (!pose.IsLocked && !ctx.SimpleGestures)
                    {
                        Say(out text, out voice, "Allez sur la flèche jaune DERRIÈRE elle puis [Appuyez sur C]", "Passez derrière elle, sur la flèche jaune, et appuyez sur la touche C.");
                        if (ctx.Target.LockAnchor != null) markerTarget = ctx.Target.LockAnchor.position + Vector3.up * 0.3f;
                    }
                    else if (aimed == ZoneType.Shoulder) Say(out text, out voice, "[Clic gauche] Vérifiez : peut-elle parler, tousser, respirer ?", "Cliquez sur son épaule pour vérifier si elle peut parler.");
                    else { Say(out text, out voice, "Visez son épaule (la flèche jaune) puis [Clic gauche]", "Visez son épaule puis cliquez."); Mark(ctx, ZoneType.Shoulder, head); }
                    break;

                case 2: // Désobstruction
                    if (ctx.SimpleGestures)
                    {
                        if (!near && !pose.IsLocked) { Say(out text, out voice, "Approchez-vous de la victime", "Approchez-vous de la victime."); markerTarget = head; }
                        else if (!ctx.BackBlows.SeriesComplete) { Say(out text, out voice, "[Clic gauche] sur la victime : une claque dans le dos", "Cliquez sur la victime pour lui donner une claque dans le dos."); Mark(ctx, ZoneType.Back, head); }
                        else { Say(out text, out voice, "[Clic gauche] sur la victime : une compression abdominale", "Cliquez encore pour une compression abdominale."); Mark(ctx, ZoneType.Abdomen, head); }
                        break;
                    }
                    if (!pose.IsLocked)
                    {
                        Say(out text, out voice, "Placez-vous derrière elle (flèche jaune) : [Appuyez sur C]", "Placez-vous derrière elle et appuyez sur C.");
                        markerTarget = ctx.Target.LockAnchor != null ? ctx.Target.LockAnchor.position + Vector3.up * 0.3f : head;
                    }
                    else if (!ctx.BackBlows.SeriesComplete)
                    {
                        string n = ctx.BackBlows.MaxPerSeries == 1 ? string.Empty : $"({ctx.BackBlows.SeriesCount}/{ctx.BackBlows.MaxPerSeries})";
                        if (aimed == ZoneType.Back) Say(out text, out voice, "[Clic gauche ferme] Claque entre les omoplates " + n, "Une claque ferme entre les omoplates.");
                        else { Say(out text, out voice, "Visez le HAUT DU DOS (flèche jaune), entre les omoplates " + n, "Visez le haut du dos, entre les omoplates."); Mark(ctx, ZoneType.Back, head); }
                    }
                    break;

                case 3: // Alerte
                    if (!ctx.RescueCall.IsConnected)
                        Say(out text, out voice, $"Alertez les secours : [{K(Key.Q)}] téléphone ou [Maintenez {K(Key.V)}] « Appelle le 15 »",
                            "L'objet est sorti. Alertez maintenant les secours : appelez le quinze.");
                    else
                    {
                        if (alert == null) alert = FindAnyObjectByType<AlertDialogController>(FindObjectsInactive.Include);
                        if (alert != null && alert.InMessage && alert.CurrentQuestion != null && alert.CurrentAnswers.Count >= 2)
                            Say(out text, out voice,
                                $"Le régulateur demande : {alert.CurrentQuestion}\n[1] {alert.CurrentAnswers[0]}     [2] {alert.CurrentAnswers[1]}\n(touche 1 ou 2, ou cliquez la bonne réponse sur le téléphone)",
                                $"Le régulateur demande : {alert.CurrentQuestion}. Appuyez sur 1 pour : {alert.CurrentAnswers[0]}. Ou sur 2 pour : {alert.CurrentAnswers[1]}.");
                        else if (alert != null && alert.InMessage)
                            Say(out text, out voice, "Message complet : cliquez sur [Terminer le message] sur le téléphone", "Le message est complet, cliquez sur terminer le message.");
                        else Say(out text, out voice, "Écoutez le régulateur, puis raccrochez seulement quand il vous le dit", "Écoutez le régulateur.");
                    }
                    break;

                case 4: // Surveillance
                    if (!log.Any(ScenarioEventType.BreathingChecked))
                    {
                        if (!near) { Say(out text, out voice, "Retournez près de la victime", "Retournez près de la victime."); markerTarget = head; }
                        else if (GuidePrefs.XrActive)
                        {
                            int secs = Mathf.RoundToInt(ctx.Definition.breathingCheckDuration);
                            Say(out text, out voice, $"Regardez la victime sans bouger pendant {secs} s : vous vérifiez qu'elle respire normalement",
                                $"Regardez la victime sans bouger pendant {secs} secondes pour vérifier sa respiration.");
                        }
                        else if (aimed == ZoneType.Head) Say(out text, out voice, $"[Maintenez {K(Key.E)}] {Mathf.RoundToInt(ctx.Definition.breathingCheckDuration)} s : vérifiez qu'elle respire normalement", "Maintenez la touche E pour vérifier sa respiration.");
                        else { Say(out text, out voice, $"Regardez son visage (flèche jaune) puis [Maintenez {K(Key.E)}]", "Regardez son visage et maintenez E."); Mark(ctx, ZoneType.Head, head); }
                    }
                    else if (!log.Any(ScenarioEventType.TalkedToVictim))
                    {
                        if (aimed == ZoneType.Head) Say(out text, out voice, "[Clic gauche] Parlez-lui pour la rassurer", "Cliquez pour lui parler et la rassurer.");
                        else { Say(out text, out voice, "Visez sa tête (flèche jaune) puis [Clic gauche] pour la rassurer", "Visez sa tête et cliquez pour la rassurer."); Mark(ctx, ZoneType.Head, head); }
                    }
                    else Say(out text, out voice, "Restez avec elle jusqu'à l'arrivée des secours (ne raccrochez pas avant)", "Restez avec elle jusqu'à l'arrivée des secours.");
                    break;

                default:
                    Say(out text, out voice, "Lisez votre rapport au mur, puis [Clic gauche] pour le débriefing", "Lisez votre rapport, puis cliquez pour continuer.");
                    break;
            }
        }

        private void ExtraTasks(ScenarioContext ctx, int phase, ref string text, ref string voice)
        {
            bool mainBusy = phase <= 2 || (phase == 3 && !ctx.Log.Any(ScenarioEventType.AlertCompleted)) ||
                            (phase == 4 && !ctx.Log.Any(ScenarioEventType.BreathingChecked));
            Transform aimedObject = null;
            if (cam != null && Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, ReachDistance, ~0, QueryTriggerInteraction.Ignore))
                aimedObject = hit.transform;
            bool click = !GuidePrefs.XrActive && (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                         (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

            foreach (var task in tasks)
            {
                if (task.done || phase < task.fromPhase || phase > task.toPhase) continue;
                if (!task.announced && !mainBusy && feedback != null)
                {
                    task.announced = true;
                    feedback.ShowMessage(FeedbackLevel.Info, "Nouvelle tâche. " + task.voice, null);
                }

                if (task.byProximity)
                {
                    Vector3 d = DoorPoint - ctx.Pose.Position;
                    d.y = 0f;
                    if (d.magnitude < 1.3f && ctx.Log.Any(ScenarioEventType.BreathingChecked)) Complete(ctx, task, phase);
                    else if (!mainBusy && text != null && text.StartsWith("Restez")) markerTarget = DoorPoint + Vector3.up * 2.3f;
                    continue;
                }

                if (GuidePrefs.XrActive && task.id == "gel") continue; // validation uniquement par le geste physique
                if (task.target == null) continue;
                bool aimedAtIt = aimedObject != null && (aimedObject == task.target || aimedObject.IsChildOf(task.target));
                if (aimedAtIt)
                {
                    text = "[Clic gauche] " + task.action;
                    voice = "Cliquez pour " + task.action.ToLowerInvariant() + ".";
                    if (click) Complete(ctx, task, phase);
                }
                else if (!mainBusy && !markerTarget.HasValue)
                {
                    markerTarget = task.target.position + Vector3.up * 0.45f;
                }
            }
        }

        private void Complete(ScenarioContext ctx, ExtraTask task, int phase)
        {
            task.done = true;
            ctx.Log.Add(ScenarioEventType.ExtraTaskDone, ctx.Clock.Now, phase).text = task.label;
            if (feedback != null) feedback.ShowMessage(FeedbackLevel.Success, "Fait : " + task.label, null);
            if (task.id == "heure") feedback?.ShowMessage(FeedbackLevel.Info, $"Heure notée : {System.DateTime.Now:HH:mm} — à transmettre aux secours.", null);
        }

        /// <summary>Place la flèche sur la zone à cliquer, légèrement devant le corps (côté apprenant) pour rester visible.</summary>
        private void Mark(ScenarioContext ctx, ZoneType zone, Vector3 fallback)
        {
            if (!victimZones.TryGetValue(zone, out var z) || z == null) { markerTarget = fallback; return; }
            Vector3 p = z.transform.position;
            Vector3 toPlayer = (ctx.Pose.Position + Vector3.up * 1.5f) - p;
            markerTarget = p + toPlayer.normalized * 0.22f;
        }

        private static void Say(out string text, out string voice, string t, string v)
        {
            text = t;
            voice = v;
        }

        private static string Move() => $"{K(Key.W)} {K(Key.A)} {K(Key.S)} {K(Key.D)}";

        private static string K(Key key)
        {
            var kb = Keyboard.current;
            string name = kb != null ? kb[key].displayName : key.ToString();
            return string.IsNullOrEmpty(name) ? key.ToString() : name.ToUpperInvariant();
        }

        private void OnGUI()
        {
            if (controller == null || GuidePrefs.XrActive) return;
            EnsureStyles();
            if (controller.BriefingOpen)
            {
                DrawBriefing();
                return;
            }
            if (controller.Context == null) return;
            DrawStepper();
            // Consigne d'action : une seule bulle, dans le tiers inférieur (le viseur du HUD reste au centre).
            float cx = Screen.width / 2f;
            if (!string.IsNullOrEmpty(hint) && !GuidePrefs.XrActive) // en XR, la consigne est sur le panneau 3D
            {
                // Les touches entre crochets sont mises en valeur en jaune, le reste du texte reste blanc et fin.
                string rich = System.Text.RegularExpressions.Regex.Replace(hint, @"\[([^\]]+)\]", "<color=#F4C542>$1</color> ·");
                var content = new GUIContent(rich);
                float w = Mathf.Min(promptStyle.CalcSize(content).x, Mathf.Min(Screen.width * 0.6f, UiTheme.Base * 38f));
                float hh = promptStyle.CalcHeight(content, w);
                GUI.Box(new Rect(cx - w / 2f, Screen.height * 0.74f, w, hh), content, promptStyle);
            }

            // Tâches en plus : seulement après l'expulsion, et seulement celles qui restent à faire.
            int phase = controller.Runner != null ? controller.Runner.PhaseIndex : 0;
            var open = tasks.FindAll(t => !t.done && phase >= t.fromPhase && phase <= t.toPhase);
            if (open.Count == 0) return;
            if (alert == null) alert = FindAnyObjectByType<AlertDialogController>(FindObjectsInactive.Include);
            if (alert != null && alert.IsVisible) return; // ne pas recouvrir le téléphone
            float lw = Mathf.Min(Screen.width * 0.24f, UiTheme.Base * 17f);
            GUILayout.BeginArea(new Rect(Screen.width - lw - 16, UiTheme.Base * 4f, lw, Screen.height * 0.4f));
            GUILayout.BeginVertical(UiTheme.CardStyle);
            int done = tasks.FindAll(t => t.done).Count;
            GUILayout.Label($"À FAIRE AUSSI  {done}/{tasks.Count}", UiTheme.H2);
            foreach (var t in open) GUILayout.Label("•  " + t.label, UiTheme.Small);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private void EnsureStyles()
        {
            UiTheme.Ensure();
            promptStyle = UiTheme.Prompt;
            listTitle = UiTheme.H2;
            listStyle = UiTheme.Small;
            bigTitle = new GUIStyle(UiTheme.Hero) { fontSize = Mathf.RoundToInt(UiTheme.Base * 2.2f) };
            bodyStyle = UiTheme.Body;
            buttonStyle = UiTheme.Button;
            stepOn = UiTheme.PillActive;
            stepOff = UiTheme.Pill;
            stepDone = UiTheme.PillDone;
        }

        /// <summary>Écran de bienvenue avant le départ du chrono.</summary>
        private void DrawBriefing()
        {
            UiTheme.Background(0.97f);
            float w = Mathf.Min(Screen.width * 0.82f, UiTheme.Base * 58f);
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2f, Screen.height * 0.05f, w, Screen.height * 0.92f));
            GUILayout.Label("Mission : Étouffement", bigTitle);
            GUILayout.Label(GuidePrefs.XrActive ? (UnityEngine.XR.XRSettings.isDeviceActive ? "Lisez ou écoutez le briefing, puis appuyez sur A (ou la gâchette) pour commencer." : "Lisez le briefing, puis faites un CLIC GAUCHE pour commencer.") : "Lisez ou écoutez le briefing, puis cliquez sur COMMENCER.", new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleCenter });
            GUILayout.BeginVertical(UiTheme.CardStyle);
            GUILayout.Space(12);
            GUILayout.Label("LA SITUATION", listTitle);
            GUILayout.Label("Vous êtes en salle de soins. Une personne d'environ 40 ans vient d'avaler de travers. Un témoin est présent dans la salle.", bodyStyle);
            GUILayout.Space(8);
            GUILayout.Label("VOTRE MISSION", listTitle);
            GUILayout.Label("1. Évaluer : elle tousse ? Encouragez-la à tousser, ne frappez pas.\n" +
                            "2. Reconnaître : elle ne peut plus parler ni tousser = obstruction totale.\n" +
                            $"3. Désobstruer : {GestureText.Blows(ScenarioController.Blows)} dans le dos, entre les omoplates : l'objet sort.\n" +
                            "4. Alerter : appelez le 15 (ou le 112) et transmettez le message.\n" +
                            "5. Surveiller : vérifiez la respiration, rassurez-la jusqu'à l'arrivée des secours.", bodyStyle);
            GUILayout.Space(8);
            GUILayout.Label("COMMANDES", listTitle);
            if (GuidePrefs.XrActive && !UnityEngine.XR.XRSettings.isDeviceActive)
                GUILayout.Label("CLIC GAUCHE : faire l'étape en cours (vous êtes placé automatiquement près de la victime)\n" +
                                "Molette : choix suivant  •  Clic gauche : valider", bodyStyle);
            else if (GuidePrefs.XrActive)
                GUILayout.Label("Joystick droit : se téléporter (cercle bleu)  •  Gâchette ou Grip : agir sur la zone visée\n" +
                                "A / B : valider, choisir, répondre  •  Clic du joystick : répéter la consigne\n" +
                                "X maintenu : parler  •  Y ou Menu : pause  •  Regarder la victime : vérifier la respiration", bodyStyle);
            else
                GUILayout.Label($"{Move()} : se déplacer  •  Souris : regarder  •  Clic gauche : agir sur ce que vise le viseur (+)\n" +
                            $"C : se placer derrière la victime (et se libérer)  •  {K(Key.E)} maintenu : vérifier la respiration\n" +
                            $"{K(Key.Q)} : téléphone  •  {K(Key.V)} maintenu : commande vocale  •  R : répéter la consigne  •  {K(Key.Escape)} : pause", bodyStyle);
            GUILayout.Space(8);
            GUILayout.Label(GuidePrefs.Guided
                ? "VOTRE GUIDE : la consigne s'affiche sous le viseur" + (GuidePrefs.Voice ? " et est lue à voix haute" : string.Empty) + " ; une FLÈCHE JAUNE montre où aller et où cliquer."
                : "MODE ÉVALUATION : aucune aide pendant la mise en situation. Activez le mode guidé sur l'écran d'accueil pour être accompagné.", bodyStyle);
            GUILayout.EndVertical();
            GUILayout.Space(18);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(GuidePrefs.XrActive ? "COMMENCER  (bouton A ou gâchette)" : "COMMENCER  (Entrée)", buttonStyle, GUILayout.Width(Mathf.Min(w * 0.5f, 520f)))) controller.StartFromBriefing();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        /// <summary>Barre de progression des étapes en haut de l'écran (remplace le titre de phase du HUD).</summary>
        private void DrawStepper()
        {
            int phase = controller.Runner != null ? controller.Runner.PhaseIndex : 0;
            float sw = Mathf.Min(Screen.width * 0.095f, UiTheme.Base * 7.5f), sh = UiTheme.Base * 1.6f;
            float total = sw * PhaseNames.Length + 6f * (PhaseNames.Length - 1);
            float x = (Screen.width - total) / 2f;
            for (int i = 0; i < PhaseNames.Length; i++)
            {
                var style = i < phase ? stepDone : i == phase ? stepOn : stepOff;
                GUI.Box(new Rect(x + i * (sw + 6f), 14f, sw, sh), PhaseNames[i], style);
            }
        }

        private void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
        }
    }
}
