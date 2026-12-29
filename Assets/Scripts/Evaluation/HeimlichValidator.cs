using UnityEngine;

namespace SafeGestures.Evaluation
{
    /// <summary>
    /// Valide les compressions abdominales (manœuvre de Heimlich) : zone abdomen, profondeur simulée par la durée d'appui,
    /// rythme imposé (1 compression toutes les 2 s par défaut), relâchement complet entre deux compressions, 5 maximum par série.
    /// </summary>
    public sealed class HeimlichValidator
    {
        private readonly float minHold;
        private readonly float deepHold;
        private readonly float targetInterval;
        private readonly float intervalTolerance;
        private readonly float minReleaseTime;
        private readonly float minPlacement;

        private bool hasPrevious;
        private float lastPressStart;
        private float lastRelease;

        public int MaxPerSeries { get; }
        public int SeriesCount { get; private set; }
        public int TotalCount { get; private set; }
        public bool SeriesComplete => SeriesCount >= MaxPerSeries;

        public HeimlichValidator(int maxPerSeries, float minHold, float deepHold, float targetInterval,
            float intervalTolerance, float minReleaseTime, float minPlacement)
        {
            MaxPerSeries = Mathf.Max(1, maxPerSeries);
            this.minHold = Mathf.Max(0f, minHold);
            this.deepHold = Mathf.Max(this.minHold + 0.01f, deepHold);
            this.targetInterval = Mathf.Max(0.1f, targetInterval);
            this.intervalTolerance = Mathf.Max(0.01f, intervalTolerance);
            this.minReleaseTime = Mathf.Max(0f, minReleaseTime);
            this.minPlacement = Mathf.Clamp01(minPlacement);
        }

        public GestureVerdict Validate(in GestureSample sample)
        {
            SeriesCount++;
            TotalCount++;

            float pressStart = sample.PressStartTime;
            var verdict = new GestureVerdict
            {
                PlacementOk = sample.Zone == ZoneType.Abdomen && sample.Placement01 >= minPlacement,
                ForceOk = sample.HoldDuration >= minHold,
                Force01 = Mathf.Clamp01(sample.HoldDuration / deepHold),
                SeriesCount = SeriesCount,
                CountExceeded = SeriesCount > MaxPerSeries,
                RhythmOk = true,
                ReleaseOk = true,
                Rhythm01 = 1f
            };

            if (hasPrevious)
            {
                // Rythme mesuré de début d'appui à début d'appui ; relâchement mesuré entre deux appuis.
                verdict.Interval = pressStart - lastPressStart;
                float delta = verdict.Interval - targetInterval;
                verdict.TooFast = delta < -intervalTolerance;
                verdict.TooSlow = delta > intervalTolerance;
                verdict.RhythmOk = !verdict.TooFast && !verdict.TooSlow;
                verdict.Rhythm01 = Mathf.Clamp01(1f - Mathf.Abs(delta) / targetInterval);
                verdict.ReleaseOk = pressStart - lastRelease >= minReleaseTime;
            }

            hasPrevious = true;
            lastPressStart = pressStart;
            lastRelease = sample.Time;

            verdict.Valid = verdict.PlacementOk && verdict.ForceOk && verdict.RhythmOk && verdict.ReleaseOk && !verdict.CountExceeded;
            return verdict;
        }

        /// <summary>Nouvelle série : le rythme repart de zéro.</summary>
        public void ResetSeries()
        {
            SeriesCount = 0;
            hasPrevious = false;
        }
    }
}
