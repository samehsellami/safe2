using System.Collections.Generic;
using SafeGestures.Core;
using SafeGestures.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SafeGestures.XR
{
    /// <summary>
    /// Mode XR des écrans 2D (chargement, accueil, débriefing, post-test, prise en main) : la scène reçoit le rig XR
    /// (manettes, simulateur sans casque) et chaque écran UI Toolkit est affiché sur un grand panneau devant l'apprenant.
    /// <list type="bullet">
    /// <item>viser le panneau avec la manette (point jaune = curseur) ;</item>
    /// <item>gâchette, grip ou A = cliquer (boutons, réponses du post-test, cases) ;</item>
    /// <item>joystick haut / bas = faire défiler ;</item>
    /// </list>
    /// La mise en situation (S03) a son propre rig : <see cref="XrScenarioRig"/>.
    /// </summary>
    public sealed class XrScreenRig : MonoBehaviour
    {
        private const float PanelDistance = 1.45f;  // plus près…
        private const float PanelWidth = 2.2f;      // …et interface 1,5× plus grande (voir UiScale) : lisible

        private sealed class XrPanel
        {
            public UIDocument doc;
            public RenderTexture texture;
            public Transform quad;
            public Collider collider;
        }

        private readonly List<XrPanel> screens = new List<XrPanel>();
        private Camera xrCamera;
        private Transform rightHand, leftHand, cursor;
        private InputAction click, scroll;
        private Vector2? lastHitPanelPos;
        private XrPanel lastHitScreen;

        // ---------------------------------------------------------------- démarrage

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate();
            TryCreate();
        }

        private static void TryCreate()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == SceneNames.Scenario) return;  // rig dédié (XrScenarioRig)
            if (scene == SceneNames.Tutoriel) return;  // prise en main clavier/souris : masquée à l'accueil en XR
            if (System.Array.IndexOf(SceneNames.All, scene) < 0) return;
            if (!GuidePrefs.XrMode && !UnityEngine.XR.XRSettings.isDeviceActive) return;
            var config = Resources.Load<XrRigConfig>(XrRigConfig.ResourcePath);
            if (config == null || config.xrOrigin == null) return;
            if (FindAnyObjectByType<XrScreenRig>() != null) return;
            new GameObject("XR_Ecrans").AddComponent<XrScreenRig>().Build(config);
        }

        private void Build(XrRigConfig config)
        {
            GuidePrefs.XrActive = true;
            var originGo = XrEventSystemGuard.CreateOrigin(config.xrOrigin, Vector3.zero, Quaternion.identity);
            originGo.name = "XR Origin (SafeGestures)";
            var origin = originGo.GetComponentInChildren<XROrigin>();
            xrCamera = origin != null && origin.Camera != null ? origin.Camera : originGo.GetComponentInChildren<Camera>();
            if (!UnityEngine.XR.XRSettings.isDeviceActive || config.alwaysSimulate)
                if (config.simulator) Instantiate(config.simulator).name = "Simulateur XR";
            XrEventSystemGuard.KeepSingle(originGo);

            foreach (var cam in FindObjectsByType<Camera>())
                if (!cam.transform.IsChildOf(originGo.transform)) cam.enabled = false;
            foreach (var listener in FindObjectsByType<AudioListener>())
                if (!listener.transform.IsChildOf(originGo.transform)) listener.enabled = false;
            if (xrCamera)
            {
                xrCamera.clearFlags = CameraClearFlags.SolidColor;
                xrCamera.backgroundColor = new Color(0.035f, 0.086f, 0.157f);
            }

            foreach (var t in originGo.GetComponentsInChildren<Transform>(true))
            {
                if (rightHand == null && t.name.Contains("Right") && (t.name.Contains("Controller") || t.name.Contains("Hand"))) rightHand = t;
                if (leftHand == null && t.name.Contains("Left") && (t.name.Contains("Controller") || t.name.Contains("Hand"))) leftHand = t;
            }

            HideDecor(originGo);
            BuildFloor();
            BuildScreens();

            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c.name = "XR_Curseur";
            Destroy(c.GetComponent<Collider>());
            c.transform.localScale = Vector3.one * 0.03f;
            c.GetComponent<Renderer>().sharedMaterial = Unlit(new Color(1f, 0.82f, 0.15f));
            cursor = c.transform;
            c.SetActive(false);

            click = new InputAction("XR_Clic", InputActionType.Button);
            foreach (var hand in new[] { "RightHand", "LeftHand" })
            {
                click.AddBinding($"<XRController>{{{hand}}}/{{TriggerButton}}");
                click.AddBinding($"<XRController>{{{hand}}}/{{GripButton}}");
                click.AddBinding($"<XRController>{{{hand}}}/primaryButton");
            }
            click.Enable();
            scroll = new InputAction("XR_Defiler", InputActionType.Value);
            scroll.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            scroll.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            scroll.Enable();
        }

        private void OnDestroy()
        {
            click?.Dispose();
            scroll?.Dispose();
            foreach (var s in screens) if (s.texture) s.texture.Release();
        }

        private static Material Unlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return m;
        }

        /// <summary>
        /// Écrans 2D en XR (débriefing, post-test…) : le décor de la scène (murs, porte, personnage) passait devant le
        /// panneau. On masque ses rendus : salle sombre et dégagée, comme l'accueil.
        /// </summary>
        private static void HideDecor(GameObject xrRoot)
        {
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (xrRoot != null && r.transform.IsChildOf(xrRoot.transform)) continue;
                if (r.name.StartsWith("XR_") || r.transform.root.name == "Simulateur XR") continue;
                r.enabled = false;
            }
            foreach (var l in FindObjectsByType<Light>()) if (l.type != LightType.Directional) l.enabled = false;
        }

        private static void BuildFloor()
        {
            // Sol sombre pour se situer (ces écrans n'ont pas de décor).
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "XR_Sol";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = Unlit(new Color(0.06f, 0.13f, 0.22f));
        }

        private void BuildScreens()
        {
            var clones = new Dictionary<PanelSettings, PanelSettings>();
            var docs = new List<UIDocument>(FindObjectsByType<UIDocument>());
            docs.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
            int index = 0;
            foreach (var doc in docs)
            {
                if (doc.panelSettings == null || doc.panelSettings.targetTexture != null) continue; // déjà rendu dans une texture
                if (!clones.TryGetValue(doc.panelSettings, out var ps))
                {
                    // Texture 2560×1440 avec mipmaps + filtrage anisotrope : texte net, sans crénelage de loin ni en biais.
                    var desc = new RenderTextureDescriptor(2560, 1440, RenderTextureFormat.ARGB32, 24) { useMipMap = true, autoGenerateMips = true };
                    var rt = new RenderTexture(desc) { name = "RT_XR_" + doc.name, filterMode = FilterMode.Trilinear, anisoLevel = 16, mipMapBias = -0.6f };
                    rt.Create();
                    ps = Instantiate(doc.panelSettings);
                    ps.name = doc.panelSettings.name + "_XR";
                    ps.targetTexture = rt;
                    // Interface mise en page sur 1280×720 puis rendue ×2 : tout est 1,5× plus grand qu'à l'écran et net.
                    ps.scaleMode = PanelScaleMode.ConstantPixelSize;
                    ps.scale = 2f;
                    ps.clearColor = true;
                    ps.colorClearValue = new Color(0.035f, 0.086f, 0.157f, 1f);
                    ps.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN)); // pas de souris directe : clics relayés
                    clones[doc.panelSettings] = ps;

                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = "XR_Ecran_" + doc.name;
                    quad.transform.position = new Vector3(0f, 1.4f, PanelDistance + index * 0.01f);
                    quad.transform.localScale = new Vector3(PanelWidth, PanelWidth * 9f / 16f, 1f);
                    var mat = Unlit(Color.white);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
                    mat.mainTexture = rt;
                    quad.GetComponent<Renderer>().sharedMaterial = mat;
                    screens.Add(new XrPanel { doc = doc, texture = rt, quad = quad.transform, collider = quad.GetComponent<Collider>() });
                    index++;
                }
                doc.panelSettings = ps;
            }
        }

        // ---------------------------------------------------------------- boucle

        private void Update()
        {
            lastHitPanelPos = null;
            lastHitScreen = null;

            // Rayon : manette droite, sinon gauche, sinon regard. Au simulateur (aucun casque), la souris vise et
            // clique directement : c'est le simulateur qui remplace les manettes.
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool sim = !UnityEngine.XR.XRSettings.isDeviceActive && mouse != null && xrCamera != null;
            Ray? ray = null;
            if (sim)
            {
                var mouseRay = xrCamera.ScreenPointToRay(mouse.position.ReadValue());
                if (HitScreen(mouseRay, out _, out _)) ray = mouseRay;
            }
            if (ray == null)
            {
                var hand = rightHand != null && rightHand.gameObject.activeInHierarchy ? rightHand : leftHand;
                if (hand != null) ray = new Ray(hand.position, hand.forward);
                else if (xrCamera != null) ray = new Ray(xrCamera.transform.position, xrCamera.transform.forward);
            }

            if (ray.HasValue && HitScreen(ray.Value, out var screen, out var hit))
            {
                cursor.gameObject.SetActive(true);
                cursor.position = hit.point - hit.normal * -0.005f;
                lastHitScreen = screen;
                lastHitPanelPos = ToPanel(screen, hit.textureCoord);
            }
            else if (cursor) cursor.gameObject.SetActive(false);

            bool pressed = (click != null && click.WasPressedThisFrame()) || (sim && mouse.leftButton.wasPressedThisFrame);
            if (pressed && lastHitScreen != null && lastHitPanelPos.HasValue) Click(lastHitScreen, lastHitPanelPos.Value);

            float wheel = scroll != null ? scroll.ReadValue<Vector2>().y * 900f * Time.deltaTime : 0f;
            if (sim) wheel += mouse.scroll.ReadValue().y * 0.5f;
            if (Mathf.Abs(wheel) > 0.01f && lastHitScreen != null && lastHitPanelPos.HasValue) Scroll(lastHitScreen, lastHitPanelPos.Value, -wheel);
        }

        private bool HitScreen(Ray ray, out XrPanel screen, out RaycastHit hit)
        {
            screen = null;
            hit = default;
            float best = float.MaxValue;
            foreach (var s in screens)
            {
                if (s.collider == null || !s.collider.Raycast(ray, out var h, 20f) || h.distance >= best) continue;
                best = h.distance;
                screen = s;
                hit = h;
            }
            return screen != null;
        }

        /// <summary>Coordonnées de texture du panneau -> position dans le panneau UI Toolkit.</summary>
        private static Vector2 ToPanel(XrPanel s, Vector2 uv)
        {
            var root = s.doc.rootVisualElement;
            var size = root?.panel != null ? root.panel.visualTree.layout.size : new Vector2(1920f, 1080f);
            return new Vector2(uv.x * size.x, (1f - uv.y) * size.y);
        }

        private static void Click(XrPanel s, Vector2 panelPos)
        {
            var root = s.doc.rootVisualElement;
            if (root?.panel == null) return;
            for (var e = root.panel.Pick(panelPos); e != null; e = e.parent)
            {
                if (!e.enabledInHierarchy) return;
                switch (e)
                {
                    case Button button:
                        using (var evt = NavigationSubmitEvent.GetPooled())
                        {
                            evt.target = button;
                            button.SendEvent(evt);
                        }
                        return;
                    case RadioButton radio:
                        radio.value = true;
                        return;
                    case Toggle toggle:
                        toggle.value = !toggle.value;
                        return;
                    case TextField field:
                        field.Focus(); // saisie au clavier virtuel du casque si disponible
                        return;
                }
            }
        }

        private static void Scroll(XrPanel s, Vector2 panelPos, float pixels)
        {
            var root = s.doc.rootVisualElement;
            if (root?.panel == null) return;
            for (var e = root.panel.Pick(panelPos); e != null; e = e.parent)
                if (e is ScrollView view)
                {
                    view.scrollOffset += new Vector2(0f, pixels);
                    return;
                }
        }
    }
}
