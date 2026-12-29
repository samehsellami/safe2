using System;
using System.Collections.Generic;
using SafeGestures.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace SafeGestures.XR
{
    /// <summary>Station de gel physique : aucun bouton, clic fictif, écran ou compteur de progression.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class XrHandDisinfection : MonoBehaviour
    {
        public const float RequiredRubbingSeconds = 20f;
        private const float PalmReach = 0.095f;
        private const float DoseReach = 0.19f;

        private Transform trackingSpace, originRoot, nozzle, pump, bottle, station;
        private XRGrabInteractable grab;
        private Rigidbody body;
        private XRBaseInteractor holder;
        private HandView left, right;
        private Material skin, gelMaterial;
        private Transform leftGel, rightGel;
        private readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        private XRHandSubsystem hands;
        private InputAction leftTrigger, rightTrigger, leftGrip, rightGrip;
        private Vector3 lastRelative;
        private bool lastContact, wetLeft, wetRight, completed, logged;
        private float rubbing, pumpUntil, doseTime = -100f, nextDrop, nextPulse;
        private HandView receiving;
        private readonly List<Drop> drops = new List<Drop>();
        private Material plastic, dark, green, white;

        public bool IsManipulating => holder != null || (!completed && (wetLeft || wetRight) && left != null && right != null && left.valid && right.valid && Vector3.Distance(left.palm, right.palm) < 0.14f);
        public bool IsBottle(XRGrabInteractable item) => item == grab;

        private sealed class Drop
        {
            public Transform visual;
            public Vector3 start, impact;
            public HandView target;
            public float birth;
        }

        private sealed class HandView
        {
            public bool left, valid, native;
            public Transform controller, pivot, model;
            public Vector3 palm, normal, forward;
            public float curl;
            public readonly List<Finger> fingers = new List<Finger>();
        }
        private sealed class Finger
        {
            public Transform bone;
            public Quaternion rest;
            public Vector3 axis;
            public float angle;
        }

        public void Build(XROrigin origin, XrRigConfig config, Vector3 stationPosition, Quaternion yaw)
        {
            originRoot = origin.transform;
            trackingSpace = origin.Camera != null ? origin.Camera.transform.parent : originRoot;
            skin = Lit(new Color(0.67f, 0.43f, 0.30f), 0.28f);
            gelMaterial = Lit(new Color(0.38f, 0.87f, 0.94f), 0.92f);
            plastic = Lit(new Color(0.77f, 0.92f, 0.95f), 0.57f);
            dark = Lit(new Color(0.045f, 0.23f, 0.25f), 0.37f);
            green = Lit(new Color(0.04f, 0.49f, 0.40f), 0.45f);
            white = Lit(new Color(0.97f, 0.98f, 0.95f), 0.35f);

            leftTrigger = Control("LeftHand", "trigger");
            rightTrigger = Control("RightHand", "trigger");
            leftGrip = Control("LeftHand", "grip");
            rightGrip = Control("RightHand", "grip");
            left = MakeHand(true, config.leftControllerHand);
            right = MakeHand(false, config.rightControllerHand);
            leftGel = Part("Gel_Paume_Gauche", null, PrimitiveType.Sphere, Vector3.zero, Vector3.one, gelMaterial);
            rightGel = Part("Gel_Paume_Droite", null, PrimitiveType.Sphere, Vector3.zero, Vector3.one, gelMaterial);
            leftGel.SetParent(transform, true);
            rightGel.SetParent(transform, true);
            leftGel.gameObject.SetActive(false);
            rightGel.gameObject.SetActive(false);

            BuildStation(stationPosition, yaw);
            Debug.Log("[SafeGestures XR] Station de désinfection créée : saisir le flacon, verser dans la paume libre, reposer puis frotter les mains.");
        }

        private static InputAction Control(string side, string control)
        {
            var a = new InputAction("Gel_" + side + "_" + control, InputActionType.Value, "<XRController>{" + side + "}/" + control);
            a.Enable();
            return a;
        }
        private static float Value(InputAction action) => action == null ? 0f : action.ReadValue<float>();

        private HandView MakeHand(bool isLeft, GameObject prefab)
        {
            string side = isLeft ? "Left" : "Right";
            var h = new HandView { left = isLeft };
            foreach (var t in originRoot.GetComponentsInChildren<Transform>(true))
                if (t.name == side + " Controller") { h.controller = t; break; }
            if (h.controller == null) return h;
            foreach (var t in h.controller.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf("Controller Visual", StringComparison.OrdinalIgnoreCase) >= 0)
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

            h.pivot = new GameObject("XR_Main_" + (isLeft ? "Gauche" : "Droite")).transform;
            h.pivot.SetParent(h.controller, false);
            // La paume est orientée vers le centre lorsque les deux manettes sont au repos.
            h.pivot.localRotation = Quaternion.LookRotation(Vector3.forward, isLeft ? Vector3.right : Vector3.left);
            h.pivot.localPosition = Vector3.forward * 0.025f;
            if (prefab != null)
            {
                h.model = Instantiate(prefab, h.pivot, false).transform;
                h.model.name = "Modele_Main_XR";
                foreach (var animator in h.model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var r in h.model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = skin;
                    r.sharedMaterials = mats;
                    r.enabled = true;
                    if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
                }
                Transform wrist = Bone(h.model, "Wrist"), palm = Bone(h.model, "Palm");
                Transform middle = Bone(h.model, "MiddleProximal"), index = Bone(h.model, "IndexProximal"),
                    little = Bone(h.model, "LittleProximal") ?? Bone(h.model, "PinkyProximal") ?? Bone(h.model, "RingProximal");
                if (wrist != null && palm != null && middle != null && index != null && little != null)
                {
                    Vector3 f = (middle.position - wrist.position).normalized;
                    Vector3 n = Vector3.Cross(f, index.position - little.position).normalized * (isLeft ? 1f : -1f);
                    if (f.sqrMagnitude > 0.5f && n.sqrMagnitude > 0.5f)
                    {
                        // Repère de la paume du FBX -> repère de la manette. Pas de rotation arbitraire du modèle.
                        Quaternion basisInModel = Quaternion.Inverse(h.model.rotation) * Quaternion.LookRotation(f, n);
                        h.model.localRotation = Quaternion.Inverse(basisInModel);
                        h.model.position += h.pivot.position - palm.position;
                        Vector3 axis = Vector3.Cross(h.pivot.forward, h.pivot.up).normalized;
                        foreach (var bone in h.model.GetComponentsInChildren<Transform>(true))
                        {
                            string name = bone.name;
                            if (!(name.Contains("Proximal") || name.Contains("Intermediate") || name.Contains("Distal"))) continue;
                            bool thumb = name.Contains("Thumb");
                            h.fingers.Add(new Finger { bone = bone, rest = bone.localRotation, axis = bone.InverseTransformDirection(axis), angle = thumb ? 30f : 66f });
                        }
                        return h;
                    }
                }
                // Le modèle livré est riggé ; ce filet de sécurité reste disponible si l'import change ses noms.
                Destroy(h.model.gameObject);
            }
            BuildFallback(h);
            return h;
        }

        private static Transform Bone(Transform root, string end)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(end, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        private void BuildFallback(HandView h)
        {
            h.model = new GameObject("Main_Articulee_Secours").transform;
            h.model.SetParent(h.pivot, false);
            Part("Paume", h.model, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.082f, 0.032f, 0.094f), skin);
            Part("Poignet", h.model, PrimitiveType.Sphere, new Vector3(0, 0, -0.059f), new Vector3(0.055f, 0.036f, 0.08f), skin);
            for (int i = 0; i < 4; i++)
            {
                float length = new[] { 0.076f, 0.086f, 0.080f, 0.061f }[i];
                var joint = new GameObject("Doigt_" + i).transform;
                joint.SetParent(h.model, false);
                joint.localPosition = new Vector3((i - 1.5f) * 0.019f * (h.left ? 1f : -1f), 0f, 0.043f);
                for (int j = 0; j < 3; j++)
                {
                    float l = length * (j == 0 ? 0.43f : j == 1 ? 0.33f : 0.24f);
                    Part("Phalange", joint, PrimitiveType.Sphere, new Vector3(0, 0, l * 0.5f), new Vector3(0.018f - j * 0.002f, 0.018f - j * 0.002f, l + 0.008f), skin);
                    h.fingers.Add(new Finger { bone = joint, rest = joint.localRotation, axis = Vector3.left, angle = 55f });
                    var next = new GameObject("Articulation").transform;
                    next.SetParent(joint, false);
                    next.localPosition = Vector3.forward * l;
                    joint = next;
                }
            }
            var thumb = new GameObject("Pouce").transform;
            thumb.SetParent(h.model, false);
            thumb.localPosition = new Vector3(h.left ? 0.035f : -0.035f, 0.004f, -0.012f);
            thumb.localRotation = Quaternion.Euler(0f, h.left ? 48f : -48f, 0f);
            Part("Pouce", thumb, PrimitiveType.Sphere, new Vector3(0, 0, 0.024f), new Vector3(0.024f, 0.025f, 0.067f), skin);
            h.fingers.Add(new Finger { bone = thumb, rest = thumb.localRotation, axis = Vector3.left, angle = 40f });
        }

        private void BuildStation(Vector3 position, Quaternion yaw)
        {
            station = new GameObject("XR_Station_Desinfection").transform;
            station.SetPositionAndRotation(position, yaw);
            station.SetParent(transform, true);

            // Un vrai petit meuble de soins, visible dès l'arrivée ; son dessus arrête le flacon relâché.
            Part("Pied", station, PrimitiveType.Cylinder, new Vector3(0, 0.45f, 0), new Vector3(0.07f, 0.45f, 0.07f), dark);
            Part("Base", station, PrimitiveType.Cylinder, new Vector3(0, 0.025f, 0), new Vector3(0.38f, 0.025f, 0.38f), dark);
            Part("Plateau", station, PrimitiveType.Cube, new Vector3(0, 0.91f, 0), new Vector3(0.44f, 0.045f, 0.42f), white, true);
            Part("Tapis_Antiderapant", station, PrimitiveType.Cube, new Vector3(0, 0.938f, 0), new Vector3(0.25f, 0.012f, 0.25f), green);

            bottle = new GameObject("XR_Gel").transform;
            bottle.SetParent(transform, false);
            bottle.SetPositionAndRotation(station.TransformPoint(new Vector3(0, 1.048f, 0)), yaw);
            Part("Flacon", bottle, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.082f, 0.10f, 0.082f), plastic);
            Part("Epaule", bottle, PrimitiveType.Sphere, new Vector3(0, 0.09f, 0), new Vector3(0.081f, 0.046f, 0.081f), plastic);
            Part("Etiquette", bottle, PrimitiveType.Cube, new Vector3(0, -0.003f, -0.041f), new Vector3(0.061f, 0.103f, 0.003f), white);
            Part("Bande_Verte", bottle, PrimitiveType.Cube, new Vector3(0, 0.027f, -0.043f), new Vector3(0.062f, 0.022f, 0.003f), green);
            var label = new GameObject("Etiquette_Imprimee").AddComponent<TextMesh>();
            label.transform.SetParent(bottle, false);
            label.transform.localPosition = new Vector3(0, -0.012f, -0.045f);
            label.text = "GEL\nMAINS";
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = 0.0022f;
            label.color = dark.color;
            Part("Col", bottle, PrimitiveType.Cylinder, new Vector3(0, 0.117f, 0), new Vector3(0.049f, 0.017f, 0.049f), dark);
            pump = new GameObject("Pompe_Mobile").transform;
            pump.SetParent(bottle, false);
            pump.localPosition = new Vector3(0, 0.145f, 0);
            Part("Tige", pump, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.020f, 0.027f, 0.020f), white);
            Part("Poussoir", pump, PrimitiveType.Cube, new Vector3(0, 0.026f, 0.017f), new Vector3(0.047f, 0.023f, 0.084f), green);
            Part("Bec", pump, PrimitiveType.Cube, new Vector3(0, 0.014f, 0.055f), new Vector3(0.024f, 0.027f, 0.025f), green);
            nozzle = new GameObject("Sortie_Gel").transform;
            nozzle.SetParent(pump, false);
            nozzle.localPosition = new Vector3(0, -0.001f, 0.061f);

            var collider = bottle.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 0.023f, 0);
            collider.size = new Vector3(0.087f, 0.246f, 0.090f);
            body = bottle.gameObject.AddComponent<Rigidbody>();
            body.mass = 0.22f;
            body.useGravity = true;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            grab = bottle.gameObject.AddComponent<XRGrabInteractable>();
            grab.colliders.Clear();
            grab.colliders.Add(collider);
            var attach = new GameObject("Attach_Point").transform;
            attach.SetParent(bottle, false);
            attach.localPosition = new Vector3(0, -0.015f, 0);
            grab.attachTransform = attach;
            grab.useDynamicAttach = false;
            grab.throwOnDetach = false;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.selectEntered.AddListener(OnGrab);
            grab.selectExited.AddListener(OnDrop);
            XrHighlight.Attach(grab, false);
        }

        private void OnGrab(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            holder = args.interactorObject as XRBaseInteractor;
        }
        private void OnDrop(SelectExitEventArgs args)
        {
            if (!ReferenceEquals(args.interactorObject, holder)) return;
            holder = null;
            if (!grab.isSelected) body.isKinematic = false;
        }

        private void LateUpdate()
        {
            if (left == null || right == null || bottle == null) return;
            if (hands == null || !hands.running)
            {
                SubsystemManager.GetSubsystems(subsystems);
                hands = subsystems.Find(s => s.running);
            }
            RefreshHand(left, hands != null ? hands.leftHand : default, Value(leftGrip));
            RefreshHand(right, hands != null ? hands.rightHand : default, Value(rightGrip));
            if (Time.deltaTime <= 0f) return;
            UpdateDose();
            UpdateDrops();
            UpdateRubbing();
            if (completed && !logged && ScenarioGuide.Instance != null) logged = ScenarioGuide.Instance.TryCompleteTask("gel");
            WetPatch(leftGel, left, wetLeft);
            WetPatch(rightGel, right, wetRight);
            if (!grab.isSelected && bottle.position.y < station.position.y - 0.5f)
            {
                // Ne jamais perdre définitivement le flacon sous le décor.
                body.isKinematic = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = station.TransformPoint(new Vector3(0, 1.048f, 0));
                body.rotation = station.rotation;
            }
        }

        private void RefreshHand(HandView h, XRHand hand, float grip)
        {
            h.valid = false;
            h.native = false;
            if (hands != null && hand.isTracked && hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm)
                && hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wrist)
                && hand.GetJoint(XRHandJointID.MiddleProximal).TryGetPose(out Pose middle))
            {
                h.native = true;
                h.valid = true;
                h.palm = trackingSpace.TransformPoint(palm.position);
                h.forward = trackingSpace.TransformDirection((middle.position - wrist.position).normalized);
                if (hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose index)
                    && hand.GetJoint(XRHandJointID.LittleProximal).TryGetPose(out Pose little))
                    h.normal = trackingSpace.TransformDirection(Vector3.Cross(middle.position - wrist.position, index.position - little.position).normalized * (h.left ? 1f : -1f));
                else h.normal = trackingSpace.TransformDirection(palm.rotation * Vector3.up);
            }
            if (h.pivot == null) return;
            h.pivot.gameObject.SetActive(!h.native);
            if (h.native || !h.controller.gameObject.activeInHierarchy) return;
            h.valid = true;
            bool holding = holder != null && IsLeft(holder.transform) == h.left;
            h.pivot.localPosition = Vector3.forward * 0.025f - (h.left ? Vector3.right : Vector3.left) * (holding ? 0.038f : 0f);
            h.palm = h.pivot.position;
            h.normal = h.pivot.up;
            h.forward = h.pivot.forward;
            float targetCurl = holding ? 0.80f : Mathf.Clamp01(grip) * 0.9f;
            h.curl = Mathf.MoveTowards(h.curl, targetCurl, Time.deltaTime * 8f);
            foreach (var f in h.fingers)
                if (f.bone) f.bone.localRotation = f.rest * Quaternion.AngleAxis(h.curl * f.angle, f.axis);
        }

        private bool IsLeft(Transform t)
        {
            for (var p = t; p != null && p != originRoot; p = p.parent)
            {
                if (p.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (p.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            }
            return left.valid && (!right.valid || Vector3.Distance(t.position, left.palm) < Vector3.Distance(t.position, right.palm));
        }

        private void UpdateDose()
        {
            float down = Time.time < pumpUntil ? Mathf.Sin(Mathf.Clamp01((pumpUntil - Time.time) / 0.3f) * Mathf.PI) : 0f;
            pump.localPosition = new Vector3(0, 0.145f - 0.013f * down, 0);
            if (completed || holder == null || Time.time < doseTime + 0.8f) return;
            bool inLeft = IsLeft(holder.transform);
            HandView holding = inLeft ? left : right;
            HandView target = inLeft ? right : left;
            if (!holding.valid || !target.valid || Vector3.Distance(holding.palm, bottle.position) > 0.30f) return;
            Vector3 delta = target.palm - nozzle.position;
            if (delta.magnitude > DoseReach || delta.magnitude < 0.018f || Vector3.Dot(delta, -nozzle.up) < 0.005f) return;
            if (Vector3.Dot(target.normal, -delta.normalized) < 0.15f) return;
            // Avec manettes : gâchette du flacon. Avec mains suivies : maintenir la saisie et présenter la paume sous le bec.
            if (!holding.native && Value(inLeft ? leftTrigger : rightTrigger) < 0.45f) return;
            if (target.left ? wetLeft : wetRight) return;
            receiving = target;
            doseTime = Time.time;
            nextDrop = Time.time;
            pumpUntil = Time.time + 0.3f;
            Pulse(0.25f);
        }

        private void UpdateDrops()
        {
            if (receiving != null)
            {
                if (Time.time - doseTime < 0.38f && Time.time >= nextDrop)
                {
                    nextDrop += 0.035f;
                    Transform visual = Part("Goutte_Gel", transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.008f, 0.016f, 0.008f), gelMaterial);
                    visual.position = nozzle.position;
                    drops.Add(new Drop { visual = visual, start = nozzle.position, target = receiving, impact = receiving.palm + receiving.normal * 0.018f, birth = Time.time });
                }
                if (Time.time - doseTime >= 0.4f) receiving = null;
            }
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                Drop d = drops[i];
                float t = Mathf.Clamp01((Time.time - d.birth) / 0.23f);
                d.visual.position = Vector3.Lerp(d.start, d.impact, t) + Vector3.up * (0.012f * Mathf.Sin(t * Mathf.PI));
                if (t < 1f) continue;
                if (d.target.valid && Vector3.Distance(d.target.palm, d.impact) < 0.065f)
                {
                    if (d.target.left) wetLeft = true; else wetRight = true;
                }
                Destroy(d.visual.gameObject);
                drops.RemoveAt(i);
            }
        }

        private void UpdateRubbing()
        {
            if (completed || holder != null || !(wetLeft || wetRight) || !left.valid || !right.valid)
            {
                lastContact = false;
                return;
            }
            Vector3 relative = left.palm - right.palm;
            bool touching = relative.magnitude < PalmReach && relative.magnitude > 0.012f;
            // Les deux mains doivent se déplacer l'une par rapport à l'autre, en restant proches.
            float speed = lastContact && touching ? (relative - lastRelative).magnitude / Mathf.Max(Time.deltaTime, 0.001f) : 0f;
            lastRelative = relative;
            lastContact = touching;
            if (!touching || speed < 0.045f || speed > 1.6f) return;
            wetLeft = wetRight = true;
            rubbing = Mathf.Min(RequiredRubbingSeconds, rubbing + Time.deltaTime);
            if (Time.time >= nextPulse) { nextPulse = Time.time + 0.6f; Pulse(0.12f); }
            if (rubbing >= RequiredRubbingSeconds)
            {
                completed = true;
                wetLeft = wetRight = false;
                Pulse(0.65f);
                Debug.Log("[SafeGestures XR] Désinfection validée après friction réelle des mains.");
            }
        }

        private void WetPatch(Transform patch, HandView h, bool wet)
        {
            bool visible = wet && h.valid && !completed;
            patch.gameObject.SetActive(visible);
            if (!visible) return;
            patch.SetPositionAndRotation(h.palm + h.normal * 0.019f, Quaternion.LookRotation(h.forward, h.normal));
            float amount = 1f - 0.8f * Mathf.Clamp01(rubbing / RequiredRubbingSeconds);
            patch.localScale = new Vector3(0.038f * amount, 0.004f, 0.047f * amount);
        }

        private static void Pulse(float amp)
        {
            foreach (var h in FindObjectsByType<HapticImpulsePlayer>()) h.SendHapticImpulse(amp, 0.12f);
        }
        private static Material Lit(Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }
        private static Transform Part(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, bool solid = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (!solid && col != null) { col.enabled = false; Destroy(col); }
            return go.transform;
        }
        private void OnDestroy()
        {
            leftTrigger?.Dispose(); rightTrigger?.Dispose(); leftGrip?.Dispose(); rightGrip?.Dispose();
            if (grab != null) { grab.selectEntered.RemoveListener(OnGrab); grab.selectExited.RemoveListener(OnDrop); }
            foreach (var mat in new[] { skin, gelMaterial, plastic, dark, green, white })
                if (mat != null) Destroy(mat);
        }
    }
}
