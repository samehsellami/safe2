using System;
using System.Collections.Generic;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.Tests
{
    public sealed class ManualClock : IScenarioClock
    {
        public float Now { get; set; }
    }

    public sealed class FakePose : ILearnerPose
    {
        public Vector3 Position { get; set; }
        public Vector3 Forward { get; set; } = Vector3.forward;
        public bool IsLocked { get; private set; }

        public bool TryLock(Transform anchor, Transform faceTarget)
        {
            IsLocked = true;
            Position = anchor.position;
            return true;
        }

        public void Unlock() => IsLocked = false;
        public void Teleport(Vector3 position, Vector3 lookAt) => Position = position;
    }

    /// <summary>Gestes scriptés : remplace le GestureRouter (souris/manette/voix).</summary>
    public sealed class ScriptedGestures : IGestureSource
    {
        private readonly ManualClock clock;
        public ScriptedGestures(ManualClock clock) { this.clock = clock; }

        public event Action<GestureSample> PressReleased;
        public event Action<bool> LockChanged;
        public event Action AlertRequested;
        public event Action<float> CheckReleased;
        public event Action<ZoneType> PointedAt;
        public event Action<string, bool> VoiceCommand;

        public ZoneType AimedZone { get; set; }
        public bool IsCheckHeld { get; set; }
        public float CheckHoldDuration { get; set; }

        public void Press(ZoneType zone, float hold, float placement = 0.9f)
        {
            AimedZone = zone;
            PressReleased?.Invoke(new GestureSample(zone, hold, placement, clock.Now));
        }

        public void Lock(bool held) => LockChanged?.Invoke(held);
        public void Alert() => AlertRequested?.Invoke();
        public void Voice(string id, bool fallback = false) => VoiceCommand?.Invoke(id, fallback);
        public void Point(ZoneType zone) => PointedAt?.Invoke(zone);

        public void ReleaseCheck()
        {
            float d = CheckHoldDuration;
            IsCheckHeld = false;
            CheckHoldDuration = 0f;
            CheckReleased?.Invoke(d);
        }
    }

    /// <summary>Retours enregistrés ; les choix de dialogue sont répondus automatiquement.</summary>
    public sealed class RecordingFeedback : IFeedbackSink
    {
        public readonly List<(FeedbackLevel level, string text)> Messages = new List<(FeedbackLevel, string)>();
        public int Phase;
        public int AutoChoice;
        public bool ChoicesOpen => false;

        public void ShowMessage(FeedbackLevel level, string text, string voiceId = null) => Messages.Add((level, text));
        public void ShowInstruction(string title, string body, string voiceId = null) { }
        public void SetPhase(int phaseNumber, string label) => Phase = phaseNumber;
        public void SetCounters(int blows, int maxBlows, int thrusts, int maxThrusts) { }
        public void SetQuality(float quality01) { }
        public void SetProgress(string label, float value01) { }
        public void HideProgress() { }
        public void ShowChoices(string prompt, IReadOnlyList<string> options, Action<int> onChosen) => onChosen(AutoChoice);
    }

    /// <summary>Appel factice : le test compose, dicte le message et raccroche.</summary>
    public sealed class FakeRescueCall : IRescueCall
    {
        public event Action<string, bool> NumberDialed;
        public event Action<string, bool, bool> MessageItemGiven;
        public event Action AlertCompleted;
        public event Action<bool> HungUp;

        public bool IsOpen { get; private set; }
        public bool IsConnected { get; private set; }
        public bool RescueArrived { get; private set; }

        public void Open(string preselectedNumber, bool viaVoice)
        {
            IsOpen = true;
            if (preselectedNumber == null || IsConnected) return;
            IsConnected = true;
            NumberDialed?.Invoke(preselectedNumber, viaVoice);
        }

        public void HandleVoiceCommand(string commandId) { }
        public void NotifyRescueArrived() => RescueArrived = true;
        public void ConnectDirect(string number) { IsOpen = true; IsConnected = true; }

        public void GiveCompleteMessage(IEnumerable<MessageItemDefinition> items)
        {
            foreach (var item in items) MessageItemGiven?.Invoke(item.id, true, false);
            AlertCompleted?.Invoke();
        }

        public void HangUp() => HungUp?.Invoke(!RescueArrived);
    }

    /// <summary>Séquences Timeline jouées instantanément.</summary>
    public sealed class ImmediateSequencer : ISequencePlayer
    {
        public readonly List<SequenceId> Played = new List<SequenceId>();
        public void Play(SequenceId id, Action onComplete)
        {
            Played.Add(id);
            onComplete?.Invoke();
        }
    }
}
