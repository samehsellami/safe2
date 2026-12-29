using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Applique la taille de texte choisie (GuidePrefs) à tous les écrans UI Toolkit : on réduit la résolution de
    /// référence des panneaux écran (ScaleWithScreenSize), ce qui agrandit textes et boutons de façon homogène.
    /// Les valeurs d'origine des PanelSettings sont restaurées en quittant (l'asset n'est pas modifié durablement).
    /// L'IMGUI (guide, consignes) suit la même préférence via UiTheme.Base.
    /// </summary>
    public static class TextScaler
    {
        private static readonly Dictionary<PanelSettings, Vector2Int> originals = new Dictionary<PanelSettings, Vector2Int>();
        private static bool hooked;

        public static void ApplyAll()
        {
            if (!hooked)
            {
                hooked = true;
                Application.quitting += Restore;
            }
            float scale = GuidePrefs.TextScale;
            foreach (var doc in Object.FindObjectsByType<UIDocument>())
            {
                var panel = doc.panelSettings;
                if (panel == null || panel.targetTexture != null || panel.scaleMode != PanelScaleMode.ScaleWithScreenSize) continue;
                if (!originals.TryGetValue(panel, out var reference))
                {
                    reference = panel.referenceResolution;
                    originals[panel] = reference;
                }
                panel.referenceResolution = new Vector2Int(Mathf.RoundToInt(reference.x / scale), Mathf.RoundToInt(reference.y / scale));
            }
        }

        private static void Restore()
        {
            foreach (var pair in originals)
                if (pair.Key != null) pair.Key.referenceResolution = pair.Value;
            originals.Clear();
        }
    }
}
