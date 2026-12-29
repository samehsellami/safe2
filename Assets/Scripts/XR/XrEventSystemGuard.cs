#if SG_XRI
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace SafeGestures.XR
{
    /// <summary>
    /// Le rig XR apporte son propre EventSystem (XRUIInputModule) alors que la scène en a déjà un : Unity se plaint
    /// alors « There are 2 event systems in the scene » à chaque image. On garde celui du rig XR et on désactive les autres.
    /// </summary>
    public static class XrEventSystemGuard
    {
        // XRUIInputModule recherche un EventSystem dès son activation.
        // Désactiver les modules concurrents avant de créer le rig.
        public static GameObject CreateOrigin(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            foreach (var es in Object.FindObjectsByType<EventSystem>())
                foreach (var module in es.GetComponents<BaseInputModule>())
                    if (!(module is XRUIInputModule)) module.enabled = false;
            var rig = Object.Instantiate(prefab, position, rotation);
            KeepSingle(rig);
            return rig;
        }

        public static void KeepSingle(GameObject xrRoot)
        {
            var all = Object.FindObjectsByType<EventSystem>();
            if (all.Length == 0) return;

            EventSystem keep = null;
            foreach (var es in all)
                if (xrRoot != null && es.transform.IsChildOf(xrRoot.transform)) { keep = es; break; }
            if (keep == null)
                foreach (var es in all)
                    if (es.GetComponent<XRUIInputModule>() != null) { keep = es; break; }
            if (keep == null) keep = all[0];

            foreach (var es in all)
                if (es != keep) es.gameObject.SetActive(false);
            var xr = keep.GetComponent<XRUIInputModule>();
            if (!xr) xr = keep.gameObject.AddComponent<XRUIInputModule>();
            foreach (var module in keep.GetComponents<BaseInputModule>())
                if (module != xr) module.enabled = false;
            xr.enabled = true;
            EventSystem.current = keep;
        }
    }
}
#endif
