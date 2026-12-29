const $ = (id) => document.getElementById(id);
const { run: r, sha, scores: s } = JSON.parse($("data").textContent);
const models = [
  "Calibrated",
  "Before calibration",
  ...r.agents.map((a) => a.name),
  "2023 comparison",
];
let model = models[0],
  level = "80",
  view = "Stations",
  project = "Line 14",
  year = "2025",
  focusKey = "";
const fmt = (n, d = 0) =>
  n == null
    ? "—"
    : n.toLocaleString("en-GB", {
        maximumFractionDigits: d,
        minimumFractionDigits: d,
      });
const signed = (n, d = 0) => (n == null ? "—" : (n > 0 ? "+" : "") + fmt(n, d));
const pct = (n) => (n == null ? "—" : fmt(n * 100, 1) + "%");
const difference = (a, b) => (b == null ? "—" : signed(a - b));
const err = (a, b) => (b ? signed(100 * (a / b - 1), 1) + "%" : "—");
const esc = (x) =>
  String(x)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;");
const range = (bounds) => bounds.map((n) => fmt(n)).join(" – ");
const cover = (x) => (x?.n ? `${x[level].hits} / ${x.n}` : "—");
const within = ([a, b], v) => v != null && v >= a && v <= b;
const box = (head, body) =>
  `<section class="panel"><h3>${head}</h3>${body}</section>`;
const note = (body) => `<div class="notice">${body}</div>`;
const row = (cells, cls = "") =>
  `<tr class="${cls}">${cells.map((x) => `<td>${x}</td>`).join("")}</tr>`;
const table = (head, rows, cls = "") =>
  `<div class="scroll"><table class="${cls}"><thead><tr>${head.map((x) => `<th>${x}</th>`).join("")}</tr></thead><tbody>${rows.join("")}</tbody></table></div>`;
const switcher = (values, current, key) =>
  values
    .map(
      (v) =>
        `<button data-${key}="${v}" class="${current === v ? "on" : ""}" aria-pressed="${current === v}">${v}</button>`,
    )
    .join("");
const selected = (name) =>
  `<button class="link" data-model="${name}">${name}</button>`;
const train = r.model;

function overview() {
  if (!s)
    return note(
      `<b>Forecasts locked.</b> No held-out observations are embedded here. Select a project to see the forecast ranges before scoring.`,
    );
  const g = s.pooled[model],
    c = s.pooled.Calibrated,
    base = s.pooled["Before calibration"];
  const shift = (c.wape - base.wape) * 100;
  return `<div class="intro"><small>Line 11 calibration</small><strong>${pct(base.wape)} → ${pct(c.wape)}</strong><span>Test error ${shift > 0 ? "rose" : "fell"} by ${fmt(Math.abs(shift), 1)} percentage points.</span></div>
 <div><small>${model} · Weighted error</small><strong>${pct(g.wape)}</strong><span>${fmt(g.mae)} taps off per station on average</span></div>
 <div><small>${level}% range · Observed coverage</small><strong>${cover(g)} <em>${pct(g[level].hits / g.n)}</em></strong><span>Station-year observations inside the range</span></div>`;
}
const caseTitle = (p, y) =>
  `<span class="badge ${p === "RER E" ? "rer" : ""}">${p === "RER E" ? "E" : "14"}</span>${p} · ${y}`;
function projects() {
  return `<div class="micro muted casesLabel">Daily validations · ${s ? "Forecast / observed" : "Forecast and " + level + "% range"}</div><div id="projects">${Object.entries(
    r.projects,
  )
    .flatMap(([p, runs]) =>
      Object.entries(runs).map(([y, t]) => {
        const actual = s?.groups[p][y].total,
          v = t.total.predictions[model],
          on = p === project && year === y;
        return `<button data-project="${p}" data-year="${y}" aria-pressed="${on}"><b>${caseTitle(p, y)}</b>
  <span><strong>${fmt(v)}</strong>${s ? " / " + fmt(actual) : " predicted"}</span>
  <span class="caption">${s ? err(v, actual) + " vs observed" : range(t.total.ranges[model][level])}</span></button>`;
      }),
    )
    .join("")}</div>`;
}
function tableDetail(t, group) {
  const choose =
    t.rows.find((v) => v.key === focusKey) ||
    t.rows.reduce((a, b) =>
      Math.abs(
        a.predictions[model] -
          (s?.records[year][a.key].actual ?? a.predictions[model]),
      ) >=
      Math.abs(
        b.predictions[model] -
          (s?.records[year][b.key].actual ?? b.predictions[model]),
      )
        ? a
        : b,
    );
  const observed = (k) => s?.records[year][k].actual;
  const max =
    Math.max(
      ...t.rows.flatMap((row) => [
        row.ranges[model][level][1],
        observed(row.key) || 0,
      ]),
    ) * 1.03;
  const scale = (v) => (100 * v) / max + "%";
  const rows = t.rows.map((x) => {
    const b = x.ranges[model][level],
      p = x.predictions[model],
      a = observed(x.key),
      hit = within(b, a);
    return row(
      [
        `<button class="link" data-station="${x.key}" aria-pressed="${x === choose}">${x.name}${x.base ? " *" : ""}</button>`,
        `<div class="intervalPlot" aria-hidden="true"><i style="left:${scale(b[0])};width:${scale(b[1] - b[0])}"></i><u style="left:${scale(p)}"></u>${a != null ? `<b class="${hit ? "" : "out"}" style="left:${scale(a)}"></b>` : ""}</div>`,
        fmt(p),
        range(b),
        ...(s
          ? [
              `<b>${fmt(a)}</b>`,
              err(p, a),
              a == null
                ? "—"
                : `<span class="status ${hit ? "" : "miss"}">${hit ? "Inside" : "Outside"}</span>`,
            ]
          : []),
      ],
      x === choose ? "active" : "",
    );
  });
  const b = t.total.ranges[model][level],
    v = t.total.predictions[model];
  const act = group?.total;
  const record = s?.records[year][choose.key];
  const sources = record
    ? Object.entries(record.components).map(([label, d]) =>
        row([
          esc(label),
          Object.keys(d).length,
          fmt(
            Object.values(d).reduce((a, b) => a + b, 0) / Object.keys(d).length,
          ),
        ]),
      )
    : [];
  const warn =
    s && project === "RER E" && year === "2024"
      ? "La Défense has a published SNCF total in this sample, with no separate RER E code. Treat the 2024 comparison with caution. "
      : project === "Line 14" && year === "2024"
        ? "Villejuif – Gustave Roussy was absent from the 2024 timetable. "
        : "";
  return `<section class="panel"><div class="row wrap"><div class="grow"><h3>${project} · November ${year}</h3><p>${r.days[year].length} weekdays · ${t.rows.length} stations · mean daily ticket taps</p></div><div class="keys"><i></i> ${level}% range <u></u> Forecast ${s ? "<b></b> Observed" : ""}</div></div>
 ${table(["Station", "", "Forecast", level + "% range", ...(s ? ["Observed", "Error", "Range check"] : [])], rows, "stationTable")}
 <div class="summary"><b>Forecast total ${fmt(v)}</b><span>${level}% range ${range(b)}</span>${s ? `<span>Observed ${fmt(act)}</span><span>${pct(group.scores[model].wape)} station error</span><span>${cover(group.scores[model])} inside</span>` : ""}</div>
 <p class="micro">${warn}* Shared station areas include pre-existing ${project === "Line 14" ? "Métro" : "SNCF"} services. Counts can include several taps by one person.</p>
 ${note(`<b>${choose.name}</b> · ${choose.departures} scheduled departures on ${project} · ${fmt(choose.feeders)} nearby bus and tram departures
 <p>${choose.base ? `2023 baseline ${fmt(choose.base)} · Predicted change ${signed(choose.predictions[model] - choose.base)}${record?.actual != null ? ` · Observed change ${signed(record.actual - choose.base)}` : ""}` : "New gate in this operator group."} ${record?.actual != null ? `Forecast minus observed ${difference(choose.predictions[model], record.actual)} taps per day.` : ""}</p>
 <p>80% range ${range(choose.ranges[model]["80"])} &nbsp; · &nbsp; 95% range ${range(choose.ranges[model]["95"])}</p>
 ${
   record
     ? `<details><summary>Daily counts and source codes</summary>${table(["Operator / network / stop", "Days", "Daily average"], sources)}
 ${table(
   ["November", "Validations"],
   r.days[year].map((d) => row([d, fmt(record.days[d])])),
 )}
 ${record.additional ? "Matched using a separate operator code after the initial pass." : ""}</details>`
     : ""
 }`)}
 </section>`;
}
function stations() {
  return (
    projects() +
    tableDetail(r.projects[project][year], s?.groups[project][year])
  );
}
function scores() {
  const ranked = [...models].sort(
    (a, b) => s.pooled[a].wape - s.pooled[b].wape,
  );
  const groups = Object.entries(s.groups).flatMap(([p, yr]) =>
    Object.entries(yr).map(([y, g]) => ({
      label: p + " · " + y,
      group: g.scores,
    })),
  );
  const samples = [
    ["New gates", s.new],
    ["Shared areas", s.shared],
    ["Original operator codes", s.original],
    ["Excluding La Défense 2024", s.identified],
    ["All stations", s.pooled],
  ];
  return (
    box(
      "Which forecast came closest?",
      `<p>Weighted absolute error adds absolute misses and divides by observed taps. Lower is better. Select a model to inspect its stations.</p>` +
        table(
          ["Model", ...groups.map((g) => g.label), "All stations"],
          ranked.map((n) =>
            row(
              [
                selected(n),
                ...groups.map((g) => pct(g.group[n].wape)),
                `<b>${pct(s.pooled[n].wape)}</b>`,
              ],
              n === model ? "active" : "",
            ),
          ),
        ) +
        note(
          "Before calibration uses the three agents’ average before fitting Line 11. The 2023 comparison keeps existing counts unchanged and uses the outer-area median of the same operator family at new gates.",
        ),
    ) +
    box(
      "Were the ranges reliable?",
      table(
        [
          "Model",
          level + "% coverage",
          "Inside",
          "Mean width",
          "Interval score",
        ],
        ranked.map((n) => {
          const g = s.pooled[n];
          return row(
            [
              selected(n),
              pct(g[level].hits / g.n),
              cover(g),
              fmt(g[level].width),
              fmt(g[level].score),
            ],
            n === model ? "active" : "",
          );
        }),
      ) +
        `<p>Wider ranges catch more results. The interval score charges the full width plus a penalty when observations fall outside. Lower is better. The sample contains repeated years at the same stations.</p>`,
    ) +
    box(
      "Do the results depend on the sample?",
      table(
        [
          "Sample",
          "Cases",
          "Before calibration",
          "Calibrated",
          "Selected model",
        ],
        samples.map(([name, g]) =>
          row([
            name,
            g[model].n,
            pct(g["Before calibration"].wape),
            pct(g.Calibrated.wape),
            pct(g[model].wape),
          ]),
        ),
      ) +
        `<p>Three stations use separate operator codes. The original subset excludes them. The last sensitivity check removes only La Défense in 2024, when IDFM reported no separate RER E code there.</p>`,
    )
  );
}
function calibration() {
  const c = train.coefficients;
  return (
    box(
      "What did Line 11 teach the agents?",
      `<p>Starting with ${r.prior.stations} established station areas in 2023, three agents estimate how residents and workers choose rail entrances. Line 11 then adjusts their forecasts. These tests use this regional model throughout.</p>` +
        table(
          [
            "Agent",
            "Scale",
            "2024 factor",
            "Interchange factor",
            "Held-out error",
            "Weight",
          ],
          r.agents.map((a, i) =>
            row([
              a.name,
              ...c.map((d) => fmt(Math.exp(d[i]), 2) + "×"),
              pct(train.agent_cv[i]),
              pct(train.weights[i]),
            ]),
          ),
        ) +
        note(
          `The uncalibrated error on Line 11 was <b>${pct(train.raw_wape)}</b>. It was <b>${pct(train.fit_wape)}</b> when fitted on all stations and <b>${pct(train.cv_wape)}</b> when each station was left out in turn. Both years stay together. Model design used Line 11, so only the other lines test transfer to new projects.`,
        ),
    ) +
    box(
      "Line 11 · calibration sample",
      table(
        ["Station", "Year", "Observed", "Before", "Held out", "Held-out error"],
        train.records.map((x, i) =>
          row([
            x.name,
            x.year,
            fmt(x.actual),
            fmt(x.raw),
            fmt(train.cv_forecast[i]),
            err(train.cv_forecast[i], x.actual),
          ]),
        ),
      ),
    ) +
    box(
      "How to read the ranges",
      `<p>The model simulates ${fmt(r.draws)} possible outcomes using the errors at held-out Line 11 stations and established gates. It assigns some uncertainty to a common project shock and the rest to individual stations. The airport, SNCF stations and shared gates rely more heavily on the 2023 evidence.</p>
 <p>An 80% range aims to contain about 8 in 10 comparable outcomes over many tests. With only two test projects, these ranges are provisional. They describe the mean for the sample, not individual days.</p>`,
    )
  );
}
function evidence() {
  return (
    box(
      "What was locked?",
      `<p>Both test projects and both years were saved together before the scoring step. The digest checks that results belong to this forecast. It provides no independent timestamp.</p>
 <code>${sha}</code>
 <button id="save">Download ${s ? "study" : "forecasts"} · JSON</button>` +
        table(
          ["Year", "Scheduled service", "November test days"],
          Object.entries(r.days).map(([y, d]) =>
            row([y, r.service[y], d.map((day) => day.slice(-2)).join(", ")]),
          ),
        ) +
        note(
          "This is a retrospective test. It uses the published service schedule for each year, 2023 ticket counts and Line 11 outcomes. It measures station traffic. It cannot isolate the effect of construction or prove time savings.",
        ),
    ) +
    box(
      "Inputs and measurement",
      `<p>${fmt(r.cells)} residential cells · ${fmt(r.residents)} weighted residents · Tickets from Île-de-France Mobilités under ODbL</p>
 <ul>${Object.entries(r.files)
   .map(
     ([k, t]) =>
       `<li><a href="${t.url}" target="_blank" rel="noopener">${k} ↗</a></li>`,
   )
   .join("")}
 <li><a href="https://live.euronext.com/en/products/equities/company-news/2023-12-18-aeroports-paris-sa-november-2023-traffic-figures">Groupe ADP · November 2023 air traffic ↗</a></li>
 ${
   s
     ? Object.entries(s.files)
         .map(
           ([y, t]) =>
             `<li><a href="${t.url}">${y} rail validations ↗</a></li>`,
         )
         .join("")
     : ""
 }</ul>
 <p>${r.protocol}</p>${s ? `<p>After the first scoring pass, exact stop codes and names linked Orly (760), Villejuif (761) and Saint-Denis Pleyel (762). The original operator subset and the expanded results are both available in Model scores.</p>` : ""}`,
    )
  );
}
function render() {
  $("model").value = model;
  $("overview").classList.toggle("blind", !s);
  $("overview").innerHTML = overview();
  $("tabs").innerHTML = switcher(
    ["Stations", ...(s ? ["Model scores"] : []), "Calibration", "Evidence"],
    view,
    "view",
  );
  $("content").innerHTML = {
    Stations: stations,
    "Model scores": scores,
    Calibration: calibration,
    Evidence: evidence,
  }[view]();
}
$("model").innerHTML = models.map((n) => `<option>${n}</option>`).join("");
$("model").onchange = (e) => {
  model = e.target.value;
  render();
};
$("level").onchange = (e) => {
  level = e.target.value;
  render();
};
document.addEventListener("click", (e) => {
  const b = e.target.closest("button");
  if (!b) return;
  if (b.id === "save") {
    const a = document.createElement("a"),
      url = URL.createObjectURL(
        new Blob([$("data").textContent], { type: "application/json" }),
      );
    a.href = url;
    a.download = "paris-rail-study.json";
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
    return;
  }
  const d = b.dataset;
  if (d.view) view = d.view;
  if (d.model) {
    model = d.model;
    view = "Stations";
    focusKey = "";
  }
  if (d.project) {
    project = d.project;
    year = d.year;
    focusKey = "";
  }
  if (d.station) focusKey = d.station;
  render();
  if (d.station)
    $("content").querySelector(".notice").scrollIntoView({ block: "nearest" });
});
if (location.protocol === "file:")
  document
    .querySelectorAll("header a")
    .forEach(
      (a) => (a.href = "http://127.0.0.1:8765" + a.getAttribute("href")),
    );
render();
