using System;
using System.Collections.Generic;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>Cible des gestes de désobstruction : victime Mixamo ou mannequin d'étouffement.</summary>
    public interface IChokeTarget
    {
        Transform Root { get; }
        /// <summary>Position idéale de l'apprenant derrière la cible (verrouillage clic droit).</summary>
        Transform LockAnchor { get; }
        bool IsChoking { get; }
        bool IsUnconscious { get; }
        bool IsInRecoveryPosition { get; }
        /// <summary>Obstruction partielle : la victime tousse fort, peut parler, porte la main à la gorge.</summary>
        void BeginPartial();
        /// <summary>Obstruction totale.</summary>
        /// <param name="immediate">Vrai pour passer directement à l'état « s'étouffe » (rejeu) sans la séquence Timeline.</param>
        void BeginChoking(bool immediate);
        void ReactToBackBlow(float force01);
        void ReactToThrust(float force01);
        /// <summary>L'objet est expulsé.</summary>
        void Relieve();
        void SetRecovery(ReliefOutcome outcome);
        void SetRecoveryPosition();
        void SetBreathingVisible(bool visible);
    }

    /// <summary>Horloge du scénario (secondes depuis le début, temps suspendu pendant la pause).</summary>
    public interface IScenarioClock
    {
        float Now { get; }
    }

    /// <summary>Position et verrouillage de l'apprenant.</summary>
    public interface ILearnerPose
    {
        Vector3 Position { get; }
        Vector3 Forward { get; }
        bool IsLocked { get; }
        bool TryLock(Transform anchor, Transform faceTarget);
        void Unlock();
        void Teleport(Vector3 position, Vector3 lookAt);
    }

    /// <summary>Intentions de l'apprenant, issues du clavier/souris, de la manette ou de la voix.</summary>
    public interface IGestureSource
    {
        /// <summary>Appui (clic gauche / A / RT) relâché sur une zone, avec sa durée et sa précision.</summary>
        event Action<GestureSample> PressReleased;
        /// <summary>Clic droit / LT : vrai à l'appui, faux au relâchement.</summary>
        event Action<bool> LockChanged;
        /// <summary>Raccourci d'alerte (touche A AZERTY / bouton Y).</summary>
        event Action AlertRequested;
        /// <summary>Touche E / bouton X relâchée, avec la durée de maintien.</summary>
        event Action<float> CheckReleased;
        /// <summary>Pointage (clic molette / RB) vers une zone.</summary>
        event Action<ZoneType> PointedAt;
        /// <summary>Commande vocale reconnue (identifiant du dictionnaire) ; vrai si saisie via le menu de repli.</summary>
        event Action<string, bool> VoiceCommand;

        ZoneType AimedZone { get; }
        bool IsCheckHeld { get; }
        float CheckHoldDuration { get; }
    }

    public enum FeedbackLevel { Info, Success, Warning, Error }

    /// <summary>Affichage HUD, consignes 3D, voix off et sous-titres.</summary>
    public interface IFeedbackSink
    {
        void ShowMessage(FeedbackLevel level, string text, string voiceId = null);
        /// <summary>Consigne de phase (HUD + panneau 3D), lue par la voix off si <paramref name="voiceId"/> est fourni.</summary>
        void ShowInstruction(string title, string body, string voiceId = null);
        void SetPhase(int phaseNumber, string label);
        void SetCounters(int blows, int maxBlows, int thrusts, int maxThrusts);
        void SetQuality(float quality01);
        void SetProgress(string label, float value01);
        void HideProgress();
        void ShowChoices(string prompt, IReadOnlyList<string> options, Action<int> onChosen);
        bool ChoicesOpen { get; }
    }

    public enum HandPose
    {
        Idle = 0,
        Reach = 1,
        BehindVictim = 2,
        BackBlow = 3,
        HeimlichPosition = 4,
        HeimlichThrust = 5,
        CheckingBreathing = 6,
        CallingHelp = 7,
        Pointing = 8
    }

    /// <summary>Main de l'apprenant en vue FPS.</summary>
    public interface IHandPresenter
    {
        void PlayOverride(HandPose pose, float duration);
        void SetHeldPose(HandPose pose, bool active);
        void Tremble(float intensity, float duration);
        void Impulse(Vector3 velocity);
    }

    public enum HapticCue { BackBlow, Heimlich, Success, Error }

    public interface IHapticSink
    {
        void Play(HapticCue cue, float intensity01);
    }

    /// <summary>Appel des secours (dialogue téléphone, régulateur).</summary>
    public interface IRescueCall
    {
        /// <summary>Numéro composé et vrai si l'appel a été déclenché à la voix.</summary>
        event Action<string, bool> NumberDialed;
        /// <summary>Identifiant d'élément du message, exactitude, vrai si dicté à la voix.</summary>
        event Action<string, bool, bool> MessageItemGiven;
        event Action AlertCompleted;
        /// <summary>Vrai si l'apprenant a raccroché trop tôt.</summary>
        event Action<bool> HungUp;

        bool IsOpen { get; }
        bool IsConnected { get; }
        void Open(string preselectedNumber, bool viaVoice);
        void HandleVoiceCommand(string commandId);
        void NotifyRescueArrived();
        /// <summary>Rejeu : place directement l'appel en communication avec le régulateur.</summary>
        void ConnectDirect(string number);
    }

    public interface IWitness
    {
        void SetPanic(bool panic);
        void Instruct();
        void SetWaiting();
    }

    public enum SequenceId { PartialObstruction, TotalObstructionOnset, Relief, RescueArrival }

    public interface ISequencePlayer
    {
        void Play(SequenceId id, Action onComplete);
    }

    /// <summary>Phase du scénario (P1 à P4, puis débriefing).</summary>
    public interface IScenarioPhase
    {
        string Label { get; }
        bool IsComplete { get; }
        void Enter(ScenarioContext context);
        void Tick(ScenarioContext context);
        void Exit(ScenarioContext context);
        /// <summary>Applique l'état de fin de phase sans la jouer (rejeu d'une phase ultérieure).</summary>
        void FastForward(ScenarioContext context);
    }
}
