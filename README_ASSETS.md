# Import des assets tiers

Source : **`C:\Users\sameh\Downloads\Nouveau dossier (39)`** (modifiable dans l'assistant). L'assistant vérifie chaque élément, copie/extrait
uniquement les fichiers utiles, puis écrit le journal détaillé (source exacte, destination, taille) dans `Assets/ThirdParty/IMPORT_LOG.md`.
Les copies sont idempotentes (un fichier de même taille n'est pas recopié).

| Asset | Chemin source attendu | Dossier Unity cible | Licence (résumé) | Date d'import |
|---|---|---|---|---|
| Free Modular 3D hospital environment — FBX | `…\FBX_models_no_textures.zip` (1,4 Mo) ou dossier extrait `FBX_models*` | `Assets/ThirdParty/HospitalAssets/FBX/` | MadDuck : commercial et non commercial, modification autorisée, revente/redistribution comme asset interdite, crédit apprécié | inscrite dans IMPORT_LOG.md |
| idem — textures PBR | `…\blend_file+textures.zip` (205 Mo) ou dossier extrait `blend_file*` | `Assets/ThirdParty/HospitalAssets/Textures/` (+ `Packed/`) | idem | idem |
| Personnages et animations Mixamo | `…\FBX\` (With Skin + Without Skin) | `Assets/ThirdParty/Mixamo/` (arborescence conservée) | Adobe Mixamo (voir README_LICENSES.md) | idem |
| Main réaliste CGTrader (item 3670422) | premier dossier dont le nom contient `hand` (ou `main`), sinon une archive `*hand*.zip` | `Assets/ThirdParty/Hand/` | CGTrader, licence de l'item (à vérifier, voir README_LICENSES.md) | idem |

## Particularités HospitalAssets

- **Seuls les FBX (`FBX_models_no_textures`) et les PNG** sont importés. Les `.blend` et la variante **UE5 `.TGA`** sont ignorés : les normales UE5
  sont au format DirectX (vert inversé) alors qu'Unity attend OpenGL ; les PNG de la version Blender sont au bon format.
- Les modèles Blender ont des **matériaux nommés mais aucune texture appliquée**. Pour chaque matériau, `HospitalImportPipeline` crée un
  **URP Lit** dans `HospitalAssets/Materials/` et choisit le jeu de textures dont le nom correspond au matériau (`TextureSetMatcher` :
  « Wall » ↔ `Wall_BaseColor.png`, `wall-normal.png`…). Cartes reconnues : BaseColor/Albedo/Diffuse, Normal (importée en *Normal map*),
  Roughness + Metallic (fusionnées en une carte *Metallic / Smoothness* : lissé = 1 − rugosité, dans l'alpha), AO, Emission.
  Le matériau est ensuite **remappé** dans l'importeur FBX (*Remapped Materials*).
- Le matériau **« Window » n'a pas de texture** : il devient une **vitre translucide URP Lit** (surface *Transparent*, mélange *Alpha*,
  couleur (0,78 ; 0,88 ; 0,95 ; α 0,22), lissé 0,95, sans écriture de profondeur ni ombre portée, double face).
- Un matériau sans texture correspondante reçoit une couleur unie (signalé en avertissement dans le rapport).
- Colliders générés à l'import (*Generate Colliders*). Échelle : si un mur dépasse 30 m (export en centimètres), *Scale Factor* = 0,01.
- Assemblage : `HospitalLayoutBuilder` classe les modules par nom (floor, wall, door, window, ceiling, bed, cart, autres) et construit un
  **couloir + salle de simulation** (cloison avec porte, fenêtre au fond, lit, chariot, mobilier) à partir des boîtes englobantes, quel que soit
  le pivot des modules. Contrôlez le résultat dans S03 et ajustez à la main si un module est mal orienté : la scène n'est régénérée que si vous
  relancez l'étape 3.

## Particularités Mixamo

Voir `README_MIXAMO.md` (rig, avatars, retargeting, clips requis).

## Particularités de la main CGTrader

- Modèle retenu : le premier `.fbx` (sinon `.obj`) du dossier ; un autre peut être choisi via `Assets/Settings/SafeGesturesSetup.asset` (`handModel`).
- Échelle ramenée à ~19 cm si le modèle est trop grand ou trop petit ; ombres désactivées ; matériaux URP depuis les textures du dossier.
- Rig détecté automatiquement : avec os de doigts → flexion procédurale ; sans rig → animation par transforms (aucune flexion).
- Orientation : ajustez une fois `MainFPS/HandRoot/HandTremble/ModelOffset` (voir README.md § 7).
- Le dossier `Assets/ThirdParty/` est exclu du dépôt Git (`.gitignore`) : ces fichiers ne doivent pas être redistribués.
