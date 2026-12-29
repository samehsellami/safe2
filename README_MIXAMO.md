# Pipeline Mixamo

## Import

| Type | Dossier source | Réglages appliqués par `MixamoImportPipeline` |
|---|---|---|
| Personnages « With Skin » | `C:\Users\sameh\Downloads\Nouveau dossier (39)\FBX` | Rig **Humanoid**, Avatar **Create From This Model** (validé : `isHuman && isValid`), matériaux par *Material Description* (URP Lit), textures extraites dans `Assets/ThirdParty/Mixamo/Textures/<modèle>/` |
| Animations « Without Skin » | idem | Rig **Humanoid**, Avatar **Copy From Other = avatar de la victime** (retargeting), clip renommé d'après le fichier, *Root Transform Rotation / Position Y / Position XZ* **Bake Into Pose** (jouées sur place), *Loop Time* selon l'état |

Un FBX est classé « personnage » s'il contient un `SkinnedMeshRenderer` avec maillage. Les rôles (victime, témoin, formateur, mannequin) se choisissent
dans l'assistant. La table **réellement produite** chez vous (fichiers, avatars) est écrite dans `Assets/Animations/MIXAMO_MAPPING.md`.

## Clips à télécharger sur Mixamo (FBX for Unity, *Without Skin*, 30 fps, *In Place* coché quand l'option existe)

Liste demandée : **Choking, Coughing, Holding Throat, Chest Pain, Panic, Falling To Knees, Clapping, Pushing, Standing To Kneeling**.
Indispensables en plus pour que tous les états aient un clip : **Idle** (ou *Standing Idle*), **Talking**, **Looking Around**, **Talking On Phone**,
**Hit Reaction** (ou *Hit React*), **Pushed**, **Dying** (ou *Unconscious* / *Falling Back Death*).
Optionnel (variante PLS) : un clip allongé sur le côté (*Laying* / *Sleeping Idle*).

La recherche se fait sur le nom de fichier (lettres seules, minuscules) : gardez les noms Mixamo par défaut (« Holding Throat.fbx », etc.).

## Animator Controllers et moments du scénario

### VictimeEtouffement — paramètres `isChoking` (bool), `isCoughing` (trigger), `isPanicking`, `isHoldingThroat`, `isKneeling`, `isUnconscious`, `backBlowActive`, `heimlichActive`, `isRecoveryPosition` (bool)

| État | Clip (mots-clés, par priorité) | Transition d'entrée | Moment |
|---|---|---|---|
| Idle | Idle, Standing Idle | défaut | Début de S03 |
| HoldingThroat | Holding Throat, Chest Pain | `isHoldingThroat` | P1 t = 0 (posé par le code à l'entrée de P1) |
| Coughing | Coughing | trigger `isCoughing` | P1 t = 2,5 s (Timeline) ; fin P2 (toux après expulsion) |
| Panicking | **Choking**, Panic, Terrified | `isPanicking && isChoking` | P1 t = 5 s (Timeline) → P2 |
| HitReact | Hit Reaction | `backBlowActive && isChoking` (impulsion 0,2 s) | P2 : chaque claque |
| Pushed | Pushed, Pushing | `heimlichActive && isChoking` | P2 : chaque compression |
| *(retour)* | | HitReact/Pushed → Panicking si `isChoking`, → Coughing sinon (exit time 0,85) | P2 : succès = Coughing |
| Kneeling | Falling To Knees, Standing To Kneeling | `isKneeling` (depuis Coughing ou Panicking) | Fin P2 → P4 : victime affaiblie + respiration procédurale du thorax |
| Unconscious | Dying, Unconscious | `isUnconscious` | Variante inconsciente uniquement |
| RecoveryPosition | Laying / Sleeping (optionnel) | `isRecoveryPosition` | Variante : PLS |

### Apprenant (main FPS) — `handState` (int), `backBlowForce`, `heimlichForce`, `handPositionX`, `handPositionY` (float)

Transitions **AnyState** sur `handState` : 0 Idle, 1 Approach (main tendue vers l'épaule), 2 **BehindVictim** (*blend 2D* `handPositionX/Y`),
3 **BackBlow** (*blend 1D* `backBlowForce` : 0 = main au contact, 1 = main armée), 4 **HeimlichPosition** (*blend 2D*), 5 **HeimlichThrust**
(*blend 1D* `heimlichForce` : 0 = poing posé, 1 = compression profonde avec rotation), 6 CheckingBreathing (paume devant la bouche),
7 CallingHelp (téléphone), 8 Pointing (consigne au témoin). La force monte pendant l'appui puis retombe en 0,1 s au relâchement :
c'est le **mouvement descendant rapide** de la claque. Clips générés (transforms de `HandRoot`) : `Assets/Animations/Apprenant/`.

| Phase | Pose de la main |
|---|---|
| P1 | clic gauche sur l'épaule → Approach (0,8 s) ; clic droit derrière → BehindVictim |
| P2 | appui sur le dos → BackBlow ; appui sur l'abdomen → HeimlichThrust ; visée seule → BehindVictim / HeimlichPosition ; tremblement si force ou placement insuffisants ; impulsion Cinemachine à chaque geste |
| P3 | CallingHelp tant que l'écran d'appel est affiché (composition 15/112 sur l'écran du téléphone) |
| P4 | CheckingBreathing tant que E est maintenu ; CallingHelp pour raccrocher |

### Temoin — `isTalking`, `isPanicking`, `isLookingAround`, `isCallingEmergency`

Idle → Panic (P1-P2) → Talking (consigne reçue, 2 s) → CallingEmergency (appel à l'accueil, 8 s) → LookingAround (attente des secours, P4).

### Formateur — `isTalking` (bool), `clap` (trigger)

Idle → Talking (S02 : à chaque étape du tutoriel ; S03 P4 : arrivée de l'équipe, via Timeline ; S04 : débriefing non réussi) → Idle ;
Clapping (S04 : scénario réussi).

### MannequinEtouffement — mêmes paramètres que la victime (piloté par `ChokeReactionDriver`)

Neutral → ChokingIdle (`isChoking`) → BackBlowReact (`backBlowActive`) / HeimlichReact (`heimlichActive`) → ChokingIdle ;
Relief (`!isChoking`) → ChokingIdle (le tutoriel relance l'étouffement 3 s après chaque réussite).

## Timelines

| Timeline | Pistes | Contenu |
|---|---|---|
| `TL_P1_Etouffement` | AnimatorParameter (victime), Sous-titres | 2,5 s `isCoughing` ; 5 s `isPanicking` ; sous-titres « mains à la gorge », « Il s'étouffe ! » |
| `TL_P2_Reaction` | AnimatorParameter (victime), Sous-titres | expulsion : `isCoughing`, « L'objet est expulsé… » (3,5 s) |
| `TL_P4_ArriveeSecours` | Activation (formateur), AnimatorParameter (formateur), Sous-titres | l'équipe entre, parle, prend le relais (6 s) |

Les pistes pilotent les **paramètres** de l'Animator, jamais les clips directement : la machine à états reste la seule source d'animation,
ce qui évite les conflits Timeline/Animator et permet le rejeu d'une sous-phase (le code applique alors l'état sans jouer la séquence).
