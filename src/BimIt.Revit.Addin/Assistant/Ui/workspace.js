"use strict";

// Shell layout is independent of the editor and of the host transport.
function workspaceShell(get) {
  const shell = get("workspace");
  const chat = get("conversation");
  function toggle(button, panel) {
    get(button).addEventListener("click", () => {
      panel.hidden = !panel.hidden;
      get(button).setAttribute("aria-expanded", String(!panel.hidden));
    });
  }
  toggle("toggle-chat", chat);
  toggle("toggle-properties", get("properties"));

  return {
    batch: get("batch"), canvas: get("canvas"), inspector: get("inspector"),
    caption: get("canvas-caption"), status: get("canvas-status"),
    show(open, title, subtitle) {
      document.body.classList.toggle("in-workspace", open);
      shell.hidden = !open;
      get("workspace-title").textContent = title;
      get("workspace-revision").textContent = subtitle;
      if (!open) {
        chat.hidden = false;
        get("toggle-chat").setAttribute("aria-expanded", "true");
      }
    }
  };
}

// Assistant adapter. Only the existing page transport can post native messages.
window.createWorkspace = function createWorkspace(postMessage) {
  const get = id => document.getElementById(id);
  const shell = workspaceShell(get);
  const card = get("sheet-action");
  const send = get("composer").querySelector("button[type=submit]");
  let token, sheet, editor, planning, blocked = true;

  function submit(message) {
    if (blocked) return;
    blocked = card.disabled = send.disabled = true;
    postMessage({ ...message, token });
  }

  card.addEventListener("click", () => submit(sheet
    ? { type: "openWorkspace" }
    : { type: "sendCommand", text: planning ? "/plan" : "/sheet" }));

  return {
    send: text => submit({ type: "sendCommand", text }),
    pending: () => blocked,
    render(snapshot) {
      const previous = sheet;
      token = snapshot.submission;
      sheet = snapshot.sheet;
      blocked = !token || snapshot.status.busy || snapshot.editingSheet;
      send.disabled = blocked;
      const open = !!(sheet && snapshot.workspaceOpen && !snapshot.approval);
      planning = /\.(csv|xlsx)$/i.test(snapshot.attachment?.displayName || "");
      const title = sheet?.batch ? "Production planner" : "Sheet layout";
      const kind = sheet?.batch ? "Read-only" : "Synthetic";
      shell.show(open, title, sheet ? kind + "  /  Rev " + sheet.revision : "");
      const error = get("workspace-error");
      error.textContent = snapshot.workspaceError || "";
      error.hidden = !error.textContent;
      get("sheet-card").hidden = !!snapshot.approval || (!sheet && !snapshot.empty && !planning);
      card.disabled = blocked || open || snapshot.status.assistant !== "ready";
      get("sheet-label").textContent = open ? title : sheet ? "Open Workspace" : planning ? "Plan sheets" : "Try sheet layout";
      get("sheet-summary").textContent = sheet?.batch
        ? sheet.batch.rows.length + " rows · Read-only · Rev " + sheet.revision
        : sheet
        ? "A-101 · Synthetic sheet · Rev " + sheet.revision
        : planning ? "Match rows to this Revit project" : "Create a synthetic draft in Workspace";
      card.querySelector(".card-chevron").hidden = open;
      if (open && !editor) {
        editor = window.createSheetEditor({
          ...shell, commit: move => submit({ type: "moveViewport", move })
        });
      }
      editor?.render(open ? sheet : null, blocked, sheet?.id);
      if (sheet && sheet.id !== previous?.id) get("sheet-card").scrollIntoView({ block: "nearest" });
    }
  };
};
