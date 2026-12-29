# Désinfection des mains — interaction XR

## Démarrage
- Ouvrir le projet existant et la scène `Assets/Scenes/S03_Scenario_Etouffement.unity`.
- Appuyer sur Play. Dans l'éditeur, la scène démarre automatiquement avec le XR Origin et le simulateur si aucun casque n'est actif. Le mode XR sur casque reste accessible normalement depuis l'accueil.
- Démarrer la mission avec A / gâchette (ou bouton gauche dans Game avec le simulateur).

## Geste en casque
1. La station de soins est placée devant et à droite du point de départ, avec un flacon sur le plateau.
2. Saisir le flacon avec le Grip de la manette ou la saisie de la main suivie. Il utilise un vrai `XRGrabInteractable`, un Rigidbody, un BoxCollider et un `Attach_Point`.
3. Maintenir le bec au-dessus de la paume libre (paume tournée vers le bec). Avec la manette qui tient le flacon, presser la gâchette ; avec le suivi des mains, présenter la paume libre sous le bec en maintenant la saisie.
4. Les gouttes de gel tombent sur la paume. Une trace brillante indique le dépôt.
5. Reposer le flacon sur le plateau et le relâcher. Rapprocher les paumes et les frotter réellement l'une contre l'autre : mouvement relatif continu de 20 secondes cumulées dans cette simulation. Une main immobile à côté de l'autre, ou un clic, ne suffit pas.
6. Le gel se répartit sur les deux paumes puis diminue, un retour haptique confirme la fin. La tâche est enregistrée dans le journal de scénario lorsqu'il est actif.

Le chiffre de 20 secondes est un paramètre pédagogique de l'interaction, pas une validation clinique exhaustive de la technique.

## Simulateur XR (sans casque)
Les fichiers Input Actions livrés avec ce projet associent les touches suivantes aux périphériques simulés :
- `[` / `]` : sélectionner la manipulation gauche / droite ; `Tab` : parcourir les périphériques.
- `WASD` : déplacement relatif, `Q/E` : bas/haut, flèches : rotation.
- `G` : Grip ; `T` : gâchette ; `1` : bouton principal A.
- Les gestes simulés de mains utilisent notamment `K` (grab), `M` (pinch), `O` (open). Sur clavier AZERTY, se référer aux positions physiques / indications du simulateur.

Positionner d'abord une main libre, déplacer l'autre vers la bouteille, saisir, placer le bec au-dessus de la paume libre et doser. Puis relâcher le flacon et déplacer une main près de l'autre à plusieurs reprises. L'entrée souris ne valide jamais directement le gel.

## Interface et intégration
- Le HUD, la tablette et les consignes permanentes devant les yeux ne sont plus affichés pendant la mise en situation XR.
- Les décisions indispensables (démarrage, choix, pause, rapport) restent disponibles ; l'écran d'appel est fixé sur le véritable objet téléphone.
- Les modèles gauche/droite XR Hands déjà importés sont référencés dans XrRigConfig. Avec suivi natif, le visualiseur officiel suit les articulations ; avec contrôleurs, les modèles de remplacement suivent les manettes et les doigts se replient à la saisie.
- Les objets sont créés automatiquement à l'exécution, sous le contrôleur de scénario et le rig XR. Aucune création manuelle dans l'inspecteur.

## Vérifications dans Unity
- Console : aucune erreur de compilation.
- Hiérarchie en Play : XR Origin (SafeGestures), XR_Main_Gauche/Droite sous les contrôleurs, XR_Station_Desinfection, XR_Gel, Attach_Point, Pompe_Mobile et Sortie_Gel.
- Saisir/relâcher le flacon, vérifier la physique et les deux mains.
- Appuyer sans paume sous le bec : pas de gel ni validation.
- Déposer du gel, rapprocher les mains sans mouvement : aucune validation.
- Frotter puis vérifier la trace dans le journal/débriefing.
- Tester l'appel et les choix du scénario existant après la désinfection.

La compilation Unity et le test en casque restent nécessaires sur une installation Unity du projet.
