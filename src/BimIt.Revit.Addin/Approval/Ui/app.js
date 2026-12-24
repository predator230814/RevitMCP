(function () {
  var idle = document.getElementById("idle");
  var metadata = document.getElementById("review-metadata");
  var createdAt = document.getElementById("created-at");
  var expiresAt = document.getElementById("expires-at");
  var items = document.getElementById("items");
  var approve = document.getElementById("approve");
  var reject = document.getElementById("reject");
  var cancel = document.getElementById("cancel");
  var buttons = [approve, reject, cancel];
  var sessionRef = "";
  var pending = false;
  var noAction = false;

  function setEnabled(enabled) {
    for (var index = 0; index < buttons.length; index++) {
      buttons[index].disabled = !enabled || (noAction && buttons[index] === approve);
    }
  }

  function textLine(label, value) {
    var line = document.createElement("p");
    var name = document.createElement("strong");
    name.textContent = label;
    line.appendChild(name);
    line.appendChild(document.createTextNode(" " + value));
    return line;
  }

  function formatValue(value) {
    if (!value) {
      return "No value";
    }

    if (value.kind === "quantity") {
      return String(value.value) + " (" + value.unitTypeId + ")";
    }

    return String(value.value);
  }

  function clearMetadata() {
    createdAt.textContent = "";
    expiresAt.textContent = "";
    metadata.hidden = true;
  }

  function clearReview() {
    sessionRef = "";
    pending = false;
    items.textContent = "";
    clearMetadata();
    idle.hidden = false;
    setEnabled(false);
  }

  function renderReview(message) {
    noAction = message.reviewKind === "csharp_write" && message.noAction === true;
    sessionRef = typeof message.sessionRef === "string" ? message.sessionRef : "";
    pending = false;
    items.textContent = "";
    createdAt.textContent = "Created " + String(message.createdAt);
    expiresAt.textContent = "Expires " + String(message.expiresAt);
    metadata.hidden = false;
    idle.hidden = true;
    if (message.reviewKind === "csharp_write") {
      renderGeneratedCSharpWrite(message);
      setEnabled(sessionRef.length > 0);
      return;
    }

    if (message.reviewKind === "pattern_mep_placements") {
      renderPatternPlacement(message);
      setEnabled(sessionRef.length > 0);
      return;
    }

    if (message.reviewKind === "mep_device_placements") {
      renderMep(message);
      setEnabled(sessionRef.length > 0);
      return;
    }

    var list = message.items || [];
    for (var index = 0; index < list.length; index++) {
      var item = list[index];
      var article = document.createElement("article");
      var heading = document.createElement("h2");
      heading.textContent = (item.elementName || "") + (item.elementNameTruncated ? "…" : "")
        + " / "
        + (item.categoryName || "")
        + (item.categoryNameTruncated ? "…" : "");
      article.appendChild(heading);
      article.appendChild(textLine("Parameter", (item.parameterName || "") + (item.parameterNameTruncated ? "…" : "")));
      var before = item.before && item.before.hasValue ? formatValue(item.before.value) : "No value";
      article.appendChild(textLine("Current value", before));
      article.appendChild(textLine("Proposed value", formatValue(item.proposed)));
      if (item.dataType && item.dataType.kind) {
        article.appendChild(textLine("Data type", String(item.dataType.kind)));
      }
      items.appendChild(article);
    }

    setEnabled(sessionRef.length > 0);
  }

  function renderGeneratedCSharpWrite(message) {
    var article = document.createElement("article");
    if (!message.proposedOperation) {
      var heading = document.createElement("h2");
      heading.textContent = noAction ? "Aucune modification à approuver" : message.title || "Modification proposée";
      article.appendChild(heading);
    }
    renderWriteImpact(article, message, false, addBulletLines);
    var details = document.createElement("details");
    var detailsSummary = document.createElement("summary");
    detailsSummary.textContent = "Détails techniques Revit";
    details.appendChild(detailsSummary);
    renderWriteImpact(details, message, true);
    addRows(details, message.verifiedRows);
    if (Array.isArray(message.impactLines) && message.impactLines.length) {
      addPlainLines(impactDisclosure(details, "Notifications Revit · effets non confirmés"), message.impactLines);
    }
    addTargetList(details, message);
    if (message.proposedRows && message.proposedRows.length) {
      details.appendChild(textHeading("Détails proposés par le script · non vérifiés"));
      addRows(details, message.proposedRows);
    }
    if (typeof message.linkedLine === "string" && message.linkedLine) {
      var linked = document.createElement("p");
      linked.style.whiteSpace = "pre-line";
      linked.textContent = message.linkedLine;
      details.appendChild(linked);
    }
    if (typeof message.contextLine === "string" && message.contextLine) {
      var context = document.createElement("p");
      context.style.whiteSpace = "pre-line";
      context.textContent = message.contextLine;
      details.appendChild(context);
    }
    article.appendChild(details);

    items.appendChild(article);
  }

  function addBulletLines(parent, lines) {
    if (!Array.isArray(lines) || !lines.length) {
      return;
    }
    var list = document.createElement("ul");
    for (var index = 0; index < lines.length; index++) {
      if (typeof lines[index] !== "string" || !lines[index]) {
        continue;
      }
      var item = document.createElement("li");
      item.textContent = lines[index];
      list.appendChild(item);
    }
    if (list.childNodes.length) {
      parent.appendChild(list);
    }
  }

  function renderGeneratedCSharpWritePhase(message) {
    idle.hidden = true;
    metadata.hidden = true;
    items.textContent = "";
    pending = true;
    setEnabled(false);
    var article = document.createElement("article");
    var phase = typeof message.phase === "string" ? message.phase : "";
    var kicker = document.createElement("p");
    kicker.className = "approval-kicker";
    var heading = document.createElement("h2");
    if (phase === "applying") {
      kicker.textContent = "Application Revit";
      heading.textContent = "Application en cours";
      article.appendChild(kicker);
      article.appendChild(heading);
      addPlainLines(article, message.lines);
    } else if (phase === "applied") {
      kicker.textContent = "Résultat Revit";
      heading.textContent = "Modification appliquée";
      article.appendChild(kicker);
      article.appendChild(heading);
      renderAppliedImpact(article, message, addBulletLines);
    } else {
      kicker.textContent = "Échec Revit";
      var failureTitle = typeof message.title === "string" && message.title
        ? message.title
        : "La modification n'a pas été appliquée";
      heading.textContent = failureTitle;
      article.appendChild(kicker);
      article.appendChild(heading);
      var failureMessage = typeof message.message === "string" ? message.message : "";
      var failureLines = Array.isArray(message.lines) ? message.lines.filter(function (line) {
        return typeof line === "string" && line && line !== failureTitle && line !== failureMessage;
      }) : [];
      addPlainLines(article, failureLines);
      if (failureMessage && failureMessage !== failureTitle) {
        addPlainLines(article, [failureMessage]);
      }
    }
    items.appendChild(article);
  }

  function textHeading(text) {
    var heading = document.createElement("h3");
    heading.textContent = text;
    return heading;
  }

  function addRows(parent, rows) {
    if (!Array.isArray(rows)) {
      return;
    }
    for (var index = 0; index < rows.length; index++) {
      var row = rows[index];
      if (!row || typeof row.label !== "string" || typeof row.value !== "string") {
        continue;
      }
      parent.appendChild(textLine(row.label, row.value));
    }
  }

  function addPlainLines(parent, lines) {
    if (!Array.isArray(lines)) {
      return;
    }
    for (var index = 0; index < lines.length; index++) {
      if (typeof lines[index] !== "string" || !lines[index]) {
        continue;
      }
      var line = document.createElement("p");
      line.textContent = lines[index];
      parent.appendChild(line);
    }
  }

  function addTargetList(parent, message) {
    var targets = Array.isArray(message.targets) ? message.targets : [];
    if (!targets.length) {
      return;
    }
    var block = document.createElement("details");
    var summary = document.createElement("summary");
    summary.textContent = typeof message.targetsLabel === "string" && message.targetsLabel
      ? message.targetsLabel
      : "Afficher la liste";
    block.appendChild(summary);
    var list = document.createElement("ul");
    for (var index = 0; index < targets.length; index++) {
      var item = document.createElement("li");
      item.textContent = String(targets[index]);
      list.appendChild(item);
    }
    block.appendChild(list);
    parent.appendChild(block);
  }

  function renderPatternPlacement(message) {
    var article = document.createElement("article");
    var heading = document.createElement("h2");
    heading.textContent = "Pattern placement";
    article.appendChild(heading);
    article.appendChild(textLine("Targets", String(message.roomCount || 0) + " rooms"));
    article.appendChild(textLine("Devices", String(message.deviceCount || 0)));
    if (message.linkedRoomCount) {
      article.appendChild(textLine("Linked rooms", String(message.linkedRoomCount) + " linked target rooms"));
    }

    var placements = message.placementLabels || [];
    for (var placement = 0; placement < placements.length; placement++) {
      article.appendChild(textLine("Placement", String(placements[placement])));
    }

    var links = message.linkLabels || [];
    if (links.length) {
      article.appendChild(textLine("Architecture link", links.join(", ")));
    }
    var labels = message.roomLabels || [];
    if (labels.length) {
      article.appendChild(textLine("Rooms", labels.join(", ")));
    }

    var lines = message.lines || [];
    for (var index = 0; index < lines.length; index++) {
      var block = document.createElement("p");
      block.style.whiteSpace = "pre-line";
      block.textContent = String(lines[index]);
      article.appendChild(block);
    }

    items.appendChild(article);
  }

  function renderMep(message) {
    var article = document.createElement("article");
    var heading = document.createElement("h2");
    heading.textContent = typeof message.title === "string" ? message.title : "Create MEP devices";
    article.appendChild(heading);
    article.appendChild(textLine("Placement", String(message.placementLabel || "")));
    article.appendChild(textLine("Template", String(message.categoryName || "")));
    article.appendChild(textLine("Family", String(message.familyName || "") + " : " + String(message.typeName || "")));
    if (message.hostName) {
      article.appendChild(textLine("Host", String(message.hostName)));
    }
    article.appendChild(textLine("Level", String(message.levelName || "")));
    var lines = message.placementLines || [];
    for (var index = 0; index < lines.length; index++) {
      article.appendChild(textLine("Placement", String(lines[index])));
    }

    items.appendChild(article);
  }

  function send(type) {
    if (noAction && type === "approveCurrent") return;
    if (!sessionRef || pending || !window.chrome || !window.chrome.webview) {
      return;
    }

    pending = true;
    setEnabled(false);
    window.chrome.webview.postMessage({ type: type, sessionRef: sessionRef });
  }

  function onHostMessage(event) {
    var message = event.data;
    if (!message || typeof message.type !== "string") {
      return;
    }

    if (message.type === "renderReview") {
      renderReview(message);
      return;
    }

    if (message.type === "generatedCSharpWritePhase") {
      renderGeneratedCSharpWritePhase(message);
      return;
    }

    if (message.type === "clearReview" || message.type === "unavailable") {
      clearReview();
      return;
    }

    if (message.type === "actionResult" && message.reviewRemains && sessionRef) {
      pending = false;
      setEnabled(true);
      return;
    }

    if (message.type === "actionResult") {
      clearReview();
    }
  }

  approve.addEventListener("click", function () { send("approveCurrent"); });
  reject.addEventListener("click", function () { send("rejectCurrent"); });
  cancel.addEventListener("click", function () { send("dismissCurrent"); });

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", onHostMessage);
  }

  setEnabled(false);
}());
