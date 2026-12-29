using System;
using SafeGestures.Core;
using SafeGestures.Input;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.FirstPerson
{
    /// <summary>
    /// Déplacement première personne (CharacterController) : ZQSD / stick gauche, regard souris / stick droit,
    /// verrouillage derrière la victime (clic droit maintenu) avec placement automatique sur l'ancre arrière.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour, ILearnerPose
    {
        [SerializeField] private Transform head;
        [SerializeField] private float walkSpeed = 1.6f;
        [Tooltip("Degrés par pixel de souris.")]
        [SerializeField] private float mouseSensitivity = 0.08f;
        [Tooltip("Degrés par seconde au stick droit à fond.")]
        [SerializeField] private float stickSensitivity = 140f;
        [SerializeField] private float minPitch = -70f;
        [SerializeField] private float maxPitch = 75f;
        [SerializeField] private float gravity = -9.81f;
        [Tooltip("Durée du placement automatique derrière la victime.")]
        [SerializeField] private float lockBlendTime = 0.3f;

        private CharacterController body;
        private SafeGesturesInputActions controls;
        private float yaw;
        private float pitch;
        private float verticalSpeed;
        private bool moveEnabled = true;
        private bool lookEnabled = true;
        private bool cursorFree;

        private Transform lockAnchor;
        private Transform lockFaceTarget;
        private float lockStartTime;
        private Vector3 lockStartPosition;

        /// <summary>Mode XR : la position et l'orientation suivent le casque (le corps FPS ne lit plus clavier/souris).</summary>
        public Transform ExternalHead { get; private set; }
        private Transform externalFloor;
        /// <summary>Mode XR : téléportation déléguée au rig XR.</summary>
        public Action<Vector3, Vector3> ExternalTeleport { get; set; }

        public void SetExternalRig(Transform head, Transform floor)
        {
            ExternalHead = head;
            externalFloor = floor;
            if (body) body.enabled = head == null;
            cursorFree = head != null;
            ApplyCursor();
        }

        public bool IsLocked => lockAnchor != null;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
        }

        private void Start()
        {
            controls = GameManager.EnsureExists().Controls;
            ApplyCursor();
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (ExternalHead != null)
            {
                Vector3 p = ExternalHead.position;
                transform.position = new Vector3(p.x, externalFloor ? externalFloor.position.y : transform.position.y, p.z);
                Vector3 f = Vector3.ProjectOnPlane(ExternalHead.forward, Vector3.up);
                if (f.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(f);
                return;
            }
            if (controls == null) return;
            if (lookEnabled) Look();
            if (IsLocked) FollowLock();
            else if (moveEnabled) Move();
        }

        public void SetInputEnabled(bool move, bool look)
        {
            moveEnabled = move;
            lookEnabled = look;
        }

        public void SetCursorFree(bool free)
        {
            if (ExternalHead != null) free = true;
            if (cursorFree == free) return;
            cursorFree = free;
            ApplyCursor();
        }

        public bool TryLock(Transform anchor, Transform faceTarget)
        {
            if (anchor == null) return false;
            lockAnchor = anchor;
            lockFaceTarget = faceTarget;
            lockStartTime = Time.time;
            lockStartPosition = transform.position;
            return true;
        }

        public void Unlock()
        {
            lockAnchor = null;
            lockFaceTarget = null;
        }

        public void Teleport(Vector3 position, Vector3 lookAt)
        {
            if (ExternalTeleport != null)
            {
                ExternalTeleport(position, lookAt);
                return;
            }
            body.enabled = false;
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            body.enabled = true;
            Vector3 dir = lookAt - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void Look()
        {
            Vector2 mouse = controls.ReadMouseLook() * mouseSensitivity;
            Vector2 stick = controls.ReadStickLook() * (stickSensitivity * Time.deltaTime);
            Vector2 delta = mouse + stick;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (head) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void Move()
        {
            Vector2 input = controls.ReadMove();
            Vector3 motion = (transform.right * input.x + transform.forward * input.y) * walkSpeed;
            verticalSpeed = body.isGrounded ? -1f : verticalSpeed + gravity * Time.deltaTime;
            motion.y = verticalSpeed;
            body.Move(motion * Time.deltaTime);
        }

        private void FollowLock()
        {
            float t = lockBlendTime <= 0f ? 1f : Mathf.Clamp01((Time.time - lockStartTime) / lockBlendTime);
            Vector3 target = new Vector3(lockAnchor.position.x, transform.position.y, lockAnchor.position.z);
            Vector3 next = Vector3.Lerp(new Vector3(lockStartPosition.x, transform.position.y, lockStartPosition.z), target, t);
            body.Move(next - transform.position);

            if (lockFaceTarget != null && t < 1f)
            {
                Vector3 dir = lockFaceTarget.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f) yaw = Mathf.LerpAngle(yaw, Quaternion.LookRotation(dir).eulerAngles.y, t);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        private void ApplyCursor()
        {
            Cursor.lockState = cursorFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = cursorFree;
        }
    }
}
