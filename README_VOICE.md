# Commandes vocales

## Principe

- **Appuyer pour parler** : maintenir **V** (clavier) ou **LB** (manette). L'écoute continue 0,8 s après le relâchement.
- **Tout est local** : `KeywordSpotter` utilise le moteur de reconnaissance vocale de Windows (`UnityEngine.Windows.Speech.KeywordRecognizer`),
  restreint aux phrases du dictionnaire. Aucun audio ne quitte le poste, aucun service cloud.
- Prérequis Windows : langue de reconnaissance vocale **Français (France)** installée (Paramètres > Heure et langue > Voix) et micro autorisé
  pour les applications de bureau. La langue reconnue est celle de la reconnaissance vocale Windows, pas celle du dictionnaire.

## Dictionnaire (`Assets/StreamingAssets/keywords.json`)

```json
{ "version": 1, "language": "fr-FR", "minimumConfidence": "Medium", "pushToTalkReleaseDelay": 0.8,
  "commands": [ { "id": "call_15", "label": "Appeler le 15 (SAMU)", "phrases": ["appelle le quinze", "appelez le samu"] } ] }
```

| Identifiant | Exemples de phrases | Effet |
|---|---|---|
| `call_15` | « appelle le quinze », « appelez le SAMU » | ouvre le téléphone et compose le 15 (compte comme **appel vocal**) |
| `call_112` | « appelle le cent douze » | compose le 112 |
| `call_help` | « appelle les secours » | ouvre le téléphone sur le choix du numéro |
| `msg_lieu`, `msg_victime`, `msg_etat`, `msg_gestes` | « je suis à l'hôpital », « un homme adulte », « il respire », « j'ai fait des claques dans le dos » | dicte l'élément du message au régulateur |
| `talk_reassure` | « je reste avec vous », « les secours arrivent » | parler à la victime (P4) |
| `instruct_witness` | « prévenez l'accueil », « allez chercher de l'aide » | consigne au témoin (toutes phases) |
| `hang_up` | « je raccroche » | raccrocher (refusé avant l'arrivée des secours) |

Écrivez les nombres **en toutes lettres** (« quinze », « cent douze ») : le moteur reconnaît des mots. On peut ajouter des variantes sans
recompiler (redémarrer le simulateur). Seules les commandes du **contexte de la phase** sont acceptées (ex. pas de « je raccroche » en P1),
ce qui limite les faux positifs.

## Seuils de confiance

`minimumConfidence` : `Low` (0,4), `Medium` (0,7, défaut), `High` (0,9). Une phrase reconnue sous le seuil est affichée (« Entendu : … »)
mais ignorée. En salle bruyante, passez à `High` ; avec un micro de casque de mauvaise qualité, `Low` peut être nécessaire.

## Fallback clavier / manette (obligatoire)

Activé automatiquement si la reconnaissance est indisponible (Windows sans reconnaissance vocale, micro absent, build non Windows) ou choisi
à l'accueil (« Utiliser le menu vocal »). Maintenir **V / LB** ouvre alors le **menu vocal** listant les phrases du contexte :
touches **1–4**, flèches + Entrée, croix directionnelle + A, ou clic. Une commande choisie dans ce menu est traitée comme une commande verbale
(elle compte pour le critère « appel vocal ») : le menu simule la parole, il ne la contourne pas. Retour arrière / B ferme le menu.

## Diagnostic

L'accueil indique l'état (« reconnaissance locale Windows active » ou la raison du repli). Le HUD affiche, pendant l'écoute, la dernière phrase
entendue et sa confiance. Le boot journalise un avertissement si la reconnaissance est indisponible.
