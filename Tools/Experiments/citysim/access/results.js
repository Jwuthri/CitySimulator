const {
  run: r,
  scores,
  scenarios,
  audit,
  sha,
  matches,
} = JSON.parse(document.getElementById("data").textContent);
const view = document.getElementById("view");
const models = {
  household: "Households",
  access: "+ Catchments",
  feeder: "+ Feeder buses",
  induced: "+ New trips",
  economic: "+ Economy",
};
const gates = ["S72396", "S426083", "S426093"];
const metro = "M69884";
let year = "2018",
  project = "t11",
  chosen = "economic",
  gate = gates[0],
  scenario = "today";
const f = (n, d = 0) =>
  n.toLocaleString("en-US", {
    maximumFractionDigits: d,
    minimumFractionDigits: d,
  });
const pct = (n, d = 2) => f(100 * n, d) + "%";
const signed = (n, d = 1) => (n > 0 ? "+" : "") + f(n, d);
const eur = (n) => "€" + f(n);
const fact = (k, v) =>
  `<div class="tileline"><span>${k}</span><b>${v}</b></div>`;
const card = (k, v, h, cls = "") =>
  `<div><small>${k}</small><b class="${cls}">${v}</b><span>${h}</span></div>`;
const row = (label, n, max, style = "", text = f(n)) =>
  `<div class="barline"><span>${label}</span><div class="track"><i class="${style}" style="width:${pct(n / Math.max(0.000001, max))}"></i></div><b>${text}</b></div>`;
const tabs = (id, choices, key) =>
  `<div id="${id}" class="switch">${Object.entries(choices)
    .map(
      ([v, label]) =>
        `<button data-key="${v}" class="${key === v ? "on" : ""}" aria-pressed="${v === key}">${label}</button>`,
    )
    .join("")}</div>`;
const dropdown = (id, label, choices, key) =>
  `<label>${label}<select id="${id}">${Object.entries(choices)
    .map(
      ([v, label]) =>
        `<option value="${v}" ${v === key ? "selected" : ""}>${label}</option>`,
    )
    .join("")}</select></label>`;
function accuracy() {
  const main = project === "t11",
    keys = main ? gates : [metro];
  const s = scores?.scores[year],
    m = s?.metrics[project],
    delta = m ? (m[chosen].wape - m.household.wape) * 100 : 0;
  const max = Math.max(
    ...keys.flatMap((k) => [
      r.stations[k].household.point,
      r.stations[k][chosen].point,
      s?.actual[k] || 0,
    ]),
  );
  const bars = keys
    .map((k) => {
      const station = r.stations[k],
        actual = s?.actual[k],
        estimate = station[chosen];
      const bias = estimate.point / actual - 1;
      const days = scores?.observations[year][k].values.filter(
        (v) => v !== null,
      ).length;
      return `<section class="sep compare"><div class="between"><h3>${station.name}</h3>${s ? `<b>${pct(Math.abs(bias), 1)} ${bias > 0 ? "high" : "low"}</b>` : ""}</div>
${row("Households", station.household.point, max)}
${row(models[chosen].slice(2), estimate.point, max, "economic")}
${s ? row("Observed", actual, max, "actual") : ""}
<p class="hint">80% band ${estimate.range80.map((n) => f(n)).join(" – ")}${s ? " · " + days + " reporting days" : ""}</p></section>`;
    })
    .join("");
  return `<div class="between">${tabs("project", { t11: "T11 Express", line8: "Line 8 check" }, project)}
${s ? tabs("year", { 2018: "Nov 2018", 2017: "Nov 2017" }, year) : "<b>Locked predictions</b>"}</div>
${main ? "" : `<div class="note">Pointe du Lac was excluded from this fit. Earlier research used it as a control and it was already open in 2016. This is a secondary check.</div>`}
<div class="summary">${s ? [card("Previous error", pct(m.household.wape), "Household benchmark"), card("Model error", pct(m[chosen].wape), "Through " + models[chosen].slice(2).toLowerCase()), card("Change", signed(delta, 2) + " pp", delta < 0 ? "Lower error" : "Higher error", delta < 0 ? "good" : "bad")].join("") : [card("Training", "2016", "November"), card("Stations", r.controls, "Métro and suburban rail"), card("Test", "Sealed", "Outcomes hidden")].join("")}</div>
<div class="cols"><section class="panel">
<div class="between"><h2>Daily validations</h2>${dropdown(
    "model",
    "Through",
    Object.fromEntries(
      Object.entries(models)
        .slice(1)
        .map(([k, v]) => [k, v.slice(2)]),
    ),
    chosen,
  )}</div>
<p>${main ? "Three new stations on the Épinay-sur-Seine to Le Bourget section." : "Créteil · Line 8 extension"} ${s && year === "2017" ? "Early service check." : ""}</p>
${bars}</section>
<aside class="stack"><section class="panel"><h2>${s ? "What changed the error?" : "Test protocol"}</h2>
${
  s
    ? `<p>Each row adds one feature to the previous model. Lower weighted absolute error is better.</p><div class="sep">${Object.keys(
        models,
      )
        .map((k) =>
          row(
            models[k],
            m[k].wape,
            Math.max(...Object.values(m).map((v) => v.wape)),
            k === chosen ? "economic" : "",
            pct(m[k].wape),
          ),
        )
        .join("")}</div>
<div class="note">${m[chosen].inside80} of ${keys.length} observations inside the estimated range. ${f(m[chosen].mae)} validations off per station on average.</div>`
    : `<p>${r.protocol.primary}</p>`
}
</section><section class="panel"><h2>How to read this</h2>
<p>${main ? "The 2018 test uses the first full calendar year. The same forecast is checked against 2017, a few months after opening." : "This single-station result stays separate from the T11 test."}</p>
<p>All historical estimates use 2016 conditions. Later economic scenarios stay separate.</p>
<p><a href="#method">Review the inputs and assumptions →</a></p></section></aside></div>`;
}
const colors = ["#0c8672", "#70b8bd", "#9a73bd", "#dd9234"];
const modes = ["Walk", "Cycle", "Park & ride", "Feeder bus"];
const sum = (x) => x.reduce((a, b) => a + b, 0);
function split(values) {
  const total = sum(values);
  return `<div class="stacked">${values.map((n, i) => `<span style="background:${colors[i]};width:${pct(n / (total || 1))}"></span>`).join("")}</div>
${values.map((v, i) => fact(`<i class="dot" style="background:${colors[i]}"></i>${modes[i]}`, f(v) + " · " + pct(v / (total || 1), 1))).join("")}`;
}
function access() {
  const p = r.population;
  const x = r.diagnostics.economic[gate === metro ? "before" : "after"];
  const g = x.gates[gate];
  return `<div class="between"><h2>Getting to the station</h2>${dropdown("gate", "Station", Object.fromEntries([...gates, metro].map((k) => [k, r.stations[k].name])), gate)}</div>
<div class="summary">${
    card("Round trips", f(sum(g.modes)), "Starting at this gate") +
    card("By bus", pct(g.modes[3] / sum(g.modes), 1), "Feeder share") +
    card("New outings", f(g.new, 1), "From previously free time")
  }</div>
<div class="cols"><div class="panel"><h2>${r.stations[gate].name}</h2>
<p>How residents reach the gate on an average simulated weekday. Each round trip is counted once.</p>${split(g.modes)}
<h3 class="sep">Most used feeders</h3>
<p>Estimated scheduled round trips by outbound bus route.</p>
${g.routes.map(([k, n]) => row("Bus " + k, n, g.routes[0][1], "economic", f(n, 1))).join("") || "<p>No matched feeder.</p>"}
<div class="note">These shares describe simple adult tours with one destination. The validation forecast also uses other trips, station service and surrounding jobs.</div></div>
<div class="stack"><section class="panel"><h2>Access network</h2>
${fact("Bus stops", f(p.busStops))}${fact("Scheduled connections", f(p.links))}${fact("Park-and-ride gates", p.parkGates)}${fact("Parking spaces", f(p.spaces))}
<p>Walking and cycling use street lengths. Bus riders need trips out and back. Drivers need a reserved car and a station with parking capacity.</p>
</section><section class="panel"><h2>Where trips come from</h2>
<p>Of ${f(x.tours)} modeled tours, ${f(x.eligible)} have a feasible rail option. Changes in mode can move existing trips onto rail or away from it.</p>
${fact("Switched to rail", f(x.switched))}${fact("Switched away", f(x.lost))}${fact("New round trips", f(x.new, 1))}
<p class="hint">Region-wide weighted estimates against the household plans. Extra trips use free time and improved access relative to ${gate === metro ? "removing Pointe du Lac" : "the network without T11"}.</p></section></div></div>`;
}
const priceNames = {
  prices: "All prices",
  rent: "Rent",
  food: "Food",
  energy: "Home energy",
  petrol: "Petrol",
  diesel: "Diesel",
  rail: "Rail prices",
  pass: "Navigo / mo",
  wage: "Gross SMIC / mo",
  unemployment: "Unemployment",
  cac: "CAC 40",
};
function price(k, v) {
  if (k === "pass" || k === "wage") return "€" + f(v, 2);
  if (k === "unemployment") return f(v, 1) + "%";
  return f(v, 2);
}
function economy() {
  if (!scenarios)
    return "<section class='panel'><h2>Historical inputs only</h2><p>The blind report excludes the later economic scenarios.</p></section>";
  const { cases, current } = scenarios;
  const selected = cases[scenario],
    ref =
      cases[
        scenario === "market"
          ? "exposed"
          : scenario === "today"
            ? "historic"
            : "today"
      ];
  const diff = sum(selected.info.modes) - sum(ref.info.modes),
    m = selected.info;
  const obs = current.values;
  return `<div class="between"><h2>Living costs · ${current.month}</h2>
${dropdown("scenario", "Scenario", Object.fromEntries(Object.entries(cases).map(([k, v]) => [k, v.label])), scenario)}</div>
<div class="summary">${
    card("Budget", eur(selected.pockets[1]), "Median remaining per month") +
    card("Rail tours", f(sum(m.modes)), signed(diff, 0) + " vs " + ref.label) +
    card("New outings", f(m.new, 1), "Estimated extra round trips")
  }</div>
<div class="cols"><section class="panel">
<div class="between"><h2>Economic conditions</h2><span class="pill">${selected.label}</span></div>
<p>Observed values in France and Île-de-France. Annual changes compare the same month last year. Price indices use 2025 = 100.</p>
<div class="metrics"><small>Indicator</small><small>Oct 2026</small><small>Annual Δ</small><small>Scenario</small>
${Object.entries(priceNames)
  .map(
    ([key, name]) =>
      `<span>${name}</span><b>${price(key, obs[key])}</b><span>${key === "pass" ? "—" : key === "unemployment" ? signed(obs[key] - current.previous[key]) + " pp" : signed(100 * (obs[key] / current.previous[key] - 1)) + "%"}</span><b>${price(key, selected.prices[key])}</b>`,
  )
  .join("")}</div>
<div class="note">${scenario === "market" || scenario === "exposed" ? "Equity stress test assumes holdings worth one year's income and 3% of gains or losses passed through to spending. The crash is compared with the same exposed households." : "Stock prices are tracked separately. Choose an equity scenario to model market exposure. The baseline assumes no direct effect on spending."}</div>
<p class="hint">The 2016 price scenario uses October 2016 levels. Any later scenario holds the same population, street network and timetable fixed. The results isolate changes in economic conditions.</p></section>
<aside class="stack"><section class="panel"><h2>Household purchasing power</h2>
<p>Modeled amount left per month after housing, food and energy, in nominal euros per consumption unit.</p>
${["10th percentile", "Median", "90th percentile"].map((t, i) => fact(t, eur(selected.pockets[i]))).join("")}
<p class="hint">INSEE neighborhood living standards with assumed spending shares and minimum wage growth as a proxy. Percentiles cover sampled tours.</p>
</section>
<section class="panel"><h2>Travel impact</h2>
${fact("Compared with", ref.label)}
${fact("Change in rail tours", signed(diff, 0))}
${fact("Extra outings · change", signed(m.new - ref.info.new, 1))}
<p>Regional simple round trips by rail. Branches use the same sampled residents and travel choices.</p>
</section></aside></div>`;
}
function daily() {
  if (!scores || project !== "t11") return "";
  const check = audit?.periods[year];
  return `<details class="panel" id="audit"><summary>Inspect daily counts and the wider test window</summary>
<p>Large changes can reflect demand, service disruption or validation equipment. The ticket files alone cannot distinguish the cause. All reporting days remain in the main score.</p>
<div class="metrics"><small>Date</small><small>Villetaneuse</small><small>Stains</small><small>Dugny</small>
${r.protocol.dates[year].map((d, i) => `<span>${d.slice(5)}</span>${gates.map((k) => `<b>${scores.observations[year][k].values[i] ?? "—"}</b>`).join("")}`).join("")}</div>
${
  check
    ? `<h3 class="sep">Wider check · ${check.days} common dates</h3><p>After scoring, we repeated the comparison on all Tuesdays through Thursdays from July to December. This includes school holidays. The original predictions stay fixed.</p>
${fact("Error on daily means", pct(check.mean.wape.household) + " → " + pct(check.mean.wape[chosen]))}
${fact("Error on daily medians", pct(check.median.wape.household) + " → " + pct(check.median.wape[chosen]))}`
    : ""
}</details>`;
}
function method() {
  const p = r.population;
  return `<div class="cols">
<div class="stack"><section class="panel"><h2>What was held out?</h2>
<p>The first T11 section opened in 2017. Three gates were new to rail. Le Bourget and the other interchanges stay outside the test because existing lines already served them.</p>
<p>Each model fits the same ${r.controls} stations using November 2016 counts. We locked the forecasts before loading the two later validation archives. The primary comparison covers November 2018. November 2017 checks the same forecasts during early service.</p>
<p>${r.protocol.secondary} ${r.protocol.coverage}</p>
<h3 class="sep">Measuring accuracy</h3>
<p>Weighted absolute percentage error divides the sum of absolute station misses by the observed total. An error above 100% is possible. The 80% bands come from absolute log errors in five geographic folds of older stations. They do not include all historical uncertainties.</p>
</section>
<section class="panel"><h2>What the model assumes</h2>
<p>${f(p.agents)} synthetic people represent ${f(p.residents)} residents aged 6 and up. Incomes, households and ages come from 2015 cells and jobs from 2016 flows. Trip diaries, facilities, streets and the cut-back timetable use later data.</p>
<p>Only simple adult round trips are rerouted. Walking and cycling use a road network proxy. Bus transfers use nearby stops and a limited set of directed departures. Other tours keep the household model’s rules. The extra outings use daily gaps and a time-sensitive activity choice.</p>
<p>Spending shares, wage pass-through, bicycle access, trip sensitivity and market exposure are assumptions. Local living standards are area averages. October 2026 indicators enter only the later scenarios. Travel volumes represent a fixed population under different conditions.</p>
</section></div><aside class="stack">
<section class="panel"><h2>Forecast lock</h2><p>${matches ? "The model matches the locked version." : "Model files have changed since locking."}</p>
<p class="hash">SHA-256 · ${sha}</p>${fact("Seed", r.seed)}${fact("Nominal weight", r.weight)}
${fact("Commute flows", f(p.flows))}${fact("Populated cells", f(p.cells))}</section>
<section class="panel"><h2>Sources</h2>
${Object.entries({ ...r.sources, ...scores?.sources })
  .map(([k, v]) => `<p><a href="${v.url}">${k} ↗</a></p>`)
  .join("")}
<p><a href="https://data.iledefrance-mobilites.fr/explore/dataset/parking_relais_idf/">Park-and-ride sites ↗</a></p>
<details><summary>Economic series</summary>
${Object.entries(r.economy.sources)
  .map(
    ([k, v]) =>
      `<p><a href="${v.url}">${priceNames[k]}${k === "pass" ? " 2016" : ""} ↗</a></p>`,
  )
  .join("")}
${scenarios ? `<p><a href="${scenarios.current.sources.pass.url}">Navigo 2026 ↗</a></p>` : ""}</details>
</section></aside></div>`;
}
function render() {
  const page = location.hash.slice(1);
  const tab = ["access", "economy", "method"].includes(page) ? page : "test";
  for (const el of document.querySelectorAll("#pages a")) {
    if (el.hash === "#" + tab) el.setAttribute("aria-current", "page");
    else el.removeAttribute("aria-current");
  }
  view.innerHTML =
    tab === "test" ? accuracy() + daily() : { access, economy, method }[tab]();
}
view.addEventListener("change", (e) => {
  const { id, value } = e.target;
  if (id === "model") chosen = value;
  if (id === "gate") gate = value;
  if (id === "scenario") scenario = value;
  render();
  document.getElementById(id)?.focus({ preventScroll: true });
});
view.addEventListener("click", (e) => {
  const button = e.target.closest("button[data-key]");
  if (!button) return;
  const id = button.parentNode.id;
  if (id === "project") project = button.dataset.key;
  if (id === "year") year = button.dataset.key;
  render();
  document.querySelector("#" + id + " .on").focus({ preventScroll: true });
});
addEventListener("hashchange", render);
render();
