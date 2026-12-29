using UnityEngine;

namespace SafeGestures.UI
{
    /// <summary>Préférences de l'apprenant (enregistrées) : mode guidé, voix du guide, taille du texte.</summary>
    public static class GuidePrefs
    {
        public static readonly float[] TextScales = { 0.8f, 1f, 1.25f, 1.5f, 1.75f };

        /// <summary>Mode guidé : consignes sous le viseur et flèche jaune. Désactivé = mise en situation sans aide.</summary>
        public static bool Guided { get => PlayerPrefs.GetInt("sg_guided", 1) == 1; set => PlayerPrefs.SetInt("sg_guided", value ? 1 : 0); }
        public static bool Voice { get => PlayerPrefs.GetInt("sg_voice", 1) == 1; set => PlayerPrefs.SetInt("sg_voice", value ? 1 : 0); }
        public static int TextScaleIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("sg_textscale", 1), 0, TextScales.Length - 1);
            set => PlayerPrefs.SetInt("sg_textscale", Mathf.Clamp(value, 0, TextScales.Length - 1));
        }
        public static float TextScale => TextScales[TextScaleIndex];

        /// <summary>
        /// Gestes simplifiés : 1 claque puis 1 compression suffisent (par défaut). Désactivé : séries PSC1 de 5 + 5.
        /// </summary>
        /// <summary>Mode XR (casque ou simulateur) : nécessite XR Interaction Toolkit et SafeGestures > 6. Configurer le mode XR.</summary>
        public static bool XrMode { get => PlayerPrefs.GetInt("sg_xr", 0) == 1; set => PlayerPrefs.SetInt("sg_xr", value ? 1 : 0); }

        /// <summary>Vrai pendant une mise en situation XR : les raccourcis clavier du guide sont coupés (le clavier sert au simulateur).</summary>
        public static bool XrActive { get; set; }

        public static bool SimpleGestures { get => PlayerPrefs.GetInt("sg_simple", 1) == 1; set => PlayerPrefs.SetInt("sg_simple", value ? 1 : 0); }
    }

    /// <summary>Formulations accordées au nombre de gestes (affichage et voix restent cohérents).</summary>
    public static class GestureText
    {
        public static string Blows(int n) => n <= 1 ? "une claque" : $"{n} claques";
        public static string Thrusts(int n) => n <= 1 ? "une compression" : $"{n} compressions";
        public static string UpToBlows(int n) => n <= 1 ? "une claque" : $"jusqu'à {n} claques";
        public static string UpToThrusts(int n) => n <= 1 ? "une compression" : $"jusqu'à {n} compressions";
    }

    /// <summary>
    /// Charte graphique commune des écrans dessinés en IMGUI (bienvenue, guide, consignes) :
    /// police Segoe UI de Windows (repli Arial), palette « premiers secours » (bleu nuit, rouge croix, vert validation,
    /// jaune consigne), cartes à coins arrondis générées par code.
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Night = new Color32(9, 22, 40, 255);
        public static readonly Color NightLight = new Color32(20, 52, 88, 255);
        public static readonly Color Card = new Color32(16, 36, 62, 235);
        public static readonly Color CardHover = new Color32(26, 56, 94, 245);
        public static readonly Color Red = new Color32(230, 57, 70, 255);
        public static readonly Color Green = new Color32(42, 157, 143, 255);
        public static readonly Color GreenHover = new Color32(52, 184, 168, 255);
        public static readonly Color Yellow = new Color32(244, 197, 66, 255);
        public static readonly Color Text = new Color32(241, 245, 249, 255);
        public static readonly Color Muted = new Color32(168, 184, 204, 255);

        private static Font regular, bold;
        private static int scaleFor = -1;
        private static Texture2D gradient;

        public static GUIStyle Hero, H1, H2, Body, Small, Button, ButtonSecondary, CardStyle, Prompt, Pill, PillActive, PillDone, Field, Chip;

        /// <summary>Taille de base proportionnelle à la hauteur d'écran (lisible en 720p comme en 4K).</summary>
        public static int Base => Mathf.RoundToInt(Mathf.Clamp(Screen.height / 46f, 13f, 32f) * GuidePrefs.TextScale);

        public static void Ensure()
        {
            if (scaleFor == Base && Hero != null) return;
            scaleFor = Base;
            if (regular == null) regular = OsFont("Segoe UI", "Arial");
            if (bold == null) bold = regular; // le gras est obtenu par FontStyle.Bold (pas de chargement d'une face séparée)
            int b = Base;

            Hero = Label(bold, b * 3, Text, TextAnchor.MiddleCenter, true);
            H1 = Label(bold, Mathf.RoundToInt(b * 1.6f), Text, TextAnchor.UpperLeft, true);
            H2 = Label(bold, Mathf.RoundToInt(b * 1.05f), Yellow, TextAnchor.UpperLeft, true);
            Body = Label(regular, b, Text, TextAnchor.UpperLeft);
            Small = Label(regular, Mathf.RoundToInt(b * 0.82f), Muted, TextAnchor.UpperLeft);

            Button = Box(Green, GreenHover, bold, Mathf.RoundToInt(b * 1.1f), Color.white, 14, new RectOffset(26, 26, 14, 14), true);
            Button.alignment = TextAnchor.MiddleCenter;
            ButtonSecondary = Box(Card, CardHover, bold, b, Text, 14, new RectOffset(22, 22, 12, 12), true);
            ButtonSecondary.alignment = TextAnchor.MiddleCenter;
            CardStyle = Box(Card, Card, regular, b, Text, 18, new RectOffset(26, 26, 22, 22));
            Prompt = Box(new Color(0.03f, 0.07f, 0.13f, 0.72f), new Color(0.03f, 0.07f, 0.13f, 0.72f), regular, Mathf.RoundToInt(b * 1.05f), Text, 22, new RectOffset(28, 28, 12, 12));
            Prompt.alignment = TextAnchor.MiddleCenter;
            Prompt.wordWrap = true;
            Pill = Box(new Color(0.06f, 0.12f, 0.2f, 0.85f), new Color(0.06f, 0.12f, 0.2f, 0.85f), regular, Mathf.RoundToInt(b * 0.78f), Muted, 14, new RectOffset(10, 10, 6, 6));
            Pill.alignment = TextAnchor.MiddleCenter;
            PillActive = new GUIStyle(Pill) { font = bold };
            PillActive.normal.background = Rounded(Yellow, 14);
            PillActive.normal.textColor = Night;
            PillDone = new GUIStyle(Pill);
            PillDone.normal.background = Rounded(Green, 14);
            PillDone.normal.textColor = Color.white;
            Chip = Box(Red, Red, bold, Mathf.RoundToInt(b * 0.8f), Color.white, 10, new RectOffset(10, 10, 4, 4), true);
            Chip.alignment = TextAnchor.MiddleCenter;
            Field = new GUIStyle(GUI.skin.textField) { font = regular, fontSize = b, padding = new RectOffset(12, 12, 10, 10) };
            Field.normal.background = Field.focused.background = Field.hover.background = Rounded(new Color32(8, 18, 32, 255), 10);
            Field.border = new RectOffset(10, 10, 10, 10);
            Field.normal.textColor = Field.focused.textColor = Field.hover.textColor = Text;
        }

        /// <summary>Première police installée de la liste (évite l'avertissement « Unable to load font face »).</summary>
        private static Font OsFont(params string[] names)
        {
            var installed = new System.Collections.Generic.HashSet<string>(Font.GetOSInstalledFontNames());
            foreach (var n in names)
                if (installed.Contains(n)) return Font.CreateDynamicFontFromOSFont(n, 32);
            return null; // police par défaut d'IMGUI
        }

        /// <summary>Fond plein écran en dégradé vertical bleu nuit.</summary>
        public static void Background(float alpha = 1f)
        {
            if (gradient == null)
            {
                gradient = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) gradient.SetPixel(0, y, Color.Lerp(Night, NightLight, y / 63f));
                gradient.Apply();
            }
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), gradient, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>Croix rouge stylisée (logo).</summary>
        private static Texture2D crossTex;

        public static void Cross(Rect r)
        {
            var tex = crossTex != null ? crossTex : (crossTex = Rounded(Red, 6));
            float t = r.width / 3f;
            GUI.DrawTexture(new Rect(r.x + t, r.y, t, r.height), tex);
            GUI.DrawTexture(new Rect(r.x, r.y + t, r.width, t), tex);
        }

        private static GUIStyle Label(Font font, int size, Color color, TextAnchor anchor, bool isBold = false)
        {
            var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, wordWrap = true, alignment = anchor, richText = true,
                fontStyle = FontStyle.Normal }; // écriture fine : la hiérarchie vient de la taille et de la couleur
            s.normal.textColor = color;
            return s;
        }

        private static GUIStyle Box(Color normal, Color hover, Font font, int size, Color text, int radius, RectOffset padding, bool isBold = false)
        {
            var s = new GUIStyle(GUI.skin.box) { font = font, fontSize = size, padding = padding, border = new RectOffset(radius, radius, radius, radius), wordWrap = true, richText = true,
                fontStyle = FontStyle.Normal }; // écriture fine : la hiérarchie vient de la taille et de la couleur
            s.normal.background = Rounded(normal, radius);
            s.hover.background = Rounded(hover, radius);
            s.active.background = Rounded(hover, radius);
            s.normal.textColor = s.hover.textColor = s.active.textColor = text;
            s.alignment = TextAnchor.UpperLeft;
            return s;
        }

        /// <summary>Texture 9-slice à coins arrondis (anticrénelés).</summary>
        public static Texture2D Rounded(Color color, int radius)
        {
            int size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
            }
            tex.Apply();
            return tex;
        }
    }
}
