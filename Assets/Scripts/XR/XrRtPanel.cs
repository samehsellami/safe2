#if SG_XRI
using System;
using UnityEngine;
using UnityEngine.UIElements;
using SafeGestures.UI;

namespace SafeGestures.XR
{
    /// <summary>
    /// Panneau d'interface XR rendu par UI Toolkit dans une texture, affichée sur un quad dans la scène.
    /// Avantages par rapport au texte uGUI / TextMesh : même police et même charte que les écrans du guide, texte SDF
    /// net, et texture avec mipmaps + filtrage anisotrope (pas de crénelage de loin ni en biais).
    /// Clic et survol : rayon de manette (ou souris au simulateur) → coordonnées de texture → élément UI Toolkit.
    /// </summary>
    public sealed class XrRtPanel
    {
        public UIDocument Doc { get; private set; }
        public VisualElement Root { get; private set; }
        public Transform Quad { get; private set; }
        public Collider Collider { get; private set; }
        public RenderTexture Texture { get; private set; }

        private VisualElement hovered;

        /// <param name="pixels">Résolution de la texture.</param>
        /// <param name="uiScale">Pixels de texture par pixel d'interface (2 = deux fois plus net).</param>
        /// <param name="meters">Taille du quad en mètres.</param>
        /// <param name="transparent">Fond transparent (seules les cartes sont visibles).</param>
        public static XrRtPanel Create(string name, Vector2Int pixels, float uiScale, Vector2 meters, bool transparent, bool clickable)
        {
            var p = new XrRtPanel();
            var desc = new RenderTextureDescriptor(pixels.x, pixels.y, RenderTextureFormat.ARGB32, 24)
            {
                useMipMap = true,
                autoGenerateMips = true,
                msaaSamples = 1,
            };
            p.Texture = new RenderTexture(desc) { name = "RT_" + name, filterMode = FilterMode.Trilinear, anisoLevel = 16, wrapMode = TextureWrapMode.Clamp, mipMapBias = -0.6f };
            p.Texture.Create();

            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = "PS_" + name;
            ps.targetTexture = p.Texture;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            ps.scale = uiScale;
            ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>("SafeGesturesUI/RuntimeTheme");
            ps.clearColor = true;
            ps.colorClearValue = transparent ? new Color(0f, 0f, 0f, 0f) : UiTheme.Night;
            ps.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN)); // clics relayés par le rayon

            var go = new GameObject(name + "_UI");
            go.SetActive(false);
            p.Doc = go.AddComponent<UIDocument>();
            p.Doc.panelSettings = ps;
            go.SetActive(true);
            p.Root = p.Doc.rootVisualElement;
            p.Root.style.flexGrow = 1f;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.localScale = new Vector3(meters.x, meters.y, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = MakeMaterial(p.Texture, transparent);
            p.Quad = quad.transform;
            p.Collider = quad.GetComponent<Collider>();
            if (!clickable && p.Collider) { UnityEngine.Object.Destroy(p.Collider); p.Collider = null; }
            return p;
        }

        private static UnityEngine.Material MakeMaterial(UnityEngine.Texture tex, bool transparent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            UnityEngine.Material m;
            if (shader != null)
            {
                m = new UnityEngine.Material(shader);
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                if (transparent)
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);         // texture UI Toolkit : alpha prémultiplié
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
            }
            else
            {
                m = new UnityEngine.Material(Shader.Find(transparent ? "Unlit/Transparent" : "Unlit/Texture"));
            }
            m.mainTexture = tex;
            return m;
        }

        /// <summary>Affiche le panneau par-dessus la scène (pas masqué par un personnage ou un mur).</summary>
        public static void DrawOnTop(XrRtPanel p)
        {
            var r = p.Quad ? p.Quad.GetComponent<Renderer>() : null;
            if (r == null) return;
            var m = r.sharedMaterial;
            if (m.HasProperty("_ZTest")) m.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            m.renderQueue = 4000;
        }

        public bool Raycast(Ray ray, out RaycastHit hit, float max = 10f)
        {
            hit = default;
            return Collider != null && Collider.enabled && Quad.gameObject.activeInHierarchy && Collider.Raycast(ray, out hit, max);
        }

        private Vector2 ToPanel(Vector2 uv)
        {
            var size = Root?.panel != null ? Root.panel.visualTree.layout.size : Vector2.zero;
            return new Vector2(uv.x * size.x, (1f - uv.y) * size.y);
        }

        private VisualElement Interactive(Vector2 uv)
        {
            if (Root?.panel == null) return null;
            for (var e = Root.panel.Pick(ToPanel(uv)); e != null; e = e.parent)
            {
                if (!e.enabledInHierarchy) return null;
                if (e is Button || e is Toggle) return e;
            }
            return null;
        }

        /// <summary>Survol : éclaircit le bouton visé.</summary>
        public void Hover(Vector2? uv)
        {
            var e = uv.HasValue ? Interactive(uv.Value) : null;
            if (e == hovered) return;
            if (hovered != null) hovered.RemoveFromClassList("xr-hover");
            if (hovered is Button hb && hb.userData is Color baseColor) hb.style.backgroundColor = baseColor;
            hovered = e;
            if (hovered != null) hovered.AddToClassList("xr-hover");
            if (hovered is Button b && b.userData is Color c) b.style.backgroundColor = Color.Lerp(c, Color.white, 0.25f);
        }

        /// <summary>Clic à la position visée. Vrai si un bouton ou une case a été activé.</summary>
        public bool Click(Vector2 uv)
        {
            switch (Interactive(uv))
            {
                case Button button:
                    using (var evt = NavigationSubmitEvent.GetPooled())
                    {
                        evt.target = button;
                        button.SendEvent(evt);
                    }
                    Flash(button);
                    return true;
                case Toggle toggle:
                    toggle.value = !toggle.value;
                    return true;
            }
            return false;
        }

        private static void Flash(Button b)
        {
            if (!(b.userData is Color c)) return;
            b.style.backgroundColor = Color.Lerp(c, Color.white, 0.55f);
            b.schedule.Execute(() => b.style.backgroundColor = c).StartingIn(160);
        }

        public void Release()
        {
            if (Texture) Texture.Release();
            if (Doc) UnityEngine.Object.Destroy(Doc.gameObject);
            if (Quad) UnityEngine.Object.Destroy(Quad.gameObject);
        }

        // ------------------------------------------------------------ éléments (charte des écrans du guide)

        public static VisualElement Card(Color background, float radius = 22f, float padding = 24f)
        {
            var e = new VisualElement();
            e.style.backgroundColor = background;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
            e.style.paddingLeft = e.style.paddingRight = padding;
            e.style.paddingTop = e.style.paddingBottom = padding * 0.8f;
            return e;
        }

        public static Label Text(string text, float size, Color color, bool bold = false)
        {
            var l = new Label(text);
            l.enableRichText = true;
            l.style.fontSize = size;
            l.style.color = color;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            return l;
        }

        public static Button MakeButton(string text, Color color, Action onClick, float height = 78f)
        {
            var b = new Button(() => onClick?.Invoke()) { text = text, userData = color };
            b.style.height = height;
            b.style.marginLeft = b.style.marginRight = 0;
            b.style.marginTop = 0;
            b.style.marginBottom = 14;
            b.style.backgroundColor = color;
            b.style.color = Color.white;
            b.style.fontSize = 32;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 16;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            return b;
        }
    }
}
#endif
