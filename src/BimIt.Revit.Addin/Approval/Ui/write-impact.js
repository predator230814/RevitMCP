// Both local surfaces use the same text-only review. No action or session data is read here.
function impactLine(parent, tag, text, style) {
  const node = document.createElement(tag);
  node.className = style || "";
  node.textContent = text;
  parent.appendChild(node);
  return node;
}

function impactPair(parent, heading, before, after) {
  const box = impactLine(parent, "div", "", "impact-change");
  impactLine(box, "strong", heading);
  const values = impactLine(box, "div", "", "impact-values");
  for (const [label, value] of [["Avant", before], ["Après", after]]) {
    const cell = impactLine(values, "div", "", "impact-cell");
    impactLine(cell, "span", label);
    impactLine(cell, "bdi", value);
  }
}

// Script labels are free text. Keep the original claim and never use it to scope a measurement.
function parameterScope(rows) {
  const parameters = rows.filter(row => /^(paramètre( modifié| de type| du type| d['’]occurrence| d['’]instance)?|type parameter|instance parameter|parameter)$/i.test(row.label));

  const typeSuffix = /\s*\((?:paramètre de )?type(?:\s*;\s*paramètre partagé)?\)$/i;
  const type = parameters.some(row => /\btype\b/i.test(row.label) || typeSuffix.test(row.value));
  const instanceSuffix = /(?:\s*\((?:instance|occurrence)\)| d['’](?:instance|occurrence)(?: \(intégré\))?)$/i;
  const instance = parameters.some(row => /\b(instance|occurrence)\b/i.test(row.label) || instanceSuffix.test(row.value));
  return { parameters, type, instance, typeSuffix, instanceSuffix };
}

function showParameterProposal(parent, rows, measured) {
  const { parameters, type, instance, typeSuffix, instanceSuffix } = parameterScope(rows);
  if (!parameters.length) return;
  const caption = row => row.label + " · " + row.value;
  const targets = rows.filter(row => /^(type( conservé| \(nom conservé\))?|élément( ciblé)?|occurrence|luminaire( sélectionné)?)$/i.test(row.label));
  const target = targets[0];
  const parameter = parameters[0];
  const name = parameter.value.replace(type ? typeSuffix : instanceSuffix, "");
  const scoped = /^(paramètre( modifié)?|parameter)$/i.test(parameter.label) && type !== instance;
  const title = scoped
    ? (type ? "Paramètre de type" : "Paramètre d’occurrence") + " · " + name
    : caption(parameter);
  const heading = target ? target.value + " · " + title : title;
  const before = rows.filter(row => /^(valeur actuelle|valeur précédente|valeur avant|avant|before|current value|previous value)$/i.test(row.label));
  const after = rows.filter(row => /^(valeur proposée|nouvelle valeur|valeur après|après|after|new value)$/i.test(row.label));
  const combined = rows.filter(row => /^valeur$/i.test(row.label));
  const pair = !before.length && !after.length && combined.length === 1 && /^[^→]+ → [^→]+$/.test(combined[0].value)
    ? combined[0].value.split(" → ") : null;
  // A shared scope alone cannot identify a parameter. Keep ambiguous or conflicting claims visible.
  if (parameters.length === 1 && type !== instance) {
    const matches = measured.filter(row => !row.technical &&
      (type ? row.field === "TypeMark" : row.field === "Comments" || row.field === "Mark") &&
      row.property === name);
    if (matches.length === 1) {
      const row = matches[0];
      const sameTarget = targets.every(item => row.subject === row.category + " « " + item.value + " »");
      const agrees = (claims, value) => !claims.length ||
        (claims.length === 1 && value === "« " + claims[0].value + " »");
      const sameValues = pair
        ? row.before === "« " + pair[0] + " »" && row.after === "« " + pair[1] + " »"
        : !combined.length && agrees(before, row.before) && agrees(after, row.after);
      if (sameTarget && sameValues) return;
    }
  }
  const box = impactLine(parent, "div", "", "impact-proposal");
  impactLine(box, "strong", "Proposition du script · non vérifiée");
  if (parameters.length !== 1) {
    impactLine(box, "div", "Plusieurs paramètres proposés. Voir les détails.");
    return;
  }
  if (before.length === 1 && after.length === 1 && !combined.length) {
    impactPair(box, heading, before[0].value, after[0].value);
  } else if (pair) {
    impactPair(box, heading, pair[0], pair[1]);
  } else {
    impactLine(box, "div", heading);
    for (const row of [...before, ...after, ...combined]) impactLine(box, "div", caption(row));
  }
  if (type && !instance) {
    impactLine(box, "div", "Ce paramètre s’applique à toutes les occurrences du type.");
  }
}

function showMeasuredGroups(parent, rows) {
  const groups = new Map();
  for (const row of rows) {
    if (row.technical) continue;
    const key = JSON.stringify([row.category, row.field]);
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(row);
  }
  if (!groups.size) return;
  let labelled = false;
  const scope = { Comments: "Occurrence", Mark: "Occurrence", TypeMark: "Type" };
  const ordered = [...groups.values()].sort((a, b) => Number(!!scope[b[0].field]) - Number(!!scope[a[0].field]));
  for (const group of ordered) {
    const row = group[0];
    if (row.field === "TagText" && group.length > 1) {
      impactLine(parent, "p", "Le texte de plusieurs étiquettes change dans l’aperçu.", "impact-scope");
      continue;
    }
    if (!labelled) {
      impactLine(parent, "p", "Mesuré dans l’aperçu", "impact-scope");
      labelled = true;
    }
    const subject = group.length === 1 ? row.subject : row.category;
    const heading = [subject, scope[row.field], row.property].filter(Boolean).join(" · ");
    if (row.field === "TagHead" || row.field === "Position") {
      const movement = row.movement && group.every(item => item.movement === row.movement);
      impactLine(parent, "p", heading + (movement ? " · " + row.movement : " · déplacement mesuré"));
    } else if (group.every(item => item.before === row.before && item.after === row.after)) {
      impactPair(parent, heading, row.before, row.after);
    } else {
      impactLine(parent, "p", heading + " · valeurs distinctes dans les détails");
    }
  }
}

function showOperation(parent, review) {
  if (review.proposedOperation) {
    const proposal = impactLine(parent, "div", "", "impact-proposal");
    impactLine(proposal, "div", "Proposition du script · non vérifiée", "impact-scope");
    const heading = impactLine(proposal, "h2", "", "impact-operation");
    impactLine(heading, "bdi", review.proposedOperation);
  }
  if (review.deletedCount > 0) {
    const partial = review.incomplete ? "Aperçu partiel · " : "";
    if (review.proposedOperation && review.unidentifiedDeletionsOnly) {
      impactLine(parent, "strong", partial + "Portée des suppressions à confirmer.", "impact-note");
    } else {
      const label = "Suppressions détectées dans l’aperçu.";
      impactLine(parent, "strong", partial + label + " " + (review.deletionScope || "Leur portée est inconnue."), "impact-alert");
    }
  } else if (review.incomplete) {
    impactLine(parent, "p", "Aperçu partiel · voir les limites dans les détails", "impact-note");
  }
}

function impactDisclosure(parent, title) {
  const section = document.createElement("details");
  impactLine(section, "summary", title);
  parent.appendChild(section);
  return section;
}

function showImpactEvidence(parent, review) {
  const rows = review.measuredRows || [];
  if (rows.length) {
    const section = impactDisclosure(parent, "Différences mesurées dans l’aperçu (" + rows.length + ")");
    if (review.incomplete) {
      impactLine(section, "p", "Ce nombre couvre uniquement les différences relevées sur les éléments examinés.", "impact-scope");
    }
    for (const row of rows) impactPair(section, row.label, row.before, row.after);
  }
}

function showImpactWarnings(parent, review) {
  for (const warning of review.warnings || []) {
    impactLine(parent, "p", "Avertissement du script · " + warning, "impact-alert");
  }
  if (review.createdCount > 0 && !review.creationProposed) {
    impactLine(parent, "p", "Créations détectées dans l’aperçu. Vérifiez les éléments concernés dans les détails.", "impact-alert");
  }
}

function renderWriteImpact(parent, review, details, bullets) {
  const rows = review.measuredRows || [];
  if (details) {
    impactLine(parent, "p", "Aperçu Revit · créations " + review.createdCount +
      " · notifications de modification " + review.modifiedCount + " · suppressions " + review.deletedCount);
    showImpactEvidence(parent, review);
    const notes = [...(review.technicalLines || []), ...(review.coverage || [])];
    if (notes.length) {
      const section = impactDisclosure(parent, "Limites de la comparaison");
      for (const note of notes) impactLine(section, "p", note, "impact-scope");
    }
    return;
  }

  showOperation(parent, review);
  showImpactWarnings(parent, review);
  if (!review.noAction) showParameterProposal(parent, review.proposedRows || [], rows);
  showMeasuredGroups(parent, rows);
  if (!review.createdCount && !review.deletedCount && !rows.some(row => !row.technical)) {
    if (review.primaryLines?.length) {
      bullets(parent, review.primaryLines);
    } else {
      impactLine(parent, "p", review.incomplete
        ? "Revit a signalé une activité sans effet confirmé. Consultez les détails."
        : "Aucune autre différence mesurée sur les champs comparés.");
    }
  }
  if (review.rollbackLine) impactLine(parent, "p", review.rollbackLine, "impact-status");
}

// Only the host's applied phase reaches this renderer. The topic describes
// the operation without asserting a readback of any value or object identity.
function appliedTopic(message) {
  const review = message.preview;
  if (!review) return "Opération terminée dans Revit.";
  if (review.deletedCount) return review.createdCount ? "Mise à jour du modèle." : "Suppression dans le modèle.";
  if (review.createdCount) return message.creationTopic || "Ajout au modèle Revit.";
  const rows = (review.measuredRows || []).filter(row => !row.technical);
  if (rows.length && rows.every(row => row.field === "Comments")) {
    const subject = rows[0].subject;
    return rows.length === 1 && subject && subject.length <= 80
      ? "Mise à jour des commentaires · " + subject : "Mise à jour des commentaires.";
  }
  if (rows.length && rows.every(row => row.field === "TagText")) return "Mise à jour des étiquettes.";
  if (rows.length === 1 && rows[0].property) return "Mise à jour · " + rows[0].property;
  return "Mise à jour du modèle Revit.";
}

function renderAppliedImpact(parent, message, bullets) {
  const review = message.preview;
  impactLine(parent, "p", appliedTopic(message));
  if (review?.deletedCount) {
    impactLine(parent, "strong", "Suppressions constatées à l’application. " +
      (review.deletionScope || "Leur portée est inconnue."), "impact-alert");
  }
  if (review) {
    showImpactWarnings(parent, review);
    const scope = parameterScope(review.proposedRows || []);
    if ((scope.type && !scope.instance) || review.measuredRows?.some(row => row.field === "TypeMark")) {
      impactLine(parent, "p", "Un paramètre de type concerne toutes les occurrences du type.", "impact-alert");
    }
  }
  const extra = impactDisclosure(parent, "Détails techniques Revit");
  if (!review) {
    bullets(extra, message.lines || []);
    return;
  }
  if (review.incomplete) {
    impactLine(extra, "p", "Aperçu partiel · voir les limites de la comparaison", "impact-scope");
  }
  impactLine(extra, "p", "Résultat fonctionnel non vérifié · propriétés non revérifiées après application.", "impact-scope");
  impactLine(extra, "p", "Décompte vérifié · créations " + review.createdCount + " · suppressions " + review.deletedCount);
  renderWriteImpact(extra, review, true);
  if (review.verifiedRows?.length || review.targets?.length) {
    const names = impactDisclosure(extra, "Noms relevés dans l’aperçu");
    for (const row of review.verifiedRows || []) impactLine(names, "p", row.label + " · " + row.value);
    bullets(names, review.targets || []);
  }
  if (review.proposedOperation || review.proposedRows?.length) {
    const claims = impactDisclosure(extra, "Détails proposés par le script · non vérifiés");
    if (review.proposedOperation && !review.proposedRows?.some(row => row.value === review.proposedOperation)) {
      impactLine(claims, "p", review.proposedOperation);
    }
    for (const row of review.proposedRows || []) impactLine(claims, "p", row.label + " · " + row.value);
  }
  bullets(impactDisclosure(extra, "Vérifications et notifications Revit"), message.lines || []);
}
