const statusLine = document.getElementById("status-line");
const statusText = document.getElementById("status-text");
const statusDot = document.getElementById("status-dot");
const providerTrigger = document.getElementById("provider");
const providerMenu = document.getElementById("provider-menu");
const providerOption = document.getElementById("provider-option");
const selectableProviderId = "github-copilot";

// New user-facing strings use data-copy keys in index.html. This object holds
// the strings the page fills from runtime state. A future fr-CA catalog can
// replace both. This slice does not translate them.
const assistantCopy = {
  copyResponse: "Copy response as Markdown",
  copied: "Copied",
  copyFailed: "Copy failed",
  providerState: {
    not_configured: "Not configured",
    starting: "Starting",
    ready: "Ready",
    unavailable: "Unavailable"
  },
  assistantSession: "Assistant server session: ",
  mcpRegistration: {
    not_configured: "Not registered",
    configured: "Registered",
    outdated: "Update available",
    disabled: "Disabled",
    conflict: "Conflict",
    failed: "Not changed"
  },
  mcpPresence: {
    detected: "Installed",
    not_detected: "Not found"
  },
  mcpActionLabel: {
    register: "Add server",
    update: "Update server"
  },
  mcpDetail: {
    codex_home_invalid: "CODEX_HOME is set but is not a usable directory. BIM-IT did not write a configuration file.",
    unsupported_syntax: "This configuration uses syntax BIM-IT will not rewrite. The file was not changed.",
    duplicate_definition: "This configuration has a duplicate table or key. The file was not changed.",
    file_locked: "The configuration file is in use. It was not changed.",
    concurrent_modification: "The configuration file changed while BIM-IT was reading it. It was not changed.",
    write_failed: "The configuration file could not be replaced. The previous file was left in place.",
    too_large: "The configuration file is too large to edit safely. It was not changed.",
    executable_missing: "BimIt.Revit.Server.exe was not found.",
    executable_rejected: "The server executable could not be verified. No configuration file was written.",
    disabled: "This server is disabled. BIM-IT will not enable it.",
    duplicate_server: "Another server already launches BimIt.Revit.Server.exe. No second entry was added.",
    foreign_command: "The bim-it_revit command is not BimIt.Revit.Server.exe. It was not changed.",
    arguments: "The bim-it_revit arguments are not empty. They were not changed.",
    env: "The bim-it_revit entry has environment settings. They were not changed.",
    environment: "The bim-it_revit environment is not local. It was not changed.",
    read_failed: "The configuration file was not changed.",
    ambiguous: "The bim-it_revit entry is ambiguous. It was not changed.",
    claude_config_ambiguous: "Claude Desktop's configuration file could not be identified. None was changed.",
    claude_home_missing: "Claude Desktop has no configuration file yet. BIM-IT did not create its data folder.",
    cwd: "The bim-it_revit entry has a working directory. It was not changed.",
    transport: "The bim-it_revit entry is not a local command. It was not changed."
  }
};
const attachIcon = `<svg class="attach-icon" viewBox="0 0 24 24" aria-hidden="true"><path fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" d="M14 3.5H7.5A1.5 1.5 0 0 0 6 5v14a1.5 1.5 0 0 0 1.5 1.5h9A1.5 1.5 0 0 0 18 19V8.2L14 3.5z"/><path fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" d="M14 3.5V8h4M12 11.5v5M9.5 14h5"/></svg>`;
const welcome = document.getElementById("welcome");
const timeline = document.getElementById("timeline");
const diagnostics = document.getElementById("diagnostics-panel");
const command = document.getElementById("command");
let commandComposing = false;
const retry = document.getElementById("retry");

const webview = window.chrome && window.chrome.webview;

const workspace = window.createWorkspace?.(message => webview?.postMessage(message));

function post(message) {
  if (message.type === "sendCommand" && workspace) {
    workspace.send(message.text);
    return;
  }
  if (webview) {
    webview.postMessage(message);
  }
}

function chip(label, value, state) {
  const tone = state || value;
  const bad = tone === "unavailable";
  const wait = tone === "starting";
  return `<span class="chip${bad ? " bad" : ""}${wait ? " wait" : ""}">${label}: ${escapeHtml(value)}</span>`;
}

function compactStatus(status) {
  if (status.assistant === "unavailable" || status.mcp === "unavailable") {
    return "Unavailable";
  }
  if (status.assistant === "starting" || status.mcp === "starting" || status.aiProviderState === "starting") {
    return "Starting";
  }
  if (status.aiProviderState === "unavailable") {
    return "AI provider unavailable";
  }
  if (status.mcp === "ready" && status.aiProviderState === "ready") {
    return "Ready";
  }
  return "Connected";
}

function activityLabel(item, turn) {
  if (!item.skill) return escapeHtml(item.label);
  const skill = item.skill;
  const action = skill.file === "SKILL.md" ? "Read Skill" : "Read reference";
  return `<details data-activity-key="file-${turn}-${item.sequence}"><summary>${action} · ${escapeHtml(skill.name)} · ${escapeHtml(skill.file)}</summary>
    <div>Source: ${escapeHtml(skill.source)}<br>Package SHA-256: <code>${escapeHtml(skill.sha256)}</code><br>Truncated: ${skill.truncated ? "Yes" : "No"}</div></details>`;
}

function activityHistory(message, turn) {
  if (!Array.isArray(message.activities)) return "";
  const rows = message.activities.map(item => {
    const phase = item.state === "started" ? "Started" : "Completion observed";
    return `<li><small>${phase}</small> ${activityLabel(item, turn)}</li>`;
  }).join("");
  const limit = message.activityLimitReached ? "<p>Recording limit reached. Later events may be missing.</p>" : "";
  return `<details class="activity-history" data-activity-key="turn-${turn}"><summary>Activities</summary>
    ${rows ? `<ol>${rows}</ol><small>A start alone does not confirm success.</small>` : "<p>No activity events recorded.</p>"}${limit}</details>`;
}

function skillSummary(message) {
  if (!Array.isArray(message.activities)) return "";
  const events = message.activities.filter(item => item.kind === "reading_skill");
  const reads = events.filter(item => item.state === "completed" && item.skill);
  const count = new Set(reads.map(item => item.skill.name)).size;
  const notes = [];
  if (count) notes.push(`${message.activityLimitReached ? "At least " : ""}${count} Skill${count === 1 ? "" : "s"} consulted`);
  if (reads.some(item => item.skill.truncated)) notes.push("Some text was truncated");
  if (message.activityLimitReached) notes.push("Activity record incomplete");
  else if (events.some(item => item.state === "completed" && !item.skill)
      || events.filter(item => item.state === "started").length > reads.length) {
    notes.push(count ? "Some Skill reads unconfirmed" : "No Skill read confirmed");
  }
  return notes.length ? `<p class="used">${notes.join(" · ")}</p>` : "";
}

function transcriptRow(message, turn, diagnostic) {
  const role = message.role === "error" ? "error" : message.role === "user" ? "user" : "assistant";
  const used = diagnostic && message.used ? `<p class="used">${escapeHtml(message.used)}</p>` : "";
  const body = role === "user"
    ? `<p class="plain">${escapeHtml(message.body || "")}</p>`
    : `<div class="rich">${renderAssistantMarkdown(message.body || "")}</div>`;
  const activity = diagnostic ? activityHistory(message, turn) : skillSummary(message);
  const copy = message.role === "assistant" && typeof message.body === "string" && message.body.trim()
    ? `<div class="copy-response">
         <button type="button" class="icon-button" data-copy-turn="${turn}" aria-label="${assistantCopy.copyResponse}" title="${assistantCopy.copyResponse}">
           <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7">
             <rect x="8" y="8" width="12" height="13" rx="2"/><path d="M15 5V4a1 1 0 0 0-1-1H5a2 2 0 0 0-2 2v10a1 1 0 0 0 1 1h1"/>
           </svg>
         </button>
         <span role="status"></span>
       </div>` : "";
  return `<li class="msg ${role}"><h3>${escapeHtml(message.title || "")}</h3>${body}${copy}${used}${activity}</li>`;
}

function bindResponseCopies(messages) {
  for (const button of timeline.querySelectorAll("button[data-copy-turn]")) {
    // Capture only the original Markdown for this snapshot, never rendered or diagnostic text.
    const body = messages[button.dataset.copyTurn].body;
    const status = button.nextElementSibling;
    let reset;
    let pending = false;
    button.addEventListener("click", async event => {
      if (!event.isTrusted || pending) return;
      pending = true;
      window.clearTimeout(reset);
      status.textContent = "";
      try {
        await navigator.clipboard.writeText(body);
        status.textContent = assistantCopy.copied;
      } catch {
        status.textContent = assistantCopy.copyFailed;
      } finally {
        pending = false;
        reset = window.setTimeout(() => { status.textContent = ""; }, 2500);
      }
    });
  }
}

function activityCard(activities, turn, diagnostic) {
  const items = (Array.isArray(activities) ? activities : []).filter((item) => item && typeof item.label === "string" && item.label);
  const current = items.length && items[items.length - 1].state === "started" ? items[items.length - 1] : null;
  const heading = !diagnostic && current ? current.label : "Working";
  let list = "";
  if (diagnostic) {
    const rows = items.filter(item => item.state === "completed")
      .map(item => `<li class="done">${activityLabel(item, turn)}</li>`).join("")
      + (current ? `<li class="current">${escapeHtml(current.label)}</li>` : "");
    if (rows) list = `<ul class="activity-list">${rows}</ul>`;
  }
  return `<li class="msg activity" aria-live="polite"><div class="activity-head"><span class="dots" aria-hidden="true"><i></i><i></i><i></i></span><strong>${escapeHtml(heading)}</strong></div>${list}</li>`;
}

function providerStateLabel(state) {
  if (typeof state === "string" && assistantCopy.providerState[state]) {
    return assistantCopy.providerState[state];
  }
  if (typeof state === "string" && state) {
    return state;
  }
  return assistantCopy.providerState.not_configured;
}

function statusDotState(label) {
  if (label === "Ready") {
    return "ready";
  }
  if (label === "Starting") {
    return "starting";
  }
  if (label === "Connected") {
    return "partial";
  }
  return "unavailable";
}

function renderProvider(status) {
  const providers = Array.isArray(status.providers)
    ? status.providers.filter((item) => item && typeof item.id === "string" && item.id && typeof item.label === "string" && item.label)
    : [];
  const list = providers.length ? providers : [{ id: "github-copilot", label: "GitHub Copilot", active: true }];
  const summary = compactStatus(status);
  const tone = statusDotState(summary);
  statusText.textContent = summary;
  statusDot.dataset.state = tone;
  statusLine.dataset.state = tone;
  const copilot = list.find((item) => item.id === selectableProviderId);
  const copilotState = copilot && typeof copilot.state === "string" ? copilot.state : status.aiProviderState;
  syncComposerProvider(copilot, copilotState);
  const copilotNode = document.getElementById("copilot-status");
  if (copilotNode) {
    const label = providerStateLabel(copilotState);
    copilotNode.textContent = label;
    copilotNode.dataset.state = typeof copilotState === "string" && copilotState ? copilotState : "not_configured";
  }
  const copilotError = document.getElementById("copilot-error");
  if (copilotError) {
    const error = typeof status.providerError === "string" ? status.providerError : "";
    copilotError.hidden = error.length === 0;
    copilotError.textContent = error;
  }
  const mcpNode = document.getElementById("assistant-mcp-status");
  if (mcpNode) {
    mcpNode.textContent = assistantCopy.assistantSession + providerStateLabel(status.mcp);
  }
}

const openActivities = new Set();
function expandedActivities(timeline, conversationId, diagnostic) {
  if (timeline.dataset.conversation !== conversationId) {
    openActivities.clear();
  } else if (timeline.dataset.diagnostic === "true") {
    // A normal-mode snapshot has no disclosures in the DOM. Keep the last diagnostic selection.
    openActivities.clear();
    for (const node of timeline.querySelectorAll("details[data-activity-key][open]")) {
      openActivities.add(node.dataset.activityKey);
    }
  }
  timeline.dataset.conversation = conversationId;
  timeline.dataset.diagnostic = String(diagnostic);
  return openActivities;
}

function render(snapshot) {
  const status = snapshot.status || {};
  renderProvider(status);
  const unavailable = status.assistant === "unavailable" || status.mcp === "unavailable";
  retry.hidden = !unavailable;
  const messages = snapshot.messages || [];
  welcome.hidden = messages.length > 0;
  const diagnostic = status.diagnostics === true;
  document.getElementById("diagnostics").setAttribute("aria-pressed", String(diagnostic));
  const expanded = expandedActivities(timeline, snapshot.conversationId, diagnostic);
  timeline.innerHTML = messages.map((message, turn) => transcriptRow(message, turn, diagnostic)).join("");
  bindResponseCopies(messages);
  const errors = document.getElementById("connection-errors");
  errors.textContent = [status.error, status.providerError].filter(Boolean).join(" · ");
  errors.hidden = !errors.textContent;
  if (diagnostic) {
    const names = (status.toolNames || []).join("\n");
    diagnostics.hidden = false;
    diagnostics.innerHTML = `<div class="status-detail">${[
      chip("Revit / Bridge", status.revitBridge || "unavailable"),
      chip("Assistant", status.assistant || "unavailable"),
      chip("MCP", status.mcp || "unavailable"),
      chip("AI Provider", status.aiProvider || "Not configured", status.aiProviderState)
    ].join("")}</div><pre class="diagnostics-text"></pre>`;
    diagnostics.querySelector(".diagnostics-text").textContent = `Tools: ${status.toolCount ?? 0}\n${names}`;
  } else {
    diagnostics.hidden = true;
    diagnostics.innerHTML = "";
  }
  if (status.busy) {
    timeline.insertAdjacentHTML("beforeend", activityCard(status.activities, messages.length, diagnostic));
  }
  for (const node of timeline.querySelectorAll("details[data-activity-key]")) {
    node.open = expanded.has(node.dataset.activityKey);
  }
  renderSkills(snapshot.skills);
  renderMcpClients(snapshot.mcpClients);
  renderClaudeDesktop(snapshot.claudeDesktop);
  renderGeneratedWrite(snapshot.settings);
  renderAttachment(snapshot.attachment);
  renderApproval(snapshot.approval);
  renderPlacement(snapshot.placementProposal);
  patternTypes = snapshot.patternTypes && typeof snapshot.patternTypes === "object" ? snapshot.patternTypes : {};
  renderPattern(snapshot.patternReview, snapshot.patternPrepared === true);
  syncSettingsChrome();
  workspace?.render(snapshot);
}

let approvalExpanded = false;
let approvalSession = "";

function renderApproval(approval) {
  const node = document.getElementById("approval");
  if (!approval || typeof approval !== "object") {
    node.hidden = true;
    node.innerHTML = "";
    approvalExpanded = false;
    approvalSession = "";
    return;
  }

  if (approval.type === "generatedCSharpWritePhase") {
    renderGeneratedCSharpWritePhase(node, approval);
    return;
  }

  if (approval.type !== "renderReview" || typeof approval.sessionRef !== "string" || !approval.sessionRef) {
    node.hidden = true;
    node.innerHTML = "";
    approvalExpanded = false;
    approvalSession = "";
    return;
  }
  if (approval.sessionRef !== approvalSession) {
    approvalSession = approval.sessionRef;
    approvalExpanded = false;
  }
  const summary = approvalSummary(approval);
  const context = approvalContext(approval);
  node.hidden = false;
  const previewSlot = approval.reviewKind === "csharp_write" ? `<div id="approval-preview" class="approval-preview"></div>` : "";
  const noAction = approval.reviewKind === "csharp_write" && approval.noAction === true;
  const guidance = noAction ? "Fermez cet aperçu avec Reject ou Cancel." : approval.reviewKind === "csharp_write"
    ? "Approve this exact preview. BIM-IT will apply it immediately."
    : "Approve this exact preview. Changes are applied only through the existing controlled apply path.";
  const heading = noAction || (previewSlot && approval.proposedOperation) ? "" : `<p class="approval-summary">${escapeHtml(summary)}</p>`;
  node.innerHTML = `<p class="approval-kicker">Trusted Revit preview</p><h2>${noAction ? "Aucune modification à approuver" : "Approval required"}</h2>${heading}${context ? `<p class="sub">${escapeHtml(context)}</p>` : ""}${previewSlot}<p class="sub">${guidance}</p><button id="approval-details-toggle" type="button">View details</button><div id="approval-details" class="approval-details"${approvalExpanded ? "" : " hidden"}></div><div class="approval-actions"><button id="approval-cancel" type="button">Cancel</button><button id="approval-reject" type="button">Reject</button><button id="approval-approve" type="button">Approve</button></div>`;
  const details = document.getElementById("approval-details");
  const preview = document.getElementById("approval-preview");
  if (preview) {
    fillCSharpPreview(preview, approval);
  }
  fillApprovalDetails(details, approval);
  document.getElementById("approval-details-toggle").addEventListener("click", () => {
    approvalExpanded = !approvalExpanded;
    details.hidden = !approvalExpanded;
  });
  const sessionRef = approval.sessionRef;
  document.getElementById("approval-cancel").addEventListener("click", () => post({ type: "dismissCurrent", sessionRef }));
  document.getElementById("approval-reject").addEventListener("click", () => post({ type: "rejectCurrent", sessionRef }));
  const approveButton = document.getElementById("approval-approve");
  approveButton.disabled = noAction;
  approveButton.addEventListener("click", () => {
    if (noAction) return;
    setApprovalActionsEnabled(false);
    post({ type: "approveCurrent", sessionRef });
  });
}

function renderGeneratedCSharpWritePhase(node, approval) {
  approvalExpanded = false;
  approvalSession = "";
  node.hidden = false;
  const phase = typeof approval.phase === "string" ? approval.phase : "";
  const title = typeof approval.title === "string" && approval.title
    ? approval.title
    : (typeof approval.message === "string" ? approval.message : "BIM-IT");
  const lines = Array.isArray(approval.lines) ? approval.lines.filter((line) => typeof line === "string" && line) : [];
  const message = typeof approval.message === "string" && approval.message && approval.message !== title
    ? approval.message
    : "";

  if (phase === "applying") {
    const steps = lines.length
      ? lines
      : ["Validation de l'approbation", "Application au modèle Revit"];
    const list = steps
      .map((line, index) => `<li class="${index === steps.length - 1 ? "current" : "done"}">${escapeHtml(line)}</li>`)
      .join("");
    node.innerHTML = `<p class="approval-kicker">Application Revit</p><h2 class="approval-phase-title"><span class="dots" aria-hidden="true"><i></i><i></i><i></i></span> Application en cours</h2>${message ? `<p class="sub">${escapeHtml(message)}</p>` : ""}<ul class="activity-list">${list}</ul><div class="approval-progress" aria-hidden="true"><span></span></div>`;
    return;
  }

  if (phase === "applied") {
    node.textContent = "";
    impactLine(node, "p", "Résultat Revit", "approval-kicker");
    impactLine(node, "h2", "Modification appliquée");
    renderAppliedImpact(node, approval, addPreviewBullets);
    return;
  }

  const headingText = typeof approval.title === "string" && approval.title
    ? approval.title
    : "La modification n'a pas été appliquée";
  const distinct = lines.filter((line) => line !== headingText && line !== message);
  const body = distinct.map((line) => `<p class="sub">${escapeHtml(line)}</p>`).join("");
  node.innerHTML = `<p class="approval-kicker">Échec Revit</p><h2>${escapeHtml(headingText)}</h2>${message ? `<p class="sub">${escapeHtml(message)}</p>` : ""}${body}`;
}

function setApprovalActionsEnabled(enabled) {
  ["approval-cancel", "approval-reject", "approval-approve"].forEach((id) => {
    const button = document.getElementById(id);
    if (button) {
      button.disabled = !enabled;
    }
  });
}

function approvalSummary(approval) {
  if (approval.reviewKind === "csharp_write") {
    return approval.title || "Modification proposée";
  }
  if (approval.reviewKind === "mep_device_placements") {
    const count = Array.isArray(approval.placementLines) ? approval.placementLines.length : 0;
    return (approval.title || "Create MEP devices") + " · " + count + (count === 1 ? " device" : " devices");
  }
  if (approval.reviewKind === "pattern_mep_placements") {
    return (approval.title || "Pattern placement") + " · " + String(approval.deviceCount) + " devices · " + String(approval.roomCount) + " rooms";
  }
  const count = Array.isArray(approval.items) ? approval.items.length : 0;
  return count + (count === 1 ? " parameter update" : " parameter updates");
}

function approvalContext(approval) {
  if (approval.reviewKind === "mep_device_placements") {
    return [approval.levelName, approval.typeName].filter((item) => typeof item === "string" && item).join(" · ");
  }
  if (approval.reviewKind === "pattern_mep_placements") {
    return Array.isArray(approval.roomLabels) ? approval.roomLabels.filter((item) => typeof item === "string" && item).join(", ") : "";
  }
  return "";
}

function fillCSharpPreview(parent, approval) {
  parent.textContent = "";
  renderWriteImpact(parent, approval, false, addPreviewBullets);
  document.getElementById("approval-details-toggle").textContent = "Détails techniques Revit";
}

function fillApprovalDetails(details, approval) {
  details.textContent = "";
  if (approval.reviewKind === "csharp_write") {
    renderWriteImpact(details, approval, true);
    addPreviewRows(details, approval.verifiedRows);
    if (Array.isArray(approval.impactLines) && approval.impactLines.length) {
      addPreviewLines(impactDisclosure(details, "Notifications Revit · effets non confirmés"), approval.impactLines);
    }
    addTargetList(details, approval);
    if (approval.proposedRows && approval.proposedRows.length) {
      addPreviewHeading(details, "Détails proposés par le script · non vérifiés");
      addPreviewRows(details, approval.proposedRows);
    }
    addPreviewBlock(details, approval.linkedLine);
    addPreviewBlock(details, approval.contextLine);
    return;
  }
  if (approval.reviewKind === "mep_device_placements") {
    addLine(details, "Placement", approval.placementLabel);
    addLine(details, "Category", approval.categoryName);
    addLine(details, "Family", approval.familyName);
    addLine(details, "Type", approval.typeName);
    addLine(details, "Host", approval.hostName);
    addLine(details, "Level", approval.levelName);
    addLines(details, approval.placementLines);
    return;
  }
  if (approval.reviewKind === "pattern_mep_placements") {
    addLines(details, approval.roomLabels);
    addLines(details, approval.placementLabels);
    addLines(details, approval.linkLabels);
    addLines(details, approval.lines);
    return;
  }
  const items = Array.isArray(approval.items) ? approval.items : [];
  for (const item of items) {
    const article = document.createElement("article");
    addLine(article, "Element", item.elementName);
    addLine(article, "Category", item.categoryName);
    addLine(article, "Parameter", item.parameterName);
    addLine(article, "Before", formatApprovalValue(item.before));
    addLine(article, "Proposed", formatApprovalValue(item.proposed));
    details.appendChild(article);
  }
}

function addPreviewHeading(parent, text) {
  const heading = document.createElement("h3");
  heading.textContent = text;
  parent.appendChild(heading);
}

function addPreviewRows(parent, rows) {
  if (!Array.isArray(rows)) {
    return;
  }
  for (const row of rows) {
    if (!row || typeof row.label !== "string" || typeof row.value !== "string") {
      continue;
    }
    addLine(parent, row.label, row.value);
  }
}

function addPreviewLines(parent, lines) {
  if (!Array.isArray(lines)) {
    return;
  }
  for (const line of lines) {
    if (typeof line === "string" && line) {
      const paragraph = document.createElement("p");
      paragraph.textContent = line;
      parent.appendChild(paragraph);
    }
  }
}

function addPreviewBullets(parent, lines) {
  if (!Array.isArray(lines)) {
    return;
  }
  const list = document.createElement("ul");
  list.className = "approval-bullets";
  for (const line of lines) {
    if (typeof line !== "string" || !line) {
      continue;
    }
    const item = document.createElement("li");
    item.textContent = line;
    list.appendChild(item);
  }
  if (list.childElementCount > 0) {
    parent.appendChild(list);
  }
}

function addPreviewBlock(parent, value) {
  if (typeof value !== "string" || !value) {
    return;
  }
  const paragraph = document.createElement("p");
  paragraph.style.whiteSpace = "pre-line";
  paragraph.textContent = value;
  parent.appendChild(paragraph);
}

function addTargetList(parent, approval) {
  const targets = Array.isArray(approval.targets) ? approval.targets : [];
  if (!targets.length) {
    return;
  }
  const block = document.createElement("details");
  const summary = document.createElement("summary");
  summary.textContent = typeof approval.targetsLabel === "string" && approval.targetsLabel
    ? approval.targetsLabel
    : "Afficher la liste";
  block.appendChild(summary);
  const list = document.createElement("ul");
  for (const target of targets) {
    const item = document.createElement("li");
    item.textContent = String(target);
    list.appendChild(item);
  }
  block.appendChild(list);
  parent.appendChild(block);
}

function addLine(parent, label, value) {
  if (typeof value !== "string" || !value) {
    return;
  }
  const line = document.createElement("p");
  const name = document.createElement("strong");
  name.textContent = label;
  line.appendChild(name);
  line.appendChild(document.createTextNode(" " + value));
  parent.appendChild(line);
}

function addLines(parent, values) {
  if (!Array.isArray(values)) {
    return;
  }
  for (const value of values) {
    if (typeof value === "string" && value) {
      const line = document.createElement("p");
      line.textContent = value;
      parent.appendChild(line);
    }
  }
}

function formatApprovalValue(value) {
  if (!value || typeof value !== "object") {
    return "No value";
  }
  if (value.hasValue === false) {
    return "No value";
  }
  const shown = value.hasValue === true ? value.value : value;
  if (!shown || typeof shown !== "object") {
    return "No value";
  }
  if (shown.kind === "quantity") {
    return String(shown.value) + " (" + String(shown.unitTypeId) + ")";
  }
  if (shown.value === undefined || shown.value === null) {
    return "No value";
  }
  return String(shown.value);
}

function renderPlacement(state) {
  const node = document.getElementById("placement");
  const enabled = state === "ready" || state === "needs_calibration";
  if (!enabled) {
    node.hidden = true;
    node.innerHTML = "";
    return;
  }
  node.hidden = false;
  node.innerHTML = `<h2>Placement proposal</h2><p class="sub">These actions apply to the current proposal. Approve and Reject stay on the trusted approval card. Apply runs only after that approval.</p><div class="pattern-actions"><button id="confirm-axes" type="button">Confirm project axes &amp; preview</button><button id="review-placements" type="button">Review in Revit</button><button id="apply-placements" type="button">Apply approved placements</button></div>`;
  document.getElementById("confirm-axes").addEventListener("click", () => post({ type: "confirmProjectAxesPreview" }));
  document.getElementById("review-placements").addEventListener("click", () => post({ type: "reviewInRevit" }));
  document.getElementById("apply-placements").addEventListener("click", () => post({ type: "applyApprovedPlacements" }));
}

function renderAttachment(attachment) {
  const node = document.getElementById("attachment");
  if (!attachment || !attachment.displayName) {
    node.hidden = true;
    node.innerHTML = "";
    return;
  }
  node.hidden = false;
  node.innerHTML = `<span class="clip" aria-hidden="true">${attachIcon}</span><span class="attachment-copy"><strong>${escapeHtml(attachment.displayName)}</strong><span class="sub">${escapeHtml(attachment.summary || "")}</span></span><button id="remove-attachment" type="button" aria-label="Remove document">Remove</button>`;
  document.getElementById("remove-attachment").addEventListener("click", () => post({ type: "removeDocument" }));
}

const settings = document.getElementById("settings");
const skillBadges = { built_in: "BUILT-IN", custom: "CUSTOM", external: "EXTERNAL" };
let selectedSkill = "";
let generatedWriteEnabled = false;
let generatedWriteBusy = false;

// The host snapshot is the provider state. The page can select only github-copilot.
function syncComposerProvider(copilot, copilotState) {
  if (!providerOption) {
    return;
  }
  const selected = !!(copilot && copilot.active === true);
  providerOption.setAttribute("aria-checked", selected ? "true" : "false");
  providerOption.classList.toggle("is-selected", selected);
  const stateNode = document.getElementById("provider-option-state");
  if (stateNode) {
    stateNode.textContent = providerStateLabel(copilotState);
    stateNode.dataset.state = typeof copilotState === "string" && copilotState ? copilotState : "not_configured";
  }
}

function providerMenuItems() {
  return [providerOption, document.getElementById("provider-manage")].filter((item) => item && !item.hidden);
}

function openProviderMenu() {
  if (!providerMenu.hidden) {
    return;
  }
  providerMenu.hidden = false;
  providerTrigger.setAttribute("aria-expanded", "true");
  const items = providerMenuItems();
  const selected = items.find((item) => item.getAttribute("aria-checked") === "true") || items[0];
  if (selected) {
    selected.focus();
  }
}

function closeProviderMenu(restoreFocus) {
  if (providerMenu.hidden) {
    return;
  }
  providerMenu.hidden = true;
  providerTrigger.setAttribute("aria-expanded", "false");
  if (restoreFocus) {
    providerTrigger.focus();
  }
}

function openSettings() {
  closeProviderMenu(false);
  settings.hidden = false;
  showSettingsPage("general");
  syncSettingsChrome();
  post({ type: "pageReady" });
}

function openAiProviders() {
  closeProviderMenu(false);
  settings.hidden = false;
  showSettingsPage("connections");
  showConnectionsSection("providers");
  syncSettingsChrome();
  const providersTab = document.getElementById("connections-tab-providers");
  if (providersTab) {
    providersTab.focus();
  }
  post({ type: "pageReady" });
}

function syncSettingsChrome() {
  const open = !settings.hidden;
  const approval = document.getElementById("approval");
  const reviewVisible = !!(approval && !approval.hidden);
  document.body.classList.toggle("settings-open", open);
  document.body.classList.toggle("review-pending", open && reviewVisible);
  document.getElementById("main").hidden = open && !reviewVisible;
}

function showSettingsPage(page) {
  reviewedConflictVersion = null;
  const pages = ["general", "skills", "connections"];
  const selected = pages.indexOf(page) >= 0 ? page : "general";
  document.getElementById("settings-general").hidden = selected !== "general";
  document.getElementById("settings-skills").hidden = selected !== "skills";
  document.getElementById("settings-connections").hidden = selected !== "connections";
  pages.forEach((name) => {
    const tab = document.getElementById("settings-tab-" + name);
    const on = name === selected;
    tab.classList.toggle("active", on);
    if (on) {
      tab.setAttribute("aria-current", "page");
    } else {
      tab.removeAttribute("aria-current");
    }
  });
  if (selected === "skills") {
    post({ type: "skills", action: "reload" });
  }
}

function showConnectionsSection(section) {
  const clients = section === "clients";
  document.getElementById("connections-providers").hidden = clients;
  document.getElementById("connections-clients").hidden = !clients;
  const providersTab = document.getElementById("connections-tab-providers");
  const clientsTab = document.getElementById("connections-tab-clients");
  providersTab.classList.toggle("active", !clients);
  clientsTab.classList.toggle("active", clients);
  if (clients) {
    clientsTab.setAttribute("aria-current", "page");
    providersTab.removeAttribute("aria-current");
    post({ type: "mcpClients", action: "refresh" });
    post({ type: "claudeDesktop", action: "refresh" });
    return;
  }
  providersTab.setAttribute("aria-current", "page");
  clientsTab.removeAttribute("aria-current");
}

function renderMcpClients(mcpClients) {
  const registration = document.getElementById("mcp-registration");
  const detail = document.getElementById("mcp-detail");
  const change = document.getElementById("mcp-change");
  const action = document.getElementById("mcp-action");
  if (!registration || !detail || !change || !action) {
    return;
  }
  const view = mcpClients && typeof mcpClients === "object" ? mcpClients : null;
  const state = view && typeof view.registration === "string" ? view.registration : "not_configured";
  const label = assistantCopy.mcpRegistration[state] || assistantCopy.mcpRegistration.not_configured;
  registration.dataset.state = state === "configured" ? "registered" : state;
  registration.textContent = label;
  renderMcpPresence("mcp-chatgpt-presence", view && view.chatgptDesktop);
  renderMcpPresence("mcp-codex-presence", view && view.codex);
  const code = view && typeof view.detail === "string" ? view.detail : "";
  const sentence = code && assistantCopy.mcpDetail[code] ? assistantCopy.mcpDetail[code] : "";
  detail.hidden = sentence.length === 0;
  detail.textContent = sentence;
  const current = view && typeof view.currentPath === "string" ? view.currentPath : "";
  const resolved = view && typeof view.resolvedPath === "string" ? view.resolvedPath : "";
  const currentCwd = view && typeof view.currentCwd === "string" ? view.currentCwd : "";
  const resolvedCwd = view && typeof view.resolvedCwd === "string" ? view.resolvedCwd : "";
  if (state === "outdated" && current && resolved) {
    change.hidden = false;
    let text = "Current command: " + current + ". Update will set the command to " + resolved + ".";
    if (currentCwd && resolvedCwd) {
      text += " Current working directory: " + currentCwd + ". Update will set the working directory to " + resolvedCwd + ".";
    }
    text += " Other settings on this server stay as they are.";
    change.textContent = text;
  } else {
    change.hidden = true;
    change.textContent = "";
  }
  const pathNode = document.getElementById("mcp-path");
  if (pathNode && resolved) {
    pathNode.innerHTML = pathHtml(resolved);
  }
  if (view && view.canRegister === true) {
    action.hidden = false;
    action.dataset.action = "register";
    action.textContent = assistantCopy.mcpActionLabel.register;
  } else if (view && view.canUpdate === true) {
    action.hidden = false;
    action.dataset.action = "update";
    action.textContent = assistantCopy.mcpActionLabel.update;
  } else {
    action.hidden = true;
    action.dataset.action = "";
  }
}

function renderClaudeDesktop(claudeDesktop) {
  const registration = document.getElementById("claude-registration");
  const detail = document.getElementById("claude-detail");
  const change = document.getElementById("claude-change");
  const action = document.getElementById("claude-action");
  const config = document.getElementById("claude-config");
  if (!registration || !detail || !change || !action) {
    return;
  }
  const view = claudeDesktop && typeof claudeDesktop === "object" ? claudeDesktop : null;
  const state = view && typeof view.registration === "string" ? view.registration : "not_configured";
  registration.dataset.state = state === "configured" ? "registered" : state;
  registration.textContent = assistantCopy.mcpRegistration[state] || assistantCopy.mcpRegistration.not_configured;
  renderMcpPresence("claude-presence", view && view.claudeDesktop);
  const code = view && typeof view.detail === "string" ? view.detail : "";
  const sentence = code && assistantCopy.mcpDetail[code] ? assistantCopy.mcpDetail[code] : "";
  detail.hidden = sentence.length === 0;
  detail.textContent = sentence;
  const current = view && typeof view.currentPath === "string" ? view.currentPath : "";
  const resolved = view && typeof view.resolvedPath === "string" ? view.resolvedPath : "";
  if (state === "outdated" && current && resolved) {
    change.hidden = false;
    change.textContent = "Current command: " + current + ". Update will set the command to " + resolved + ". Other settings on this server stay as they are.";
  } else {
    change.hidden = true;
    change.textContent = "";
  }
  const pathNode = document.getElementById("claude-path");
  if (pathNode && resolved) {
    pathNode.innerHTML = pathHtml(resolved);
  }
  if (config) {
    const configPath = view && typeof view.configPath === "string" ? view.configPath : "";
    config.hidden = configPath.length === 0;
    config.innerHTML = configPath.length === 0 ? "" : pathHtml(configPath);
  }
  if (view && view.canRegister === true) {
    action.hidden = false;
    action.dataset.action = "register";
    action.textContent = assistantCopy.mcpActionLabel.register;
  } else if (view && view.canUpdate === true) {
    action.hidden = false;
    action.dataset.action = "update";
    action.textContent = assistantCopy.mcpActionLabel.update;
  } else {
    action.hidden = true;
    action.dataset.action = "";
  }
}

function renderMcpPresence(id, value) {
  const node = document.getElementById(id);
  if (!node) {
    return;
  }
  const detected = value === "detected";
  node.dataset.state = detected ? "detected" : "not_detected";
  node.textContent = detected ? assistantCopy.mcpPresence.detected : assistantCopy.mcpPresence.not_detected;
}

function pathHtml(path) {
  return escapeHtml(path).replace(/[\\/]/g, (mark) => mark + "<wbr>");
}

function renderGeneratedWrite(settingsState) {
  const button = document.getElementById("generated-write-toggle");
  const message = document.getElementById("generated-write-message");
  if (!button || !message) {
    return;
  }
  const state = settingsState && typeof settingsState === "object" ? settingsState : null;
  if (!state || typeof state.generatedWriteEnabled !== "boolean") {
    button.disabled = true;
    return;
  }
  generatedWriteEnabled = state.generatedWriteEnabled === true;
  button.setAttribute("aria-checked", generatedWriteEnabled ? "true" : "false");
  const text = button.querySelector(".switch-text");
  if (text) {
    text.textContent = generatedWriteEnabled ? "ON" : "OFF";
  }
  const available = state.generatedWriteAvailable !== false;
  const error = typeof state.error === "string" ? state.error : "";
  message.hidden = error.length === 0;
  message.textContent = error;
  generatedWriteBusy = false;
  button.disabled = !available;
  button.removeAttribute("aria-busy");
}

function toggleGeneratedWrite() {
  const button = document.getElementById("generated-write-toggle");
  if (!button || generatedWriteBusy || button.disabled) {
    return;
  }
  generatedWriteBusy = true;
  button.disabled = true;
  button.setAttribute("aria-busy", "true");
  post({ type: "setGeneratedWriteEnabled", enabled: generatedWriteEnabled !== true });
}

function closeSettings() {
  reviewedConflictVersion = null;
  settings.hidden = true;
  syncSettingsChrome();
}

function skillBadge(source) {
  const label = skillBadges[source] || "UNKNOWN";
  return `<span class="badge badge-${escapeHtml(source || "unknown")}">${label}</span>`;
}

let skillsState;
// Resolve opens one review of the exact set of copies shown.
let reviewedConflictVersion = null;
let selectedFile;
let selectedDetail;
const skillNames = { ready: "Available", disabled: "Disabled", conflict: "Conflict", invalid: "Invalid", unavailable: "Unavailable" };
let previousSkills;
let skillChanges = new Map();
let removedSkills = [];
let packagesUnchanged = false;
let wizardOpen = false;

function displayName(name) {
  return name.split("-").map(word => word.charAt(0).toUpperCase() + word.slice(1)).join(" ");
}

function provenance(skill) {
  return skill.source === "external" ? "Linked · " + skill.sourceLabel : skill.source === "custom" ? "Local" : "Built-in";
}

function trackSkills(view) {
  const current = new Map(view.skills.map(skill => [skill.key, skill]));
  const uncertain = new Set(view.sources.filter(s => s.status === "unavailable" || s.diagnostic).map(s => s.id));
  skillChanges = new Map();
  removedSkills = [];
  if (previousSkills) {
    for (const [key, skill] of current) {
      const old = previousSkills.get(key);
      if (!old) skillChanges.set(key, "New");
      else if (skill.sha256 && old.sha256 && skill.sha256 !== old.sha256) skillChanges.set(key, "Updated");
    }
    for (const [key, old] of previousSkills) {
      if (current.has(key)) continue;
      if (uncertain.has(old.sourceId)) current.set(key, old);
      else if (view.sources.some(s => s.id === old.sourceId)) removedSkills.push(displayName(old.name));
    }
  }
  packagesUnchanged = !!previousSkills && !uncertain.size && !removedSkills.length && !skillChanges.size
    && current.size === previousSkills.size && [...current.values()].every(skill => skill.sha256 && previousSkills.get(skill.key)?.sha256 === skill.sha256);
  previousSkills = current;
}

function matchingSkills(view, search, status) {
  const query = search.trim().toLowerCase();
  return view.skills.filter(skill => (!status || skill.status === status)
    && [skill.name, displayName(skill.name), skill.description, provenance(skill), skill.sourceLabel]
      .some(value => value.toLowerCase().includes(query)))
    .sort((a, b) => a.name.localeCompare(b.name) || a.sourceLabel.localeCompare(b.sourceLabel));
}

function skillRow(skill) {
  const key = escapeHtml(skill.key);
  const name = escapeHtml(displayName(skill.name));
  const source = escapeHtml(provenance(skill));
  const change = skillChanges.get(skill.key);
  const toggle = skill.status === "conflict"
    ? `<button class="skill-resolve" type="button" data-skill="${key}" aria-label="Resolve conflict for ${name}">Resolve</button>`
    : ["ready", "disabled"].includes(skill.status)
      ? `<button class="switch" type="button" role="switch" aria-label="Enable ${name}, ${source}" aria-checked="${skill.enabled}"
          data-toggle-skill="${key}" data-enabled="${skill.enabled}">
          <span class="switch-track" aria-hidden="true"><span class="switch-thumb"></span></span>
          <span class="switch-text">${skill.enabled ? "On" : "Off"}</span></button>` : "";
  return `<li class="skill-row status-${escapeHtml(skill.status)}">
    <button class="skill-open" type="button" aria-pressed="${skill.key === selectedSkill}" data-skill="${key}">
      <strong>${name}${change ? ` <span class="skill-change">${change}</span>` : ""}</strong>
      <span class="sub skill-description">${escapeHtml(skill.description || skill.diagnostic || "")}</span>
      <span class="sub"><span class="skill-status">${skillNames[skill.status]}</span> · ${source}</span>
    </button>${toggle}
  </li>`;
}

function manageSource(source) {
  const scope = source.kind === "external" ? (source.single ? "Linked Skill" : "Library") : source.kind === "custom" ? "Local" : "Built-in";
  return `<div class="skill-source">
    <strong>${escapeHtml(source.label)}</strong> <span class="sub">${scope} · ${source.status === "unavailable" ? "Unavailable" : source.skillCount}</span>
    ${source.removable ? `<button type="button" class="text-button" data-remove-source="${escapeHtml(source.id)}">Unlink</button>` : ""}
    ${source.diagnostic ? `<p class="skill-diagnostic">${escapeHtml(source.diagnostic)}</p>` : ""}
  </div>`;
}

function selectSkill(key, review = false) {
  if (skillsState.busy) return;
  if (review) {
    reviewedConflictVersion = skillsState.view.skills.find(skill => skill.key === key)?.groupVersion || null;
  }
  selectedSkill = key;
  selectedFile = null;
  selectedDetail = null;
  renderSkillGroups();
  renderSkillDetail();
  document.getElementById("skill-detail").focus();
}

function renderSkillGroups() {
  const node = document.getElementById("skills-list");
  const sources = document.getElementById("skills-sources");
  const view = skillsState?.view;
  if (!view) {
    document.getElementById("skills-count").textContent = "Skills";
    node.innerHTML = sources.innerHTML = "";
    return;
  }
  document.getElementById("skills-count").textContent = view.skills.filter(s => s.status === "ready").length + " available";
  const status = document.getElementById("skills-status").value;
  const matches = matchingSkills(view, document.getElementById("skills-search").value, status);
  const offline = view.sources.filter(s => s.status === "unavailable" || s.diagnostic)
    .map(s => `<p class="skill-diagnostic">${escapeHtml(s.label)} · ${escapeHtml(s.diagnostic || "Temporarily unavailable")}</p>`).join("");
  node.innerHTML = offline + (matches.length ? `<ul class="skills-list">${matches.map(skillRow).join("")}</ul>`
    : offline && status === "unavailable" ? "" : '<p class="sub">No matching Skills.</p>');
  sources.innerHTML = view.sources.map(manageSource).join("") + '<p class="sub">Unlinking leaves files in place.</p>';
  node.querySelectorAll("[data-skill]").forEach(button => {
    button.addEventListener("click", () => selectSkill(button.dataset.skill, button.classList.contains("skill-resolve")));
  });
  node.querySelectorAll("[data-toggle-skill]").forEach(button => {
    button.addEventListener("click", () => post({ type: "skills", action: button.dataset.enabled === "true" ? "disable" : "enable", text: button.dataset.toggleSkill }));
  });
  sources.querySelectorAll("[data-remove-source]").forEach(button => {
    button.addEventListener("click", () => post({ type: "skills", action: "removeSource", text: button.dataset.removeSource }));
  });
}

function conflictPanel(entry, view) {
  if (entry.status !== "conflict") return "";
  const canChoose = !!reviewedConflictVersion && !skillsState.busy;
  const group = view.skills.filter(s => s.name === entry.name && s.status === "conflict");
  return `<section class="skill-panel"><strong>Which copy should stay enabled?</strong>
    <p class="sub">All copies are blocked until you choose one. Other copies will be disabled. Files stay in place.</p>
    ${group.map(s => `<div class="skill-choice">
      <button type="button" data-inspect="${escapeHtml(s.key)}" aria-pressed="${s.key === selectedSkill}">${escapeHtml(provenance(s))}
        <span>${escapeHtml(s.description)}</span></button>
      <button type="button" data-keep="${escapeHtml(s.key)}"${canChoose ? "" : " disabled"}>Keep this</button></div>`).join("")}
    ${!canChoose && !skillsState.busy ? '<p class="skill-diagnostic">Select Resolve to review the current copies.</p>' : ""}
    </section>`;
}

function renderWizard(preview) {
  document.getElementById("skills-wizard").hidden = !wizardOpen;
  document.getElementById("skills-choices").hidden = !!preview;
  document.getElementById("skills-add").setAttribute?.("aria-expanded", String(wizardOpen));
  const panel = document.getElementById("skills-preview");
  panel.hidden = !preview;
  if (!preview) {
    panel.innerHTML = "";
    return;
  }
  const count = preview.items.length;
  const scope = preview.single ? "this Skill" : "library (" + count + ")";
  const title = preview.import ? (preview.single ? "Import this Skill" : "Import one Skill from this library") : "Link " + scope;
  const note = preview.import ? "Copy only the selected Skill. Changes to the original won’t sync."
    : preview.single ? "Only this Skill will be linked. No files copied."
      : "All listed Skills and future Skills directly in this library will be linked. No files copied.";
  panel.innerHTML = `<strong>${count ? title : "Choose another folder"}</strong>${count ? `<p class="sub">${note}</p>` : ""}
    ${preview.problem ? `<p class="skill-diagnostic">${escapeHtml(preview.problem)}</p>` : ""}
    <div class="skill-candidates">${preview.items.map(item => `<label>
      ${preview.import ? `<input type="radio" name="candidate" aria-label="${escapeHtml(displayName(item.name))}" value="${escapeHtml(item.key)}" ${item.problem ? "disabled" : preview.single ? "checked" : ""} />` : ""}
      ${escapeHtml(displayName(item.name))}
      ${item.problem ? `<span class="skill-diagnostic">${escapeHtml(item.problem)}</span>`
        : item.conflict ? '<span class="skill-warning">Name conflict · choose a copy after adding</span>' : ""}
      </label>`).join("")}</div>
    ${preview.token ? `<button type="button" id="skills-confirm" class="skill-primary" ${preview.import && !preview.single ? "disabled" : ""}>
      ${preview.import ? "Import selected Skill" : preview.single ? "Link Skill" : "Link library"}</button>` : ""}`;
  const confirm = panel.querySelector("#skills-confirm");
  panel.querySelectorAll("input").forEach(input => input.addEventListener("change", () => { if (confirm) confirm.disabled = false; }));
  confirm?.addEventListener("click", () => {
    const text = panel.querySelector("input:checked")?.value;
    if (skillsState.busy || (preview.import && !text)) return;
    confirm.disabled = true;
    post({ type: "skills", action: preview.import ? "confirmImport" : "confirmLink", token: preview.token, text });
  });
}

function toggleWizard() {
  if (skillsState?.busy === true) return;
  const token = skillsState?.view?.preview?.token;
  wizardOpen = !wizardOpen;
  if (!wizardOpen && token) post({ type: "skills", action: "cancelPreview", token });
  renderWizard(null);
}

// Keep one bounded preview only while the selected key, package version and ordinal still match.
function reconcileSkillDetail(state, entry) {
  if (!entry || !selectedFile || entry.sha256 !== selectedFile.sha256 || !entry.files[selectedFile.index]
      || state.error || entry.status === "invalid" || entry.status === "unavailable") {
    selectedDetail = null;
    return;
  }
  const detail = state.view.detail;
  if (state.view.isError) selectedDetail = null;
  if (!state.busy && detail?.key === selectedSkill && detail.selector?.index === selectedFile.index
      && detail.selector.sha256 === selectedFile.sha256) {
    selectedDetail = detail.sha256 === entry.sha256 && (!state.view.isError || detail.content == null) ? detail : null;
  }
}

function skillPreview(entry, detail, state) {
  if (!selectedFile) return '<p class="sub">Choose a file to read it here.</p>';
  if (state.error) return '<p class="skill-diagnostic">Preview unavailable. Reload Skills.</p>';
  if (entry.sha256 !== selectedFile.sha256 || !entry.files[selectedFile.index]) {
    return '<p class="skill-diagnostic">The package changed or the file is missing. Choose a file again.</p>';
  }
  if (state.busy) return '<p class="sub">Checking files…</p>';
  if (typeof detail?.content !== "string") {
    return `<p class="skill-diagnostic">${escapeHtml(detail?.message || "Preview unavailable. Select the file again.")}</p>`;
  }
  return `<p class="sub">Read-only · ${escapeHtml(entry.files[selectedFile.index])}</p>
    ${detail.truncated ? '<p class="skill-diagnostic">Truncated. Only the beginning of this file is shown.</p>' : ""}
    <pre class="skill-markdown" tabindex="0">${escapeHtml(detail.content)}</pre>`;
}

function renderSkillDetail() {
  const node = document.getElementById("skill-detail");
  const scroll = node.querySelector(".skill-files")?.scrollTop || 0;
  const entry = skillsState?.view?.skills.find(skill => skill.key === selectedSkill);
  if (entry?.status !== "conflict" || entry.groupVersion !== reviewedConflictVersion || skillsState.error) {
    reviewedConflictVersion = null;
  }
  node.hidden = !selectedSkill;
  if (!entry) {
    node.innerHTML = selectedSkill ? '<p class="skill-diagnostic">Selected Skill unavailable. Reload or choose another Skill.</p>' : "";
    return;
  }
  const files = entry.files.map((label, index) => {
    const active = selectedFile?.sha256 === entry.sha256 && selectedFile.index === index;
    const duplicate = entry.files.indexOf(label) !== entry.files.lastIndexOf(label);
    return `<button type="button" data-file="${index}" aria-pressed="${active}">${escapeHtml(label)}${duplicate ? ` (file ${index + 1})` : ""}</button>`;
  }).join("");
  const readOnly = entry.source === "built_in" ? '<p class="sub">Built-in Skills are read-only and update with BIM-IT releases.</p>' : "";
  node.innerHTML = `<h3>${escapeHtml(displayName(entry.name))} ${skillBadge(entry.source)}</h3>
    ${conflictPanel(entry, skillsState.view)}
    <p class="sub">${escapeHtml(provenance(entry))} · ${skillNames[entry.status]}</p>
    ${entry.diagnostic && entry.status !== "conflict" ? `<p class="skill-diagnostic">${escapeHtml(entry.diagnostic)}</p>` : ""}
    <details class="skill-meta"${node.querySelector(".skill-meta")?.open ? " open" : ""}><summary>Details</summary>
      <code>${escapeHtml(entry.name)}</code>
      <p>${escapeHtml(entry.description)}</p>${readOnly}
      <p class="sub">${entry.source === "external" ? "Linked changes appear on reload or next turn." : entry.source === "custom" ? "Local copy · independent of the original." : ""}</p>
      <p class="sub">Package SHA-256<br><code>${escapeHtml(entry.sha256 || "Unavailable")}</code></p>
    </details>
    ${files ? `<h4>Files</h4><div class="skill-files">${files}</div>${skillPreview(entry, selectedDetail, skillsState)}`
      : '<p class="sub">No validated files available.</p>'}`;
  node.querySelectorAll("[data-inspect]").forEach(button => {
    button.addEventListener("click", () => selectSkill(button.dataset.inspect));
  });
  node.querySelectorAll("[data-keep]").forEach(button => {
    button.addEventListener("click", () => {
      if (button.disabled || skillsState.busy || !reviewedConflictVersion
          || reviewedConflictVersion !== entry.groupVersion) return;
      // Consume the review synchronously, before the host can reply with a newer group.
      reviewedConflictVersion = null;
      node.querySelectorAll("[data-keep]").forEach(choice => { choice.disabled = true; });
      skillsState = { ...skillsState, busy: true };
      selectedSkill = button.dataset.keep;
      selectedFile = selectedDetail = null;
      post({ type: "skills", action: "resolve", text: selectedSkill, token: entry.groupVersion });
    });
  });
  const fileList = node.querySelector(".skill-files");
  if (fileList && selectedFile) fileList.scrollTop = scroll;
  node.querySelectorAll("[data-file]").forEach(button => {
    button.addEventListener("click", () => {
      selectedFile = { sha256: entry.sha256, index: Number(button.dataset.file) };
      selectedDetail = null;
      skillsState = { ...skillsState, busy: true, error: null };
      renderSkillDetail();
      post({ type: "skills", action: "detail", text: selectedSkill, selector: selectedFile });
    });
  });
}

function renderSkills(state) {
  if (!state || JSON.stringify(state) === JSON.stringify(skillsState)) return;
  skillsState = state;
  const view = state.view;
  if (!state.busy) {
    if (view && !state.error && !view.isError && !view.detail && !view.preview && !view.diagnostic) trackSkills(view);
    wizardOpen = Boolean(view?.preview) && !state.error;
    renderWizard(wizardOpen ? view.preview : null);
  }
  const removed = removedSkills.length ? "Removed · " + removedSkills.join(", ") : "";
  const message = view?.reloaded && packagesUnchanged ? "Reloaded · No package changes." : view?.message;
  const notes = [state.busy ? "Working…" : "", state.error, message, view?.diagnostic, removed].filter(Boolean);
  const messageNode = document.getElementById("skills-message");
  messageNode.hidden = notes.length === 0;
  messageNode.className = `skills-message${state.error || view?.isError ? " search-error" : ""}`;
  messageNode.textContent = notes.join(" · ");
  const entry = view?.skills.find(skill => skill.key === selectedSkill);
  reconcileSkillDetail(state, entry);
  renderSkillGroups();
  renderSkillDetail();
}

let selectedRoom = 0;
let patternTypes = {};
const patternQueries = {};
let patternState = { generation: "", selected: [], options: {}, heights: {}, dirty: true };

function renderPattern(review, prepared) {
  const node = document.getElementById("pattern");
  if (!review || !Array.isArray(review.boundary) || !Array.isArray(review.devices)) {
    node.hidden = true;
    node.innerHTML = "";
    selectedRoom = 0;
    patternState = { generation: "", selected: [], options: {}, heights: {}, dirty: true };
    return;
  }
  const rooms = Array.isArray(review.rooms) ? review.rooms : [];
  if (patternState.generation !== review.generation) {
    const suggested = Array.isArray(review.suggestedRooms) ? review.suggestedRooms.filter((index) => rooms[index] && rooms[index].band !== "rejected") : [];
    const options = {};
    const heights = {};
    (review.roles || []).forEach((role) => {
      if (role && role.role && role.suggestedOption) {
        options[role.role] = role.suggestedOption;
      }
    });
    patternState = {
      generation: review.generation || "",
      selected: suggested,
      options,
      heights,
      roleNames: (review.roles || []).map((role) => role && role.role).filter(Boolean),
      dirty: true
    };
  }
  if (selectedRoom >= rooms.length) {
    selectedRoom = 0;
  }
  const counts = `${review.candidateCount || 0} candidate rooms · ${review.highCount || 0} high · ${review.lowerCount || 0} lower · ${review.rejectedCount || 0} rejected`;
  const image = patternImage(review);
  const ready = prepared === true && patternState.dirty !== true;
  const understoodLines = Array.isArray(review.understood) ? review.understood : [];
  const understood = understoodLines.length ? `<section class="understood"><h3>Pattern logic</h3><ul>${understoodLines.map((line) => `<li>${escapeHtml(line)}</li>`).join("")}</ul></section>` : "";
  node.hidden = false;
  node.innerHTML = `<h2>Pattern review</h2>${understood}<p class="sub">${escapeHtml(counts)}</p><div class="pattern-grid"><div class="sheet">${image}${patternSvg(review.boundary, review.entrance, review.devices, true, false)}</div><div class="rooms"><div class="room-list">${rooms.map((room, index) => roomButton(room, index)).join("")}</div><div class="room-preview">${rooms.length ? roomPreview(rooms[selectedRoom]) : "<p>No Revit rooms were compared.</p>"}</div></div></div>${roleConfig(review)}<div class="pattern-actions"><button type="button" id="prepare-pattern">Prepare Revit pattern preview</button><button type="button" id="review-pattern" ${ready ? "" : "disabled"}>Review in Revit</button><button type="button" id="apply-pattern" ${ready ? "" : "disabled"}>Apply approved pattern</button></div>`;
  node.querySelectorAll("[data-room]").forEach((button) => {
    button.addEventListener("click", () => {
      selectedRoom = Number(button.dataset.room);
      renderPattern(review, prepared);
    });
  });
  node.querySelectorAll("[data-target]").forEach((input) => {
    input.addEventListener("change", () => {
      const index = Number(input.dataset.target);
      const selected = new Set(patternState.selected);
      if (input.checked) {
        selected.add(index);
      } else {
        selected.delete(index);
      }
      patternState.selected = [...selected];
      patternState.dirty = true;
      renderPattern(review, prepared);
    });
  });
  node.querySelectorAll("[data-option]").forEach((select) => {
    select.addEventListener("change", () => {
      patternState.options[select.dataset.option] = select.value;
      patternState.dirty = true;
      renderPattern(review, prepared);
    });
  });
  node.querySelectorAll("[data-type-search]").forEach((form) => {
    form.addEventListener("submit", (event) => {
      event.preventDefault();
      const role = form.dataset.typeSearch;
      const input = form.querySelector("input");
      const query = input ? input.value.trim() : "";
      patternQueries[role] = query;
      if (query) {
        post({ type: "searchPatternTypes", action: role, text: query });
      }
    });
  });
  node.querySelectorAll("[data-height]").forEach((input) => {
    input.addEventListener("change", () => {
      patternState.heights[input.dataset.height] = input.value;
      patternState.dirty = true;
      renderPattern(review, prepared);
    });
  });
  document.getElementById("prepare-pattern").addEventListener("click", () => {
    patternState.dirty = false;
    post({ type: "preparePatternPreview", text: patternConfiguration() });
  });
  document.getElementById("review-pattern").addEventListener("click", () => {
    if (!ready) {
      return;
    }
    post({ type: "reviewPatternInRevit" });
  });
  document.getElementById("apply-pattern").addEventListener("click", () => {
    if (!ready) {
      return;
    }
    post({ type: "applyApprovedPattern" });
  });
}

function roomButton(room, index) {
  const incomplete = typeof room.adaptationStatus === "string" && room.adaptationStatus !== "resolved";
  const rejected = room.band === "rejected" || incomplete;
  const checked = patternState.selected.includes(index);
  return `<div class="room-row ${index === selectedRoom ? "selected" : ""}"><label><input type="checkbox" data-target="${index}" ${rejected ? "disabled" : ""} ${checked && !rejected ? "checked" : ""} /> ${escapeHtml(room.band || "rejected")}</label><button type="button" data-room="${index}"><strong>${escapeHtml(room.label || "Room")}</strong><span>${escapeHtml(roomBand(room))}</span></button></div>`;
}

function roleConfig(review) {
  const roles = Array.isArray(review.roles) ? review.roles : [];
  if (!roles.length) {
    return "<p class=\"sub\">No loaded type choices are available yet.</p>";
  }
  const linkedWalls = linkedBoundaryRoles(review);
  return `<div class="roles">${roles.map((role) => {
    const options = roleOptions(role);
    const search = patternTypes[role.role] || null;
    const selected = patternState.options[role.role] || "";
    const height = patternState.heights[role.role] ?? "";
    const linked = linkedWalls.has(role.role);
    const omitted = selected === "omit";
    const choices = [`<option value="">Choose a loaded type</option>`, `<option value="omit" ${omitted ? "selected" : ""}>Omit this role (place nothing)</option>`].concat(options.map((option) => {
      const blocked = linked && option.placementClassification === "one_level_based_hosted";
      return `<option value="${escapeHtml(option.key || "")}" ${option.key === selected ? "selected" : ""} ${blocked ? "disabled" : ""}>${escapeHtml(option.familyName || "")} / ${escapeHtml(option.typeName || "")} · ${escapeHtml(option.placementClassification || "")}${blocked ? " · host walls only" : ""}</option>`;
    }));
    const chosen = options.find((option) => option.key === selected);
    const warning = linked && chosen && chosen.placementClassification === "one_level_based_hosted" ? " · linked walls need a work-plane-based or level-based type" : "";
    return `<section><h3>${escapeHtml(role.role || "")}</h3><p class="sub">${role.familyHint ? "Hint: " + escapeHtml(role.familyHint) : "No family hint"}${role.ambiguous ? " · choose one" : ""}${escapeHtml(warning)}</p><form class="type-search" data-type-search="${escapeHtml(role.role || "")}"><label>Search loaded types <input type="search" maxlength="80" placeholder="Family or type name" value="${escapeHtml(patternQueries[role.role] || "")}" /></label><button type="submit">Search</button></form>${search && search.message ? `<p class="sub${search.isError ? " search-error" : ""}">${escapeHtml(search.message)}</p>` : ""}<label>Loaded type <select data-option="${escapeHtml(role.role || "")}">${choices.join("")}</select></label><label>Mounting height (mm) <input data-height="${escapeHtml(role.role || "")}" type="number" min="0" max="6000" step="1" value="${omitted ? "" : escapeHtml(height)}" ${omitted ? "disabled" : ""} /></label></section>`;
  }).join("")}</div>`;
}

function roleOptions(role) {
  const merged = [];
  const seen = new Set();
  const add = (option) => {
    if (option && typeof option.key === "string" && !seen.has(option.key)) {
      seen.add(option.key);
      merged.push(option);
    }
  };
  (Array.isArray(role.options) ? role.options : []).forEach(add);
  const search = patternTypes[role.role];
  const found = search && search.result && Array.isArray(search.result.options) ? search.result.options : [];
  found.forEach(add);
  return merged;
}

function linkedBoundaryRoles(review) {
  const rooms = Array.isArray(review.rooms) ? review.rooms : [];
  const roles = new Set();
  patternState.selected.forEach((index) => {
    const room = rooms[index];
    if (!room || room.source !== "link" || !Array.isArray(room.devices)) {
      return;
    }
    room.devices.forEach((device) => {
      if (device && device.placement === "boundary" && device.role) {
        roles.add(device.role);
      }
    });
  });
  return roles;
}

function patternConfiguration() {
  const roles = (patternState.roleNames || []).map((role) => {
    const height = patternState.heights[role];
    const option = patternState.options[role] || "";
    if (option === "omit") {
      return { role, option };
    }
    return {
      role,
      option,
      height_mm: height === undefined || height === "" ? null : Number(height)
    };
  });
  return JSON.stringify({ rooms: patternState.selected, roles });
}

function patternImage(review) {
  if ((review.imageMime !== "image/jpeg" && review.imageMime !== "image/png") || typeof review.imageBase64 !== "string" || !/^[A-Za-z0-9+/=]+$/.test(review.imageBase64)) {
    return "";
  }
  return `<img alt="Attached drawing page" src="data:${review.imageMime};base64,${review.imageBase64}" />`;
}

function patternSvg(boundary, entrance, devices, showRoles, flipY) {
  const yOf = (value) => {
    const y = unit(value);
    return flipY ? 1 - y : y;
  };
  const points = boundary.map((point) => `${unit(point.x)},${yOf(point.y)}`).join(" ");
  const labels = [];
  const markers = (devices || []).map((device) => {
    const x = unit(device.x);
    const y = yOf(device.y);
    let label = "";
    if (showRoles) {
      const text = device.role || "";
      const left = x > 0.7;
      let labelY = Math.max(0.04, y - 0.015);
      while (labels.some((placed) => Math.abs(placed.y - labelY) < 0.035 && Math.abs(placed.x - x) < 0.2)) {
        labelY += 0.04;
      }
      labels.push({ x, y: labelY });
      label = `<text x="${left ? x - 0.02 : x + 0.02}" y="${Math.min(0.98, labelY)}"${left ? " text-anchor=\"end\"" : ""}>${escapeHtml(text)}</text>`;
    }
    return `<circle cx="${x}" cy="${y}" r="0.012"></circle>${label}`;
  }).join("");
  const door = entrance ? `<rect x="${unit(entrance.x) - 0.01}" y="${yOf(entrance.y) - 0.01}" width="0.02" height="0.02"></rect>` : "";
  return `<svg viewBox="0 0 1 1" role="img" aria-label="Room pattern">${points ? `<polygon points="${points}"></polygon>` : ""}${door}${markers}</svg>`;
}

function roomPreview(room) {
  const adaptation = `${room.rotationDegrees || 0}°${room.mirrored ? " · mirrored" : ""}`;
  const outline = Array.isArray(room.outline) ? room.outline : [];
  const devices = Array.isArray(room.devices) ? room.devices : [];
  const notes = Array.isArray(room.reasoning) ? room.reasoning : [];
  const reasoning = notes.length ? `<ul class="reasoning">${notes.map((line) => line === "Resolved" || line === "Unresolved" ? `<li class="heading">${escapeHtml(line)}</li>` : `<li>${escapeHtml(line)}</li>`).join("")}</ul>` : "";
  const status = room.adaptationStatus ? ` · adaptation ${escapeHtml(room.adaptationStatus)}` : "";
  return `<p><strong>${escapeHtml(room.label || "Room")}</strong> ${escapeHtml(room.level || "")}</p><p class="sub">geometry ${escapeHtml(room.band || "rejected")} · ${escapeHtml(String(room.score ?? 0))} · ${escapeHtml(adaptation)}${status}${room.reason ? " · " + escapeHtml(room.reason) : ""}</p>${reasoning}${patternSvg(outline, null, devices, true, true)}`;
}

function roomBand(room) {
  const mirror = room.mirrored ? " · mirrored" : "";
  const source = room.source === "link" ? ` · link${room.linkLabel ? " " + room.linkLabel : ""}` : room.source === "host" ? " · host" : "";
  const status = room.adaptationStatus ? ` · ${room.adaptationStatus}` : "";
  return `${room.band || "rejected"} · ${room.rotationDegrees || 0}°${mirror}${source}${status}`;
}

function unit(value) {
  const number = Number(value);
  if (!Number.isFinite(number)) {
    return 0;
  }
  return Math.min(1, Math.max(0, number));
}

function escapeHtml(value) {
  return String(value).replace(/[&<>"']/g, (character) => ({
    "&": "&amp;",
    "<": "&lt;",
    ">": "&gt;",
    "\"": "&quot;",
    "'": "&#39;"
  })[character]);
}

if (webview) {
  webview.addEventListener("message", (event) => {
    const data = typeof event.data === "string" ? JSON.parse(event.data) : event.data;
    if (data && data.type === "snapshot") {
      render(data);
    }
  });
}

document.querySelectorAll("[data-action]").forEach((button) => {
  button.addEventListener("click", () => post({ type: "runQuickAction", action: button.dataset.action }));
});

document.getElementById("new-chat").addEventListener("click", () => post({ type: "newConversation" }));
retry.addEventListener("click", () => post({ type: "retryConnection" }));
document.getElementById("diagnostics").addEventListener("click", () => post({ type: "openDiagnostics" }));
document.getElementById("attach").addEventListener("click", () => post({ type: "attachDocument" }));
providerTrigger.addEventListener("click", () => {
  if (providerMenu.hidden) {
    openProviderMenu();
  } else {
    closeProviderMenu(false);
  }
});
providerTrigger.addEventListener("keydown", (event) => {
  if (event.key === "Escape") {
    if (!providerMenu.hidden) {
      event.preventDefault();
      closeProviderMenu(true);
    }
    return;
  }
  if (event.key !== "ArrowDown" && event.key !== "ArrowUp") {
    return;
  }
  event.preventDefault();
  const opening = providerMenu.hidden;
  if (opening) {
    openProviderMenu();
  }
  if (event.key === "ArrowUp") {
    const items = providerMenuItems();
    const last = items[items.length - 1];
    if (last) {
      last.focus();
    }
  } else if (!opening) {
    const first = providerMenuItems()[0];
    if (first) {
      first.focus();
    }
  }
});
providerMenu.addEventListener("keydown", (event) => {
  const items = providerMenuItems();
  const index = items.indexOf(document.activeElement);
  if (event.key === "Escape") {
    event.preventDefault();
    closeProviderMenu(true);
    return;
  }
  if (event.key === "ArrowDown" || event.key === "ArrowUp" || event.key === "Home" || event.key === "End") {
    event.preventDefault();
    if (!items.length) {
      return;
    }
    const current = index >= 0 ? index : event.key === "ArrowUp" ? 0 : -1;
    const next = event.key === "Home" ? 0
      : event.key === "End" ? items.length - 1
      : event.key === "ArrowDown" ? (current + 1) % items.length
      : (current - 1 + items.length) % items.length;
    if (items[next]) {
      items[next].focus();
    }
    return;
  }
  if (event.key === "Tab") {
    closeProviderMenu(false);
    return;
  }
  if ((event.key === "Enter" || event.key === " ") && items.includes(document.activeElement)) {
    event.preventDefault();
    document.activeElement.click();
  }
});
providerOption.addEventListener("click", () => {
  const id = providerOption.dataset.provider;
  if (id !== selectableProviderId) {
    return;
  }
  post({ type: "selectProvider", action: id });
  closeProviderMenu(true);
});
document.getElementById("provider-manage").addEventListener("click", () => openAiProviders());
document.addEventListener("click", (event) => {
  if (providerMenu.hidden) {
    return;
  }
  const target = event.target;
  if (target instanceof Node && (providerTrigger.contains(target) || providerMenu.contains(target))) {
    return;
  }
  closeProviderMenu(false);
});
document.getElementById("settings-open").addEventListener("click", openSettings);
document.getElementById("settings-close").addEventListener("click", closeSettings);
document.getElementById("settings-dismiss").addEventListener("click", closeSettings);
document.getElementById("settings-tab-general").addEventListener("click", () => showSettingsPage("general"));
document.getElementById("settings-tab-skills").addEventListener("click", () => showSettingsPage("skills"));
document.getElementById("settings-tab-connections").addEventListener("click", () => showSettingsPage("connections"));
document.getElementById("connections-tab-providers").addEventListener("click", () => showConnectionsSection("providers"));
document.getElementById("connections-tab-clients").addEventListener("click", () => showConnectionsSection("clients"));
document.getElementById("mcp-action").addEventListener("click", () => {
  const action = document.getElementById("mcp-action").dataset.action;
  if (action === "register" || action === "update") {
    post({ type: "mcpClients", action });
  }
});
document.getElementById("claude-action").addEventListener("click", () => {
  const action = document.getElementById("claude-action").dataset.action;
  if (action === "register" || action === "update") {
    post({ type: "claudeDesktop", action });
  }
});
document.getElementById("generated-write-toggle").addEventListener("click", toggleGeneratedWrite);
document.getElementById("skills-add").addEventListener("click", toggleWizard);
document.getElementById("skills-cancel").addEventListener("click", toggleWizard);
document.getElementById("skills-search").addEventListener("input", renderSkillGroups);
document.getElementById("skills-status").addEventListener("change", renderSkillGroups);
document.getElementById("skills-reload").addEventListener("click", () => post({ type: "skills", action: "reload" }));
document.getElementById("skills-import").addEventListener("click", () => post({ type: "skills", action: "previewImport" }));
document.getElementById("skills-add-source").addEventListener("click", () => post({ type: "skills", action: "previewLink" }));
document.getElementById("skills-open-custom").addEventListener("click", () => post({ type: "skills", action: "openCustomFolder" }));
command.addEventListener("compositionstart", () => {
  commandComposing = true;
});
command.addEventListener("compositionend", () => {
  window.setTimeout(() => {
    commandComposing = false;
  }, 0);
});
command.addEventListener("keydown", (event) => {
  if (event.key !== "Enter" || event.shiftKey || event.altKey || event.ctrlKey || event.metaKey) {
    return;
  }
  if (event.isComposing || event.keyCode === 229 || commandComposing) {
    return;
  }
  event.preventDefault();
  if (event.repeat) {
    return;
  }
  const form = event.currentTarget.form;
  if (form) {
    form.requestSubmit();
  }
});
document.getElementById("composer").addEventListener("submit", (event) => {
  event.preventDefault();
  const text = command.value.trim();
  if (!text || workspace?.pending()) {
    return;
  }
  command.value = "";
  post({ type: "sendCommand", text });
});

if (webview) {
  post({ type: "pageReady" });
}
