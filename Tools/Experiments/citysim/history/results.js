const { run, sha, result, matches } = JSON.parse(
  document.getElementById("data").textContent,
);
const view = document.getElementById("view"),
  cal = run.calibration,
  pop = run.population;
const labels = {
  regional: "Land use",
  household: "Households",
  history: "Historical",
  calibrated: "Calibrated",
  actual: "Observed",
};
const names = Object.keys(run.stations).sort().reverse();
let year = "2015",
  region = 0,
  selected = "calibrated";
const fmt = (n, d = 0) =>
  n.toLocaleString("en-US", {
    minimumFractionDigits: d,
    maximumFractionDigits: d,
  });
const pct = (v, d = 2) => fmt(v * 100, d) + "%";
const million = (n) => fmt(n / 1e6, 2) + "M";
const card = (key, value, tip, cls = "") =>
  `<div><small>${key}</small><b class="${cls}">${value}</b><span>${tip}</span></div>`;
const fact = (key, value) =>
  `<div class="tileline"><span>${key}</span><b>${value}</b></div>`;
const toggle = (id, options, choice) =>
  `<div class="switch" id="${id}">${Object.entries(options)
    .map(
      ([k, label]) =>
        `<button data-value="${k}" class="${k == choice ? "on" : ""}" aria-pressed="${k == choice}">${label}</button>`,
    )
    .join("")}</div>`;
function bar(m, v, max, label) {
  return `<div class="barline"><span>${labels[m]}</span><div class="track"><i class="${m}" style="width:${pct(v / max)}"></i></div><b>${label}</b></div>`;
}
function profile(k, s) {
  const station = run.stations[k],
    obs = result?.observations[year].stations[k];
  const row = s?.rows[k],
    modes = ["household", "history", "calibrated"];
  let values = modes.map((m) => (row ? row[m].point : station[m].annual));
  if (row) {
    modes.push("actual");
    values.push(row.actual);
  }
  const scale = Math.max(
    ...names.flatMap((key) =>
      modes.map((m) =>
        s
          ? m === "actual"
            ? s.rows[key].actual
            : s.rows[key][m].point
          : run.stations[key][m].annual,
      ),
    ),
  );
  let band = row ? row[selected].range80 : station[selected].range80;
  const error = row?.[selected].error;
  const format = row ? (v) => fmt(v, 1) : million;
  return `<section class="sep"><div class="between"><h3><span class="line ${station.line === "4" ? "purple" : ""}">${station.line}</span>${station.name}</h3>
${row ? `<strong>${pct(Math.abs(error) / row.actual, 1)} ${error > 0 ? "high" : "low"}</strong>` : ""}</div>
${modes.map((m, i) => bar(m, values[i], scale, format(values[i]))).join("")}
<p class="hint">${labels[selected]} · Estimated 80% band ${band.map(format).join(" – ")}${obs ? ` · ${fmt(obs.total)} estimated validations over ${obs.days} days` : ""}</p></section>`;
}
function test() {
  const s = result?.scores[year],
    metrics = s?.metrics;
  const diff = s?.improvementPP;
  const summary = s
    ? [
        card("Households", pct(metrics.household.wape), "Previous model"),
        card(
          "Calibrated",
          pct(metrics.calibrated.wape),
          "Historical demand + calibration",
        ),
        card(
          "Error change",
          `${diff > 0 ? "−" : "+"}${fmt(Math.abs(diff), 2)} pp`,
          diff > 0 ? "Lower error" : "Higher error",
          diff > 0 ? "good" : "bad",
        ),
      ]
    : [
        card("Training", "2011", "RATP entries"),
        card("Stations", run.controls, "Established gates"),
        card("Holdout", "Sealed", "Results hidden"),
      ];
  return `<div class="between"><h2>${s ? (year === "2015" ? "Primary test" : "Repeat test") + " · " + year : "Locked forecasts"}</h2>
${s ? toggle("period", { 2015: "2015", 2016: "2016" }, year) : ""}</div>
<div class="summary">${summary.join("")}</div>
<div class="cols">
<section class="panel"><div class="between"><h2>Station forecasts</h2>${toggle("model", { household: "Households", history: "Historical", calibrated: "Calibrated" }, selected)}</div>
<p>${s ? "Station entries per 100,000 entries across " + s.count + " older Métro stations. Select a model to inspect its error and range." : "Annual entries in 2011 equivalents. Both years use the same mature demand estimate."}</p>
${names.map((k) => profile(k, s)).join("")}
</section><aside class="stack">
<section class="panel"><h2>${s ? "Weighted absolute error" : "Forecast protocol"}</h2>
${
  s
    ? `<p>Lower is better. Each station contributes its absolute miss. The larger station has more influence on the overall percentage.</p><div class="sep">${Object.keys(
        metrics,
      )
        .sort((a, b) => metrics[a].wape - metrics[b].wape)
        .map((m) =>
          bar(
            m,
            metrics[m].wape,
            Math.max(...Object.values(metrics).map((x) => x.wape)),
            pct(metrics[m].wape),
          ),
        )
        .join("")}</div>
<div class="note">${metrics[selected].inside80} of 2 observations inside the ${labels[selected].toLowerCase()} range. Two stations are too few to verify 80% coverage.</div>`
    : `<p>${run.protocol.primary}</p><p>${run.protocol.repeat}</p>`
}</section>
<section class="panel"><h2>Why use shares?</h2><p>RATP counted station entries in 2011. Later ticket validations cover a different mix of riders. Scaling by the same older stations reduces network-wide differences. Local ticket mix can still bias the comparison.</p>
<p><a href="#method">Check the sources and limits →</a></p></section>
</aside></div>`;
}
function calibration() {
  const r = cal.regions[region],
    params = cal.parameters;
  return `<div class="summary">
${card("Residents", million(pop.population.reduce((x, y) => x + y)), "Age 6+ · EGT 2010")}
${card("Agents", fmt(pop.agents), fmt(pop.train.households) + " synthetic households")}
${card("Job flows", fmt(pop.flows), "2011 origin–destination pairs")}
</div>
<div class="cols">
<section class="panel"><div class="between"><h2>Weekday travel</h2>${toggle(
    "region",
    cal.regions.map((x) => x.region),
    region,
  )}</div>
<p>Millions of trips by residents. Each household receives one weight fitted to the 2010 travel survey, held fixed after the extension.</p>
<div class="survey sep"><small>Mode</small><small>Before</small><small>Fitted</small><small>Survey</small>
${["Walking", "Cycling", "Motor + other", "Public transit"].map((label, i) => `<b>${label}</b>${[r.before, r.after, r.targets].map((a) => `<span>${million(a[i])}</span>`).join("")}`).join("")}</div>
<div class="note">${fmt(r.households)} households · Effective sample ${fmt(r.effective)} after weighting. Matching these totals measures the fit to known inputs. Accuracy comes from the withheld stations.</div>
<h3 class="sep">Reconstructed demand</h3>
${fact("Populated 200 m cells", fmt(pop.cells))}
${fact("Cells assigned from nearby grid", fmt(pop.nearest))}
${fact("Workers assigned", fmt(pop.matched) + " / " + fmt(pop.workers))}
${fact("Sampled weekday trips", fmt(pop.legs))}
</section>
<section class="panel"><h2>Station choice</h2>
<p>${cal.trials.length} rules tested on five geographic sectors. Each sector takes a turn outside the station demand fit.</p>
${fact("Access time weight", params[0] + "×")}
${fact("Wait time weight", params[1] + "×")}
${fact("Choice dispersion", params[2] + " min")}
<div class="note">${params[2] === 0 ? "The fastest feasible route won. The model kept the existing station rule." : "The selected rule spreads trips across feasible gates."}</div>
<h3 class="sep">Training error</h3>
<p class="hint">Root mean square log error across older stations. Lower is better.</p>
${["regional", "household", "history", "calibrated"].map((m) => fact(labels[m], fmt(run.training[m].logRms, 4))).join("")}
<details><summary>All ${cal.trials.length} choices</summary><p class="hint">Access × wait × dispersion in minutes</p>
${[...cal.trials]
  .sort((a, b) => a.loss - b.loss)
  .map((t) => fact(t.params.join(" × "), fmt(t.loss, 5)))
  .join("")}</details>
</section></div>`;
}
function sensitivity() {
  if (!result) return "";
  return `<details><summary>Check changes in station IDs</summary>
<p>Fourteen older stations needed a match by stop code and name. One area ID referred to Buzenval in 2015 and Avron in the newer timetable. Removing all fourteen gives the following changes in weighted error.</p>
${Object.entries(result.stable)
  .map(([y, s]) =>
    fact(
      y + " · " + s.count + " unchanged IDs",
      (s.improvementPP < 0 ? "+" : "−") +
        fmt(Math.abs(s.improvementPP), 2) +
        " pp",
    ),
  )
  .join("")}</details>`;
}
function method() {
  return `<div class="cols"><div class="stack">
<section class="panel"><h2>What the test measures</h2>
<p>Front Populaire opened in December 2012. Mairie de Montrouge followed in March 2013. The test estimates established demand at these two new terminals. It cannot measure how many trips were newly created or diverted from other stations.</p>
<p>${run.protocol.primary} ${run.protocol.repeat}</p>
<h3 class="sep">Common comparison market</h3><p>${run.protocol.denominator} ${run.protocol.coverage}</p>
<p>WAPE divides the sum of absolute station errors by the sum of observed shares. An 80% band uses the 80th percentile of absolute log errors in the five training folds. The same folds select the gate rule, so these ranges can be optimistic.</p>${sensitivity()}
</section>
<section class="panel"><h2>Four models, one training panel</h2>
<p><b>Land use</b> uses service and access to homes and jobs. <b>Households</b> adds linked daily trips using the existing 2019 population. <b>Historical</b> replaces that population, commute flows and vehicle mix. <b>Calibrated</b> fits household travel and selects an entry rule.</p>
<p>All use the same 300 older Métro stations and three demand regressions. Later data supply age profiles, trip diaries, facilities, road geometry and a cut-back 2023 timetable. This is a retrospective reconstruction with held-out outcomes. Later inputs can encode changes that followed the projects.</p>
</section></div>
<aside class="stack"><section class="panel"><h2>Forecast lock</h2>
<p>${matches ? "Model files match the frozen run." : "Model code has changed since this run."}</p>
<p class="hash">SHA-256 · ${sha}</p>${fact("Seed", run.seed)}${fact("Nominal weight", run.weight)}
</section>
<section class="panel"><h2>Source files</h2>
${Object.entries({ ...run.sources, ...result?.sources })
  .map(([key, v]) => `<p><a href="${v.url}">${key} ↗</a></p>`)
  .join("")}
</section></aside></div>`;
}
function render() {
  const key = ["fit", "method"].includes(location.hash.slice(1))
    ? location.hash.slice(1)
    : "test";
  for (let el of document.querySelectorAll("#pages a")) {
    if (el.hash === "#" + key) el.setAttribute("aria-current", "page");
    else el.removeAttribute("aria-current");
  }
  view.innerHTML = { test, fit: calibration, method }[key]();
}
view.addEventListener("click", (e) => {
  const button = e.target.closest("button[data-value]");
  if (!button) return;
  const id = button.parentNode.id,
    value = button.dataset.value;
  if (id === "model") selected = value;
  if (id === "period") year = value;
  if (id === "region") region = Number(value);
  render();
  document.querySelector(`#${id} .on`).focus({ preventScroll: true });
});
addEventListener("hashchange", render);
render();
