# Licences des assets tiers

> Ce document n'est pas un avis juridique. Vérifiez les conditions exactes sur la page de chaque asset avant toute diffusion du simulateur.

## 1. HospitalAssets — « Free Modular 3D hospital environment » (MadDuck / maddgameart)

- Usage **commercial et non commercial autorisé**, **modification autorisée**.
- **Interdit** : revendre ou redistribuer les modèles/textures en tant qu'asset (pack, dépôt public, archive téléchargeable).
- **Crédit non obligatoire mais apprécié** → crédit affiché dans l'écran Accueil > Crédits : « Environnement hospitalier : Free Modular 3D hospital environment — MadDuck (maddgameart) ».
- Conséquence projet : `Assets/ThirdParty/HospitalAssets/` est exclu du dépôt Git ; chaque membre de l'équipe l'importe depuis son téléchargement.

## 2. Main réaliste — CGTrader (item 3670422)

Je n'ai pas pu ouvrir la page de téléchargement (accès réservé au compte). **À vérifier sur la page du produit** (encart « License ») :

| Si la licence est… | Usage dans SafeGestures | Attribution | Redistribution |
|---|---|---|---|
| **Royalty Free** (cas le plus fréquent, y compris pour les modèles gratuits) | Autorisé, y compris commercial, à condition que le modèle soit **intégré** au produit et que des tiers ne puissent pas le récupérer seul | Non requise (crédit facultatif) | Interdite (fichier brut, archive, dépôt public) |
| **Royalty Free, No AI** | Idem, mais interdiction d'utiliser le modèle pour entraîner une IA | Non requise | Interdite |
| **Editorial** | Usage éditorial uniquement : **ne convient pas** à un produit de formation diffusé | — | Interdite |
| **Creative Commons** (certains modèles gratuits) | Selon la variante : CC-BY impose l'attribution, CC-BY-NC interdit l'usage commercial | Selon la variante | Selon la variante |

À compléter après vérification : **Auteur :** ________ **Licence :** ________ **Date de vérification :** ________

Mesure prise dans le build : le modèle est empaqueté dans les données Unity (non extractible tel quel par l'utilisateur final), ce qui répond
à l'exigence « intégré au produit » de la licence Royalty Free.

## 3. Mixamo (Adobe)

- Personnages et animations utilisables **gratuitement, y compris commercialement**, dans des projets (jeux, films, formations), sans redevance.
- **Pas d'attribution obligatoire** (crédit « Adobe Mixamo » affiché par courtoisie dans Crédits).
- **Interdit** : redistribuer ou revendre les fichiers Mixamo en tant que tels (bibliothèque de personnages/animations, pack d'assets).
- Un compte Adobe est nécessaire pour télécharger ; les conditions d'utilisation Adobe s'appliquent.

## 4. Contenus pédagogiques

Les messages, QCM et barèmes sont rédigés d'après les recommandations PSC1 / SST (obstruction totale des voies aériennes de l'adulte).
L'attestation générée précise qu'elle **ne remplace pas** le certificat PSC1 / SST délivré par un organisme habilité.

## 5. Obligations récapitulées

| Asset | Attribution | Dans le dépôt | Dans le build |
|---|---|---|---|
| MadDuck | appréciée (faite) | non | oui (intégré) |
| CGTrader | selon licence (à vérifier) | non | oui (intégré) |
| Mixamo | non requise (faite) | non | oui (intégré) |
