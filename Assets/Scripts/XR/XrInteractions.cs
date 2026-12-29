#if SG_XRI
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;
using SafeGestures.UI;
using Align = UnityEngine.UIElements.Align;
using Justify = UnityEngine.UIElements.Justify;

namespace SafeGestures.XR
{
    /// <summary>
    /// Retour visuel des objets XR : couleur au repos, survolé (rayon ou main dessus) et actif (sélectionné / rempli).
    /// Utilise des MaterialPropertyBlock : les matériaux partagés et les textures ne sont pas modifiés.
    /// </summary>
    public sealed class XrHighlight : MonoBehaviour
    {
        public enum State { Idle, Hover, Active }

        [Tooltip("Remplace la couleur (cercles, socles). Sinon, la couleur d'origine est seulement teintée (objets à saisir).")]
        public bool replaceColor = true;
        public Color idle = new Color(0.2f, 0.75f, 0.95f);
        public Color hover = new Color(1f, 0.82f, 0.15f);
        public Color active = new Color(0.25f, 0.9f, 0.4f);
        [Tooltip("Pulsation de taille quand l'objet est survolé.")]
        public bool pulse;

        private readonly List<(Renderer r, int index, Color baseColor)> slots = new List<(Renderer, int, Color)>();
        private MaterialPropertyBlock block;
        private State state;
        private float flashUntil = -1f;
        private Vector3 baseScale;
        private Color current;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            baseScale = transform.localScale;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponent<TextMesh>()) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    Color c = Color.white;
                    if (m != null && m.HasProperty(BaseColorId)) c = m.GetColor(BaseColorId);
                    else if (m != null && m.HasProperty(ColorId)) c = m.GetColor(ColorId);
                    slots.Add((r, i, c));
                }
            }
        }

        private void Start()
        {
            // Réglages (couleurs, mode teinte) posés juste après AddComponent : on part de l'état « repos ».
            current = replaceColor ? idle : Color.clear;
            Apply(current, 1f);
        }

        public void Set(State s) => state = s;

        /// <summary>Éclair de la couleur « actif » (téléportation réussie, objet posé).</summary>
        public void Flash(float seconds = 0.6f) => flashUntil = Time.time + seconds;

        private Color TargetColor()
        {
            var s = Time.time < flashUntil ? State.Active : state;
            if (replaceColor) return s == State.Hover ? hover : s == State.Active ? active : idle;
            // Teinte : transparent au repos (= couleurs d'origine).
            return s == State.Hover ? hover : s == State.Active ? active : Color.clear;
        }

        private void Update()
        {
            current = Color.Lerp(current, TargetColor(), 1f - Mathf.Exp(-14f * Time.deltaTime));
            Apply(current, 1f);
            if (pulse)
            {
                bool hot = state == State.Hover || Time.time < flashUntil;
                float k = hot ? 1f + 0.12f * Mathf.Sin(Time.time * 9f) : 1f;
                transform.localScale = new Vector3(baseScale.x * k, baseScale.y, baseScale.z * k);
            }
        }

        private void Apply(Color c, float _)
        {
            foreach (var (r, index, baseColor) in slots)
            {
                if (r == null) continue;
                Color final = replaceColor ? c : Color.Lerp(baseColor, new Color(c.r, c.g, c.b, baseColor.a), c.a * 0.55f);
                r.GetPropertyBlock(block, index);
                block.SetColor(BaseColorId, final);
                block.SetColor(ColorId, final);
                r.SetPropertyBlock(block, index);
            }
        }

        /// <summary>Branche la surbrillance sur les événements de survol / sélection d'un interactable XRI.</summary>
        public static XrHighlight Attach(XRBaseInteractable interactable, bool replace, bool pulse = false)
        {
            var h = interactable.GetComponent<XrHighlight>();
            if (h == null) h = interactable.gameObject.AddComponent<XrHighlight>();
            h.replaceColor = replace;
            h.pulse = pulse;
            if (!replace) h.idle = Color.clear;
            interactable.hoverEntered.AddListener(_ => { if (!interactable.isSelected) h.Set(State.Hover); });
            interactable.hoverExited.AddListener(_ => { if (!interactable.isHovered && !interactable.isSelected) h.Set(State.Idle); });
            interactable.selectEntered.AddListener(_ => h.Set(replace ? State.Active : State.Idle));
            interactable.selectExited.AddListener(_ => h.Set(interactable.isHovered ? State.Hover : State.Idle));
            return h;
        }
    }

    /// <summary>
    /// Fabrique des interactions XR de la mise en situation : cercles de téléportation colorés, objets à saisir,
    /// socles (socket) où poser un objet, et tablette d'interface (XR UI, Canvas + rayon des manettes).
    /// </summary>
    public static class XrInteractions
    {
        // ------------------------------------------------------------ matériaux / textes

        public static Material Unlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return m;
        }

        /// <summary>Étiquette en pastille arrondie (rendu UI Toolkit net), toujours tournée vers le joueur.</summary>
        public static GameObject Label(Transform parent, string text, Vector3 worldPos, float size = 0f)
        {
            var p = XrRtPanel.Create("Etiquette", new Vector2Int(800, 160), 2f, new Vector2(0.64f, 0.128f), transparent: true, clickable: false);
            p.Root.style.alignItems = Align.Center;
            p.Root.style.justifyContent = Justify.Center;
            var card = XrRtPanel.Card(new Color(UiTheme.Night.r, UiTheme.Night.g, UiTheme.Night.b, 0.92f), 30f, 22f);
            card.style.paddingTop = card.style.paddingBottom = 10f;
            card.Add(XrRtPanel.Text(text, 32f, UiTheme.Text));
            p.Root.Add(card);
            p.Quad.position = worldPos;
            if (parent) p.Quad.SetParent(parent, true);
            p.Quad.gameObject.AddComponent<XrBillboard>();
            return p.Quad.gameObject;
        }

        // ------------------------------------------------------------ téléportation

        /// <summary>
        /// Cercle de téléportation : bleu au repos, jaune (et pulsation) quand le rayon de téléportation le vise,
        /// vert au moment de la téléportation.
        /// </summary>
        public static TeleportationAnchor TeleportCircle(string name, string label, Vector3 position, Vector3 lookAt, Action onArrive = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = position + Vector3.up * 0.015f;
            Vector3 dir = lookAt - position;
            dir.y = 0f;
            go.transform.rotation = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
            go.transform.localScale = new Vector3(0.7f, 0.01f, 0.7f);
            go.GetComponent<Renderer>().sharedMaterial = Unlit(Color.white);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1f, 2f, 1f);

            // Flèche indiquant l'orientation d'arrivée.
            var arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.name = "Direction";
            UnityEngine.Object.Destroy(arrow.GetComponent<Collider>());
            arrow.transform.SetParent(go.transform, false);
            arrow.transform.localPosition = new Vector3(0f, 0.6f, 0.32f);
            arrow.transform.localScale = new Vector3(0.12f, 0.5f, 0.3f);
            arrow.GetComponent<Renderer>().sharedMaterial = Unlit(Color.white);

            var anchor = go.AddComponent<TeleportationAnchor>();
            anchor.teleportAnchorTransform = go.transform;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            anchor.interactionLayers = (InteractionLayerMask)(-1);

            var h = XrHighlight.Attach(anchor, true, pulse: true);
            anchor.teleporting.AddListener(_ => { h.Flash(0.8f); onArrive?.Invoke(); });

            if (!string.IsNullOrEmpty(label)) Label(null, label, position + Vector3.up * 0.45f);
            return anchor;
        }

        // ------------------------------------------------------------ saisie (grab)

        /// <summary>
        /// Objet à saisir (Grip) : se teinte en jaune quand une main ou un rayon le survole, se tient là où on l'a pris
        /// (attache dynamique), tombe s'il est lâché dans le vide, se range s'il est lâché près d'un socle.
        /// </summary>
        public static XRGrabInteractable Grabbable(GameObject go, Action onGrabbedByHand, bool throwable = false)
        {
            if (!go.GetComponent<Collider>()) go.AddComponent<BoxCollider>();
            var body = go.GetComponent<Rigidbody>();
            if (body == null) body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;   // reste en place tant qu'on ne l'a pas pris
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            grab.throwOnDetach = throwable;
            grab.selectEntered.AddListener(args =>
            {
                if (!(args.interactorObject is XRSocketInteractor)) onGrabbedByHand?.Invoke();
            });
            // Lâché hors d'un socle : il tombe au sol (sinon il reste en l'air).
            grab.selectExited.AddListener(_ => { if (!grab.isSelected) body.isKinematic = false; });
            XrHighlight.Attach(grab, false);
            return grab;
        }

        // ------------------------------------------------------------ socle (socket)

        /// <summary>
        /// Socle où poser un objet saisi : anneau orange au repos, jaune quand l'objet attendu s'en approche, vert
        /// quand il est posé. Seul <paramref name="accepted"/> peut y entrer.
        /// </summary>
        public static XRSocketInteractor Socket(string name, string label, Vector3 position, Quaternion rotation,
                                                XRGrabInteractable accepted, float radius, Action onPlaced,
                                                Action onRemoved = null, bool startFilled = false)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, rotation);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Anneau";
            UnityEngine.Object.Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.005f, 0f);
            ring.transform.localScale = new Vector3(radius * 2.2f, 0.004f, radius * 2.2f);
            ring.GetComponent<Renderer>().sharedMaterial = Unlit(Color.white);
            var ringLight = ring.AddComponent<XrHighlight>();
            ringLight.idle = new Color(1f, 0.55f, 0.15f);
            ringLight.pulse = true;

            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = radius;

            var attach = new GameObject("Attache").transform;
            attach.SetParent(root.transform, false);
            attach.localPosition = Vector3.up * 0.02f;

            var socket = root.AddComponent<XRSocketInteractor>();
            socket.attachTransform = attach;
            socket.showInteractableHoverMeshes = false;
            socket.recycleDelayTime = 0.5f;

            // Filtre : seul l'objet attendu peut être survolé / posé.
            if (accepted != null)
            {
                socket.hoverFilters.Add(new XRHoverFilterDelegate((_, interactable) => ReferenceEquals(interactable, accepted)));
                socket.selectFilters.Add(new XRSelectFilterDelegate((_, interactable) => ReferenceEquals(interactable, accepted)));
                if (startFilled) socket.startingSelectedInteractable = accepted;
            }

            GameObject text = string.IsNullOrEmpty(label) ? null : Label(null, label, position + Vector3.up * 0.3f);
            bool initial = startFilled;

            socket.hoverEntered.AddListener(_ => { if (!socket.hasSelection) ringLight.Set(XrHighlight.State.Hover); });
            socket.hoverExited.AddListener(_ => { if (!socket.hasSelection) ringLight.Set(XrHighlight.State.Idle); });
            socket.selectEntered.AddListener(_ =>
            {
                ringLight.Set(XrHighlight.State.Active);
                ringLight.Flash(0.8f);
                if (text) text.SetActive(false);
                if (initial) { initial = false; return; } // objet posé là au départ : pas une action du joueur
                onPlaced?.Invoke();
            });
            socket.selectExited.AddListener(_ =>
            {
                ringLight.Set(XrHighlight.State.Idle);
                if (text) text.SetActive(true);
                onRemoved?.Invoke();
            });
            return socket;
        }

        /// <summary>
        /// Repère bien visible pour un socle posé au sol : carré orange en relief, colonne lumineuse d'1,4 m et grande
        /// étiquette. Jaune quand l'objet attendu est en main ou approche, vert (et colonne masquée) une fois posé.
        /// </summary>
        public static void Beacon(XRSocketInteractor socket, string text, float size = 0.6f)
        {
            var root = socket.transform;
            var ring = root.Find("Anneau");
            if (ring) ring.gameObject.SetActive(false); // remplacé par le carré
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "Repere_Carre";
            UnityEngine.Object.Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(root, false);
            pad.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            pad.transform.localScale = new Vector3(size, 0.025f, size);
            pad.GetComponent<Renderer>().sharedMaterial = Unlit(Color.white);
            var padLight = pad.AddComponent<XrHighlight>();
            padLight.idle = new Color(1f, 0.5f, 0.1f);
            padLight.pulse = true;

            var inner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            inner.name = "Repere_Centre";
            UnityEngine.Object.Destroy(inner.GetComponent<Collider>());
            inner.transform.SetParent(root, false);
            inner.transform.localPosition = new Vector3(0f, 0.016f, 0f);
            inner.transform.localScale = new Vector3(size * 0.72f, 0.025f, size * 0.72f);
            inner.GetComponent<Renderer>().sharedMaterial = Unlit(new Color(0.12f, 0.12f, 0.14f));

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Repere_Colonne";
            UnityEngine.Object.Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root, false);
            beam.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            beam.transform.localScale = new Vector3(0.05f, 0.7f, 0.05f);
            beam.GetComponent<Renderer>().sharedMaterial = Unlit(new Color(1f, 0.6f, 0.15f));

            var label = Label(null, text, root.position + Vector3.up * 1.55f);
            label.transform.localScale *= 1.4f;

            socket.hoverEntered.AddListener(_ => { if (!socket.hasSelection) padLight.Set(XrHighlight.State.Hover); });
            socket.hoverExited.AddListener(_ => { if (!socket.hasSelection) padLight.Set(XrHighlight.State.Idle); });
            socket.selectEntered.AddListener(_ =>
            {
                padLight.Set(XrHighlight.State.Active);
                padLight.Flash(1f);
                beam.SetActive(false);
                label.SetActive(false);
            });
            socket.selectExited.AddListener(_ =>
            {
                padLight.Set(XrHighlight.State.Idle);
                beam.SetActive(true);
                label.SetActive(true);
            });
        }

        // ------------------------------------------------------------ interface (XR UI)

        public sealed class UiPanel
        {
            public Canvas canvas;
            public Text status;
            public Toggle voice;
        }

        /// <summary>
        /// Tablette d'interface en monde (Canvas uGUI + TrackedDeviceGraphicRaycaster) : on la vise avec le rayon de
        /// la manette (le bouton s'éclaire) et on appuie sur la gâchette. Même charte que les écrans du guide :
        /// bleu nuit, coins arrondis, Segoe UI, vert / rouge / jaune.
        /// </summary>
        public static UiPanel Tablet(Vector3 position, Vector3 lookFrom, string title,
                                     IList<(string label, Color color, Action onClick)> buttons, Action<bool> onVoice, bool voiceOn)
        {
            const float W = 620f;
            var canvas = XrUiKit.WorldCanvas("XR_UI_Tablette", new Vector2(W, 1000f), 0.00085f, raycast: true);
            var rt = (RectTransform)canvas.transform;
            rt.position = position;
            Vector3 dir = position - lookFrom;
            dir.y = 0f;
            rt.rotation = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;

            // Carte principale : hauteur automatique selon le contenu.
            var card = XrUiKit.Card(canvas.transform, new Color(UiTheme.Night.r, UiTheme.Night.g, UiTheme.Night.b, 0.96f));
            var cardRt = card.rectTransform;
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(W, 0f);
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(36, 36, 30, 36);
            v.spacing = 16f;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            var fit = card.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // En-tête : croix rouge + titre.
            var header = XrUiKit.Row(card.transform, 56f, 18f);
            var cross = XrUiKit.Card(header.transform, UiTheme.Red);
            XrUiKit.Fixed(cross.gameObject, 52f, 52f);
            var plus = XrUiKit.Text(cross.transform, "+", 46, Color.white, TextAnchor.MiddleCenter);
            XrUiKit.Stretch(plus.rectTransform);
            var titleText = XrUiKit.Text(header.transform, title, 42, UiTheme.Text, TextAnchor.MiddleLeft);
            XrUiKit.Flexible(titleText.gameObject);

            // Consigne en cours.
            XrUiKit.Text(card.transform, "ÉTAPE EN COURS", 24, UiTheme.Muted, TextAnchor.MiddleLeft);
            var statusBox = XrUiKit.Card(card.transform, UiTheme.Card);
            var sv = statusBox.gameObject.AddComponent<VerticalLayoutGroup>();
            sv.padding = new RectOffset(22, 22, 16, 18);
            sv.childControlWidth = sv.childControlHeight = true;
            sv.childForceExpandHeight = false;
            var status = XrUiKit.Text(statusBox.transform, "", 30, UiTheme.Yellow, TextAnchor.MiddleLeft);
            XrUiKit.MinHeight(status.gameObject, 84f);

            // Boutons.
            foreach (var (label, color, onClick) in buttons)
                XrUiKit.Button(card.transform, label, color, onClick);

            // Option voix.
            var toggle = XrUiKit.Toggle(card.transform, "Voix guidée", voiceOn, onVoice);

            XrUiKit.Text(card.transform, UnityEngine.XR.XRSettings.isDeviceActive
                ? "Visez un bouton avec la manette, puis gâchette."
                : "Clic gauche sur un bouton.", 24, UiTheme.Muted, TextAnchor.MiddleCenter);

            return new UiPanel { canvas = canvas, status = status, voice = toggle };
        }

        // ------------------------------------------------------------ utilitaire

        /// <summary>
        /// Vrai si une manette vise une interface (bouton XR UI) ou un objet saisissable / socle / cercle : le clic
        /// sert alors à cet élément, pas à l'action automatique de l'étape (simulateur).
        /// </summary>
        public static bool PointerBusy()
        {
            foreach (var interactor in UnityEngine.Object.FindObjectsByType<XRBaseInteractor>())
            {
                if (interactor is IUIInteractor ui && ui.TryGetUIModel(out var model) && model.currentRaycast.isValid) return true;
                foreach (var h in interactor.interactablesHovered)
                    if (h is XRGrabInteractable || h is TeleportationAnchor) return true;
                if (interactor.hasSelection && !(interactor is XRSocketInteractor)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Briques uGUI pour l'interface XR, avec la charte des écrans du guide (UiTheme) : police Segoe UI nette en monde
    /// (rendu haute densité), cartes et boutons à coins arrondis.
    /// </summary>
    public static class XrUiKit
    {
        private static Font font;
        private static Sprite round;

        public static Font Font
        {
            get
            {
                if (font != null) return font;
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                foreach (var n in new[] { "Segoe UI", "Segoe UI Variable Text", "Arial" })
                    if (installed.Contains(n)) { font = Font.CreateDynamicFontFromOSFont(n, 64); break; }
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Sprite blanc 9-slice à coins arrondis (rayon ≈ 18 px), teinté par Image.color.</summary>
        public static Sprite Round
        {
            get
            {
                if (round != null) return round;
                const int r = 18;
                var tex = UiTheme.Rounded(Color.white, r);
                round = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                                      SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
                return round;
            }
        }

        /// <summary>Canvas en monde (1 px = <paramref name="metersPerPixel"/> m), texte rendu en haute densité.</summary>
        public static Canvas WorldCanvas(string name, Vector2 sizePx, float metersPerPixel, bool raycast = false)
        {
            var go = raycast
                ? new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster))
                : new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 1.6f;   // densité proche de l'écran : texte lisse (trop haut = crénelé de loin, la police n'a pas de mipmaps)
            scaler.referencePixelsPerUnit = 100f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = sizePx;
            rt.localScale = Vector3.one * metersPerPixel;
            return canvas;
        }

        public static Image Card(Transform parent, Color color)
        {
            var go = new GameObject("Carte", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = Round;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(Transform parent, string text, int size, Color color, TextAnchor align)
        {
            var go = new GameObject("Texte", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static GameObject Row(Transform parent, float height, float spacing)
        {
            var go = new GameObject("Ligne", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            Fixed(go, -1f, height);
            return go;
        }

        public static void Fixed(GameObject go, float width, float height)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (width >= 0f) { le.preferredWidth = width; le.minWidth = width; }
            if (height >= 0f) { le.preferredHeight = height; le.minHeight = height; }
        }

        public static void MinHeight(GameObject go, float height)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
        }

        public static void Flexible(GameObject go)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Bouton arrondi : s'éclaircit quand le rayon le vise, flash clair au clic.</summary>
        public static Button Button(Transform parent, string label, Color color, Action onClick)
        {
            var img = Card(parent, Color.white);
            img.raycastTarget = true;
            img.name = "Bouton " + label;
            Fixed(img.gameObject, -1f, 78f);
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.28f);
            colors.pressedColor = Color.Lerp(color, Color.white, 0.55f);
            colors.selectedColor = color;
            colors.disabledColor = new Color(color.r, color.g, color.b, 0.4f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(() => onClick?.Invoke());
            var t = Text(img.transform, label, 32, Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            return button;
        }

        /// <summary>Case à cocher arrondie, coche verte.</summary>
        public static Toggle Toggle(Transform parent, string label, bool on, Action<bool> onChange)
        {
            var row = Row(parent, 60f, 18f);
            var box = Card(row.transform, Color.white);
            box.raycastTarget = true;
            Fixed(box.gameObject, 52f, 52f);
            var check = Card(box.transform, UiTheme.Green);
            check.rectTransform.anchorMin = Vector2.zero;
            check.rectTransform.anchorMax = Vector2.one;
            check.rectTransform.offsetMin = new Vector2(9f, 9f);
            check.rectTransform.offsetMax = new Vector2(-9f, -9f);

            var toggle = row.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            var colors = toggle.colors;
            colors.normalColor = UiTheme.Card;
            colors.highlightedColor = UiTheme.CardHover;
            colors.pressedColor = Color.Lerp(UiTheme.CardHover, Color.white, 0.3f);
            colors.selectedColor = UiTheme.Card;
            toggle.colors = colors;
            var nav = toggle.navigation;
            nav.mode = Navigation.Mode.None;
            toggle.navigation = nav;
            toggle.isOn = on;
            toggle.onValueChanged.AddListener(v => onChange?.Invoke(v));

            var t = Text(row.transform, label, 30, UiTheme.Text, TextAnchor.MiddleLeft);
            Flexible(t.gameObject);
            return toggle;
        }
    }

    /// <summary>Garde un texte 3D face à la caméra.</summary>
    public sealed class XrBillboard : MonoBehaviour
    {
        private static Camera cam;

        private void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled)
            {
                var origin = UnityEngine.Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                cam = origin != null && origin.Camera != null ? origin.Camera : Camera.main;
                if (cam == null) return;
            }
            Vector3 d = transform.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
#endif
