// Open table-layout.html in Edge. Measure the actual bundled CSS and renderer.
const results = [];
for (const width of [320, 900]) {
  const panel = document.createElement("main");
  panel.style.width = width + "px";
  panel.innerHTML = '<ol class="timeline"><li class="msg assistant"><div class="rich"></div></li></ol>';
  document.body.appendChild(panel);
  const longName = "LightingSchedule".repeat(8);
  panel.querySelector(".rich").innerHTML = renderAssistantMarkdown([
    "Sheet | Schedule", "--- | ---", "E300 | " + longName, "",
    "Sheet | Schedule | Phase | Level | Quantity",
    "--- | --- | --- | --- | ---:",
    "E301 | Plans d’éclairage et commandes — niveau rez-de-chaussée | Existing | Ground | 2"
  ].join("\n"));
  const [small, large] = panel.querySelectorAll(".table-scroll");
  const cell = small.querySelector("td:last-child");
  large.scrollLeft = 100;
  const fits = panel.scrollWidth === width && small.scrollWidth === small.clientWidth;
  const wraps = cell.scrollWidth === cell.clientWidth && cell.clientHeight > 2 * parseFloat(getComputedStyle(cell).lineHeight);
  const scrolls = width === 320 ? large.scrollLeft > 0 : large.scrollWidth === large.clientWidth;
  const dividers = [...large.querySelectorAll("th, td")].every(cell =>
    getComputedStyle(cell).borderInlineStartWidth === (cell.cellIndex ? "1px" : "0px"));
  const labelWidth = large.querySelector("td:nth-child(2)").clientWidth;
  results.push(width + "px " + (fits && wraps && scrolls && dividers && labelWidth >= 150 ? "PASS" : "FAIL") +
    " (dividers " + dividers + ", label " + labelWidth + ")" +
    " (panel " + panel.scrollWidth + ", wrapped cell height " + cell.clientHeight +
    ", table " + large.scrollWidth + " in " + large.clientWidth + ")");
}
document.querySelector("output").textContent = results.join(" / ");
