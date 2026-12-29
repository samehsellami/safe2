using System.Collections.Generic;

namespace SafeGestures.Evaluation
{
    public enum ErrorSeverity { Warning, Error }

    /// <summary>Codes d'erreur normalisés (exportés dans le JSON LMS), messages pédagogiques et phase à rejouer.</summary>
    public static class ErrorCatalog
    {
        public const string PartialGesture = "PARTIAL_GESTURE";
        public const string WrongAssessmentPartial = "WRONG_ASSESSMENT_PARTIAL";
        public const string WrongAssessmentTotal = "WRONG_ASSESSMENT_TOTAL";
        public const string PositionFront = "POSITION_FRONT";
        public const string RecognitionSlow = "RECOGNITION_SLOW";
        public const string NotLockedBehind = "NOT_LOCKED_BEHIND";
        public const string BackBlowZoneWrong = "BACKBLOW_ZONE_WRONG";
        public const string BackBlowForceLow = "BACKBLOW_FORCE_LOW";
        public const string BackBlowCountExceeded = "BACKBLOW_COUNT_EXCEEDED";
        public const string HeimlichBeforeBackBlows = "HEIMLICH_BEFORE_BACKBLOWS";
        public const string HeimlichZoneWrong = "HEIMLICH_ZONE_WRONG";
        public const string HeimlichForceLow = "HEIMLICH_FORCE_LOW";
        public const string HeimlichNoRelease = "HEIMLICH_NO_RELEASE";
        public const string HeimlichRhythmFast = "HEIMLICH_RHYTHM_FAST";
        public const string HeimlichRhythmSlow = "HEIMLICH_RHYTHM_SLOW";
        public const string HeimlichCountExceeded = "HEIMLICH_COUNT_EXCEEDED";
        public const string AlertTooEarly = "ALERT_TOO_EARLY";
        public const string AlertSlow = "ALERT_SLOW";
        public const string MessageIncomplete = "MESSAGE_INCOMPLETE";
        public const string LeftVictim = "LEFT_VICTIM";
        public const string LeftWithoutPls = "LEFT_WITHOUT_PLS";
        public const string BreathingCheckInterrupted = "BREATHING_CHECK_INTERRUPTED";
        public const string TalkInappropriate = "TALK_INAPPROPRIATE";
        public const string WitnessWrongInstruction = "WITNESS_WRONG_INSTRUCTION";
        public const string HungUpEarly = "HUNG_UP_EARLY";

        public sealed class Entry
        {
            public readonly string Message;
            public readonly int PhaseIndex;
            public readonly ErrorSeverity Severity;
            public readonly string VoiceId;

            public Entry(string message, int phaseIndex, ErrorSeverity severity, string voiceId = null)
            {
                Message = message; PhaseIndex = phaseIndex; Severity = severity; VoiceId = voiceId;
            }
        }

        // Index de phase : 0 = Évaluation, 1 = Reconnaissance, 2 = Désobstruction, 3 = Alerte, 4 = Surveillance.
        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>
        {
            { PartialGesture, new Entry("Obstruction partielle : la victime tousse, ne la frappez pas ! Encouragez-la à tousser.", 0, ErrorSeverity.Error, "fb_partielle_ne_pas_frapper") },
            { WrongAssessmentPartial, new Entry("Elle tousse et parle : c'est une obstruction partielle. Encouragez-la à tousser.", 0, ErrorSeverity.Warning, "fb_analyse_partielle") },
            { WrongAssessmentTotal, new Entry("Elle ne peut plus parler, tousser ni respirer : c'est une obstruction totale.", 1, ErrorSeverity.Warning, "fb_analyse_totale") },
            { PositionFront, new Entry("Placez-vous derrière la victime.", 1, ErrorSeverity.Warning, "fb_placez_derriere") },
            { RecognitionSlow, new Entry("Réagissez plus vite : reconnaissez l'obstruction totale en moins de 10 secondes.", 1, ErrorSeverity.Warning, "fb_reagissez") },
            { NotLockedBehind, new Entry("Appuyez sur C pour vous placer derrière la victime.", 2, ErrorSeverity.Warning, "fb_restez_derriere") },
            { BackBlowZoneWrong, new Entry("Frappez entre les omoplates, avec le talon de la main.", 2, ErrorSeverity.Warning, "fb_entre_omoplates") },
            { BackBlowForceLow, new Entry("Plus fort !", 2, ErrorSeverity.Warning, "fb_plus_fort") },
            { BackBlowCountExceeded, new Entry("Assez de claques : passez aux compressions abdominales.", 2, ErrorSeverity.Error, "fb_5_claques_max") },
            { HeimlichBeforeBackBlows, new Entry("Commencez par les claques dans le dos.", 2, ErrorSeverity.Error, "fb_commencez_claques") },
            { HeimlichZoneWrong, new Entry("Placez vos mains sous le sternum, au creux de l'estomac.", 2, ErrorSeverity.Warning, "fb_sous_sternum") },
            { HeimlichForceLow, new Entry("Plus fort !", 2, ErrorSeverity.Warning, "fb_plus_fort") },
            { HeimlichNoRelease, new Entry("Relâchez complètement entre deux compressions.", 2, ErrorSeverity.Warning, "fb_relachez") },
            { HeimlichRhythmFast, new Entry("Plus lentement : une compression toutes les 2 secondes.", 2, ErrorSeverity.Warning, "fb_plus_lentement") },
            { HeimlichRhythmSlow, new Entry("Plus rapidement : une compression toutes les 2 secondes.", 2, ErrorSeverity.Warning, "fb_plus_vite") },
            { HeimlichCountExceeded, new Entry("Assez de compressions : reprenez les claques dans le dos.", 2, ErrorSeverity.Error, "fb_5_compressions_max") },
            { AlertTooEarly, new Entry("Priorité à la désobstruction : demandez au témoin de prévenir l'accueil.", 2, ErrorSeverity.Warning, "fb_priorite_desob") },
            { AlertSlow, new Entry("Alertez les secours sans attendre (15 ou 112).", 3, ErrorSeverity.Warning, "fb_alertez") },
            { MessageIncomplete, new Entry("Message incomplet : lieu, victime, état et gestes effectués.", 3, ErrorSeverity.Warning, "fb_message_incomplet") },
            { LeftVictim, new Entry("Restez auprès de la victime.", 3, ErrorSeverity.Warning, "fb_restez_aupres") },
            { LeftWithoutPls, new Entry("Ne laissez pas une victime inconsciente qui respire sans l'avoir mise en PLS !", 3, ErrorSeverity.Error, "fb_pls_avant") },
            { BreathingCheckInterrupted, new Entry("Vérification interrompue : continuez à observer sa respiration sans détourner le regard.", 4, ErrorSeverity.Warning, "fb_respiration_10s") },
            { TalkInappropriate, new Entry("Rassurez la victime et gardez-la au repos.", 4, ErrorSeverity.Warning, "fb_rassurez") },
            { WitnessWrongInstruction, new Entry("Donnez une consigne utile au témoin : prévenir et guider les secours.", 1, ErrorSeverity.Warning, "fb_consigne_temoin") },
            { HungUpEarly, new Entry("Ne raccrochez pas avant que le régulateur vous y autorise.", 4, ErrorSeverity.Error, "fb_ne_raccrochez_pas") }
        };

        public static Entry Get(string code)
        {
            return code != null && Entries.TryGetValue(code, out var entry)
                ? entry
                : new Entry(code ?? "Erreur", 0, ErrorSeverity.Warning);
        }
    }
}
