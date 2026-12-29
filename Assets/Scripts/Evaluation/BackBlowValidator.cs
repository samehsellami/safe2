using UnityEngine;

namespace SafeGestures.Evaluation
{
    /// <summary>
    /// Valide les claques dans le dos : zone (collider dos), force simulée par la durée d'appui,
    /// compteur limité à 5 par série (référentiel PSC1 : « jusqu'à 5 claques »).
    /// </summary>
    public sealed class BackBlowValidator
    {
        private readonly float minHold;
        private readonly float firmHold;
        private readonly float minPlacement;

        public int MaxPerSeries { get; }
        public int SeriesCount { get; private set; }
        public int TotalCount { get; private set; }
        public bool SeriesComplete => SeriesCount >= MaxPerSeries;

        /// <param name="maxPerSeries">Nombre maximal de claques par série (5).</param>
        /// <param name="minHold">Durée d'appui minimale pour une claque suffisamment ferme (s).</param>
        /// <param name="firmHold">Durée d'appui correspondant à une claque ferme (force = 1).</param>
        /// <param name="minPlacement">Précision minimale (0–1) dans la zone dos.</param>
        public BackBlowValidator(int maxPerSeries, float minHold, float firmHold, float minPlacement)
        {
            MaxPerSeries = Mathf.Max(1, maxPerSeries);
            this.minHold = Mathf.Max(0f, minHold);
            this.firmHold = Mathf.Max(this.minHold + 0.01f, firmHold);
            this.minPlacement = Mathf.Clamp01(minPlacement);
        }

        public GestureVerdict Validate(in GestureSample sample)
        {
            SeriesCount++;
            TotalCount++;

            var verdict = new GestureVerdict
            {
                PlacementOk = sample.Zone == ZoneType.Back && sample.Placement01 >= minPlacement,
                ForceOk = sample.HoldDuration >= minHold,
                Force01 = Mathf.Clamp01(sample.HoldDuration / firmHold),
                // Les claques n'ont pas de rythme imposé ni de relâchement à mesurer.
                RhythmOk = true,
                ReleaseOk = true,
                Rhythm01 = 1f,
                SeriesCount = SeriesCount,
                CountExceeded = SeriesCount > MaxPerSeries
            };
            verdict.Valid = verdict.PlacementOk && verdict.ForceOk && !verdict.CountExceeded;
            return verdict;
        }

        /// <summary>Démarre une nouvelle série (alternance claques / compressions).</summary>
        public void ResetSeries() => SeriesCount = 0;
    }
}
