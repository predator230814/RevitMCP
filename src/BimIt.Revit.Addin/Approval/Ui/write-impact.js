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
function showParameterProposal(parent, rows, measured) {
  const parameters = rows.filter(row => /^(paramètre( de type| du type| d['’]occurrence| d['’]instance)?|type parameter|instance parameter|parameter)$/i.test(row.label));
  if (!parameters.length) return;
  // Prefer measured parameters. An explicitly different scope still matters.
  const type = parameters.some(row => /\btype\b/i.test(row.label));
  const instance = parameters.some(row => /\b(instance|occurrence)\b/i.test(row.label));
  const hasType = measured.some(row => row.field === "TypeMark");
  const hasInstance = measured.some(row => row.field === "Comments" || row.field === "Mark");
  if ((hasType || hasInstance) && (!type || hasType) && (!instance || hasInstance)) return;
  const box = impactLine(parent, "div", "", "impact-proposal");
  impactLine(box, "strong", "Proposition du script · non vérifiée");
  if (parameters.length !== 1) {
    impactLine(box, "div", "Plusieurs paramètres proposés. Voir les détails.");
    return;
  }
  const caption = row => row.label + " · " + row.value;
  const target = rows.find(row => /^(type( \(nom conservé\))?|élément|occurrence|luminaire sélectionné)$/i.test(row.label));
  if (target) impactLine(box, "div", caption(target));
  const heading = caption(parameters[0]);
  const before = rows.filter(row => /^(valeur actuelle|valeur avant|avant|before|current value)$/i.test(row.label));
  const after = rows.filter(row => /^(valeur proposée|nouvelle valeur|valeur après|après|after|new value)$/i.test(row.label));
  const combined = rows.filter(row => /^valeur$/i.test(row.label));
  if (before.length === 1 && after.length === 1 && !combined.length) {
    impactPair(box, heading, before[0].value, after[0].value);
  } else {
    impactLine(box, "div", heading);
    for (const row of [...before, ...after, ...combined]) impactLine(box, "div", caption(row));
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
  impactLine(parent, "p", "Mesuré dans l’aperçu", "impact-scope");
  const scope = { Comments: "Occurrence", Mark: "Occurrence", TypeMark: "Type" };
  const ordered = [...groups.values()].sort((a, b) => Number(!!scope[b[0].field]) - Number(!!scope[a[0].field]));
  for (const group of ordered) {
    const row = group[0];
    const subject = group.length === 1 ? row.subject : row.category + " (×" + group.length + ")";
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

function renderWriteImpact(parent, review, details, bullets) {
  const rows = review.measuredRows || [];
  if (details) {
    for (const note of [...(review.technicalLines || []), ...(review.coverage || [])]) {
      impactLine(parent, "p", note, "impact-scope");
    }
    for (const row of rows) impactPair(parent, row.label, row.before, row.after);
    return;
  }

  showParameterProposal(parent, review.proposedRows || [], rows);
  showMeasuredGroups(parent, rows);
  const primary = review.primaryLines || [];
  if (primary.length) {
    bullets(parent, primary);
  } else if (!rows.some(row => !row.technical) && !review.incomplete) {
    impactLine(parent, "p", "Aucune autre différence mesurée sur les champs comparés.");
  }
  for (const warning of review.warnings || []) {
    impactLine(parent, "p", "Avertissement du script · " + warning, "impact-alert");
  }
  if (review.incomplete || review.coverage?.length) {
    impactLine(parent, "p", review.incomplete
      ? "Comparaison incomplète. Certains effets restent indéterminés."
      : "Comparaison limitée aux propriétés contrôlées.", review.incomplete ? "impact-alert" : "impact-scope");
  }
  if (review.rollbackLine) impactLine(parent, "p", review.rollbackLine, "impact-status");
}

function renderAppliedImpact(parent, message, bullets) {
  const review = message.preview;
  if (!review) {
    bullets(parent, message.lines || []);
    return;
  }
  impactLine(parent, "p", "Décompte vérifié · créations " + review.createdCount + " · suppressions " + review.deletedCount);
  impactLine(parent, "p", "Aperçu approuvé · propriétés non revérifiées après application", "impact-scope");
  renderWriteImpact(parent, review, false, bullets);
  const extra = document.createElement("details");
  impactLine(extra, "summary", "Détails techniques Revit");
  for (const row of review.measuredRows) impactPair(extra, row.label, row.before, row.after);
  bullets(extra, message.lines || []);
  parent.appendChild(extra);
}
