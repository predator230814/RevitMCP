"use strict";

// Edge contact is allowed. Only positive-area intersections count.
function overlappingViews(views) {
  const conflicts = new Set();
  for (const a of views) {
    for (const b of views) {
      if (a !== b && a.x < b.x + b.width && b.x < a.x + a.width
          && a.y < b.y + b.height && b.y < a.y + a.height) conflicts.add(a.name);
    }
  }
  return conflicts;
}

// No WebView or Assistant dependencies. Only bundled drawing paths are markup.
window.createSheetEditor = function createSheetEditor({ canvas, inspector, status, caption, commit }) {
  canvas.innerHTML = `
    <svg viewBox="0 0 841 594" aria-label="Synthetic sheet A-101">
      <defs>
        <pattern id="hatch" width="7" height="7" patternUnits="userSpaceOnUse">
          <path d="M0 7L7 0" stroke="#667d8c" stroke-width="1"/>
        </pattern>
        <g id="Plan" class="drawing">
          <path class="axis" d="M20 50H404M20 140H404M20 218H404M42 14V244M156 14V244M280 14V244M382 14V244"/>
          <path class="cut" d="M42 50H382V218H260M223 218H42ZM156 50V106M156 133V155H42M280 50V155H382M280 185V218M156 185V218"/>
          <path d="M42 142H90M119 142H156M280 118H315M344 118H382M214 50V86H280M214 86V119H244M156 155H218V143"/>
          <path class="fine" d="M223 218V181A37 37 0 0 1 260 218M156 106H129A27 27 0 0 0 156 133M315 118V89A29 29 0 0 1 344 118M90 142V113A29 29 0 0 1 119 142"/>
          <path d="M59 66H108V90H59ZM59 94H108V118H59ZM168 65H204V127H168ZM300 64H361V79H300ZM306 168H361V202H306Z"/>
          <path class="fine" d="M168 73H204M168 81H204M168 89H204M168 97H204M168 105H204M168 113H204M168 121H204M42 26H382M38 30L46 22M152 30L160 22M276 30L284 22M378 30L386 22"/>
          <path stroke="#fcfcfa" stroke-width="3" d="M70 50H126M306 50H354M42 72V118M382 65V103M382 175V204M69 218H127M304 218H353"/>
        </g>
        <g id="Section" class="drawing">
          <path class="axis" d="M18 40H406M18 77H406M18 112H406M42 14V120M156 14V120M280 14V120M382 14V120"/>
          <path class="cut" d="M35 112H389M42 112V40H382V112M156 40V112M280 40V112M42 77H382"/>
          <path d="M62 75V51H109V75M302 75V51H358V75M300 111V88H358V111M62 111V88H109V111M174 111L211 77H228L264 40M174 102L211 68H228L264 31"/>
          <path class="fine" d="M30 45H390M30 82H390M42 33V27H382V33M86 51V75M86 88V111M330 51V75M330 88V111"/>
        </g>
        <g id="Detail" class="drawing">
          <path class="axis" d="M84 16V240M18 141H240"/>
          <path fill="url(#hatch)" d="M65 30H95V118H220V150H95V222H65Z"/>
          <path class="cut" d="M65 30V222M95 30V118H220M220 150H95V222"/>
          <path d="M44 30V222M51 30V222M56 30V222M103 30V103H220M103 222V159H220M110 30V96H220M114 170H140V197H114Z"/>
          <path class="fine" d="M30 30V222M25 35L35 25M25 227L35 217M24 30H62M24 222H62M80 56L110 26H215M139 132L190 81H235M128 182L170 224H228M135 50H199M135 57H178"/>
          <circle cx="128" cy="182" r="7"/><circle cx="139" cy="132" r="3"/><circle cx="80" cy="56" r="3"/>
        </g>
      </defs>
      <rect class="paper" width="841" height="594"/>
      <path class="paper-frame" d="M16 16H825V578H16ZM506 578V466H825M506 535H825M726 535V578"/>
      <g class="paper-label">
        <text x="522" y="490">BIM-IT   /   WORKSPACE</text>
        <text x="522" y="519" font-size="20">General arrangement</text>
        <text x="522" y="561">SYNTHETIC   ·   A1</text>
        <text x="740" y="563" font-size="20">A-101</text>
      </g>
      <g id="views"></g>
    </svg>`;
  inspector.innerHTML = `
    <h3>Viewports</h3><div class="choices"></div>
    <form>
      <h3>Position · mm</h3>
      <div class="position">
        <label>X<input name="x" type="number" required min="0" step="1"></label>
        <label>Y<input name="y" type="number" required min="0" step="1"></label>
      </div>
      <button type="submit">Set position</button>
      <p>Measured from the top left. Y increases down the sheet.</p>
    </form>
    <h3>Viewport size</h3><strong class="dimensions"></strong>
    <h3>Layout check</h3><p class="check"></p>`;
  const svg = canvas.querySelector("svg");
  const layer = svg.querySelector("#views");
  const choices = inspector.querySelector(".choices");
  const form = inspector.querySelector("form");
  const { x, y } = form.elements;
  const apply = form.querySelector("button");
  const check = inspector.querySelector(".check");
  let sheet, selected, drag, locked;
  const current = () => sheet.views.find(v => v.name === selected);

  function draw(views) {
    const conflicts = overlappingViews(views);
    views.forEach((v, i) => {
      const group = layer.children[i];
      group.setAttribute("transform", "translate(" + v.x + " " + v.y + ")");
      group.classList.toggle("selected", v.name === selected);
      group.classList.toggle("conflict", conflicts.has(v.name));
      choices.children[i].setAttribute("aria-pressed", String(v.name === selected));
    });
    check.textContent = conflicts.size ? "Overlapping viewports · " + [...conflicts].join(", ") : "All viewports are clear.";
    check.classList.toggle("conflict", !!conflicts.size);
    status.classList.toggle("warning", !!conflicts.size);
    status.textContent = conflicts.size ? conflicts.size + " overlapping" : "No overlaps";
  }

  function updateButton() {
    apply.disabled = locked || !sheet || !form.checkValidity()
      || (x.valueAsNumber === current().x && y.valueAsNumber === current().y);
  }

  function select(name) {
    selected = name;
    const view = current();
    x.max = sheet.width - view.width;
    y.max = sheet.height - view.height;
    x.value = view.x;
    y.value = view.y;
    inspector.querySelector(".dimensions").textContent = view.width + " × " + view.height + " mm";
    draw(sheet.views);
    updateButton();
  }

  function mount(view, index) {
    const group = document.createElementNS(svg.namespaceURI, "g");
    group.setAttribute("class", "viewport");
    group.dataset.name = view.name;
    group.innerHTML = '<rect class="bounds"/><use/><text class="paper-label" x="14"/>';
    const rect = group.querySelector("rect");
    rect.setAttribute("width", view.width);
    rect.setAttribute("height", view.height);
    group.querySelector("use").setAttribute("href", "#" + view.name);
    const number = "0" + (index + 1);
    const label = group.querySelector("text");
    label.setAttribute("y", view.height - 12);
    label.textContent = number + "    /    " + view.name;
    layer.append(group);
    const option = document.createElement("button");
    option.className = "view-choice";
    const badge = document.createElement("span");
    badge.textContent = number;
    option.append(badge, view.name);
    option.addEventListener("click", () => select(view.name));
    choices.append(option);
  }

  form.addEventListener("input", updateButton);
  form.addEventListener("submit", event => {
    event.preventDefault();
    if (apply.disabled || drag) return;
    commit({ id: sheet.id, revision: sheet.revision, name: selected, x: x.valueAsNumber, y: y.valueAsNumber });
  });

  const point = event => new DOMPoint(event.clientX, event.clientY).matrixTransform(svg.getScreenCTM().inverse());
  svg.addEventListener("pointerdown", event => {
    const target = event.target.closest(".viewport");
    if (!target || !sheet || locked || drag || event.button !== 0) return;
    select(target.dataset.name);
    svg.setPointerCapture(event.pointerId);
    drag = { pointer: event.pointerId, start: point(event), view: current() };
  });
  svg.addEventListener("pointermove", event => {
    if (!drag || event.pointerId !== drag.pointer) return;
    const p = point(event);
    const { view, start } = drag;
    const clamp = (n, max) => Math.max(0, Math.min(max, Math.round(n)));
    x.value = clamp(view.x + p.x - start.x, sheet.width - view.width);
    y.value = clamp(view.y + p.y - start.y, sheet.height - view.height);
    draw(sheet.views.map(v => v.name === view.name ? { ...v, x: x.valueAsNumber, y: y.valueAsNumber } : v));
  });
  svg.addEventListener("pointerup", event => {
    if (!drag || event.pointerId !== drag.pointer) return;
    drag = null;
    updateButton();
    if (!apply.disabled) form.requestSubmit();
  });
  svg.addEventListener("lostpointercapture", event => {
    if (drag && event.pointerId === drag.pointer) {
      drag = null;
      select(selected);
    }
  });

  return {
    render(next, blocked) {
      locked = blocked;
      if (!next) {
        drag = null;
        sheet = null;
        return;
      }
      const changed = sheet?.id !== next.id;
      const refresh = changed || sheet.revision !== next.revision || locked;
      sheet = next;
      if (changed) {
        layer.replaceChildren();
        choices.replaceChildren();
        sheet.views.forEach(mount);
        selected = sheet.views[0].name;
        caption.textContent = "A-101   ·   " + sheet.width + " × " + sheet.height + " mm";
      }
      x.disabled = y.disabled = locked;
      if (refresh) {
        drag = null;
        select(selected);
      }
      updateButton();
    }
  };
};
