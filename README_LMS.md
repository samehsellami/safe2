# Traçabilité LMS

Le résultat officiel transmis est le **premier passage complet** du scénario (les rejeux d'erreur depuis le débriefing sont marqués
`isReplay` et ne sont jamais transmis). La transmission a lieu **après le post-test** (`GameManager.SubmitFinalResults`).

## 1. JSON d'export (`ResultExporter`)

Écrit dans `%USERPROFILE%\AppData\LocalLow\SafeGestures\SafeGestures\SafeGestures\results\<scenario>_<apprenant>_<date>.json`
(schéma : `StreamingAssets/Schemas/result.schema.json`, exemple : `example_result.json`). Nombres toujours au point décimal (indépendant de la langue de Windows).

```json
{
  "learnerId": "...",
  "sessionToken": "...",
  "scenarioId": "choking_adult",
  "scoreGlobal": 82,
  "scoresParCompetence": { "reactivite": 16, "precision": 26, "ordre": 26, "communication": 14 },
  "duree": 245,
  "erreurs": [ { "code": "POSITION_FRONT", "timestamp": 12.3 }, { "code": "HEIMLICH_FORCE_LOW", "timestamp": 45.1 } ],
  "timestamp": "2026-11-17T10:00:00Z",
  "reussite": true,
  "postTest": { "correct": 5, "total": 5, "ratio": 1.0, "passed": true }
}
```

`reussite` et `postTest` sont deux extensions ajoutées au format demandé (le LMS peut les ignorer). Codes d'erreur : voir `ErrorCatalog.cs`.

Identité : `-learnerId`, `-learnerName`, `-sessionToken` en ligne de commande (lancement par le LMS ou un script), sinon saisie à l'accueil ;
sans jeton, un GUID est généré.

## 2. SCORM 1.2 (`LmsBridgeSCORM`)

| Élément cmi | Valeur |
|---|---|
| `cmi.core.score.raw` / `min` / `max` | score global arrondi / 0 / 100 |
| `cmi.core.lesson_status` | `passed` si réussite (≥ 70 et toutes les compétences au seuil), sinon `failed` |
| `cmi.core.session_time` | durée au format `HH:MM:SS.SS` |
| `cmi.core.exit` | vide (sortie normale) |
| `cmi.suspend_data` | JSON d'export compact ; limité à **4096 caractères** (SCORM 1.2) : les dernières erreurs sont retirées si nécessaire |

**Limite technique importante** : l'API SCORM (`window.API.LMSSetValue…`) est un objet JavaScript du LMS, joignable uniquement par un contenu
**web** lancé dans le navigateur. Un `.exe` Windows ne peut pas l'appeler. Deux modes sont donc fournis :

- **Build Windows (par défaut)** : `FileScormApi` écrit les valeurs dans `…\SafeGestures\lms\scorm_cmi.json`, récupérable par un lanceur /
  connecteur LMS. Pour une remontée automatique depuis le PC, utilisez **xAPI** (ci-dessous) — c'est le canal recommandé.
- **Build WebGL** (si votre LMS doit héberger le module en SCORM) : `WebGLScormApi` + `Assets/Plugins/WebGL/ScormBridge.jslib` appellent
  réellement `LMSInitialize / LMSSetValue / LMSCommit / LMSFinish` (recherche de `API` dans les cadres parents). Le paquet SCORM (imsmanifest.xml
  pointant vers l'`index.html` du build) reste à constituer avec votre outil habituel.

## 3. xAPI 1.0.3 (`LmsBridgeXAPI`)

Configuration sans recompiler : `StreamingAssets/lms_config.json` (ou `-xapiEndpoint`, `-xapiUser`, `-xapiPassword`).

```json
{ "xapiEnabled": true, "xapiEndpoint": "https://lrs.mon-etablissement.fr/xapi/", "xapiUsername": "cle", "xapiPassword": "secret",
  "activityIdBase": "https://safegestures.mon-etablissement.fr/activities", "accountHomePage": "https://lms.mon-etablissement.fr" }
```

Requête : `POST <endpoint>/statements`, en-têtes `X-Experience-API-Version: 1.0.3`, `Content-Type: application/json`, authentification Basic.
Statement envoyé (schéma `Schemas/xapi_statement.schema.json`, exemple `Schemas/example_xapi_statement.json`) :

- `actor` : Agent avec `account { homePage, name = learnerId }` ;
- `verb` : `http://adlnet.gov/expapi/verbs/completed` ;
- `object` : `<activityIdBase>/scenarios/choking_adult`, type `…/activities/simulation` ;
- `result` : `score { raw, min 0, max 100, scaled }`, **`success`**, `completion: true`, `duration` ISO 8601, extensions
  `scores-par-competence`, `erreurs`, `post-test` ;
- `context` : `registration` (= sessionToken s'il s'agit d'un UUID), `platform`, `language`, extension `session-token`.

Ne mettez pas de compte LRS à privilèges élevés dans `lms_config.json` : utilisez une clé « écriture de statements » dédiée au simulateur.

## 4. Mode hors ligne

Chaque statement est d'abord **mis en file d'attente** (`OfflineQueue`) puis envoyé. En cas d'échec réseau ou d'erreur HTTP, il reste en file et
est **rejoué au démarrage suivant et après chaque nouvel envoi**, dans l'ordre. La file est stockée dans les PlayerPrefs
(`HKCU\Software\SafeGestures\SafeGestures`) chiffrée en **AES-256-CBC** (IV aléatoire par écriture), clé dérivée (SHA-256) de l'identifiant
de la machine : cela empêche la lecture ou la modification triviale des résultats, mais ne protège pas contre un attaquant disposant du poste
et du code. Une copie de chaque statement est aussi écrite dans `…\SafeGestures\lms\xapi\<id>.json`.

KPI « Remontée LMS ≥ 98 % » : statements acceptés par le LRS / statements émis (mesuré côté LRS) ; `LmsBridgeXAPI.PendingCount` donne ce qui reste en file. L'écran de résultats du post-test indique si le statement est
envoyé ou en attente.

## 5. Attestation et Open Badges

Si le scénario officiel **et** le post-test (≥ 80 %, `SharedScoreConfig.postTestPassRatio`) sont réussis :
- attestation PDF : `…\certificates\*_attestation.pdf` ;
- badge **Open Badges 2.0** : `…\badges\*_badge.png` avec l'assertion « cuite » dans le PNG (chunk `iTXt` « openbadges ») et l'assertion JSON à côté.
  La vérification « hosted » exige que vous publiiez l'assertion à l'URL indiquée (`<issuerUrl>/assertions/<id>.json`), ainsi que
  `issuer.json` et `badges/choking_adult.json` ; configurez `issuerUrl` dans `Assets/Data/SharedScoreConfig.asset`.
