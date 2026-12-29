using System.Collections.Generic;
using UnityEngine;

namespace SafeGestures.Animations
{
    /// <summary>Noms des paramètres des Animator Controllers générés (voir README_MIXAMO.md).</summary>
    public static class AnimParams
    {
        // Victime / mannequin
        public const string IsChoking = "isChoking";
        public const string IsCoughing = "isCoughing";
        public const string IsPanicking = "isPanicking";
        public const string IsHoldingThroat = "isHoldingThroat";
        public const string IsKneeling = "isKneeling";
        public const string IsUnconscious = "isUnconscious";
        public const string BackBlowActive = "backBlowActive";
        public const string HeimlichActive = "heimlichActive";
        public const string IsRecoveryPosition = "isRecoveryPosition";

        // Témoin / formateur
        public const string IsTalking = "isTalking";
        public const string IsLookingAround = "isLookingAround";
        public const string IsCallingEmergency = "isCallingEmergency";
        public const string Clap = "clap";

        // Apprenant (main FPS)
        public const string HandState = "handState";
        public const string BackBlowForce = "backBlowForce";
        public const string HeimlichForce = "heimlichForce";
        public const string HandPositionX = "handPositionX";
        public const string HandPositionY = "handPositionY";
    }

    /// <summary>
    /// Accès sûr aux paramètres d'un Animator : hachage mis en cache, paramètres absents ignorés (avertissement unique).
    /// </summary>
    public sealed class AnimatorParameterBridge
    {
        private readonly Animator animator;
        private readonly Dictionary<string, AnimatorControllerParameterType> types = new Dictionary<string, AnimatorControllerParameterType>();
        private readonly HashSet<string> warned = new HashSet<string>();

        public AnimatorParameterBridge(Animator animator)
        {
            this.animator = animator;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters) types[p.name] = p.type;
        }

        public void SetBool(string name, bool value)
        {
            if (Check(name, AnimatorControllerParameterType.Bool)) animator.SetBool(name, value);
        }

        public void SetTrigger(string name)
        {
            if (Check(name, AnimatorControllerParameterType.Trigger)) animator.SetTrigger(name);
        }

        public void SetFloat(string name, float value)
        {
            if (Check(name, AnimatorControllerParameterType.Float)) animator.SetFloat(name, value);
        }

        public void SetFloat(string name, float value, float dampTime, float deltaTime)
        {
            if (Check(name, AnimatorControllerParameterType.Float)) animator.SetFloat(name, value, dampTime, deltaTime);
        }

        public void SetInteger(string name, int value)
        {
            if (Check(name, AnimatorControllerParameterType.Int)) animator.SetInteger(name, value);
        }

        private bool Check(string name, AnimatorControllerParameterType expected)
        {
            if (animator == null) return false;
            if (types.TryGetValue(name, out var type) && type == expected) return true;
            if (warned.Add(name))
                Debug.LogWarning($"[AnimatorParameterBridge] Paramètre {expected} « {name} » absent de {animator.runtimeAnimatorController?.name ?? "(aucun controller)"} sur {animator.name}.", animator);
            return false;
        }
    }
}
