const pct = (x) =>
  x == null ? "—" : (x > 0 ? "+" : "") + (x * 100).toFixed(1) + "%";
const pp = (x) => (x == null ? "—" : (x * 100).toFixed(2) + " pp");
const esc = (x) =>
  String(x)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
const summary = (items) =>
  `<section class="summary">${items.map(([k, v, t]) => `<div><small>${k}</small><b>${v}</b><span>${t}</span></div>`).join("")}</section>`;
const item = (label, value) =>
  `<div class="dataRow"><span>${label}</span><strong>${value}</strong></div>`;
const data = JSON.parse(document.getElementById("data").textContent),
  view = document.getElementById("view");
const num = (x) => (x == null ? "—" : Math.round(x).toLocaleString("en-US"));
const date = (k) =>
  new Date(Date.UTC(+k.slice(0, 4), +k.slice(4) - 1, 1)).toLocaleDateString(
    "en-GB",
    { timeZone: "UTC", month: "short", year: "numeric" },
  );
const labels = {
  previous: "Previous model",
  network: "All scheduled stops",
  substitution: "Passenger switching",
  induced: "Induced demand",
  development: "Local development",
  previousFit: "Previous · calibrated",
  developmentFit: "All four · calibrated",
};
const flows = {
  otherBus: "Switches from other buses",
  rail: "Switches from rail",
  otherModes: "Other modes",
  generated: "Additional or lost trips",
  local: "Local development",
};
let branches = false,
  fit = false,
  chosen = null,
  scope = "primary";
const batch = () => (branches ? data.branches : data);
const cases = () =>
  batch().run.rows.map((r, i) => ({ ...r, i, s: batch().results?.rows[i] }));
const keys = () =>
  fit ? ["previousFit", "developmentFit"] : ["previous", "development"];
const tabs = (id, pairs, selected) =>
  `<div class="switch">${pairs.map(([k, name]) => `<button data-${id}="${k}" class="${selected === k ? "on" : ""}" aria-pressed="${selected === k}">${name}</button>`).join("")}</div>`;
function tools(title) {
  return `<div class="spread"><h2>${title}</h2>${
    data.branches
      ? tabs(
          "study",
          [
            ["a", "Terminals"],
            ["b", "Branches"],
          ],
          branches ? "b" : "a",
        )
      : ""
  }</div>`;
}
function accuracy() {
  const g = batch().results?.groups.primary;
  const [old, full] = keys();
  const diff = g?.n ? g.mae[full] - g.mae[old] : 0;
  const shown = fit ? [old, full] : data.run.models;
  const limit = g?.n ? Math.max(...shown.map((k) => g.mae[k])) : 1;
  const m = batch().results?.groups.persistent;
  return `${tools("Impact prediction error")}
 ${
   !g?.n
     ? ' <section class="panel">Predictions sealed. Outcomes hidden.</section>'
     : `
 ${summary([
   ["Previous", pp(g.mae[old]), fit ? "Calibrated" : "Original estimate"],
   [
     "All four",
     pp(g.mae[full]),
     pp(Math.abs(diff)) + (diff > 0 ? " worse" : " better"),
   ],
   ["Closer on", `${fit ? g.fitWins : g.wins} of ${g.n}`, "eligible routes"],
 ])}
 <div class="compare"><section class="panel">
 <div class="spread"><h2>${fit ? "Calibrated models" : "What each input changed"}</h2>
 ${
   branches
     ? tabs(
         "fit",
         [
           ["no", "Raw"],
           ["yes", "Calibrated"],
         ],
         fit ? "yes" : "no",
       )
     : ""
 }</div>
 <p>Mean absolute error in percentage points. Shorter bars are better.</p>
 <div>${shown.map((k) => `<div class="breakdown"><span>${labels[k]}</span><div class="axisTrack"><i style="width:${(100 * g.mae[k]) / limit}%"></i></div><strong>${pp(g.mae[k])}</strong></div>`).join("")}</div>
 <p class="sep">${fit ? "Calibration scales each model’s predictions using the first study only." : "Each step uses the same routes and comparison lines. The changes accumulate from top to bottom."}</p></section>
 <section class="panel"><small>Robustness checks</small><h2 class="detailTitle">${branches ? "Branch and corridor changes" : "Terminal changes"}</h2>
 ${item("Assume zero impact", pp(g.zero))}
 ${item("Median error · all four", pp(g.median[full]))}
 ${m?.n ? item("Persistent routes · " + m.n, pp(m.mae[full])) : ""}
 <p class="sep">${branches ? "These ticket groups were kept separate from the terminal study. Most observations use the following month to avoid overlap with earlier data." : "The schedules show new boarding areas relative to the previous year. Some restore service at older stops. Shared groups and incomplete windows are excluded."}</p><a class="caseLink" href="#routes">Inspect individual routes →</a></section></div>
 <section class="panel"><h2>${branches ? "Does calibration help?" : "How reliable is the change?"}</h2><p>${branches ? `Calibrated forecasts retain ${(batch().run.fit.previous * 100).toFixed(1)}% of the previous model’s predicted change and ${(batch().run.fit.development * 100).toFixed(1)}% of the new model’s. Their respective errors are ${pp(g.mae.previousFit)} and ${pp(g.mae.developmentFit)}. The two studies have different route mixes.` : `When one route is omitted at a time, the new model’s error is ${pp(-g.omitOne[1])} to ${pp(-g.omitOne[0])} higher. Switching helps relative to the timetable step, but it does not recover the full loss.`}</p><p>Comparison lines help account for wider changes. The figures cannot establish the effect of the extension alone.</p></section>`
 }`;
}
function detail(r) {
  const v = r.s;
  const lag = branches && r.end !== "202606" ? 1 : 0;
  const start = date(String(+r.start + lag)),
    end = date(String(+r.end + lag));
  return `<small>${r.status} · ${esc(r.group)}</small><h2 class="detailTitle">${esc(r.line)} · ${esc(r.terminal)}</h2>
 <p>${start} → ${end} · ${esc(r.operator)}</p>
 ${r.old !== r.line ? `<p>Formerly ${esc(r.old)}</p>` : ""}
 ${r.reason || v?.reason ? `<div class="pill">${r.reason || v.reason}. Excluded from scoring.</div>` : ""}
 ${
   r.pred
     ? `<h3 class="sep">Impact on weekday validations</h3>
 ${keys()
   .map((k) => item(labels[k], pct(r.pred[k])))
   .join("")}
 ${v?.errors ? item("Estimated from peers", pct(v.impact)) + item("Error · all four", pp(v.errors[keys()[1]])) : ""}
 <p>${num(r.base)} before ${v?.observed ? `· ${num(v.observed)} observed after · ${num(v.without)} expected without the change` : ""}</p>
 <h3 class="sep">Modelled sources of change</h3><p>Net changes as a share of baseline trips, before calibration.</p>
 ${Object.entries(flows)
   .map(([k, l]) => item(l, pct(r.flows[k])))
   .join("")}
 <details class="sep"><summary>Service and comparison lines</summary>
 <p>Scheduled runs · ${r.runs.join(" → ")}. ${branches ? "Nearest reference stop shown for the added area." : "Representative terminal pattern."}</p>
 <p>${r.zones.map(esc).join(" · ")}</p><p>Peer groups · ${Object.keys(r.controls).join(", ")}</p></details>`
     : ""
 }`;
}
function routes() {
  let options = cases().filter(
    (r) =>
      scope === "all" ||
      (scope === "persistent"
        ? r.status === "Persistent"
        : r.newArea && !r.shared),
  );
  let r =
    options.find((x) => chosen === x.i) ||
    options.find((x) => x.s?.errors) ||
    options[0];
  chosen = r.i;
  return `${tools("Route comparisons")}
 <div class="cases"><section class="panel">
 <div class="spread">${tabs(
   "scope",
   [
     ["primary", "Main"],
     ["persistent", "Persistent"],
     ["all", "All cases"],
   ],
   scope,
 )}
 ${
   branches
     ? tabs(
         "fit",
         [
           ["no", "Raw"],
           ["yes", "Calibrated"],
         ],
         fit ? "yes" : "no",
       )
     : ""
 }</div>
 <div class="gridlist"><div class="entry labels"><span>Route</span><span>Previous</span><span>All four</span><span>Estimated</span></div>
 ${options
   .map(
     (x) =>
       `<button class="entry ${x.i === chosen ? "selected" : ""}" data-row="${x.i}" aria-pressed="${x.i === chosen}"><span><strong>${esc(x.line)}</strong><em>${date(x.end)}</em></span>${keys()
         .map((k) => `<span>${pct(x.pred?.[k])}</span>`)
         .join("")}<span>${pct(x.s?.impact)}</span></button>`,
   )
   .join("")}</div>
 <p>Schedule month shown. Select a row for observation dates. Dashes mean missing data.</p></section>
 <section class="panel focus" id="detail" aria-live="polite">${detail(r)}</section></div>`;
}
function history() {
  return `<section class="panel"><h2>Archived service across Île-de-France</h2><p>Each snapshot uses a Tuesday timetable. Routes include buses, trams, Métro, RER and regional trains.</p><div class="scroll"><table><thead><tr><th>Service date</th><th>Lines</th><th>Scheduled runs</th></tr></thead><tbody>
 ${Object.values(data.run.schedules)
   .map(
     (r) =>
       `<tr><td>${r.date}</td><td>${num(r.routes)}</td><td>${num(r.runs)}</td></tr>`,
   )
   .join("")}</tbody></table></div>
 <p>Differences include seasonal service and timetable coverage. Each route comparison uses the same month a year earlier.</p><a class="caseLink" href="/years#city">Explore local population, jobs and business counts →</a></section>`;
}
function method() {
  return `<div class="cardgrid">
 <section class="panel"><h2>Two separate tests</h2><p>The first scans representative bus patterns for new terminal areas. A qualifying boarding point has five scheduled departures at least 350 m from the old service. The second checks all branches for multiple added platforms beyond 450 m and keeps different ticket groups.</p><p>The second test uses the following month in both years, except for June 2026, the latest available period. Persistent means the added area still has service in the next snapshot and no earlier service was found. Timetables may reflect diversions and restorations.</p></section>
 <section class="panel"><h2>Comparing like with like</h2><p>The previous model combines added catchment with scheduled run growth. The new model uses all platforms and three time bands. Nearby lines compete for passengers, while better accessibility can generate extra travel. Recent local trends in population, jobs and establishments change the weight of each 200 m cell.</p><p>Passenger switches and new trips are simulated. The ticket data only measures total validations.</p></section>
 <section class="panel"><h2>Estimating impact</h2><p>We scale the original count by median growth on comparison routes, then measure the percentage difference between observed and expected counts. Each route gets equal weight. At least four peers and two observations per weekday are required.</p><p>Transfers, special events, reporting breaks and service changes can distort the estimates. The zero-impact comparison assumes each route followed its peers.</p></section>
 <section class="panel"><h2>Forecast records</h2><p>Terminal forecasts</p><p><code>${data.sha}</code></p>
 ${data.branches ? `<p>Branch forecasts</p><p><code>${data.branches.sha}</code></p>` : ""}
 <p class="sources"><a href="https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites">Timetables</a><a href="https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-surface/information/">Validations</a><a href="https://www.insee.fr/fr/statistiques/2522602">INSEE</a><a href="https://open.urssaf.fr/explore/dataset/etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last/information/">Urssaf</a></p></section></div>`;
}
function render() {
  const links = [...document.querySelectorAll("#pages a")],
    page = links.find((a) => a.hash === location.hash) || links[0];
  for (const a of links)
    if (a === page) a.setAttribute("aria-current", "page");
    else a.removeAttribute("aria-current");
  view.innerHTML = { results: accuracy, routes, history, method }[
    page.hash.slice(1)
  ]();
}
view.addEventListener("click", (e) => {
  const b = e.target.closest("button");
  if (!b) return;
  const { row, study, scope: s, fit: f } = b.dataset;
  if (row != null) {
    chosen = Number(row);
    for (const el of view.querySelectorAll("[data-row]")) {
      el.classList.toggle("selected", el === b);
      el.setAttribute("aria-pressed", el === b);
    }
    document.getElementById("detail").innerHTML = detail(cases()[chosen]);
    return;
  }
  if (study) {
    branches = study === "b";
    fit = false;
    chosen = null;
    scope = "primary";
  }
  if (s) scope = s;
  if (f) fit = f === "yes";
  const [k, v] = Object.entries(b.dataset)[0];
  render();
  view
    .querySelector("[data-" + k + '="' + v + '"]')
    ?.focus({ preventScroll: true });
});
window.addEventListener("hashchange", render);
render();
