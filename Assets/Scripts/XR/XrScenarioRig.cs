using System.Collections.Generic;
using System.Text;
using SafeGestures.Core;
using SafeGestures.FirstPerson;
using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using SafeGestures.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace SafeGestures.XR
{
    /// <summary>
    /// Mode XR de la mise en situation (S03), construit au lancement quand le mode XR est activé à l'accueil ou qu'un casque
    /// est actif. Le scénario, le score et le guide restent ceux du mode écran ; seules les entrées changent :
    /// <list type="bullet">
    /// <item>XR Origin (manettes + mains) à la place du joueur FPS, simulateur si aucun casque ;</item>
    /// <item>téléportation : sol de la salle + cercles « derrière la victime », « défibrillateur », « porte » ;
    /// arriver sur le cercle derrière la victime = se placer derrière elle ;</item>
    /// <item>gestes : claque = main rapide sur le dos, compression = gâchette/pincement maintenu sur le ventre,
    /// interpeller = toucher l'épaule, consigne au témoin = le désigner (rayon + gâchette) ; vibrations ;</item>
    /// <item>respiration : regarder le visage de la victime ;</item>
    /// <item>saisie (grab) : téléphone (ouvre l'appel), défibrillateur, flacon de gel ; horloge à pointer ;</item>
    /// <item>boutons A / B : commencer, répondre aux choix et au régulateur, raccrocher ;</item>
    /// <item>panneau de consigne devant les yeux et écran du téléphone sur la main gauche.</item>
    /// </list>
    /// </summary>
    public sealed class XrScenarioRig : MonoBehaviour
    {
        private static readonly Vector3 DoorPoint = new Vector3(0f, 0f, 0.4f);

        private ScenarioController controller;
        private GestureRouter router;
        private PlayerMotor player;
        private HudController hud;
        private AlertDialogController alert;
        private XROrigin origin;
        private Camera xrCamera;
        private UnityEngine.UIElements.Label panelText;
        private UnityEngine.UIElements.VisualElement panelBack;
        private XrRtPanel panelRt, tabletPanel;
        private UnityEngine.UIElements.Label tabletStatus;
        private Transform rightRay;
        private XRGrabInteractable daeGrab;
        private XRSocketInteractor daeSocket;
        private bool carryingDae;
        private bool uiConsumed;
        private Transform phoneScreen, physicalPhone;
        private XrHandDisinfection disinfection;
        private Material highlightMat, anchorMat;
        private InputAction buttonA, buttonB, buttonStick, pressAny, buttonTalk, buttonPause;
        private int voiceIndex;
        private XrZoneInteractable hovered;
        private Transform hoveredBy;
        private float pressStart = -1f, lastGestureTime = -10f;
        private int choiceIndex;
        private bool zonesReady;
        private float lockCooldown, lastVictimAim = -10f, forcedCheckUntil = -10f;
        private bool checkStartedByClick;

        private readonly Dictionary<Transform, (Vector3 pos, float speed)> tracked = new Dictionary<Transform, (Vector3, float)>();
        private readonly List<Transform> interactors = new List<Transform>();
        private float nextInteractorScan;

        // ---------------------------------------------------------------- démarrage

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate();
            TryCreate();
        }

        private static void TryCreate()
        {
            if (SceneManager.GetActiveScene().name != SceneNames.Scenario) return;
            var config = Resources.Load<XrRigConfig>(XrRigConfig.ResourcePath);
            // En ouvrant directement S03 dans l'éditeur, le simulateur VR est prêt sans configuration manuelle.
            bool preview = Application.isEditor && config != null && config.previewScenarioInEditor;
            if (!GuidePrefs.XrMode && !UnityEngine.XR.XRSettings.isDeviceActive && !preview) return;
            if (config == null || config.xrOrigin == null)
            {
                Debug.LogError("[SafeGestures XR] Mode XR demandé mais non configuré : lancez SafeGestures > 6. Configurer le mode XR (après avoir importé les échantillons XR Interaction Toolkit).");
                return;
            }
            var c = FindAnyObjectByType<ScenarioController>();
            if (c == null) { Debug.LogError("[SafeGestures XR] S03 : ScenarioController introuvable."); return; }
            if (c.GetComponent<XrScenarioRig>() != null) return;
            c.gameObject.AddComponent<XrScenarioRig>().Build(config);
        }

        private void Build(XrRigConfig config)
        {
            controller = GetComponent<ScenarioController>();
            router = FindAnyObjectByType<GestureRouter>();
            player = FindAnyObjectByType<PlayerMotor>();
            hud = FindAnyObjectByType<HudController>();
            alert = FindAnyObjectByType<AlertDialogController>(FindObjectsInactive.Include);

            highlightMat = Unlit(new Color(1f, 0.82f, 0.15f));
            anchorMat = Unlit(new Color(0.2f, 0.75f, 0.95f));

            // 1. Rig XR à la place du joueur FPS.
            Vector3 spawn = player ? player.transform.position : Vector3.zero;
            Quaternion yaw = player ? Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f) : Quaternion.identity;
            var originGo = XrEventSystemGuard.CreateOrigin(config.xrOrigin, new Vector3(spawn.x, 0f, spawn.z), yaw);
            originGo.name = "XR Origin (SafeGestures)";
            origin = originGo.GetComponentInChildren<XROrigin>();
            xrCamera = origin != null && origin.Camera != null ? origin.Camera : originGo.GetComponentInChildren<Camera>();

            if (!UnityEngine.XR.XRSettings.isDeviceActive || config.alwaysSimulate)
                if (config.simulator) Instantiate(config.simulator).name = "Simulateur XR";
            XrEventSystemGuard.KeepSingle(originGo);
            foreach (var t in originGo.GetComponentsInChildren<Transform>(true))
                if (rightRay == null && t.name.Contains("Right") && t.name.Contains("Controller")) rightRay = t;

            foreach (var cam in FindObjectsByType<Camera>())
                if (!cam.transform.IsChildOf(originGo.transform)) cam.enabled = false;
            foreach (var listener in FindObjectsByType<AudioListener>())
                if (!listener.transform.IsChildOf(originGo.transform)) listener.enabled = false;
            if (player)
            {
                foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false; // main FPS masquée
                player.SetExternalRig(xrCamera ? xrCamera.transform : originGo.transform, originGo.transform);
                player.ExternalTeleport = TeleportTo;
            }
            if (router)
            {
                router.ExternalInput = true;
                if (xrCamera) router.SetAimCamera(xrCamera);
            }

            // 2. Téléportation.
            BuildTeleportation();

            // 3. Objets à saisir ou à pointer.
            BuildGrabbables();
            if (origin != null)
            {
                var decor = GameObject.Find("Gel_Hydroalcoolique");
                if (decor) HideDecor(decor);
                Vector3 spot = new Vector3(spawn.x, 0f, spawn.z) + yaw * new Vector3(0.28f, 0f, 0.72f);
                spot.y = FloorHeight(spot, 0f);
                disinfection = gameObject.AddComponent<XrHandDisinfection>();
                disinfection.Build(origin, config, spot, yaw);
            }
            else Debug.LogError("[SafeGestures XR] S03 : XROrigin introuvable, station non créée.");
            if (hud != null && hud.Root != null) hud.Root.style.display = UnityEngine.UIElements.DisplayStyle.None;

            // 4. Panneau de consigne + écran du téléphone.
            BuildPanel();
            BuildPhoneScreen(originGo.transform);

            // Pas de tablette d'aide ni de HUD pendant les gestes physiques.

            // 5. Boutons A / B des manettes (droite et gauche).
            buttonA = new InputAction("XR_A", InputActionType.Button);
            buttonA.AddBinding("<XRController>{RightHand}/primaryButton");
            buttonA.Enable();
            buttonB = new InputAction("XR_B", InputActionType.Button);
            buttonB.AddBinding("<XRController>{RightHand}/secondaryButton");
            buttonB.Enable();
            // Manette gauche : X maintenu = parler (remplace V), Y ou Menu = pause (remplace Échap).
            buttonTalk = new InputAction("XR_Parler", InputActionType.Button);
            buttonTalk.AddBinding("<XRController>{LeftHand}/primaryButton");
            buttonTalk.Enable();
            buttonPause = new InputAction("XR_Pause", InputActionType.Button);
            buttonPause.AddBinding("<XRController>{LeftHand}/secondaryButton");
            buttonPause.AddBinding("<XRController>{LeftHand}/menuButton");
            buttonPause.Enable();

            buttonStick = new InputAction("XR_Stick", InputActionType.Button);
            buttonStick.AddBinding("<XRController>{RightHand}/primary2DAxisClick");
            buttonStick.AddBinding("<XRController>{LeftHand}/primary2DAxisClick");
            buttonStick.Enable();
            // Gâchette OU Grip sur la zone survolée (les deux marchent, quelle que soit la configuration du rig).
            pressAny = new InputAction("XR_Press", InputActionType.Button);
            foreach (var hand in new[] { "RightHand", "LeftHand" })
            {
                pressAny.AddBinding($"<XRController>{{{hand}}}/{{TriggerButton}}");
                pressAny.AddBinding($"<XRController>{{{hand}}}/{{GripButton}}");
            }
            pressAny.Enable();
            GuidePrefs.XrActive = true;
            FeedbackController.SpokenTextFilter = XrSpoken;

            Debug.Log("[SafeGestures XR] Mode XR actif" + (UnityEngine.XR.XRSettings.isDeviceActive ? " (casque)." : " (simulateur)."));
        }

        private void OnDestroy()
        {
            buttonA?.Dispose();
            buttonB?.Dispose();
            buttonStick?.Dispose();
            pressAny?.Dispose();
            panelRt?.Release();
            tabletPanel?.Release();
            buttonTalk?.Dispose();
            buttonPause?.Dispose();
        }

        // ---------------------------------------------------------------- construction

        private static Material Unlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return m;
        }

        private static InteractionLayerMask TeleportLayer()
        {
            int mask = InteractionLayerMask.GetMask("Teleport");
            return mask != 0 ? (InteractionLayerMask)mask : (InteractionLayerMask)(-1);
        }

        private void BuildTeleportation()
        {
            // Sol : zone de téléportation libre couvrant tout l'environnement.
            var env = GameObject.Find("Environnement");
            var bounds = new Bounds(Vector3.zero, new Vector3(12f, 0f, 16f));
            if (env)
            {
                var renderers = env.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    bounds = renderers[0].bounds;
                    foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                }
            }
            var floor = new GameObject("XR_SolTeleportation");
            var box = floor.AddComponent<BoxCollider>();
            box.center = new Vector3(bounds.center.x, 0f, bounds.center.z);
            box.size = new Vector3(bounds.size.x, 0.02f, bounds.size.z);
            var area = floor.AddComponent<TeleportationArea>();
            area.interactionLayers = TeleportLayer();

            // Cercles : derrière la victime (= se placer derrière), défibrillateur, porte.
            TryBuildVictimCircle();
            var dae = GameObject.Find("Boitier_DAE");
            if (dae)
            {
                Vector3 p = dae.transform.position + dae.transform.rotation * new Vector3(0f, 0f, -0.9f);
                XrInteractions.TeleportCircle("XR_Cercle_DAE", "Défibrillateur", new Vector3(p.x, 0f, p.z), dae.transform.position);
            }
            XrInteractions.TeleportCircle("XR_Cercle_Porte", "Porte", DoorPoint, DoorPoint + Vector3.back);
        }

        private void BuildGrabbables()
        {
            var ctx = controller.Context;
            Transform victim = ctx != null && ctx.Target != null ? ctx.Target.Root : null;

            // Défibrillateur : le saisir (Grip), l'apporter et le POSER sur le socle orange à côté de la victime.
            // Le boîtier du décor est « static » (fusionné au décor) : il ne peut pas bouger. On le masque et on met à sa
            // place un DAE mobile, qu'on peut prendre et poser.
            var daeDecor = GameObject.Find("Boitier_DAE");
            GameObject dae = daeDecor ? MovableDae(daeDecor) : null;
            if (dae)
            {
                daeGrab = XrInteractions.Grabbable(dae, () => ScenarioGuide.Instance?.CompleteTask("dae"));
                TryBuildDaeSocket();
            }

            // Horloge : à pointer (rayon + gâchette) pour noter l'heure.
            var clock = GameObject.Find("Horloge");
            if (clock)
            {
                if (!clock.GetComponent<Collider>()) clock.AddComponent<BoxCollider>();
                var simple = clock.GetComponent<XRSimpleInteractable>();
                if (simple == null) simple = clock.AddComponent<XRSimpleInteractable>();
                XrHighlight.Attach(simple, false);
                simple.selectEntered.AddListener(_ => ScenarioGuide.Instance?.CompleteTask("heure"));
            }

            // Téléphone rangé dans un socle sur un guéridon : le prendre lance l'appel, on peut le reposer ensuite.
            Vector3 basePos = victim != null ? victim.position + victim.right * 1.4f : new Vector3(1.5f, 0f, 2f);
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "XR_Gueridon";
            stand.transform.position = new Vector3(basePos.x, 0.45f, basePos.z);
            stand.transform.localScale = new Vector3(0.35f, 0.45f, 0.35f);
            stand.GetComponent<Renderer>().sharedMaterial = Unlit(new Color(0.75f, 0.6f, 0.45f));
            var phone = new GameObject("XR_Telephone");
            phone.transform.position = new Vector3(basePos.x, 0.93f, basePos.z);
            Box("Boitier", phone.transform, Vector3.zero, new Vector3(0.075f, 0.012f, 0.15f), new Color(0.08f, 0.08f, 0.1f));
            phone.AddComponent<BoxCollider>().size = new Vector3(0.075f, 0.012f, 0.15f);
            physicalPhone = phone.transform;
            var phoneGrab = XrInteractions.Grabbable(phone, () => { if (alert == null || !alert.IsVisible) router?.InjectAlert(); });
            XrInteractions.Socket("XR_Socle_Telephone", "Téléphone", new Vector3(basePos.x, 0.915f, basePos.z), Quaternion.identity,
                phoneGrab, 0.16f, onPlaced: () => Pulse(0.3f, 0.1f), startFilled: true);
        }


        /// <summary>
        /// Socle du DAE à côté de la victime. La victime n'est connue qu'après l'écran Mission : on réessaie à chaque
        /// image tant que le socle n'existe pas (sinon il n'était jamais créé).
        /// </summary>
        private bool victimCircleBuilt;

        /// <summary>Cercle « Derrière la victime » : créé dès que la victime est connue (après l'écran Mission).</summary>
        private void TryBuildVictimCircle()
        {
            if (victimCircleBuilt) return;
            var ctx = controller != null ? controller.Context : null;
            if (ctx == null || ctx.Target == null || ctx.Target.LockAnchor == null || ctx.Target.Root == null) return;
            victimCircleBuilt = true;
            var a = ctx.Target.LockAnchor.position;
            float y = FloorHeight(a, ctx.Target.Root.position.y);
            XrInteractions.TeleportCircle("XR_Cercle_DerriereVictime", "Derrière la victime", new Vector3(a.x, y, a.z), ctx.Target.Root.position);
        }

        private void TryBuildDaeSocket()
        {
            if (daeSocket != null || daeGrab == null) return;
            Transform victim = controller != null && controller.Context != null && controller.Context.Target != null ? controller.Context.Target.Root : null;
            if (victim == null)
            {
                var v = GameObject.Find("VictimeEtouffement");
                if (v) victim = v.transform;
            }
            if (victim == null) return;
                // Au sol, à gauche de la victime et un peu vers vous (quand vous êtes derrière elle) : bien dans le champ.
                Vector3 fwd = victim.forward; fwd.y = 0f; fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 spot = victim.position - right * 0.75f - fwd * 0.2f;
                float floorY = FloorHeight(spot, victim.position.y);
                daeSocket = XrInteractions.Socket("XR_Socle_DAE", null, new Vector3(spot.x, floorY, spot.z),
                    Quaternion.LookRotation(fwd), daeGrab, 0.45f,
                    onPlaced: () => { ScenarioGuide.Instance?.CompleteTask("dae"); Pulse(0.5f, 0.15f); });
                daeSocket.attachTransform.localPosition = new Vector3(0f, 0.2f, 0f); // la mallette repose SUR le carré
                XrInteractions.Beacon(daeSocket, "POSEZ LE DAE ICI");
        }

        // ---------------------------------------------------------------- objets mobiles

        /// <summary>Hauteur du sol sous un point (le sol du décor n'est pas forcément à y = 0).</summary>
        private static float FloorHeight(Vector3 at, float fallback)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<Animator>() != null) continue;   // pas la victime
                if (h.normal.y < 0.7f) continue;                                       // surfaces horizontales seulement
                if (h.point.y < fallback + 0.6f && h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        /// <summary>Centre visuel d'un objet du décor (les objets « static » ont un pivot peu fiable).</summary>
        private static Bounds DecorBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.3f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static void HideDecor(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Unlit(color);
            return go;
        }

        /// <summary>DAE mobile : mallette verte avec poignée et étiquette « DAE », à l'emplacement du boîtier du décor.</summary>
        private GameObject MovableDae(GameObject decor)
        {
            var b = DecorBounds(decor);
            HideDecor(decor);
            var root = new GameObject("XR_DAE");
            root.transform.position = b.center;
            root.transform.rotation = Quaternion.Euler(0f, decor.transform.eulerAngles.y, 0f);
            Box("Corps", root.transform, Vector3.zero, new Vector3(0.32f, 0.34f, 0.12f), new Color(0.1f, 0.62f, 0.32f));
            Box("Poignee", root.transform, new Vector3(0f, 0.19f, 0f), new Vector3(0.16f, 0.035f, 0.04f), new Color(0.15f, 0.15f, 0.17f));
            Box("Face", root.transform, new Vector3(0f, 0.02f, -0.062f), new Vector3(0.24f, 0.2f, 0.005f), Color.white);
            Box("Eclair", root.transform, new Vector3(0f, 0.02f, -0.066f), new Vector3(0.05f, 0.13f, 0.004f), new Color(0.9f, 0.2f, 0.25f));
            var t = new GameObject("Texte").AddComponent<TextMesh>();
            t.transform.SetParent(root.transform, false);
            t.transform.localPosition = new Vector3(0f, -0.115f, -0.066f);
            t.text = "DAE";
            t.anchor = TextAnchor.MiddleCenter;
            t.fontSize = 80;
            t.characterSize = 0.006f;
            t.color = new Color(0.1f, 0.62f, 0.32f);
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.4f, 0.45f, 0.2f); // un peu plus grand : facile à viser
            return root;
        }

        /// <summary>Petite vibration des deux manettes (objet posé, bouton validé).</summary>
        private static void Pulse(float amplitude, float duration)
        {
            foreach (var h in FindObjectsByType<HapticImpulsePlayer>()) h.SendHapticImpulse(amplitude, duration);
        }

        /// <summary>
        /// XR UI : tablette d'aide en monde (Canvas + rayon). Viser un bouton avec la manette (il devient jaune) et
        /// appuyer sur la gâchette.
        /// </summary>
        private void BuildTablet(Vector3 spawn, Quaternion yaw)
        {
            Vector3 pos = spawn + yaw * new Vector3(-0.85f, 1.25f, 1.15f);
            tabletPanel = XrRtPanel.Create("XR_UI_Tablette", new Vector2Int(1500, 1900), 2.5f, new Vector2(0.78f, 0.988f), transparent: true, clickable: true);
            tabletPanel.Quad.position = pos;
            tabletPanel.Quad.gameObject.AddComponent<XrBillboard>(); // toujours face au joueur : lisible de partout

            var card = XrRtPanel.Card(new Color(UiTheme.Night.r, UiTheme.Night.g, UiTheme.Night.b, 0.97f), 28f, 30f);
            card.style.flexGrow = 1f;

            var header = new UnityEngine.UIElements.VisualElement();
            header.style.flexDirection = UnityEngine.UIElements.FlexDirection.Row;
            header.style.alignItems = UnityEngine.UIElements.Align.Center;
            header.style.marginBottom = 22f;
            var cross = XrRtPanel.Card(UiTheme.Red, 12f, 0f);
            cross.style.width = cross.style.height = 56f;
            cross.style.alignItems = UnityEngine.UIElements.Align.Center;
            cross.style.justifyContent = UnityEngine.UIElements.Justify.Center;
            cross.style.marginRight = 16f;
            var plus = XrRtPanel.Text("+", 44f, Color.white, bold: true);
            plus.style.unityTextAlign = TextAnchor.MiddleCenter;
            cross.Add(plus);
            header.Add(cross);
            header.Add(XrRtPanel.Text("Aide SafeGestures", 40f, UiTheme.Text, bold: true));
            card.Add(header);

            var caption = XrRtPanel.Text("ÉTAPE EN COURS", 21f, UiTheme.Muted);
            caption.style.letterSpacing = 2f;
            caption.style.marginBottom = 8f;
            card.Add(caption);
            var statusBox = XrRtPanel.Card(UiTheme.Card, 16f, 18f);
            statusBox.style.minHeight = 120f;
            statusBox.style.marginBottom = 22f;
            statusBox.style.justifyContent = UnityEngine.UIElements.Justify.Center;
            tabletStatus = XrRtPanel.Text(string.Empty, 30f, UiTheme.Yellow);
            statusBox.Add(tabletStatus);
            card.Add(statusBox);

            card.Add(XrRtPanel.MakeButton("Répéter la consigne", UiTheme.Green, () => { ScenarioGuide.Instance?.RepeatHint(); Pulse(0.25f, 0.06f); }));
            card.Add(XrRtPanel.MakeButton("Appeler le 15", UiTheme.Red, () => { if (alert == null || !alert.IsVisible) router?.InjectAlert(); Pulse(0.25f, 0.06f); }));
            card.Add(XrRtPanel.MakeButton("Pause", new Color32(30, 64, 104, 255), () => { controller.TogglePauseExternal(); Pulse(0.25f, 0.06f); }));

            var voiceToggle = new UnityEngine.UIElements.Toggle("Voix guidée") { value = GuidePrefs.Voice };
            voiceToggle.style.fontSize = 30f;
            voiceToggle.style.color = UiTheme.Text;
            voiceToggle.style.marginTop = 6f;
            voiceToggle.RegisterCallback<UnityEngine.UIElements.ChangeEvent<bool>>(e => GuidePrefs.Voice = e.newValue);
            card.Add(voiceToggle);

            var hint = XrRtPanel.Text(UnityEngine.XR.XRSettings.isDeviceActive
                ? "Visez un bouton avec la manette, puis gâchette."
                : "Clic gauche sur un bouton.", 22f, UiTheme.Muted);
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.marginTop = 14f;
            card.Add(hint);

            tabletPanel.Root.Add(card);
        }

        /// <summary>
        /// Panneau de consigne devant les yeux : carte arrondie bleu nuit avec un liseré jaune, texte Segoe UI net,
        /// hauteur automatique selon le texte.
        /// </summary>
        /// <summary>
        /// Panneau de consigne devant les yeux (UI Toolkit rendu en texture) : carte bleu nuit arrondie, liseré jaune,
        /// même police que les écrans du guide, net et lisible.
        /// </summary>
        private void BuildPanel()
        {
            if (!xrCamera) return;
            panelRt = XrRtPanel.Create("XR_Consigne", new Vector2Int(1800, 600), 2f, new Vector2(1.1f, 0.3667f), transparent: true, clickable: false);
            panelRt.Quad.SetParent(xrCamera.transform, false);
            // Très près des yeux (40 cm, taille réduite d'autant) : jamais caché par la victime quand on est derrière elle.
            panelRt.Quad.localPosition = new Vector3(0f, -0.109f, 0.4f);
            panelRt.Quad.localRotation = Quaternion.Euler(12f, 0f, 0f);
            panelRt.Quad.localScale = new Vector3(0.352f, 0.1173f, 1f);
            XrRtPanel.DrawOnTop(panelRt);
            if (xrCamera.nearClipPlane > 0.05f) xrCamera.nearClipPlane = 0.05f;
            var root = panelRt.Root;
            root.style.alignItems = UnityEngine.UIElements.Align.Center;
            root.style.justifyContent = UnityEngine.UIElements.Justify.FlexEnd;

            var card = XrRtPanel.Card(new Color(UiTheme.Night.r, UiTheme.Night.g, UiTheme.Night.b, 0.94f), 20f, 22f);
            card.style.flexDirection = UnityEngine.UIElements.FlexDirection.Row;
            card.style.maxWidth = 880f;
            var accent = new UnityEngine.UIElements.VisualElement();
            accent.style.width = 7f;
            accent.style.backgroundColor = UiTheme.Yellow;
            accent.style.borderTopLeftRadius = accent.style.borderTopRightRadius = accent.style.borderBottomLeftRadius = accent.style.borderBottomRightRadius = 4f;
            accent.style.marginRight = 18f;
            card.Add(accent);
            panelText = XrRtPanel.Text(string.Empty, 36f, UiTheme.Text);
            panelText.style.flexShrink = 1f;
            card.Add(panelText);
            root.Add(card);
            panelBack = card;
        }

        private void BuildPhoneScreen(Transform originRoot)
        {
            var tex = alert != null ? alert.PhoneTexture : null;
            if (tex == null || physicalPhone == null) return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "XR_EcranTelephone";
            Destroy(quad.GetComponent<Collider>());
            // L'écran appartient au téléphone réellement saisi, pas à la caméra.
            quad.transform.SetParent(physicalPhone, false);
            quad.transform.localPosition = new Vector3(0f, 0.007f, 0f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(0.070f, 0.140f, 1f);
            var mat = Unlit(Color.white);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            quad.GetComponent<Renderer>().sharedMaterial = mat;
            phoneScreen = quad.transform;
            quad.SetActive(false);
        }

        private void PrepareZones()
        {
            foreach (var zone in FindObjectsByType<InteractionZone>())
            {
                if (zone.GetComponent<XrZoneInteractable>()) continue;
                foreach (var col in zone.GetComponents<Collider>()) col.isTrigger = false;
                zone.gameObject.AddComponent<XRSimpleInteractable>();
                zone.gameObject.AddComponent<XrZoneInteractable>().Init(this, highlightMat);
            }
            // Les colliders du corps (hors zones) bloqueraient les rayons : désactivés en XR.
            var ctx = controller.Context;
            var witness = GameObject.Find("Temoin");
            foreach (var root in new[] { ctx != null && ctx.Target != null ? ctx.Target.Root : null, witness != null ? witness.transform : null })
            {
                if (root == null) continue;
                foreach (var col in root.GetComponents<Collider>()) col.enabled = false;
            }
            zonesReady = true;
        }

        // ---------------------------------------------------------------- boucle

        private void Update()
        {
            TrackInteractors();
            var ctx = controller.Context;
            if (!zonesReady && ctx != null) PrepareZones();

            HandleTabletPointer();
            if (!uiConsumed)
            {
                HandleButtons();
                HandleZonePresses();
            }

            if (ctx != null && controller.Runner != null && router != null)
            {
                int phase = controller.Runner.PhaseIndex;
                // Se placer derrière : arriver sur le cercle derrière la victime (et s'éloigner pour se libérer).
                lockCooldown -= Time.deltaTime;
                var anchor = ctx.Target.LockAnchor;
                if (anchor != null && lockCooldown <= 0f && phase >= 1)
                {
                    Vector3 d = anchor.position - ctx.Pose.Position;
                    d.y = 0f;
                    if (!ctx.Pose.IsLocked && d.magnitude < 0.45f) { router.InjectLock(true); lockCooldown = 1f; }
                    else if (ctx.Pose.IsLocked && d.magnitude > 1.1f) { router.InjectLock(false); lockCooldown = 1f; }
                }
                // Respiration : regarder le visage de la victime.
                // Respiration : regarder la victime (visage, épaules ou dos, à moins de 2 m). Une perte de visée
                // de moins d'une seconde (tête qui bouge, victime animée) n'interrompt plus la vérification.
                if (phase == 4 && router.AimedZone != ZoneType.None && router.AimedZone != ZoneType.Witness && router.AimedZone != ZoneType.Phone)
                    lastVictimAim = Time.time;
                else if (phase == 4 && xrCamera != null && ctx.Target.Root != null)
                {
                    Vector3 toVictim = ctx.Target.Root.position + Vector3.up * 1.5f - xrCamera.transform.position;
                    if (toVictim.magnitude < 2f && Vector3.Angle(xrCamera.transform.forward, toVictim) < 25f) lastVictimAim = Time.time;
                }
                router.SetExternalCheck(phase == 4 && (Time.time - lastVictimAim < 1f || Time.time < forcedCheckUntil));
            }

            if (daeSocket == null) TryBuildDaeSocket();
            if (!victimCircleBuilt) TryBuildVictimCircle();
            if (phoneScreen) phoneScreen.gameObject.SetActive(alert != null && alert.IsVisible);
            if (tabletStatus != null)
            {
                string h = ScenarioGuide.Instance != null ? ScenarioGuide.Instance.CurrentHint : null;
                tabletStatus.text = string.IsNullOrEmpty(h) ? string.Empty : System.Text.RegularExpressions.Regex.Replace(ToXr(h), "<[^>]+>", string.Empty);
            }
            UpdatePanel();
        }

        /// <summary>
        /// Tablette XR UI : rayon de la manette droite (ou souris au simulateur) → survol et clic des boutons.
        /// Un clic sur la tablette n'est pas transmis au reste (gestes, étape en cours).
        /// </summary>
        private void HandleTabletPointer()
        {
            uiConsumed = false;
            if (tabletPanel == null || xrCamera == null) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool sim = !UnityEngine.XR.XRSettings.isDeviceActive && mouse != null;
            Ray? ray = null;
            if (sim) ray = xrCamera.ScreenPointToRay(mouse.position.ReadValue());
            else if (rightRay != null) ray = new Ray(rightRay.position, rightRay.forward);

            Vector2? uv = null;
            if (ray.HasValue && tabletPanel.Raycast(ray.Value, out var hit, 8f)) uv = hit.textureCoord;
            tabletPanel.Hover(uv);
            if (!uv.HasValue) return;

            bool press = sim ? mouse.leftButton.wasPressedThisFrame
                             : (pressAny != null && pressAny.WasPressedThisFrame()) || (buttonA != null && buttonA.WasPressedThisFrame());
            if (press)
            {
                tabletPanel.Click(uv.Value);
                uiConsumed = true;
            }
        }

        private void HandleButtons()
        {
            if (buttonStick != null && buttonStick.WasPressedThisFrame()) ScenarioGuide.Instance?.RepeatHint();
            var voice = GameManager.Instance != null ? GameManager.Instance.Voice : null;
            if (voice != null && buttonTalk != null) voice.SetExternalPushToTalk(buttonTalk.IsPressed());
            if (buttonPause != null && buttonPause.WasPressedThisFrame() && !controller.BriefingOpen) controller.TogglePauseExternal();

            bool a = buttonA != null && buttonA.WasPressedThisFrame();
            bool b = buttonB != null && buttonB.WasPressedThisFrame();
            // Simulateur (sans casque) : clic gauche = « faire l'étape », molette = choix suivant.
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool sim = !UnityEngine.XR.XRSettings.isDeviceActive && mouse != null;
            bool simClick = sim && mouse.leftButton.wasPressedThisFrame;
            bool simNext = sim && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.1f;

            // Écran Mission : n'importe quel bouton (A, B, gâchette, grip) lance le scénario. Au simulateur (sans casque),
            // un clic gauche dans la fenêtre Game suffit aussi.
            if (controller.BriefingOpen)
            {
                if (a || b || simClick || (pressAny != null && pressAny.WasPressedThisFrame())) controller.StartFromBriefing();
                return;
            }
            // DAE en main : un clic gauche près du socle le pose, même pendant l'appel au 15.
            if (simClick && carryingDae && daeSocket != null && xrCamera != null
                && NearSocket(xrCamera.ScreenPointToRay(mouse.position.ReadValue())))
            {
                PlaceDaeInSocket();
                return;
            }
            bool menu = controller.IsPaused || controller.ReportShown || (hud != null && hud.ChoicesOpen) || (alert != null && alert.IsVisible)
                        || (voice != null && voice.IsListening && voice.UsesFallback && voice.ContextCommands.Count > 0);
            if (menu) { a |= simClick; b |= simNext; }
            else if (simClick)
            {
                // Les entrées du XR Interaction Simulator doivent parvenir au vrai grab, sans validation au clic.
                if (disinfection != null && disinfection.IsManipulating) return;
                if (XrInteractions.PointerBusy()) return;
                if (!SimClickOnObject()) DoCurrentStep();
                return;
            }
            if (!a && !b) return;
            if (disinfection != null && disinfection.IsManipulating && !menu) return;

            if (controller.IsPaused)
            {
                if (a) controller.TogglePauseExternal();
                else controller.ReturnToHome();
                return;
            }
            // Menu vocal (sans micro) : B = phrase suivante, A = la dire.
            if (voice != null && voice.IsListening && voice.UsesFallback && voice.ContextCommands.Count > 0)
            {
                if (b) voiceIndex = (voiceIndex + 1) % voice.ContextCommands.Count;
                if (a) { voice.SubmitFallback(voice.ContextCommands[Mathf.Clamp(voiceIndex, 0, voice.ContextCommands.Count - 1)].id); voiceIndex = 0; }
                return;
            }

            if (controller.ReportShown)
            {
                if (a) controller.ContinueToDebriefing();
                return;
            }
            if (hud != null && hud.ChoicesOpen)
            {
                int count = hud.ChoiceTexts.Count;
                if (b && count > 0) choiceIndex = (choiceIndex + 1) % count;
                if (a) { hud.Choose(Mathf.Clamp(choiceIndex, 0, Mathf.Max(0, count - 1))); choiceIndex = 0; }
                return;
            }
            if (alert != null && alert.IsVisible)
            {
                alert.XrButton(a ? 0 : 1);
                return;
            }
            // Aucune fenêtre : B = appeler les secours (même effet que saisir le téléphone).
            if (b) router?.InjectAlert();
        }

        private void UpdatePanel()
        {
            if (panelText == null) return;
            var sb = new StringBuilder();
            var voiceP = GameManager.Instance != null ? GameManager.Instance.Voice : null;
            if (controller.IsPaused)
            {
                sb.Append("<b>Pause</b>\n<color=#F4C542>A</color> : reprendre    <color=#F4C542>B</color> : retour à l'accueil");
            }
            else if (voiceP != null && voiceP.IsListening && voiceP.UsesFallback && voiceP.ContextCommands.Count > 0)
            {
                sb.Append("Que dites-vous ?\n");
                var cmds = voiceP.ContextCommands;
                for (int i = 0; i < cmds.Count && i < 6; i++)
                {
                    string phrase = cmds[i].phrases != null && cmds[i].phrases.Count > 0 ? "« " + cmds[i].phrases[0] + " »" : cmds[i].label;
                    sb.Append(i == voiceIndex ? "<color=#F4C542>> " + phrase + "</color>\n" : phrase + "\n");
                }
                sb.Append("<color=#A8B8CC>B : suivante   A : dire</color>");
            }
            else if (controller.BriefingOpen)
            {
                sb.Append("<b>Mission : étouffement</b>\n");
                sb.Append("Une personne s'étouffe. Évaluez, désobstruez, alertez, surveillez.\n");
                sb.Append("<color=#F4C542>Appuyez sur A pour commencer</color>");
            }
            else if (hud != null && hud.ChoicesOpen)
            {
                sb.Append(Wrap(hud.ChoicesPromptText)).Append('\n');
                var options = hud.ChoiceTexts;
                for (int i = 0; i < options.Count; i++)
                    sb.Append(i == choiceIndex ? "<color=#F4C542>" : string.Empty).Append(Wrap((i == choiceIndex ? "> " : string.Empty) + options[i]))
                      .Append(i == choiceIndex ? "</color>\n" : "\n");
                sb.Append("<color=#A8B8CC>B : suivant   A : valider</color>");
            }
            else if (alert != null && alert.InMessage && alert.CurrentQuestion != null && alert.CurrentAnswers.Count >= 2)
            {
                sb.Append("Régulateur : ").Append(alert.CurrentQuestion).Append('\n');
                sb.Append("<color=#F4C542>A</color> ").Append(Wrap(alert.CurrentAnswers[0])).Append('\n');
                sb.Append("<color=#F4C542>B</color> ").Append(Wrap(alert.CurrentAnswers[1]));
            }
            else if (alert != null && alert.InDial) sb.Append("Appel : <color=#F4C542>A</color> = 15 (SAMU)    <color=#F4C542>B</color> = 112");
            else if (alert != null && alert.InMessage) sb.Append("Message complet : <color=#F4C542>A</color> pour terminer");
            else if (alert != null && alert.InCall) sb.Append("Restez en ligne. <color=#F4C542>A</color> : raccrocher quand le régulateur le dit");
            else if (controller.ReportShown) sb.Append("Lisez votre rapport au mur.\n<color=#F4C542>A</color> : voir le débriefing détaillé");
            else if (voiceP != null && voiceP.IsListening)
            {
                sb.Append("<color=#F4C542>Micro actif</color> (X maintenu) : dites « Appelle le quinze », « Toussez fort »…");
                if (!string.IsNullOrEmpty(GameManager.Instance.Voice.LastHeard)) sb.Append("\nEntendu : ").Append(GameManager.Instance.Voice.LastHeard);
            }
            // Dans le monde : aucune consigne superposée aux mains. Seules les décisions nécessaires restent lisibles.
            if (disinfection != null && disinfection.IsManipulating && !controller.BriefingOpen && !controller.IsPaused && !controller.ReportShown && !(hud != null && hud.ChoicesOpen) && !(alert != null && alert.IsVisible)) sb.Clear();
            if (alert != null && alert.IsVisible && phoneScreen != null) sb.Clear(); // les choix s'affichent sur le vrai téléphone
            panelText.text = sb.ToString();
            if (panelBack != null)
            {
                // Le fond s'adapte au nombre de lignes ; caché s'il n'y a rien à lire.
                panelBack.style.display = string.IsNullOrEmpty(panelText.text) ? UnityEngine.UIElements.DisplayStyle.None : UnityEngine.UIElements.DisplayStyle.Flex;
                if (panelRt != null && panelRt.Quad != null) panelRt.Quad.gameObject.SetActive(!string.IsNullOrEmpty(panelText.text));
            }
        }

        /// <summary>Phrases lues à voix haute : gestes et boutons des manettes au lieu du clavier et de la souris.</summary>
        public static string XrSpoken(string text)
        {
            if (!UnityEngine.XR.XRSettings.isDeviceActive)
            {
                // Simulateur : tout se fait au clic gauche.
                var simPairs = new (string from, string to)[]
                {
                    ("Appuyez sur Entrée ou cliquez sur Commencer quand vous êtes prêt.", "Cliquez quand vous êtes prêt."),
                    ("Maintenez la touche E pour vérifier sa respiration.", "Cliquez pour vérifier sa respiration."),
                    ("Regardez son visage et maintenez E.", "Cliquez."),
                    ("appuyez sur la touche C", "cliquez"), ("et appuyez sur C", "et cliquez"),
                    ("appuyez sur C", "cliquez"), ("Appuyez sur C", "Cliquez"),
                    ("maintenez le clic droit", "cliquez"), ("la touche E", "un clic"),
                };
                foreach (var (from, to) in simPairs) text = text.Replace(from, to);
                return text;
            }
            var pairs = new (string from, string to)[]
            {
                ("Appuyez sur Entrée ou cliquez sur Commencer quand vous êtes prêt.", "Appuyez sur le bouton A quand vous êtes prêt."),
                ("Maintenez la touche E pour vérifier sa respiration.", "Regardez-la quelques secondes pour vérifier sa respiration."),
                ("Regardez son visage et maintenez E.", "Regardez-la quelques secondes."),
                ("appuyez sur la touche C", "téléportez-vous sur le cercle bleu derrière elle"),
                ("et appuyez sur C", "en vous téléportant sur le cercle bleu"),
                ("appuyez sur C", "téléportez-vous sur le cercle bleu"),
                ("Appuyez sur C", "Téléportez-vous sur le cercle bleu"),
                ("maintenez le clic droit", "téléportez-vous sur le cercle bleu"),
                ("clic gauche", "gâchette"),
                ("Clic gauche", "Gâchette"),
                ("Cliquez", "Appuyez sur la gâchette"),
                ("cliquez", "appuyez sur la gâchette"),
                ("la touche E", "votre regard"),
                ("touche V", "bouton X"),
                ("Maintenez V", "Maintenez X"),
            };
            foreach (var (from, to) in pairs) text = text.Replace(from, to);
            return text;
        }

        /// <summary>Traduit les consignes du mode écran en gestes XR.</summary>
        private static string ToXr(string hint)
        {
            hint = System.Text.RegularExpressions.Regex.Replace(hint, @"\s*\(déplacement : touches[^)]*\)",
                UnityEngine.XR.XRSettings.isDeviceActive ? " (joystick : visez un cercle bleu)" : " (clic gauche sur un cercle bleu)");
            if (!UnityEngine.XR.XRSettings.isDeviceActive)
            {
                // Simulateur : une seule commande, le clic gauche, pour toutes les étapes.
                hint = System.Text.RegularExpressions.Regex.Replace(hint, @"^\s*\[[^\]]+\]", "[Clic gauche]");
                return hint.Replace("Appuyez sur C", "Cliquez").Replace("Maintenez E", "Cliquez").Replace("Maintenez V", "Maintenez X")
                           .Replace("(flèche jaune)", "(point jaune)").Replace("(la flèche jaune)", "(point jaune)");
            }
            hint = System.Text.RegularExpressions.Regex.Replace(hint, @"\[[^\]]{1,3}\] téléphone", "[B ou saisir le téléphone]");
            return hint
                .Replace("[Clic gauche ferme]", "[Main rapide sur le dos]")
                .Replace("[Clic gauche maintenu puis relâché]", "[Grip maintenu puis relâché]")
                .Replace("[Clic gauche] sur la victime : une claque dans le dos", "[Main rapide sur le dos] : une claque")
                .Replace("[Clic gauche] sur la victime : une compression abdominale", "[Grip sur le ventre] : une compression")
                .Replace("[Clic gauche]", "[Gâchette ou Grip]")
                .Replace("[Appuyez sur C]", "[Téléportez-vous sur le cercle bleu]")
                .Replace("Appuyez sur C", "Téléportez-vous sur le cercle bleu")
                .Replace("[Maintenez E]", "[Regardez-la quelques secondes]")
                .Replace("Maintenez E", "Regardez son visage")
                .Replace("[Maintenez V]", "[Maintenez X]").Replace("Maintenez V", "Maintenez X")
                .Replace("(flèche jaune)", "(point jaune)").Replace("(la flèche jaune)", "(point jaune)")
                .Replace("déplacement : touches", "téléportation : joystick ; clavier")
                .Replace("[", "<color=#F4C542>").Replace("]", "</color>");
        }

        // Le panneau uGUI revient à la ligne tout seul : pas de coupure manuelle (qui donnait des lignes inégales).
        private static string Wrap(string text, int width = 40) => text;

        private static string WrapManual(string text, int width = 40)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder();
            int line = 0;
            foreach (var word in text.Split(' '))
            {
                int visible = System.Text.RegularExpressions.Regex.Replace(word, "<[^>]+>", string.Empty).Length;
                if (line > 0 && line + visible + 1 > width) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(word);
                line += visible;
                if (word.Contains("\n")) line = 0;
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- gestes

        public void SetHovered(XrZoneInteractable zone, bool on, Transform by = null)
        {
            if (on) { hovered = zone; hoveredBy = by; }
            else if (hovered == zone) { hovered = null; hoveredBy = null; }
        }

        /// <summary>
        /// Appui sur une zone : gâchette ou grip pendant que le rayon / la main la survole (aucune souris, comme avec de
        /// vraies manettes).
        /// </summary>
        private void HandleZonePresses()
        {
            // Une fenêtre est ouverte (mission, choix, téléphone) : le clic sert à la fenêtre, pas aux gestes.
            bool menuOpen = controller.BriefingOpen || (hud != null && hud.ChoicesOpen) || (alert != null && alert.IsVisible);
            if (menuOpen || (disinfection != null && disinfection.IsManipulating))
            {
                pressStart = -1f;
                return;
            }
            if (pressAny != null)
            {
                if (pressAny.WasPressedThisFrame() && hovered != null) pressStart = Time.time;
                if (pressAny.WasReleasedThisFrame() && pressStart >= 0f)
                {
                    if (hovered != null) Gesture(hovered.Type, Time.time - pressStart, hoveredBy, 0.6f, hovered.Type == ZoneType.Abdomen ? 0.35f : 0.1f);
                    pressStart = -1f;
                }
            }
        }

        /// <summary>
        /// Mode gestes simplifiés : pas de visée fine. Toucher la victime n'importe où = le geste attendu à cette étape
        /// (interpeller aux étapes 1–2, claque/compression à l'étape 3, parler à la victime à l'étape 5).
        /// </summary>
        private ZoneType Simplify(ZoneType zone)
        {
            var ctx = controller.Context;
            if (ctx == null || !ctx.SimpleGestures || controller.Runner == null) return zone;
            bool onVictim = zone == ZoneType.Back || zone == ZoneType.Abdomen || zone == ZoneType.Shoulder || zone == ZoneType.Head;
            if (!onVictim) return zone;
            switch (controller.Runner.PhaseIndex)
            {
                case 0:
                case 1: return ZoneType.Shoulder;
                case 4: return ZoneType.Head;
                default: return zone;
            }
        }

        /// <summary>Vitesse (m/s) d'une main / manette, pour reconnaître une claque.</summary>
        public float SpeedOf(Transform t) => t != null && tracked.TryGetValue(t, out var v) ? v.speed : 0f;

        private void TrackInteractors()
        {
            if (Time.time >= nextInteractorScan)
            {
                nextInteractorScan = Time.time + 2f;
                interactors.Clear();
                foreach (var i in FindObjectsByType<XRBaseInteractor>()) interactors.Add(i.transform);
            }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            foreach (var t in interactors)
            {
                if (t == null) continue;
                Vector3 p = t.position;
                float speed = tracked.TryGetValue(t, out var prev) ? Vector3.Distance(p, prev.pos) / dt : 0f;
                // Lissage léger, avec maintien du pic pour ne pas rater une claque brève.
                float smoothed = Mathf.Max(speed, prev.speed * 0.85f);
                tracked[t] = (p, smoothed);
            }
        }

        public void Gesture(ZoneType zone, float hold, Transform interactor, float amplitude, float duration)
        {
            if (router == null || zone == ZoneType.None) return;
            zone = Simplify(zone);
            if (Time.time - lastGestureTime < 0.35f) return; // même geste reçu par plusieurs voies (grip + événement XRI)
            lastGestureTime = Time.time;
            if (zone == ZoneType.Back) hold = Mathf.Max(hold, 0.7f); // une claque rapide compte comme ferme
            router.InjectPress(zone, hold, 1f);
            var haptics = interactor ? interactor.GetComponentInParent<HapticImpulsePlayer>() : null;
            if (haptics != null && amplitude > 0f) haptics.SendHapticImpulse(amplitude, duration);
        }

        /// <summary>
        /// Simulateur : clic gauche sous la souris sur un bouton de la tablette (XR UI), un cercle de téléportation
        /// ou un objet à saisir. Renvoie faux si le clic n'a visé aucun de ces éléments.
        /// </summary>
        private bool SimClickOnObject()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || xrCamera == null) return false;
            Vector2 pos = mouse.position.ReadValue();

            // DAE porté (clic gauche dessus pour le prendre) : clic gauche près de l'anneau orange = le poser dans le socle.
            if (carryingDae)
            {
                if (daeSocket != null && NearSocket(xrCamera.ScreenPointToRay(pos))) PlaceDaeInSocket();
                else ctx_Message("Approchez-vous de la victime (cercle bleu « Derrière la victime ») : le CARRÉ ORANGE « POSEZ LE DAE ICI » est à sa gauche. Puis clic gauche.");
                return true;
            }

            // 2. Cercle de téléportation ou objet à saisir.
            var ray = xrCamera.ScreenPointToRay(pos);
            var hits = Physics.RaycastAll(ray, 12f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var hit in hits)
            {
                var anchor = hit.collider.GetComponentInParent<TeleportationAnchor>();
                if (anchor != null)
                {
                    var t = anchor.teleportAnchorTransform != null ? anchor.teleportAnchorTransform : anchor.transform;
                    TeleportTo(t.position, t.position + t.forward);
                    anchor.GetComponent<XrHighlight>()?.Flash(0.8f);
                    return true;
                }
                var grab = hit.collider.GetComponentInParent<XRGrabInteractable>();
                if (grab != null && grab == daeGrab && hit.distance < 4f)
                {
                    PickUpDae();
                    return true;
                }
                if (grab != null && hit.distance < 4f)
                {
                    // À la souris on ne peut pas tenir l'objet : on déclenche son effet (DAE, téléphone, gel).
                    grab.GetComponent<XrHighlight>()?.Flash(0.6f);
                    string n = grab.name;
                    if (n.Contains("DAE")) ScenarioGuide.Instance?.CompleteTask("dae");
                    else if (disinfection != null && disinfection.IsBottle(grab)) return true; // uniquement saisie XRI
                    else if (n.Contains("Telephone") && (alert == null || !alert.IsVisible)) router?.InjectAlert();
                    return true;
                }
                if (hit.collider.GetComponentInParent<XRSimpleInteractable>() is XRSimpleInteractable simple && simple.name.Contains("Horloge"))
                {
                    ScenarioGuide.Instance?.CompleteTask("heure");
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- DAE à la souris (simulateur)

        /// <summary>Clic gauche sur le DAE : il se place devant vous et vous suit (téléportation comprise).</summary>
        private void PickUpDae()
        {
            if (daeGrab == null || xrCamera == null) return;
            var manager = daeGrab.interactionManager;
            if (daeGrab.isSelected && manager != null)
                foreach (var sel in new List<UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor>(daeGrab.interactorsSelecting))
                    manager.SelectExit(sel, (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)daeGrab);
            var body = daeGrab.GetComponent<Rigidbody>();
            if (body) body.isKinematic = true;
            daeGrab.transform.SetParent(xrCamera.transform, true);
            daeGrab.transform.localPosition = new Vector3(0.18f, -0.28f, 0.55f);
            daeGrab.transform.localRotation = Quaternion.Euler(10f, -15f, 0f);
            foreach (var c in daeGrab.GetComponentsInChildren<Collider>()) c.enabled = false; // ne gêne plus le rayon
            carryingDae = true;
            daeGrab.GetComponent<XrHighlight>()?.Flash(0.5f);
            var pad = daeSocket != null ? daeSocket.transform.Find("Repere_Carre") : null;
            if (pad) pad.GetComponent<XrHighlight>()?.Set(XrHighlight.State.Hover); // le carré clignote en jaune
            ScenarioGuide.Instance?.CompleteTask("dae");
            ctx_Message("DAE en main : allez derrière la victime, le CARRÉ ORANGE avec une colonne est à sa gauche. Clic gauche pour l'y poser.");
        }

        private bool NearSocket(Ray ray)
        {
            Vector3 s = daeSocket.transform.position;
            // Rayon qui passe à moins de 60 cm du socle, ou socle à moins de 1,8 m de vous.
            Vector3 toS = s - ray.origin;
            float along = Vector3.Dot(toS, ray.direction);
            float miss = along > 0f ? (toS - ray.direction * along).magnitude : float.MaxValue;
            return miss < 0.8f || Vector3.Distance(new Vector3(ray.origin.x, s.y, ray.origin.z), s) < 2.5f;
        }

        /// <summary>Pose le DAE dans le socle (XRSocketInteractor) : il s'aligne, l'anneau devient vert.</summary>
        private void PlaceDaeInSocket()
        {
            carryingDae = false;
            daeGrab.transform.SetParent(null, true);
            foreach (var c in daeGrab.GetComponentsInChildren<Collider>()) c.enabled = true;
            var attach = daeSocket.attachTransform != null ? daeSocket.attachTransform : daeSocket.transform;
            daeGrab.transform.SetPositionAndRotation(attach.position, attach.rotation);
            var manager = daeSocket.interactionManager;
            if (manager != null)
                manager.SelectEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)daeSocket,
                                    (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)daeGrab);
            Pulse(0.5f, 0.15f);
            ctx_Message("DAE posé à côté de la victime.");
        }

        private void ctx_Message(string text)
        {
            var c = controller != null ? controller.Context : null;
            c?.Feedback?.ShowMessage(FeedbackLevel.Info, text, null);
        }

        private static System.Collections.IEnumerator FlashSelectable(UnityEngine.UI.Selectable sel)
        {
            var g = sel.targetGraphic;
            if (g == null) yield break;
            var c = sel.colors.pressedColor;
            g.CrossFadeColor(c, 0.05f, true, true);
            yield return new WaitForSecondsRealtime(0.15f);
            if (g != null) g.CrossFadeColor(sel.colors.normalColor, 0.2f, true, true);
        }

        /// <summary>
        /// Simulateur : un clic gauche fait l'action de l'étape en cours, sans viser ni se déplacer.
        /// Étapes 1–2 : interpeller (épaule) · 3 : claque / compression · 4 : appeler les secours ·
        /// 5 : vérifier la respiration (5 s), puis rassurer la victime.
        /// </summary>
        private void DoCurrentStep()
        {
            var ctx = controller.Context;
            if (ctx == null || controller.Runner == null || router == null) return;
            int phase = controller.Runner.PhaseIndex;
            if (phase == 3) { router.InjectAlert(); return; }

            // Trop loin : on se place automatiquement derrière la victime.
            var root = ctx.Target.Root;
            var anchor = ctx.Target.LockAnchor;
            if (root != null && xrCamera != null)
            {
                Vector3 flat = root.position - xrCamera.transform.position; flat.y = 0f;
                if (flat.magnitude > 1.6f)
                {
                    Vector3 spot = anchor != null ? anchor.position : root.position - root.forward * 0.6f;
                    TeleportTo(spot, root.position);
                }
            }

            if (phase == 4)
            {
                if (Time.time < forcedCheckUntil) return; // vérification en cours
                if (!checkStartedByClick) { checkStartedByClick = true; forcedCheckUntil = Time.time + 6f; return; }
                Gesture(ZoneType.Head, 0.3f, null, 0f, 0f);
                return;
            }
            if (phase >= 2 && !ctx.Pose.IsLocked) { router.InjectLock(true); lockCooldown = 1f; }
            Gesture(phase <= 1 ? ZoneType.Shoulder : ZoneType.Back, 0.7f, null, 0f, 0f);
        }

        private void TeleportTo(Vector3 position, Vector3 lookAt)
        {
            if (origin == null) return;
            Vector3 dir = lookAt - position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) origin.MatchOriginUpCameraForward(Vector3.up, dir.normalized);
            float height = origin.Camera ? origin.Camera.transform.position.y - origin.transform.position.y : 1.6f;
            origin.MoveCameraToWorldLocation(new Vector3(position.x, origin.transform.position.y + height, position.z));
        }
    }
}
