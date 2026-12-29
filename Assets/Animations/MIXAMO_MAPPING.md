# Correspondance Mixamo générée par l'assistant

## Personnages (With Skin, Rig Humanoid, Avatar créé depuis le modèle)

| Rôle | FBX | Avatar | Animator Controller |
|---|---|---|---|
| Victime | victime.fbx | victimeAvatar | VictimeEtouffement |
| Témoin | temoin.fbx | temoinAvatar | Temoin |
| Formateur / équipe de secours | formateur.fbx | formateurAvatar | Formateur |
| Mannequin d'étouffement | mannequin.fbx | mannequinAvatar | MannequinEtouffement |

## Animations (Without Skin, Humanoid, Avatar copié depuis « victimeAvatar »)

| Animator / état | FBX | Clip | Boucle | Moment du scénario |
|---|---|---|---|---|
| VictimeEtouffement.Idle | idle.fbx | mixamo.com | oui | Début de S03, avant l'étouffement |
| VictimeEtouffement.HoldingThroat | chestpain.fbx | mixamo.com | oui | P1 : la victime porte la main à sa gorge (isHoldingThroat) |
| VictimeEtouffement.Coughing | cough.fbx | mixamo.com | oui | P1 : toux (trigger isCoughing, Timeline 2,5 s) ; P2 : toux après expulsion |
| VictimeEtouffement.Panicking | chestpain.fbx | mixamo.com | oui | P1–P2 : suffocation (isPanicking + isChoking, Timeline 5 s) |
| VictimeEtouffement.HitReact | hit.fbx | mixamo.com | non | P2 : réaction à chaque claque dans le dos (backBlowActive) |
| VictimeEtouffement.Pushed | pushed.fbx | mixamo.com | non | P2 : réaction à chaque compression abdominale (heimlichActive) |
| VictimeEtouffement.Kneeling | kneel.fbx | mixamo.com | non | Fin P2 → P4 : victime affaiblie à genoux (isKneeling) |
| VictimeEtouffement.Unconscious | dying.fbx | mixamo.com | non | Variante : perte de connaissance après expulsion (isUnconscious) |
| VictimeEtouffement.RecoveryPosition | sleeping.fbx | mixamo.com | oui | Variante : PLS (isRecoveryPosition) |
| Temoin.Idle | idle.fbx | mixamo.com | oui | Témoin au repos |
| Temoin.Talking | talking.fbx | mixamo.com | oui | Témoin répondant à la consigne de l'apprenant |
| Temoin.Panic | terrified.fbx | mixamo.com | oui | P1–P2 : témoin paniqué |
| Temoin.LookingAround | lookingaround.fbx | mixamo.com | oui | P4 : témoin attendant les secours |
| Temoin.CallingEmergency | phone.fbx | mixamo.com | oui | Après consigne : le témoin appelle l'accueil |
| Formateur.Idle | idle.fbx | mixamo.com | oui | Formateur au repos (S02, S04) |
| Formateur.Talking | talking.fbx | mixamo.com | oui | S02 consignes ; S03 P4 arrivée des secours ; S04 débriefing |
| Formateur.Clapping | clapping.fbx | mixamo.com | non | S04 : scénario réussi |
| MannequinEtouffement.Neutral | idle.fbx | mixamo.com | oui | S02 : mannequin neutre |
| MannequinEtouffement.ChokingIdle | chestpain.fbx | mixamo.com | oui | S02 : mannequin en état de suffocation |
| MannequinEtouffement.BackBlowReact | hit.fbx | mixamo.com | non | S02 : réaction à la claque |
| MannequinEtouffement.HeimlichReact | pushed.fbx | mixamo.com | non | S02 : réaction à la compression |
| MannequinEtouffement.Relief | kneel.fbx | mixamo.com | non | S02 : expulsion réussie |

L'Animator « Apprenant » (main FPS) utilise les clips générés dans Assets/Animations/Apprenant.
