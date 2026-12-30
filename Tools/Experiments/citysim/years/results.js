const { run, sha, results, local, traffic, diagnostics } = JSON.parse(
  document.getElementById("data").textContent,
);
const view = document.getElementById("view"),
  labels = {
    tram: "Tram extension",
    pattern: "Bus pattern",
    renumbered: "Renumbered",
    shared: "Shared group",
    station: "Nearby rail gates",
    primary: "Main comparison",
  };
const num = (x) => (x == null ? "—" : Math.round(x).toLocaleString("en-US"));
const pct = (x) =>
  x == null ? "—" : (x > 0 ? "+" : "") + (x * 100).toFixed(1) + "%";
const pp = (x) => (x == null ? "—" : (x * 100).toFixed(1) + " pp");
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
const select = (id, options, current, title) =>
  `<select aria-label="${title}" id="${id}">${options.map(([k, v]) => `<option value="${esc(k)}" ${String(k) === String(current) ? "selected" : ""}>${esc(v)}</option>`).join("")}</select>`;
let active = run.rows.findIndex((r) => r.kind === "tram"),
  filter = "all",
  zone = "",
  year = "2025",
  metric = 0;
const title = (r) => esc(r.old === r.name ? r.name : r.old + " → " + r.name);
const rows = run.rows
  .map((r, i) => ({ ...r, i, s: results?.rows[i] }))
  .sort(
    (a, b) =>
      a.end - b.end || a.name.localeCompare(b.name, "en", { numeric: true }),
  );
function detail(r) {
  const s = r.s?.line,
    t = r.s?.station;
  return `<small>${labels[r.kind]} · ${r.start} – ${r.end}</small>
 <div class="focusHead"><h2>${title(r)} · ${esc(r.added.at(-1))}</h2><p>${r.added.length} added stops · ${r.group}</p></div>
 ${s?.reason ? `<div class="pill">${s.reason}. Excluded from scoring.</div>` : ""}
 ${r.kind === "shared" ? '<div class="pill">Multiple lines share this ticket series. Excluded from the main score.</div>' : ""}
 ${item("Forecast impact", pct(r.prediction))}
 ${r.width != null ? item("Nominal 80% range", pct(r.prediction - r.width) + " to " + pct(r.prediction + r.width)) : "<p>Insufficient history for an uncertainty range.</p>"}
 ${s?.observed ? item("Estimated impact", pct(s.impact)) + item("Absolute error", pp(s.error)) : ""}
 <h3 class="sep">Validations per weekday</h3>
 ${item("Before", num(r.base))}${item("Forecast at fixed background demand", num(r.point))}
 ${s?.observed ? item("Observed after", num(s.observed)) + item("Expected without change", num(s.without)) + item("Adjusted difference", num(s.difference)) + `<p>Raw growth was ${pct(s.raw)}. The comparison uses ${s.reporting} other lines to estimate background growth.</p>` : ""}
 ${r.station ? `<h3 class="sep">Nearby rail gate ${r.station.group}</h3><p>${r.station.metres} m from ${esc(r.station.stop)}</p>${item("Forecast change", pct(r.station.prediction))}${t ? item("Estimated change", pct(t.impact)) + item("Error", pp(t.error)) : ""}${t?.reason || ""}` : ""}
 <details class="sep"><summary>Catchment and comparison lines</summary><p>${r.added.map(esc).join(" · ")}</p>${item("Added access", pct(r.gain))}${item("Scheduled runs", r.kind === "tram" ? "Held fixed" : pct(r.runs - 1))}
 <p>Highest added exposure in ${r.zones.map((z) => esc(z.name)).join(", ") || "no matched grid cells"}.</p>
 <p>Peer IDs · ${Object.keys(r.controls || {}).join(", ") || "Unavailable"}</p></details>`;
}
function tests() {
  const m = results?.groups.primary;
  const subset = rows.filter(
    (r) =>
      filter === "all" ||
      r.kind === filter ||
      (filter === "station" && r.station),
  );
  if (!subset.some((r) => r.i === active)) active = subset[0]?.i;
  return `${
    m
      ? summary([
          ["Primary test", m.n + " lines", m.wins + " beat zero impact"],
          ["Mean error", pp(m.mae), "vs " + pp(m.zero) + " at zero"],
          ["Median error", pp(m.median), "adjusted change"],
        ])
      : '<section class="panel">Sealed forecast · Outcomes hidden</section>'
  }
 <div class="cases"><section class="panel"><div class="spread"><h2>Extension tests</h2>${select("filter", [["all", "All candidates"], ...["tram", "pattern", "renumbered", "shared", "station"].map((k) => [k, labels[k]])], filter, "Filter cases")}</div>
 <p>Choose a line to examine its comparison. Bus changes are detected from schedules and may include diversions.</p>
 <div class="gridlist"><div class="entry labels"><span>Service</span><span>Forecast</span><span>Estimated</span><span>Error</span></div>
 ${subset
   .map((r) => {
     const v = filter === "station" ? r.station : r,
       s = filter === "station" ? r.s?.station : r.s?.line;
     return `<button class="entry ${r.i === active ? "selected" : ""}" data-row="${r.i}" aria-pressed="${r.i === active}"><span><strong>${title(r)}</strong><em>${r.end} · ${r.kind === "tram" ? "Tram" : r.kind === "shared" ? "Shared" : "Bus"}</em></span><span>${pct(v.prediction)}</span><span>${pct(s?.impact)}</span><span>${pp(s?.error)}</span></button>`;
   })
   .join("")}</div>
 <p>Impact is relative to a comparison group. Errors are in percentage points. Dashes indicate missing data.</p></section>
 <section class="panel focus" id="detail" aria-live="polite">${detail(rows.find((row) => row.i === active))}</section></div>`;
}
const depts = {
  "": "Île-de-France",
  75: "Paris",
  77: "Seine-et-Marne",
  78: "Yvelines",
  91: "Essonne",
  92: "Hauts-de-Seine",
  93: "Seine-Saint-Denis",
  94: "Val-de-Marne",
  95: "Val-d’Oise",
};
const metrics = ["Residents", "Dwellings", "Private jobs", "Establishments"];
function city() {
  const data = (y) =>
    zone.length > 2 ? local.stocks[y][zone] : run.years[y][zone];
  const years = Object.keys(run.years),
    v = data(year),
    max = Math.max(1, ...years.map((y) => data(y)[metric]));
  const zones = [
    ...Object.entries(depts),
    ...Object.keys(local.names)
      .filter((k) => years.every((y) => local.stocks[y][k]))
      .sort()
      .map((k) => [k, k + " · " + local.names[k]]),
  ];
  const surface = traffic?.[year],
    net = run.supply[year];
  return `<section class="panel"><div class="spread"><div><small>Annual reconstruction</small><h2>${year} · ${esc(depts[zone] ?? local.names[zone])}</h2></div><div class="settings">${select("zone", zones, zone, "Area")}${select(
    "metric",
    metrics.map((s, i) => [i, s]),
    metric,
    "Indicator",
  )}</div></div>
 <div class="annual">${years.map((y) => `<button data-year="${y}" aria-label="${y} · ${num(data(y)[metric])}" aria-pressed="${year === y}"><i style="height:${(150 * data(y)[metric]) / max}px"></i>${y}</button>`).join("")}</div>
 <p>${metrics[metric]} · ${num(v[metric])} in ${year}. Choose a year to inspect its inputs.</p></section>
 <div class="cardgrid"><section class="panel"><h2>Local conditions</h2>${metrics.map((k, i) => item(k, num(v[i]))).join("")}<p>Population is interpolated for 2024. Dwellings are interpolated between censuses and held at 2023 levels after that. Commune boundaries can change. Zero can indicate an unmatched area.</p></section>
 <section class="panel"><h2>Regional transport</h2>${surface ? item("Reporting ticket groups", num(surface.reporting)) + item("Daily surface validations", num(surface.sum)) + item("Median change in matched groups", pct(surface.growth)) : ""}
 ${net ? item("Sampled scheduled routes", num(net.routes)) + item("Scheduled runs", num(net.runs)) : "<p>Detailed annual timetables available for 2023–25 only.</p>"}
 <p>November weekdays across the region. Coverage varies by year. These totals include buses and trams and can reflect ticketing changes.</p></section></div>`;
}
function bands() {
  if (!results)
    return '<section class="panel">Calibration checks become available after scoring.</section>';
  const g = results.groups,
    p = g.primary,
    h = diagnostics.replay;
  return `${summary([
    ["Target", "80%", "nominal coverage"],
    [
      "Observed",
      Math.round(p.coverage * 100) + "%",
      Math.round(p.coverage * p.bands) + " of " + p.bands + " in range",
    ],
    ["Nearby gates", pp(g.station.mae), g.station.n + " local checks"],
  ])}
 <section class="panel"><h2>Which forecasts helped?</h2><p>Mean absolute error in percentage points. The zero-impact comparison assumes the service follows its peers. Lower is better.</p>
 <div class="scroll"><table><thead><tr><th>Sample</th><th>Cases</th><th>Model</th><th>Zero impact</th><th>Wins</th><th>Inside range</th></tr></thead><tbody>
 ${["primary", "tram", "pattern", "renumbered", "stable", "shared", "station"]
   .map((k) => {
     const x = k === "stable" ? diagnostics.stable : g[k];
     return `<tr class="${k === "primary" ? "sel" : ""}"><td>${labels[k] || "Excluding renumberings"}</td><td>${x.n}</td><td>${pp(x.mae)}</td><td>${pp(x.zero)}</td><td>${x.wins}</td><td>${x.bands ? Math.round(x.coverage * x.bands) + " / " + x.bands : "—"}</td></tr>`;
   })
   .join("")}</tbody></table></div>
 <p>The main score excludes shared groups and missing windows. The rail gate checks are separate. Removing renumberings reduces the advantage over zero impact.</p></section>
 <div class="cardgrid"><section class="panel"><h2>Are the ranges reliable?</h2><p>Coverage is below target. Historical variations on comparison lines miss important changes on newly extended lines. Each width uses earlier growth deviations among at least 20 peers. T6 lacks an earlier window.</p></section>
 <section class="panel"><h2>Recalibration check</h2><p>${h ? `Using ${h.earlier} errors before 2025 gives a common margin of ±${pp(h.width)}. That covered ${h.covered} of ${h.later} cases in 2025. This retrospective check leaves the original forecasts unchanged.` : "Too few earlier errors."}</p></section></div>`;
}
function method() {
  return `<div class="cardgrid"><section class="panel"><h2>What was tested?</h2><p>Three documented extensions and 27 bus service changes. T3b here ends at Porte d’Asnières in 2018. The earlier study tested the separate 2024 extension to Porte Dauphine.</p><p>Bus candidates retain most prior stops and add a terminal segment in a representative timetable pattern. Branches, temporary changes and renumberings can look like extensions. Five routes have insufficient observations and three share ticketing groups.</p></section>
 <section class="panel"><h2>Is this the actual effect?</h2><p>Observed validations are measured. The effect is an estimate. We multiply each baseline by median growth on comparison lines, then divide the observed outcome by this estimate and subtract one.</p><p>Other service changes, reporting breaks, construction and changing neighbourhoods can move the result. A comparison requires at least four peers. Each case receives equal weight.</p></section>
 <section class="panel"><h2>Where do predictions come from?</h2><p>The model weights 200 m cells by residents, private jobs and establishments. It estimates newly accessible demand within 650 m of bus stops or 950 m of tram stops. Frequency and catchment elasticities are assumptions.</p><p>Rail checks assume 20% of the change transfers to the nearest gate, falling to zero at 650 m. This is tested separately. Earlier tram alignments are reconstructed from later maps.</p></section>
 <section class="panel"><h2>Data and reproducibility</h2><p>13–30 November, Monday to Friday, weighted equally by day of week. The forecasts were sealed before reading target outcomes. Historical estimates use revised sources and later geographic information.</p>
 <p><code>${sha}</code></p>
 <p class="sources"><a href="https://www.insee.fr/fr/statistiques/2522602">Population</a><a href="https://www.insee.fr/fr/statistiques/9003931">Housing</a><a href="https://open.urssaf.fr/explore/dataset/etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last/information/">Employment</a><a href="https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites">Timetables</a><a href="https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-surface/information/">Validations</a></p></section></div>`;
}
function render() {
  const links = [...document.querySelectorAll("#pages a")],
    current = links.find((a) => a.hash === location.hash) || links[0];
  for (const l of links)
    if (l === current) l.setAttribute("aria-current", "page");
    else l.removeAttribute("aria-current");
  view.innerHTML = { tests, city, bands, method }[current.hash.slice(1)]();
}
view.addEventListener("click", (e) => {
  const b = e.target.closest("button");
  if (!b) return;
  if (b.dataset.row) {
    active = Number(b.dataset.row);
    for (const el of view.querySelectorAll("[data-row]")) {
      el.classList.toggle("selected", el === b);
      el.setAttribute("aria-pressed", el === b);
    }
    document.getElementById("detail").innerHTML = detail(
      rows.find((row) => row.i === active),
    );
  } else if (b.dataset.year) {
    year = b.dataset.year;
    render();
    view
      .querySelector('[data-year="' + year + '"]')
      .focus({ preventScroll: true });
  }
});
view.addEventListener("change", (e) => {
  const { id, value } = e.target;
  if (id === "zone") zone = value;
  if (id === "filter") filter = value;
  if (id === "metric") metric = Number(value);
  render();
  document.getElementById(id).focus({ preventScroll: true });
});
window.addEventListener("hashchange", render);
render();
