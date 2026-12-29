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
        public static void KeepSingle(GameObject xrRoot)
        {
            var all = Object.FindObjectsByType<EventSystem>();
            if (all.Length <= 1) return;

            EventSystem keep = null;
            foreach (var es in all)
                if (xrRoot != null && es.transform.IsChildOf(xrRoot.transform)) { keep = es; break; }
            if (keep == null)
                foreach (var es in all)
                    if (es.GetComponent<XRUIInputModule>() != null) { keep = es; break; }
            if (keep == null) keep = all[0];

            foreach (var es in all)
                if (es != keep) es.gameObject.SetActive(false);
            if (keep.GetComponent<XRUIInputModule>() == null && keep.GetComponent<BaseInputModule>() == null)
                keep.gameObject.AddComponent<XRUIInputModule>();
            EventSystem.current = keep;
        }
    }
}
#endif
