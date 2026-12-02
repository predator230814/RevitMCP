<!-- Historical spike evidence. Superseded for production by ADR-0029 / CAP-0021. -->

# Rapport spike — Approve → apply (C# write)

Branche : `spike/generic-csharp-assistant`  
Périmètre : à partir du prompt « Le preview C# write est maintenant PASS… Dave a cliqué Approve, mais rien ne s'est appliqué… »  
Pas de commit / push / PR dans cette séquence.

## Problème de départ

Le preview C# write était **PASS**. Dave cliquait **Approve**, mais le modèle ne changeait pas.

Cause : l’architecture production (ADR-0010) enregistrait seulement la décision `Approved`, puis attendait un second appel LLM à `revit_apply_csharp_write_spike`.

Pour le workflow BIM-IT Assistant, ce second pas était inacceptable.

## Décision spike (non production)

Pour `ControlledWriteIntentKind.CSharpWriteSpike` seulement :

**Preview → Approve** = appliquer immédiatement exactement ce preview.

- Pas de deuxième approbation
- Pas de deuxième action utilisateur
- Pas de dépendance à un nouveau tour LLM
- Reject / Cancel n’appliquent jamais
- ADR-0010 reste l’architecture production ; le spike expérimente approve-and-apply

## Séquence d’autorité (implémentée)

1. Utilisateur clique Approve (provider Revit-local trusted)
2. Revalidation session + intent + fingerprint
3. Décision `Approved` enregistrée
4. Addin déclenche localement `ApplyApprovedLocally` du même intent
5. Apply consomme l’approbation (mécanisme existant)
6. Stale / freshness revalidés
7. Exactement l’assembly / source previewé est exécuté
8. Une seule transaction : `BIM-IT Generated C# Action`
9. Résultat terminal renvoyé à la carte

Le modèle, le Server et le WebView ne peuvent pas fabriquer une approbation ni fournir un nouveau source à cette étape.

## Failles trouvées et corrigées en live

### 1. Apply fonctionnait, carte Assistant non mise à jour

Après le premier Approve→apply réussi :

- Filtre `Protection incendie - 2h` créé
- 45 gabarits modifiés
- Lien architecture inchangé
- Mais la carte montrait encore **Approve** / « Trusted Revit preview »

Cause : les phases `Applying` / `Applied` étaient postées seulement vers le pane Approval de secours (`_surface`), alors que la review était présentée sur le primary Assistant.

Correctifs :

- Router le dispatch vers la surface présentée (`Primary` vs `Fallback`)
- Conserver l’état terminal Applied/Failed sur la carte Assistant
- Filtrer `actionResult` pour qu’il ne ravive pas Approve

### 2. Résumé preview trop verbeux

Première vue réduite aux puces intentionnelles :

- Créer N filtre(s) de vue
- Modifier N gabarit(s) de vue
- Supprimer … (si applicable)

Critères, apparence, gabarits exclus, lien, rollback, impact indirect → **View details**.

### 3. Apparence filtre = lignes seulement

« En rouge » produisait surtout des couleurs de ligne.

Correctif guidance (skill + blueprint) :

- Défaut = **plein plan + coupe** via `FillPatternElement` `IsSolidFill`
- `SurfaceForeground` + `CutForeground` + couleurs de ligne
- Lignes seules seulement si demandé

Validé live avec prompt explicite « plein en plan et coupe », puis défaut documenté pour les prochains tours.

### 4. Carte Applied incorrecte

- Kicker restait « Trusted Revit preview » → **Résultat Revit**
- « Modification appliquée » en double → un seul titre
- Carte Applying enrichie : dots + barre + étapes lisibles

### 5. Timing « Analyse BIM-IT » trop bas

`1,2 s` venait de `EntryMilliseconds` (corps généré seul).

Correctif : chrono wall-clock de la **tentative de preview réussie** =

- compilation write-spike
- + session Revit preview (transaction group, exécution, capture, rollback, projection, intent)

Ce n’est **pas** le temps LLM / découvertes / réparations antérieures.  
`Application au modèle` reste le wall-clock de l’apply contrôlé.

## Tests ajoutés / étendus (spike)

Couverture principale `CSharpWriteSpikeApproveApplyTests` :

1. Approve → apply automatique  
2. Reject → aucun apply  
3. Cancel → aucun apply  
4. Apply reçoit uniquement l’intent déjà approuvé  
5. Même assembly / source preview ↔ apply  
6. Stale → failure, aucune mutation  
7. Apply réussi → approval consommée, pas de replay  
8. Apply failure → pas de second apply automatique  
9. Une seule transaction réelle (`BIM-IT Generated C# Action`)  
10. UI Preview → Applying → Applied  
11. Primary Assistant reçoit les phases  
12. Durées analyse / apply dans le résumé Applied  

Plus asserts InlineApprovalPresentation / diagnostics skill pour plein plan-coupe et phases UI.

## Validation live (benchmark incendie 2h)

Prompt type :

> Dans le modèle d’architecture lié, trouve les murs dont le paramètre Protection contre l’incendie vaut 2h. Ensuite crée dans le modèle hôte un filtre de vue qui les affiche en rouge (plein en plan et coupe) dans les gabarits de vue compatibles. Montre-moi ce qui sera modifié avant d’appliquer.

Résultats observés :

| Check | Résultat |
| --- | --- |
| Preview PASS | Oui |
| Approve → apply immédiat | Oui |
| Carte Applying visible | Oui |
| Carte Applied « Résultat Revit » | Oui |
| 1 filtre créé | Oui (`Protection incendie - 2h`) |
| 45 gabarits | Oui |
| Plein rouge plan + coupe | Oui (avec prompt / guidance) |
| Lien non modifié | Oui |
| Undo Revit unique disponible | Oui |
| Pas d’Undo avant review Dave | Respecté |

Dernière carte Applied validée live (timings présents ; analyse corrigée ensuite pour wall-clock preview, pas seulement entry généré).

## Fichiers touchés (principaux)

- `ApprovalUiRuntime.cs` — approve→apply spike + routage primary/fallback  
- `CSharpWriteSpikeApproveApply.cs` / `CSharpWriteSpikeService.cs` — apply local + timings  
- `GeneratedWritePreview.cs` — puces primary + résumé Applied  
- `AssistantShell.cs` — publication phases / filtre actionResult  
- `Assistant/Ui/app.js` + `app.css` — cartes Preview / Applying / Applied  
- `Approval/Ui/app.js` — phases cohérentes  
- `ApprovalMessages.cs` — payloads phase  
- `skills/built-in/revit-model-query/SKILL.md`  
- `GitHubCopilotSessionBlueprint.cs`  
- Tests Addin / Assistant associés  
- `NOTES.md` — note expérience approve-and-apply

## Hors scope volontaire

- Pas de changement du comportement write production (paramètres / MEP)  
- Pas de promotion ADR-0010 → approve-and-apply production  
- Pas de stream live méthode-par-méthode de l’API Revit  
- Pas de commit / push / PR  
- UX Applying / Applied gelée après ce polish (sauf fix timing analyse)

## Suite possible (plus tard)

1. Décision d’architecture : promouvoir ou non approve-and-apply hors spike  
2. Étapes Applying réellement peintes avant le blocage thread Revit  
3. Distinguer éventuellement « analyse preview » vs « durée totale du tour Assistant »  
4. Nettoyage modèle de test / Undo contrôlé après validation produit  
