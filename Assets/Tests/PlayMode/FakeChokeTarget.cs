using SafeGestures.Data;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.Tests
{
    /// <summary>Victime factice (prefab de test créé à la volée) : enregistre les appels de la phase.</summary>
    public sealed class FakeChokeTarget : MonoBehaviour, IChokeTarget
    {
        public Transform anchor;
        public int backBlows, thrusts;
        public bool relieved, breathingVisible, partial;
        public ReliefOutcome? recovery;

        public Transform Root => transform;
        public Transform LockAnchor => anchor;
        public bool IsChoking { get; private set; }
        public bool IsUnconscious { get; private set; }
        public bool IsInRecoveryPosition { get; private set; }

        public static FakeChokeTarget Create()
        {
            var go = new GameObject("VictimeFactice");
            var target = go.AddComponent<FakeChokeTarget>();
            target.anchor = new GameObject("LockAnchor").transform;
            target.anchor.SetParent(go.transform, false);
            target.anchor.localPosition = new Vector3(0f, 0f, -0.5f);
            return target;
        }

        public void BeginPartial() { partial = true; IsChoking = false; }
        public void BeginChoking(bool immediate) { partial = false; IsChoking = true; }
        public void ReactToBackBlow(float force01) => backBlows++;
        public void ReactToThrust(float force01) => thrusts++;
        public void Relieve() { IsChoking = false; relieved = true; }
        public void SetRecovery(ReliefOutcome outcome) { recovery = outcome; IsUnconscious = outcome == ReliefOutcome.UnconsciousBreathing; }
        public void SetRecoveryPosition() => IsInRecoveryPosition = true;
        public void SetBreathingVisible(bool visible) => breathingVisible = visible;
    }
}
