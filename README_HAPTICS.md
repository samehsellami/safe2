# Retours haptiques

## Profils (`Assets/Settings/HapticProfiles/`, type `GamepadRumbleProfile`)

| Profil | Moteur basse fréq. (gauche) | Moteur haute fréq. (droit) | Impulsions | Enveloppe | Suit la force | Ressenti visé |
|---|---|---|---|---|---|---|
| **BackBlowRumble** | 0,95 | 0,35 | 1 × 0,12 s | attaque immédiate, décroissance rapide | oui | choc sec et bref : la claque |
| **HeimlichRumble** | 0,55 | 0,12 | 1 × 0,45 s | montée puis descente (cloche) | oui | poussée longue et sourde : la compression |
| **SuccessRumble** | 0,30 | 0,55 | 2 × 0,12 s (intervalle 0,10 s) | constante | non | double tic léger : geste validé / objet expulsé |
| **ErrorRumble** | 0,20 | 0,85 | 3 × 0,07 s (intervalle 0,06 s) | constante | non | bourdonnement aigu saccadé : erreur |

Les deux gestes sont différenciés par **le moteur dominant** (lourd vs léger), **la durée** (0,12 s vs 0,45 s) et **la forme** (choc vs cloche).
L'intensité des claques et compressions suit la force simulée (durée d'appui, plancher 0,35 pour rester perceptible).

## Calibration manette

Accueil > **Tester la vibration** : `HandshakeSimulator` joue une claque puis une compression. L'apprenant règle **l'intensité** (gain 0,2–1,5,
enregistré dans PlayerPrefs `sg_haptic_gain`) et confirme :
- **Oui** → vibrations physiques actives ;
- **Non** → mode simulé (même avec une manette), pour les manettes sans vibration ou les apprenants qui la trouvent gênante.

Manettes testées par l'API : toute manette reconnue comme `Gamepad` par l'Input System (XInput : Xbox 360/One/Series, la plupart des manettes
compatibles). Les vibrations sont coupées à la pause, au changement de scène et à la perte de focus.

## Fallback sans manette

Sans manette (ou vibration refusée), chaque profil émet `HapticFeedbackManager.SimulatedPulse(intensité, durée)` : le HUD affiche un **liseré
lumineux** en bord d'écran, d'intensité et de durée identiques au profil. Les **impulsions Cinemachine** (léger choc de caméra à chaque claque,
poussée vers l'avant à chaque compression) et le **tremblement de la main** (force insuffisante, mauvais placement) restent actifs dans tous les cas.

## Modifier un profil

Sélectionnez l'asset dans `Assets/Settings/HapticProfiles/` : moteurs, durée, nombre d'impulsions, intervalle et courbe d'enveloppe sont
éditables dans l'inspecteur ; aucun code n'est à modifier.
