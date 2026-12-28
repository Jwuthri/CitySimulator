const $ = (id) => document.getElementById(id);
const { run: r, years, forecast: hash } = JSON.parse($("data").textContent);
const models = [
  "Ensemble",
  ...r.agents.map((x) => x.agent.name),
  "Simple baseline",
];
let year = "2025",
  agent = "Ensemble",
  tab = "comparison",
  group = "new",
  pick = r.new.at(-1);
const fmt = (n, d = 0) =>
  n.toLocaleString("en-GB", {
    maximumFractionDigits: d,
    minimumFractionDigits: d,
  });
const signed = (n, d = 0) => (n > 0 ? "+" : "") + fmt(n, d);
const pct = (n) => fmt(n * 100, 1) + "%";
const esc = (v) =>
  String(v)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;");
const labels = {
  new: "New stations",
  legacy: "Nearby stations",
  bus: "Feeder buses",
};
const list = (k) => (k === "bus" ? r.lines.map((n) => "Bus " + n) : r[k]);
const block = (title, body) =>
  `<section class="panel"><h3>${title}</h3>${body}</section>`;
const info = (body) => `<div class="tip">${body}</div>`;
const table = (header, rows) =>
  `<div class="scroll"><table><thead><tr>${header.map((x) => `<th>${x}</th>`).join("")}</tr></thead><tbody>${rows.join("")}</tbody></table></div>`;
const row = (items, on = false) =>
  `<tr class="${on ? "selected" : ""}">${items.map((x) => `<td>${x}</td>`).join("")}</tr>`;
const buttons = (obj, key, value) =>
  `<div class="switch">${Object.entries(obj)
    .map(
      ([v, label]) =>
        `<button data-${key}="${v}" class="${v === value ? "picked" : ""}" aria-pressed="${v === value}">${label}</button>`,
    )
    .join("")}</div>`;
const yearButtons = () => buttons({ 2024: "2024", 2025: "2025" }, "year", year);
const pred = (a, y) =>
  a === "Ensemble"
    ? r.ensemble[y].package.forecast
    : a === "Simple baseline"
      ? r.naive
      : r.agents.find((x) => x.agent.name === a).outputs[y].package.forecast;
const station = (n) => (n === "Rosny-Bois-Perrier" ? "Rosny–Bois-Perrier" : n);
function overview() {
  const first = years["2024"].scores[agent].new;
  const last = years["2025"].scores[agent].new;
  $("growth").innerHTML = `<b>Nov 2024 → Nov 2025</b> <span>${signed(last.total - first.total)} predicted</span> <span>${signed(last.observed - first.observed)} observed</span> <span>daily taps across the six new stations</span>`;
  const max = Math.max(
    ...Object.values(years).flatMap((y) => [
      y.scores[agent].new.total,
      y.scores[agent].new.observed,
    ]),
  );
  for (const [y, data] of Object.entries(years)) {
    const s = data.scores[agent].new;
    const bar = (v, cls) =>
      `<div class="series"><div class="rail"><i class="${cls}" style="width:${(100 * v) / max}%"></i></div><b>${fmt(v)}</b></div>`;
    $("y" + y).innerHTML =
      `<h3>Nov ${y} <span>${r.dates[y].length} weekdays</span></h3>${bar(s.total, "estimate")}${bar(s.observed, "observed")}<div class="fact">${pct(Math.abs(s.bias / s.observed))} ${s.bias > 0 ? "above" : "below"} observed</div>`;
  }
}
function comparison() {
  const y = years[year],
    p = pred(agent, year),
    g = y.scores[agent][group],
    keys = list(group);
  const max = Math.max(...keys.flatMap((k) => [p[k], y.actual[k]]));
  const newGates = group === "new";
  const line = newGates
    ? `<div class="axis"><span>← Mairie des Lilas</span><span>Eastbound</span></div><div class="stopline">${keys.map((k, i) => `<button data-stop="${i}" class="${k === pick ? "picked" : ""}"><i></i><span>${station(k)}</span></button>`).join("")}</div>`
    : "";
  const rows = keys.map((k, i) => {
    const a = y.actual[k],
      b = p[k];
    const w = (x) => (100 * x) / max;
    return row(
      [
        `<button class="link" data-stop="${i}">${station(k)}</button>`,
        ...(newGates ? [] : [fmt(r.counts[k])]),
        `<div class="pair"><i class="estimate" style="width:${w(b)}%"></i><i class="observed" style="width:${w(a)}%"></i></div>`,
        fmt(b),
        `<span class="score">${fmt(a)}</span>`,
        signed(b - a),
        signed(100 * (b / a - 1), 1) + "%",
      ],
      pick === k,
    );
  });
  const current = y.records[pick];
  const difference = (k) => p[k] - y.actual[k];
  const largest = keys.reduce((a, b) =>
    Math.abs(difference(a)) >= Math.abs(difference(b)) ? a : b,
  );
  const other = keys.filter((k) => k !== largest);
  const remainingAbsolute = other.reduce(
    (sum, k) => sum + Math.abs(difference(k)),
    0,
  );
  const baseline = y.scores["Simple baseline"][group];
  const takeaway = newGates
    ? `The largest miss was <b>${station(largest)}</b> (${signed(difference(largest))} daily taps). The other five stations had a net error of ${signed(g.bias - difference(largest))}, with ${fmt(remainingAbsolute)} taps of absolute error.`
    : `At ${station(pick)}, the forecast change from 2023 was <b>${signed(p[pick] - r.counts[pick])}</b> daily taps. The observed change was <b>${signed(y.actual[pick] - r.counts[pick])}</b>.`;
  const note =
    group === "legacy"
      ? `After adjusting 2023 by the median change of ${signed(100 * (y.control_ratio - 1), 1)}% at ${y.panel.length} comparison stations, the observed difference is <b>${signed(y.adjusted[pick])}</b> daily taps. This is a descriptive comparison. Other changes may affect the result.`
      : group === "bus"
        ? "Whole-line bus validations include trips outside the station catchments."
        : "At Rosny, only Métro entries count. Existing RER E and transfer flows without a new validation are excluded.";
  const daily = table(
    ["Date", "Observed", "Forecast minus observed"],
    Object.entries(current.days).map(([d, v]) =>
      row([d, fmt(v), signed(p[pick] - v)]),
    ),
  );
  return `<section class="panel"><div class="row"><div class="grow">${buttons(labels, "group", group)}</div>${yearButtons()}</div>${line}${table(["Location", ...(newGates ? [] : ["2023"]), "", "Forecast", "Observed", "Error", "Error %"], rows)}
 <div class="foot"><b>${pct(g.wape)} weighted absolute error</b>${agent === "Simple baseline" ? "" : `<span>${pct(baseline.wape)} for the simple baseline</span>`}<span>${signed(g.bias)} net error</span></div>
 <p>${takeaway}</p>
 ${info(`<b>${station(pick)} · ${year}</b> &nbsp; ${note}<details><summary>Daily counts · ${esc(current.labels.join(" / "))}</summary>${daily}</details>`)}
 </section>`;
}
function modelsPanel() {
  const scores = Object.entries(years)
    .map(([y, data]) =>
      table(
        ["Model · " + y, "New stations", "Nearby stations", "Buses"],
        models.map((a) =>
          row(
            [
              `<button class="link" data-agent="${a}">${a}</button>`,
              ...Object.keys(labels).map((k) => pct(data.scores[a][k].wape)),
            ],
            a === agent,
          ),
        ),
      ),
    )
    .join("");
  return (
    block(
      "Which model forecast best?",
      `<p>Lower is better. Weighted absolute error divides the sum of individual absolute errors by all observed validations in that group. Select a model to inspect its predictions.</p>${scores}${info("The simple baseline assigns each new station the median count of six nearby stations and holds existing usage at its 2023 level.")}`,
    ) +
    block(
      "How the agents were combined",
      table(
        [
          "Hypothesis",
          "2023 error",
          "Weight",
          "Walk cost",
          "Transfer cost",
          "2024 uptake",
        ],
        r.agents.map((a, i) =>
          row([
            a.agent.name,
            pct(a.wape),
            pct(r.weights[i]),
            a.agent.walk + "×",
            a.agent.transfer + " min",
            pct(a.agent.adoption),
          ]),
        ),
      ) +
        "<p>Each agent estimates a demand scale on 21 existing gates and predicts the remaining gate in turn. The forecast averages their results using inverse squared error weights. Travel choices adjust through nine iterations. In 2025 the model assumes full uptake. No outcomes were used to select weights.</p>",
    )
  );
}
function operations() {
  const v = r.ensemble[year],
    m = v.metro,
    b = v.package;
  const field = (a, k) => fmt(a[k], 1);
  const states = [r.initial, m, b, r.stress];
  const routes = [
    ...new Set([0, 2].flatMap((i) => Object.keys(r.network[i].bus))),
  ].sort((a, b) => Number(a) - Number(b));
  const service = table(
    ["Scheduled service", "Nov 2023", "Opening plan"],
    [
      ["Line 11 stops", "stops"],
      ["All-day inbound runs", "inbound"],
      ["07–09 inbound runs", "peak_runs"],
      ["Mean interval · seconds", "headway_seconds"],
      ["Median peak ride · min", "runtime"],
      ["Minimum full-run fleet", "minimum_fleet"],
    ].map(([label, k]) => row([label, r.network[0][k], r.network[2][k]])),
  );
  const results = table(
    [
      "Ensemble · " + year,
      "2023",
      "Metro only",
      "Metro + buses",
      "2025 half service",
    ],
    [
      ["Average wait · min", "wait"],
      ["Peak onboard", "peak_load"],
      ["Denied boardings", "denials"],
      ["Unserved at cutoff", "unserved"],
    ]
      .map(([label, k]) => row([label, ...states.map((x) => field(x.rail, k))]))
      .concat([
        row(["Change in car trips", ...states.map((x) => fmt(x.car_delta))]),
        row([
          "Feeder boardings",
          ...states.map((x) => fmt(x.feeder_boardings)),
        ]),
      ]),
  );
  return (
    block(
      "Timetable and fleet",
      service +
        "<p>Full scheduled runs in both directions with four minutes at each terminus. Fleet sizing excludes reserves, maintenance, depot movements and crews.</p>",
    ) +
    block(
      "Modeled outcomes · ensemble only",
      yearButtons() +
        results +
        info(
          `The agents estimate ${signed(r.new.reduce((v, k) => v + b.forecast[k] - m.forecast[k], 0))} additional daily validations at the new stations from bus changes alongside the extension. This decomposition is simulated. Ticket counts cannot validate the isolated effect.`,
        ) +
        "<p>Inbound queues from 06:00 to 10:00 through Jourdain, cleared until 10:30. Peak demand, dwell and time lost in queues interact with route choice. The stress case removes alternate inbound trains from the 2025 simulation. Traffic uses four approach sectors and estimated car choices. Traffic, loads and waits have no observed comparison here.</p>",
    ) +
    block(
      "Feeder timetable",
      table(
        [
          "Line",
          "Daily runs 2023",
          "Opening plan",
          "Peak runs 2023",
          "Opening peak",
        ],
        routes.map((k) =>
          row(
            [
              k,
              r.network[0].bus[k]?.runs ?? "—",
              r.network[2].bus[k]?.runs ?? "—",
              r.network[0].bus[k]?.peak ?? "—",
              r.network[2].bus[k]?.peak ?? "—",
            ],
            r.lines.includes(k),
          ),
        ),
      ) +
        "<p>Highlighted lines have observed comparisons. A dash marks a line missing from that scenario. Bus 129 was missing from the design archive. Its surviving Vassou–Mairie de Montreuil section uses 2023 timings.</p>",
    )
  );
}
function audit() {
  const link = (url, name) =>
    `<a href="${url}" target="_blank" rel="noopener">${name} ↗</a>`;
  return (
    block(
      "What was held out?",
      `<p>${fmt(r.cells)} populated 200 m cells · ${fmt(r.population)} residents in the study area · 22 pre-opening rail gates · 5 Paris destination groups. Population and work flows use different vintages.</p>${table(
        ["Sample", "November weekdays"],
        Object.entries(r.dates).map(([y, days]) =>
          row([y, days.map((x) => x.slice(-2)).join(", ")]),
        ),
      )}
 <p>All target days must be present. The supplementary control comparison keeps stations with complete data across both years. ${Object.keys(r.controls).length - years[year].panel.length} of ${Object.keys(r.controls).length} comparison stations were excluded.</p>
 ${info(`The original point forecasts were saved before the scoring step. The local digest verifies consistency with those forecasts. It does not certify an external timestamp.<p><code>SHA-256 &nbsp; ${hash}</code></p>`)}<div class="foot"><button id="download">Download study JSON</button></div>`,
    ) +
    block(
      "Source records",
      `<ul><li>${link(r.sources["paris-2023.zip"], "November 2023 GTFS")} and ${link(r.sources["design.zip"], "June 11, 2024 GTFS")} · Île-de-France Mobilités. Only the planned metro and selected feeder services change.</li>
 <li>${link("https://www.insee.fr/fr/statistiques/7655475", "INSEE 2019 grid")} and ${link("https://www.insee.fr/fr/statistiques/8589904", "2022 commute flows")}</li>
 <li>Île-de-France Mobilités, historical ticket validations · ODbL. ${["2023", "2024", "2025"].map((y) => ["ferre", "surface"].map((k) => link(y === "2023" ? r.sources[k + "-2023.zip"] : years[y].files[k].url, y + (k === "ferre" ? " rail" : " bus"))).join(" · ")).join(" · ")}</li></ul>`,
    )
  );
}
function render() {
  $("agent").value = agent;
  overview();
  document
    .querySelectorAll("nav button")
    .forEach((b) => b.classList.toggle("on", b.dataset.tab === tab));
  $("content").innerHTML = {
    comparison,
    models: modelsPanel,
    ops: operations,
    audit,
  }[tab]();
}
$("agent").innerHTML = models.map((x) => `<option>${x}</option>`).join("");
$("agent").onchange = (e) => {
  agent = e.target.value;
  render();
};
document.addEventListener("click", (e) => {
  const button = e.target.closest("button");
  if (!button) return;
  const a = button.dataset;
  if (button.id === "download") {
    const url = URL.createObjectURL(
      new Blob([$("data").textContent], { type: "application/json" }),
    );
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = "line11-study.json";
    anchor.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
    return;
  }
  if (a.tab) tab = a.tab;
  if (a.agent) {
    agent = a.agent;
    tab = "comparison";
  }
  if (a.year) year = a.year;
  if (a.group) {
    group = a.group;
    pick = list(group)[0];
  }
  if (a.stop != null) pick = list(group)[Number(a.stop)];
  render();
});
if (location.protocol === "file:")
  document
    .querySelectorAll("header a")
    .forEach(
      (a) => (a.href = "http://127.0.0.1:8765" + a.getAttribute("href")),
    );
render();
