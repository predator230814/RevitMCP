// Shared by the two trusted local surfaces. Values are text only and have no action handlers.
function renderWriteImpact(parent, review, details, bullets) {
  const rows = Array.isArray(review.measuredRows) ? review.measuredRows : [];
  const visible = rows.filter(row => !row.technical);
  const limit = 3;
  function line(container, tag, text, style) {
    const node = document.createElement(tag);
    node.className = style || "";
    node.textContent = text;
    container.appendChild(node);
    return node;
  }

  function pair(row) {
    const box = line(parent, "div", "", "impact-change");
    line(box, "strong", row.label);
    if (row.movement) {
      line(box, "p", row.movement);
      if (!details) return;
    }
    const values = line(box, "div", "", "impact-values");
    for (const [label, value] of [["Avant", row.before], ["Après", row.after]]) {
      const cell = line(values, "div", "", "impact-cell");
      line(cell, "span", label);
      line(cell, "bdi", value);
    }
  }

  if (details) {
    for (const note of review.technicalLines || []) line(parent, "p", note);
    visible.slice(0, limit).filter(row => row.movement).forEach(pair);
    visible.slice(limit).forEach(pair);
    rows.filter(row => row.technical).forEach(pair);
    return;
  }

  const primary = review.primaryLines || [];
  if (visible.length) {
    visible.slice(0, limit).forEach(pair);
    if (visible.length > limit) {
      line(parent, "p", "Différences supplémentaires dans les détails · " + (visible.length - limit), "impact-alert");
    }
  }
  // Before/after pairs already name the fields. Retain the grouped summary for longer lists.
  const skip = visible.length && visible.length <= limit ? review.measuredHeadlineCount : 0;
  if (primary.length) {
    bullets(parent, primary.slice(skip));
  } else if (review.technicalLines?.length) {
    line(parent, "p", "Revit a signalé une activité technique. Voir les détails.");
  } else {
    bullets(parent, review.impactLines);
  }
  for (const warning of review.warnings || []) {
    line(parent, "p", "Avertissement du script · " + warning, "impact-alert");
  }
  for (const note of review.coverage || []) {
    line(parent, "p", note, "impact-scope");
  }
  if (review.rollbackLine) line(parent, "p", review.rollbackLine, "impact-status");
}
