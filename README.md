# SafeGestures — Module « Étouffement » (Unity 6000.6, PC Windows)

Simulateur de formation aux premiers secours (référentiels PSC1 / SST), **pas un jeu** : scénario imposé, évaluation normative,
traçabilité LMS (SCORM 1.2 / xAPI). Vue 3D première personne, clavier + souris **et** manette XInput, avec fallback clavier/souris obligatoire.
Aucune VR.

Parcours : **S00 Boot → S01 Accueil → (S02 Tutoriel) → S03 Scénario (P1 Reconnaissance → P2 Désobstruction → P3 Alerte → P4 Surveillance)
→ S04 Débriefing → S05 Post-test → export LMS, attestation PDF et badge Open Badges.**

> Ce dépôt contient le code, l'UI, les données et les **outils d'éditeur qui construisent** scènes, prefabs, Animator Controllers,
> matériaux et timelines à partir de **vos** assets (MadDuck, Mixamo, CGTrader). Ces assets ne sont pas redistribuables :
> ils sont lus dans `C:\Users\sameh\Downloads\Nouveau dossier (39)` et copiés dans `Assets/ThirdParty/` par l'assistant.

---

## 1. Installation

1. **Unity Hub** → installez **Unity 6000.6** avec le module **Windows Build Support (Mono)**.
2. Créez un projet à partir du modèle **Universal 3D (URP)** (il fournit les assets URP, le renderer PC et un volume global).
3. Copiez dans ce projet les dossiers `Assets/`, `Packages/manifest.json` et `Tools/` de ce livrable (fusionnez `Assets`).
4. Rouvrez le projet. Le Package Manager installe **Input System, Cinemachine 3, Timeline, Test Framework, uGUI**.
   Si Unity propose des versions plus récentes compatibles avec 6000.6, acceptez-les.
5. Quand Unity demande d'activer le nouvel Input System et de redémarrer : **Oui**.

## 2. Import des assets (assistant)

Menu **SafeGestures > Assistant d'installation** :

| Étape | Effet |
|---|---|
| **1. Vérifier les sources** | Contrôle la présence de `FBX_models_no_textures.zip`, `blend_file+textures.zip`, du dossier `FBX` (Mixamo) et du dossier de la main. |
| **2. Importer et configurer** | Copie/extrait vers `Assets/ThirdParty/` (journal `Assets/ThirdParty/IMPORT_LOG.md`), crée les layers, règle URP/Input/Player, crée les matériaux URP + textures PBR de l'hôpital (vitre translucide), configure Mixamo (Humanoid, avatars, retargeting), importe la main. |
| *Choix des rôles* | Après l'étape 2, choisissez quel personnage Mixamo joue **victime, témoin, formateur, mannequin**. |
| **3. Générer** | ScriptableObjects, profils haptiques, PanelSettings, 5 Animator Controllers, clips de main, prefabs, 3 timelines, 6 scènes, Build Settings. |
| **Tout installer** | Enchaîne 1 → 3. |

Le rapport s'affiche dans la fenêtre et dans `Logs/SafeGesturesSetup.md`. **Une erreur fréquente : un clip Mixamo manquant** — le rapport
indique lequel ; téléchargez-le (FBX, *Without Skin*, 30 fps) dans le dossier `FBX` et relancez l'étape 2 puis 3. Voir `README_MIXAMO.md`.

En ligne de commande : `Tools\install_assets.bat` (exécute `SafeGestures.Editor.SetupPipeline.InstallAllBatch`).

## 3. Voix off (optionnel mais recommandé)

`powershell -ExecutionPolicy Bypass -File Tools\GenerateVoiceOver.ps1` génère les 45 WAV français (synthèse vocale locale Windows) listés dans
`Assets/StreamingAssets/Audio/audio_manifest.json`. Sans eux, toutes les consignes restent affichées en sous-titres.

## 4. Lancer

Ouvrez `Assets/Scenes/S00_Boot.unity` → **Play**. Le boot vérifie les données, les fichiers StreamingAssets et les scènes, puis ouvre l'accueil.
Chaque scène peut aussi être lancée seule : le `GameManager` est instancié depuis `Resources/SafeGestures/GameManager.prefab`.

## 5. Commandes

| Action | Clavier / souris (AZERTY) | Manette XInput |
|---|---|---|
| Se déplacer | **ZQSD** (positions physiques WASD) / flèches | Stick gauche |
| Regarder | Souris | Stick droit |
| Se placer derrière la victime (maintenir) | **Clic droit** | **LT** |
| Interagir / épaule / dialogue | Clic gauche | A |
| Claque dans le dos / compression abdominale (maintenir = force) | **Clic gauche maintenu** | **RT maintenu** |
| Alerter (téléphone) | **A** (position physique Q) | Y |
| Vérifier la respiration (maintenir 10 s) | **E** | X |
| Pointer / consigne au témoin | Clic molette | RB |
| Commande vocale (appuyer pour parler) | **V** | LB |
| Mémo procédure + commandes | Tab | View |
| Pause | Échap | Menu |
| Choix dans les menus | 1–4, flèches + Entrée, clic | Croix + A |

> Choix assumés : WASD/ZQSD et la touche « A » d'alerte entraient en conflit sur AZERTY ; l'Input System lisant les **positions physiques**,
> l'alerte est liée à la position Q, qui porte la lettre **A** sur un clavier français. « Point » et « Gâchette droite » se chevauchaient avec
> les claques/compressions (RT) : le pointage passe sur RB / clic molette. Sur Xbox « Menu » et « Start » sont le même bouton : Pause = Menu, Mémo = View.

## 6. Configuration URP / Input System (faite par l'assistant)

- URP : asset du projet affecté à tous les niveaux de qualité, HDR, MSAA 4×, **SSAO** ajouté au renderer, profil `Assets/Settings/SG_PostProcess.asset`
  (bloom 0,25, tonemapping **Neutral**, color grading neutre, vignette 0,12) sur un **Global Volume** dans chaque scène 3D.
- Input System : *Active Input Handling = Input System Package (New)*. Asset `Assets/Scripts/Input/SafeGesturesInputActions.inputactions`,
  maps **Gameplay** (clavier/souris, toujours active), **Gamepad** (activée seulement si une manette est branchée), **UI**.
- Layers : `Interactable` (colliders de zones), `FirstPersonArms` (main + téléphone, rendus par une caméra Overlay, aucune collision physique).

## 7. Prefab MainFPS (main CGTrader)

Hiérarchie : `CinemachineFPS` (caméra Cinemachine 3, enfant de `Apprenant/Head`) → **`MainFPS`** (Animator « Apprenant », HandController,
HandGestureBlendTree, FirstPersonArmsRig, CinemachineImpulseSource) → `HandRoot` (animé) → `HandTremble` (tremblement additif) →
`ModelOffset` → modèle CGTrader ; `PhoneProp` (téléphone dont l'écran affiche le dialogue d'alerte).

Pose par défaut de `HandRoot` (repère caméra, mètres / degrés) : position **(0,17 ; −0,25 ; 0,38)**, rotation **(8 ; −10 ; 4)**.
Les autres poses sont dans `HandClipFactory.cs`. **Selon l'orientation d'export du modèle CGTrader, ajustez une seule fois la rotation de
`ModelOffset`** dans le prefab (paume vers l'avant en pose `BehindVictim`).

Anti-clipping : la main est sur le layer `FirstPersonArms`, exclu de la caméra principale et rendu par la caméra **Overlay** empilée
(profondeur effacée) : elle ne traverse jamais les murs. Si le modèle a des os de doigts, ils sont pliés procéduralement (poing pour Heimlich,
index tendu pour pointer) ; sinon la main est animée par transforms.

## 8. Colliders dos / abdomen (VictimeEtouffement, MannequinEtouffement)

Générés sur les os Humanoid, ils suivent l'animation (y compris à genoux) :

| Zone | Os parent | Rôle |
|---|---|---|
| `Zone_Back` | UpperChest (ou Chest) | Claques : entre les omoplates (bande haute du tronc) |
| `Zone_Abdomen` | Spine | Compressions : creux de l'estomac, atteint depuis l'arrière (bande médiane du tronc, bras autour de la taille) |
| `Zone_Shoulder` | UpperChest | Interpellation (P1), mise en PLS (variante) |
| `Zone_Head` | Head | Respiration, dialogue |

Viser trop haut pendant les compressions touche le dos → message « Placez vos mains sous le sternum ». La précision (0–1) est mesurée
par rapport au centre de la zone et alimente la barre de qualité et le blend tree 2D `handPositionX/Y`.

## 9. Évaluation

`SharedScoreEngine` (commun à tous les scénarios) + `IScenarioEvaluator` (ici `ChokingScenarioEvaluator`) → `SharedEvaluationModel`.

| Compétence | Points | Seuil | Critères (points) |
|---|---|---|---|
| Réactivité | 20 | 12 | reconnaissance < 10 s (7), 1re claque < 15 s (7), appel < 30 s **après l'expulsion** (6) — moitié des points jusqu'au double du délai |
| Précision | 30 | 18 | placement (10), force (8), ≤ 5 gestes par série (6), relâchement complet entre compressions (6) |
| Ordre | 30 | 18 | Reconnaître → Claques → Heimlich → Alerter → Surveiller (plus longue sous-suite ordonnée / 5) |
| Communication | 20 | 12 | parler à la victime (5), consigne au témoin (5), message complet au régulateur (5), appel vocal (5) |

Réussite : **total ≥ 70 ET aucune compétence sous son seuil**. Valeurs modifiables dans `Assets/Data/*.asset`.

### Valeurs par défaut des ScriptableObjects (`Assets/Data/`, créées par `DataAssetFactory`)

| Asset | Valeurs |
|---|---|
| `ChokeScenarioDefinition` | `scenarioId` choking_adult ; reconnaissance 10 s, 1re claque 15 s, alerte 30 s après expulsion ; tolérance devant la victime 3 s ; proximité 2 m, verrouillage ≤ 1,4 m, éloignement > 3,5 m ; claques : 5/série, appui ≥ 0,25 s (ferme à 0,6 s), placement ≥ 0,35 ; compressions : 5/série, appui ≥ 0,4 s (profonde à 0,9 s), 1 toutes les 2 s ± 0,6 s, relâchement ≥ 0,4 s, placement ≥ 0,35, expulsion au 5e appui valide ; issue `Conscious` ; respiration 10 s à ≤ 1,6 m ; message : lieu, victime, état, gestes (réponse juste + distracteur) |
| `SharedScoreConfig` | réussite ≥ 70/100 ; 4 compétences ; post-test ≥ 80 % ; émetteur du badge (`issuerUrl` à remplacer par votre domaine) |
| `Competency_*` | Réactivité 20/12, Précision 30/18, Ordre 30/18, Communication 20/12 (critères au § 9) |
| `Step_1…5` | Reconnaître → Claques → Heimlich → Alerter → Surveiller |
| `Kpi_*` | Complétion ≥ 90 %, Progression ≥ 95 %, Score par compétence ≥ 70 %, Rétention J+30 ≥ 75 %, Remontée LMS ≥ 98 %, Satisfaction ≥ 4,0/5 |
| `PostTest_Etouffement` | 5 QCM (reconnaissance, 1er geste, claques, compressions, conduite après désobstruction) |
| `Settings/HapticProfiles/*` | voir `README_HAPTICS.md` |

## 10. Build Windows

Menu **SafeGestures > 4. Build Windows x64**, ou :

```
"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -quit -projectPath "<projet>" ^
  -executeMethod SafeGestures.Editor.BuildScript.BuildWindows -buildOutput "<projet>\Builds\Windows" -logFile build.log
```

(`Tools\build_windows.bat`). Sortie : `Builds/Windows/SafeGestures.exe`, S00_Boot en scène de démarrage, 1920×1080 **fenêtré**.
Arguments de lancement : `-learnerId`, `-learnerName`, `-sessionToken`, `-xapiEndpoint`, `-xapiUser`, `-xapiPassword`.

## 11. Tests

Window > General > Test Runner, ou `Tools\run_tests.bat`.
- **EditMode** : CompetencyScorer, ProcedureOrderValidator, ChokeQualityMeter, BackBlowValidator, HeimlichValidator, ResultExporter
  (+ PDF, badge, SCORM, xAPI, file chiffrée), SharedScoreEngine.
- **PlayMode** : parcours P1 → P4 → débriefing sur victime factice (score 100), erreurs de position, Heimlich avant claques, variante PLS,
  raccrochage prématuré ; fallback clavier/souris sans manette, branchement/débranchement de manette (InputTestFixture).

## 12. Branchement LMS

Voir `README_LMS.md`. Résumé : JSON local systématique, **xAPI** vers votre LRS (file d'attente chiffrée hors ligne),
**SCORM 1.2** écrit en fichier pour un exécutable natif (API JavaScript joignable uniquement depuis un build WebGL lancé par le LMS).

## 13. Arborescence

```
Assets/
  Scenes/            S00_Boot … S05_PostTest (générées)
  Scripts/           Core, Input, Scenario (+ Sequences), Evaluation, Data, UI, Animations, FirstPerson, Haptics, Voice
  Editor/            Assistant d'installation, pipelines d'import, générateurs (Animators, prefabs, scènes, timelines), build
  Animations/        Controllers/, Apprenant/ (clips main), Timelines/, MIXAMO_MAPPING.md (généré)
  Prefabs/           VictimeEtouffement, Temoin, Formateur, MannequinEtouffement, MainFPS, Apprenant, WorldSpaceHUD, GamepadPromptUI
  Resources/SafeGestures/GameManager.prefab
  UI/                UXML/USS (HUD, AlertDialog, WorldInstructions, Debriefing, PostTest, Accueil, Boot), thème, Panels/
  Data/              Competency_*, Kpi_*, Step_*, ChokeScenarioDefinition, SharedScoreConfig, PostTest_Etouffement
  StreamingAssets/   keywords.json, lms_config.json, Schemas/, Audio/
  Settings/          SG_PostProcess, HapticProfiles/, SafeGesturesSetup
  Tests/             EditMode/, PlayMode/
  ThirdParty/        HospitalAssets/, Mixamo/, Hand/ (copiés depuis vos téléchargements)
  Plugins/WebGL/     ScormBridge.jslib
Tools/               GenerateVoiceOver.ps1, install_assets.bat, build_windows.bat, run_tests.bat
```

## 14. Points pédagogiques et choix de conception

- **PLS** : elle ne concerne qu'une victime **inconsciente qui respire**. Le scénario imposé (victime consciente après expulsion) ne la demande donc
  pas ; la règle « s'éloigner sans PLS → rouge » est active dans la variante `reliefOutcome = UnconsciousBreathing` de `ChokeScenarioDefinition`
  (testée en PlayMode). Une victime qui perd connaissance **pendant** l'obstruction relève de la RCP (module Arrêt cardiaque), hors périmètre.
- « Retour veineux » (critère issu du massage cardiaque) est interprété ici comme le **relâchement complet entre deux compressions abdominales**.
- Scénario imposé : les claques n'expulsent jamais l'objet ; il sort au **5e appui abdominal valide** (cumulé), en alternant 5 claques / 5 compressions.
- **XR Interaction Toolkit non inclus** : sans casque, ses interactors nécessitent un rig XR simulé qui n'apporterait rien au clavier/manette.
  Le modèle d'interaction reprend sa logique (survol de zone, *select* = appui, *activate* = maintien) dans `GestureRouter` ; une migration
  vers XRI pour la future version VR consiste à remplacer cette source de gestes (`IGestureSource`).
- Les instructions audio DAE ne concernent pas ce scénario ; elles seront ajoutées avec le module Arrêt cardiaque.
