const { run, sha, outcomes, current, labels, days } = JSON.parse(
  document.getElementById("data").textContent,
);
const view = document.getElementById("view");
let year = run.years[0],
  day = 1,
  caseId = "latest",
  modern = !!current;
const n = (v) => Math.round(v).toLocaleString("en-US");
const pct = (v, d = 2) => v.toFixed(d) + "%";
const signed = (v) => (v > 0 ? "+" : "");
const change = (v) => signed(v) + pct(v);
const avg = (values) => values.reduce((a, b) => a + b, 0) / values.length;
const old = run.models.economic,
  full = run.models.full,
  start = avg(run.train.mean);
const summary = (items) =>
  `<section class="summary">${items.map(([a, b, c]) => `<div><small>${a}</small><b>${b}</b><span>${c}</span></div>`).join("")}</section>`;
const table = (headers, rows) =>
  `<div class="scroll"><table><thead><tr>${headers.map((h) => `<th>${h}</th>`).join("")}</tr></thead><tbody>${rows.map(([active, ...row]) => `<tr class="${active ? "sel" : ""}">${row.map((v) => `<td>${v}</td>`).join("")}</tr>`).join("")}</tbody></table></div>`;
const toggle = (key, options, chosen) =>
  `<div class="switch">${options.map(([k, label]) => `<button data-${key}="${k}" class="${k === chosen ? "on" : ""}" aria-pressed="${k === chosen}">${label}</button>`).join("")}</div>`;
const bars = (items) =>
  items
    .map(
      ([label, value, disp]) =>
        `<div class="meterRow"><span>${label}</span><span class="rail"><i style="width:${value}%"></i></span><b>${disp}</b></div>`,
    )
    .join("");
const byHome = (m) =>
  bars(
    ["Paris", "Inner suburbs", "Outer suburbs"].map((k) => [
      k,
      (100 * m.origin[k]) / m.mean,
      n(m.origin[k]),
    ]),
  );
function chart(series) {
  const max = Math.max(...series.flatMap((s) => s[2])) * 1.03;
  return `<div class="keys">${series.map(([title, k]) => `<span><i class="${k}"></i>${title}</span>`).join("")}</div>
 <div class="columns">${days.map((label, i) => `<button data-day="${i}" aria-pressed="${day === i}" aria-label="${label}, ${series.map(([title, k, x]) => title + " " + n(x[i])).join(", ")}"><span class="bars">${series.map(([title, k, x]) => `<i class="${k}" style="height:${(100 * x[i]) / max}%"></i>`).join("")}</span>${label}</button>`).join("")}</div>
 <div class="values" aria-live="polite"><strong>${days[day]}</strong>${series.map(([title, k, x]) => `<div><span class="mini">${title}</span><b>${n(x[day])}</b></div>`).join("")}</div>`;
}
function test() {
  const actual = outcomes?.observed[year],
    m = outcomes?.metrics[year];
  const good = m?.gain > 0;
  const initial = m?.scores.economic,
    combined = m?.scores.full;
  const series = [
    ["Previous", "base", old.prediction],
    ["All four", "full", full.prediction],
  ];
  if (m) series.push(["Observed", "obs", actual.mean]);
  const details = Object.entries(labels).map(([key, label], i) => {
    const r = run.models[key],
      s = m?.scores[key];
    return [
      key === "full",
      (i >= 2 ? "＋ " : "") + label,
      n(r.mean),
      change(100 * (r.mean / start - 1)),
      ...(s ? [pct(s.wape), signed(s.bias) + n(s.bias)] : []),
    ];
  });
  return `<div class="spread"><div><h2>Weekday validations</h2><p>${m ? `${year === run.years[0] ? "Primary test" : "Earlier check"} · 13–30 November ${year} · Whole line` : "Sealed forecast · Outcomes hidden"}</p></div>
 ${
   m
     ? toggle(
         "year",
         run.years.map((y) => [y, "Nov " + y]),
         year,
       )
     : ""
 }</div>
 ${summary([["Previous", n(old.mean), m ? pct(initial.wape) + " error" : "Economic model"], ["All four", n(full.mean), m ? pct(combined.wape) + " error" : "Updated model"], m ? ["Observed", n(m.mean), change(m.uplift) + " vs 2023"] : ["Baseline", n(start), "Nov 2023"]])}
 <div class="cols"><section class="panel"><div class="spread"><h2>By day of week</h2><span class="mini">Select a day for counts</span></div>${chart(series)}</section>
 <section class="panel">${
   m
     ? `<small>Change in weighted error</small><b class="delta ${good ? "gain" : "loss"}">${Math.abs(m.gain).toFixed(2)} pp ${good ? "lower" : "higher"}</b>
 <p>The full forecast was closer on ${m.weekdayWins} of 5 weekdays. Its average was ${n(Math.abs(combined.bias))} validations ${combined.bias > 0 ? "above" : "below"} the observed count.</p>
 <div class="sep"><h3>Growth from 2023</h3>
 ${bars([
   ["Predicted", combined.uplift, change(combined.uplift)],
   ["Observed", m.uplift, change(m.uplift)],
 ])}</div>
 <p class="sep">The same forecast was used in both years. Other changes across the network also affect these counts.</p>`
     : `<h2>Locked before scoring</h2><p>Both evaluation years use the same forecast. Daily factors were fitted only to 2023.</p><p><code>${sha}</code></p>`
 }</section></div>
 <section class="panel"><h2>What each input changed</h2><p>Each row from regional spending onward adds one input to the row above. Order matters.</p>
 ${table(["Model", "Per day", "Growth", ...(m ? ["Error", "Bias / day"] : [])], details)}
 <p>Error is the sum of absolute gaps across five weekday averages, divided by the observed sum. Bias is predicted minus observed. A lower error is better.</p>
 ${
   m
     ? `<details class="sep"><summary>Daily observations · ${Object.keys(actual.values).length} dates</summary>${table(
         ["Date", "Day", "Validations"],
         Object.entries(actual.values)
           .sort()
           .map(([d, x]) => [
             false,
             d,
             days[(new Date(d).getUTCDay() + 6) % 7],
             n(x),
           ]),
       )}</details>`
     : ""
 }</section>`;
}
const departments = {
  75: "Paris",
  92: "Hauts-de-Seine",
  93: "Seine-Saint-Denis",
  94: "Val-de-Marne",
  77: "Seine-et-Marne",
  78: "Yvelines",
  91: "Essonne",
  95: "Val-d’Oise",
};
function inputs() {
  const c = (modern ? current : run).controls;
  const work = (modern ? current : run).population.work;
  return `<div class="spread"><h2>Paris and the suburbs</h2>${
    current
      ? toggle(
          "vintage",
          [
            ["old", "Forecast inputs"],
            ["new", "Latest data"],
          ],
          modern ? "new" : "old",
        )
      : ""
  }</div>
 <div class="cardgrid">
 <section class="panel"><small>Household spending · ${c.year}</small><h2>Where the budget goes</h2>
 ${bars(Object.entries({ housing: "Housing & utilities", food: "Food", travel: "Transport", meals: "Hotels & dining", leisure: "Leisure & culture", other: "Other" }).map(([k, l]) => [l, c.shares[k] * 100, pct(c.shares[k] * 100, 1)]))}
 <p class="sep">Estimates apply national spending changes to the 2022 Paris area basket. They influence affordability and discretionary trips.</p></section>
 <section class="panel"><small>Workplaces · ${c.base} → ${c.year}</small><h2>${n(c.flows.commuters)} commuters</h2>
 <p>INSEE recorded ${n(c.flows.pairs)} home and work pairs from ${n(c.flows.origins)} origins within the region.</p>
 <div class="values"><div><span class="mini">Private jobs in ${c.base}</span><b>${n(c.flows.oldJobs)}</b></div><div><span class="mini">In ${c.year}</span><b>${n(c.flows.jobs)}</b></div></div>
 <p class="sep">Local job changes shift destination probabilities. ${n(work.assigned)} of ${n(work.workers)} simulated workers received updated workplaces. Their median home-to-work distance is ${work.medianKm.toFixed(1)} km across the sample.</p></section>
 <section class="panel"><small>Remote work · ${c.remoteYear}</small><h2>${pct(c.remote * 100, 0)} work remotely each week</h2>
 <p>${modern ? "INSEE reports days per week for regular remote workers. Counting three or more as three gives 1.98 days." : "The regional share comes from INSEE. The forecast assumes two days per regular remote worker and estimates sector differences."}</p>
 <div class="pill"><strong>${pct(c.remote * c.days * 20, 1)} of workdays at home</strong><p>Model expectation over five weekdays. Higher remote attendance on Mondays and Fridays is assumed.</p></div></section>
 <section class="panel"><small>Income · ${c.quarter}</small><h2>Local wages and buying power</h2>
 <p>${c.base} living standards and poverty estimates set local budgets. Private payroll per job estimates income changes. French prices rose ${pct(100 * (c.deflator - 1))} over the comparison period.</p>
 <p class="sep">This is a proxy for household income. Changes to the income survey make direct comparisons between releases unreliable.</p></section></div>
 <section class="panel"><h2>Payroll by workplace department</h2><p>Trailing four quarters through ${c.quarter} versus ${c.base}. The price adjustment uses French HICP through ${c.macroMonth}.</p>
 ${table(
   ["Department", "Nominal", "Real"],
   Object.entries(departments).map(([k, d]) => [
     false,
     k + " · " + d,
     change(100 * (c.payroll[k] - 1)),
     change(100 * (c.payroll[k] / c.deflator - 1)),
   ]),
 )}</section>`;
}
function today() {
  const choices = {
    latest: "Latest estimates",
    office: "All work on site",
    three: "3 days remote for regulars",
    squeeze: "5% less real income",
    noGrowth: "No real income growth",
  };
  const a = current.models.latest,
    r = current.models[caseId],
    delta = r.mean - a.mean;
  return `<div class="spread"><div><h2>2026 scenario lab</h2><p>Simulated weekdays · Same network and 2023 calibration</p></div>
 <select id="case" aria-label="Scenario">${Object.entries(choices)
   .map(
     ([k, label]) =>
       `<option value="${k}" ${caseId === k ? "selected" : ""}>${label}</option>`,
   )
   .join("")}</select></div>
 ${summary([
   ["Per day", n(r.mean), "T3b validations"],
   ["Difference", signed(delta) + n(delta), "vs latest estimates"],
   ["Work tours", pct((100 * r.commute) / r.mean, 1), "of validations"],
 ])}
 <div class="cols"><section class="panel"><h2>Weekday demand</h2>${chart([
   ["Latest", "base", a.prediction],
   ["Selected", "full", r.prediction],
 ])}</section>
 <section class="panel"><h2>By home location</h2>${byHome(r)}<p class="sep">Counts group simulated validations by the traveller’s home. They include journeys in both directions.</p><p>Scenarios change household inputs while keeping the post-extension timetable fixed. These estimates have no 2026 validation target.</p></section></div>
 <section class="panel"><h2>All scenarios</h2>${table(
   ["Assumption", "Per day", "Difference"],
   Object.entries(choices).map(([k, label]) => [
     caseId === k,
     label,
     n(current.models[k].mean),
     change(100 * (current.models[k].mean / a.mean - 1)),
   ]),
 )}</section>`;
}
function method() {
  const spread = full.sensitivity;
  return `<div class="cols"><section class="panel"><h2>What was held out?</h2>
 <p>Paris extended T3b to Porte Dauphine on 5 April 2024. The study compares whole-line validations in November 2023 with November 2025. November 2024 is a second check on the same project.</p>
 <p>Both forecasts were locked before scoring. Data refer to pre-opening conditions, except the extension timetable. Several sources were published or revised later, so this is a retrospective test. Latest scenarios are separate.</p>
 <h3 class="sep">How the model works</h3>
 <p>${n(run.population.agents)} synthetic residents make ${n(run.population.legs)} trips. We compare direct tram and connecting rail routes against the existing railway and household travel plans. Trip frequency and fare sensitivity vary with household budgets. Remote work reduces the weight of the whole work outing.</p>
 <p>The previous model uses existing household plans and economic rules in the same tram router. The earlier station model cannot score a tram line directly. Each variant matches 2023 counts by weekday before projecting the extension.</p>
 <p>T3b service changes from ${run.service[0].trips} to ${run.service[1].trips} scheduled runs. The 2023 connecting railway stays fixed. Walking and bus access are approximations.</p>
 <h3 class="sep">What we can conclude</h3>
 <p>Tickets measure validations, including transfers. They cannot isolate new riders, individual stations or the extension’s causal effect. The two years share one line and do not establish performance elsewhere.</p></section>
 <div class="stack"><section class="panel"><h2>Route choice sensitivity</h2><b class="delta">${n(Math.min(...spread))} – ${n(Math.max(...spread))}</b>
 <p>Predicted weekday validations when the route choice scale varies between 5 and 7 minutes. This range tests one assumption and has no statistical coverage guarantee.</p></section>
 <section class="panel"><h2>Forecast record</h2><p>SHA-256 of the sealed predictions</p><p><code>${sha}</code></p>
 <p class="sep">We require two observations per weekday. Suppressed values below five count as 2.5. Each weekday has equal weight.</p></section></div></div>
 <section class="panel sources"><h2>Source records</h2>
 <p><a href="https://www.insee.fr/fr/statistiques/7649921">Paris basket</a><a href="https://www.insee.fr/fr/statistiques/8988813">Household spending</a>
 <a href="https://www.insee.fr/fr/statistiques/8201899">2021 commutes</a><a href="https://www.insee.fr/fr/statistiques/8998300">2023 commutes</a>
 <a href="https://www.insee.fr/fr/statistiques/8739400">Remote work</a>
 <a href="https://www.insee.fr/fr/statistiques/7756729">2021 incomes</a><a href="https://www.insee.fr/fr/statistiques/8984752">2023 incomes</a>
 <a href="https://open.urssaf.fr/explore/dataset/etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last/information/">Private jobs</a>
 <a href="https://open.urssaf.fr/explore/dataset/effectifs-salaries-et-masse-salariale-du-secteur-prive-par-departement-x-grand-s/information/">Quarterly payroll</a>
 <a href="https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-surface/information/">IDFM validations</a></p></section>`;
}
function render() {
  const links = [...document.querySelectorAll("#pages a")];
  const active =
    links.find((a) => a.hash === location.hash && !a.hidden) ?? links[0];
  for (const a of links)
    if (a === active) a.setAttribute("aria-current", "page");
    else a.removeAttribute("aria-current");
  view.innerHTML = { test, inputs, today, method }[active.hash.slice(1)]();
}
document.querySelector('a[href="#today"]').hidden = !current;
view.addEventListener("click", (event) => {
  const b = event.target.closest("button");
  if (!b) return;
  const { day: d, year: y, vintage: v } = b.dataset;
  if (d !== undefined) day = Number(d);
  if (y) year = Number(y);
  if (v) modern = v === "new";
  const idx = [...view.querySelectorAll("button")].indexOf(b);
  render();
  view.querySelectorAll("button")[idx]?.focus({ preventScroll: true });
});
view.addEventListener("change", (event) => {
  if (event.target.id !== "case") return;
  caseId = event.target.value;
  render();
  document.getElementById("case").focus({ preventScroll: true });
});
window.addEventListener("hashchange", render);
render();
