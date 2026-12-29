const $ = (id) => document.getElementById(id),
  data = JSON.parse($("data").textContent),
  { run: r, result: s, order } = data,
  regions = r.regions,
  names = r.purposes;
const colors = [
  "#547692",
  "#0b957c",
  "#d79735",
  "#7d61bc",
  "#dc7262",
  "#677fa2",
  "#a85885",
  "#3994bd",
  "#91a844",
  "#c27733",
  "#07615c",
];
const num = (v, n = 0) =>
    v.toLocaleString("en-US", {
      minimumFractionDigits: n,
      maximumFractionDigits: n,
    }),
  pct = (v, n = 1) => num(v * 100, n) + "%",
  sum = (a) => a.reduce((x, y) => x + y, 0),
  compact = (v) =>
    Intl.NumberFormat("en", {
      notation: "compact",
      maximumFractionDigits: 2,
    }).format(v),
  time = (m) =>
    [Math.floor(m / 60), m % 60]
      .map((x) => String(x).padStart(2, "0"))
      .join(":");
const dot = (c) => `<i class="dot" style="--c:${c}"></i>`,
  cards = (rows) =>
    `<div class="summary">${rows.map(([label, value, note]) => `<div><small>${label}</small><b>${value}</b><span>${note}</span></div>`).join("")}</div>`;
const options = (choices, index) =>
  choices
    .map(
      (v, i) =>
        `<option value="${i}" ${i === index ? "selected" : ""}>${v}</option>`,
    )
    .join("");
const toggle = (labels, index) =>
  `<div class="switch">${labels.map((v, i) => `<button class="${i === index ? "on" : ""}" data-i="${i}" aria-pressed="${i === index}">${v}</button>`).join("")}</div>`;
const bars = (labels, values, fmt, limit = labels.length) =>
  `<div class="bars">${values
    .map((v, i) => [v, i])
    .sort((a, b) => b[0] - a[0])
    .slice(0, limit)
    .map(
      ([v, i]) =>
        `<div class="bar"><span>${labels[i]}</span><i><u style="width:${pct(v / Math.max(0.00001, ...values))};background:${colors[i]}"></u></i><b>${fmt(v)}</b></div>`,
    )
    .join("")}</div>`;
let region = 0,
  purpose = 0,
  hour = 8,
  quarter = 32,
  line = 0,
  key = order[1],
  level = 80;
function chart(max, fmt, bar, overlay = "") {
  return `<div class="chartBox"><div class="yAxis">${[4, 3, 2, 1, 0].map((i) => `<span>${fmt((max * i) / 4)}</span>`).join("")}</div><div><div class="plot">${Array.from({ length: 24 }, (_, i) => `<button aria-label="${time(60 * i)}" data-hour="${i}">${bar(i)}</button>`).join("")}${overlay}</div><div class="axis">${[
    0, 4, 8, 12, 16, 20, 24,
  ]
    .map((i) => time(i * 60))
    .map((v) => `<span>${v.slice(0, 2)}</span>`)
    .join("")}</div></div></div>`;
}
function hover(callback) {
  const buttons = document.querySelectorAll("[data-hour]");
  function show(i) {
    hour = i;
    buttons.forEach((b) =>
      b.classList.toggle("active", +b.dataset.hour === hour),
    );
    callback(hour);
  }
  buttons.forEach((b) => {
    for (let ev of ["focus", "click", "pointerenter"])
      b.addEventListener(ev, () => show(+b.dataset.hour));
  });
  show(hour);
}
function diary(person) {
  if (!person) {
    $("trips").textContent = "No four-trip example in this group.";
    return;
  }
  $("trips").innerHTML =
    `<p>Resident ${num(person.id)} · ${person.region} · Age ${person.age}<br>Home area ${person.commune} (INSEE)</p><div class="steps">${person.trips.map((t) => `<div class="step"><b>${time(t.depart)}</b>${dot(colors[names.indexOf(t.purpose)])}<div><b>${t.purpose}</b><span>${t.mode} · Arrive ${time(t.arrive)}${t.directMetres != null ? ` · ${num(t.directMetres)} m direct` : ""}</span></div></div>`).join("") || "Stays home today"}</div>`;
  $("who").value = person.id;
}
function population() {
  const groups = regions.filter((_, i) => !region || i === region - 1),
    people = sum(groups.map((g) => g.population)),
    home = sum(groups.map((g) => g.home));
  const byHour = Array.from({ length: 24 }, (_, h) =>
    names.map((_, i) => sum(groups.map((g) => g.departures[i][h]))),
  );
  const trips = sum(byHour.map(sum)),
    totals = byHour.map((a) => (purpose ? a[purpose - 1] : sum(a))),
    max = Math.ceil(Math.max(...totals) / 40000) * 40000;
  const examples = groups.flatMap((g) => g.examples);
  $("view").innerHTML =
    `<div class="row wrap"><h2 class="grow">Weekday travel</h2><select id="region" aria-label="Home region">${options(["All Île-de-France", ...regions.map((g) => g.region)], region)}</select></div>${cards(
      [
        ["Residents", compact(people), "Ages 6 and up"],
        [
          "Daily trips",
          compact(trips),
          num(trips / people, 2) + " trips per resident",
        ],
        ["Stay home", pct(home / people), compact(home) + " residents"],
      ],
    )}
 <div class="cols"><div class="stack"><section class="panel"><div class="row wrap"><div class="grow"><h2>Departures by hour</h2><p>All modes · Local time</p></div><select id="purpose" aria-label="Trip purpose">${options(["All purposes", ...names], purpose)}</select></div>
 ${chart(max, compact, (h) => `<b style="height:${pct(totals[h] / max)}">${byHour[h].map((v, i) => (!purpose || i === purpose - 1 ? `<i style="height:${pct(v / (totals[h] || 1))};background:${colors[i]}"></i>` : "")).join("")}</b>`)}
 <div class="swatches">${names.map((n, i) => (!purpose || i === purpose - 1 ? `<span>${dot(colors[i])}${n}</span>` : "")).join("")}</div>
 <div id="hourdetail" class="detail"></div></section>
 <section class="panel" id="occupancy" ${data.clock ? "" : "hidden"}><div class="row"><h2 class="grow">Where people are</h2><b id="at"></b></div><input type="range" min="0" max="95" value="${quarter}" id="clock" aria-label="Quarter hour"><div id="now"></div></section></div>
 <div class="stack"><section class="panel"><h2>One resident’s day</h2><p>Synthetic itinerary · Survey modes</p>
 <select aria-label="Example resident" id="examples">${options(
   examples.map((v) => v.region + " · " + v.age + " · #" + v.id),
   Math.min(2, examples.length - 1),
 )}</select><div id="trips"></div>
 <form id="lookup" ${!data.localDay || location.protocol === "file:" ? "hidden" : ""}><label for="who">Resident ID</label><input id="who" type="number" min="0" max="${r.population.agents - 1}" required><button>Find</button></form>
 <div class="hint">${num(r.population.agents)} synthetic residents across the region. Each represents about ${r.population.weight} people.</div></section>
 <section class="panel"><h2>Why people travel</h2><p>Share of all daily departures</p>${bars(
   names,
   names.map((_, i) => sum(byHour.map((h) => h[i])) / trips),
   (v) => pct(v),
 )}</section></div></div>`;
  $("purpose").onchange = (e) => {
    purpose = +e.target.value;
    population();
  };
  $("region").onchange = (e) => {
    region = +e.target.value;
    population();
  };
  $("examples").onchange = (e) => diary(examples[e.target.value]);
  diary(examples[$("examples").value]);
  $("lookup").onsubmit = async (e) => {
    e.preventDefault();
    const area = $("trips");
    try {
      const res = await fetch("/activity-person?id=" + Number($("who").value));
      if (!res.ok) throw Error();
      const person = await res.json();
      if (area === $("trips")) {
        $("examples").selectedIndex = -1;
        diary(person);
      }
    } catch {
      area.textContent = "Full local day unavailable. Select an example above.";
    }
  };
  hover((h) => {
    const top = byHour[h].map((v, i) => [v, i]).sort((a, b) => b[0] - a[0]);
    $("hourdetail").innerHTML =
      `<strong>${time(60 * h)} – ${time(60 * h + 59)} · ${num(totals[h])} departures</strong><p>${
        purpose
          ? names[purpose - 1] +
            " · " +
            pct(totals[h] / (sum(totals) || 1)) +
            " of daily trips for this purpose"
          : top
              .slice(0, 3)
              .map(([v, i]) => names[i] + " " + pct(v / (totals[h] || 1)))
              .join(" &nbsp; · &nbsp; ")
      }</p>`;
  });
  if (data.clock) {
    function update() {
      quarter = +$("clock").value;
      $("at").textContent = time(15 * quarter);
      const values = data.states.map((_, j) =>
        sum(
          data.clock.map((c, i) =>
            !region || i === region - 1 ? c[j][quarter] : 0,
          ),
        ),
      );
      $("now").innerHTML =
        `<p>${num(values.at(-1))} residents traveling at this moment</p>` +
        bars([...names, "Traveling"], values, compact, 6);
    }
    $("clock").oninput = update;
    update();
  }
}

const traces = ["#8960ae", "#058671", "#142f40"],
  modelLabels = ["Current", "Activity", "Observed"];
const rows = r.stations,
  obs = s?.observations;
function station() {
  const row = rows[key],
    actual = obs?.[key],
    profiles = [row.current.hours, row.activity.hours];
  if (actual) profiles.push(actual.hours);
  const max = Math.ceil(Math.max(...profiles.flat()) / 0.04) * 0.04;
  const overlay = `<svg id="trace" viewBox="0 0 720 180" preserveAspectRatio="none">${profiles.map((a, j) => `<polyline fill="none" stroke="${traces[j]}" stroke-width="${j === 2 ? 2.6 : 2.2}" stroke-linejoin="round" stroke-dasharray="${j === 0 ? "5 3" : "none"}" points="${a.map((v, i) => [i * 30 + 15, 180 - (180 * v) / max].join(",")).join(" ")}"/>`).join("")}</svg>`;
  $("clockpanel").innerHTML =
    `<h2>${row.name}</h2><p>Share of weekday entries by hour · July to December 2022</p>
 ${chart(
   max,
   (v) => pct(v, 0),
   () => "",
   overlay,
 )}
 <div class="swatches" id="values"></div>
 <p class="sep">The daily model uses a typical 2021 suburban Métro profile for this timing comparison. Ticket records measure entry times. They do not record trip purpose.</p>`;
  hover((h) => {
    $("values").innerHTML =
      `<b>${time(h * 60)}</b>` +
      profiles
        .map(
          (a, i) =>
            `<span>${dot(traces[i])}${modelLabels[i]} <b>${pct(a[h])}</b></span>`,
        )
        .join("");
  });
  $("uncertainty").innerHTML =
    `<div class="row wrap"><h3 class="grow">Daily entry ranges</h3>${toggle(["80%", "95%"], level === 80 ? 0 : 1)}</div>
 ${["current", "activity"]
   .map((m, i) => {
     const [lo, hi] = row[m].ranges[level];
     return `<div class="sep"><div class="row">${dot(traces[i])}<b class="grow">${modelLabels[i]}</b>${num(row[m].daily)}</div><p>${num(lo)} – ${num(hi)} ${actual ? " · " + (lo <= actual.actual && actual.actual <= hi ? "Inside" : "Outside") : ""}</p></div>`;
   })
   .join("")}
 ${actual ? `<div class="sep">Observed <strong>${num(actual.actual)}</strong> per weekday</div>` : ""}
 <p>Estimated from errors at established stations. Coverage on new extensions is uncertain.</p>
 <details class="sep"><summary>Modeled trip purposes</summary>${bars(names, row.mix, (v) => pct(v))}</details>
 ${actual ? `<details class="sep"><summary>Daily observed counts</summary><table>${r.test_days.map((day, i) => `<tr><td>${day}</td><td>${num(actual.days[i])}</td></tr>`).join("")}</table></details>` : ""}`;
  $("uncertainty")
    .querySelectorAll("button")
    .forEach(
      (b) =>
        (b.onclick = () => {
          level = +b.dataset.i ? 95 : 80;
          station();
        }),
    );
  document
    .querySelectorAll("[data-key]")
    .forEach((t) => t.classList.toggle("sel", t.dataset.key === key));
}
function test() {
  const group = ["all", "4", "12"][line],
    subset = order.filter((k) => !line || rows[k].line === group),
    score = s?.scores[group],
    base = score?.current,
    act = score?.activity;
  if (!subset.includes(key)) key = subset[0];
  const reversals = score
    ? order.filter(
        (k) =>
          (s.omit[k].activity.wape - s.omit[k].current.wape) *
            (s.scores.all.activity.wape - s.scores.all.current.wape) <
          0,
      )
    : [];
  const delta = score ? (base.wape - act.wape) * 100 : 0;
  $("view").innerHTML =
    `<div class="row wrap compared"><div class="grow"><h2>New station demand</h2><p>November 2022 · ${r.test_days.length} midweek dates · ${subset.length} stations</p></div><div id="lines">${toggle(["Both lines", "Line 4", "Line 12"], line)}</div></div>
 ${
   score
     ? cards([
         [
           "Current error",
           pct(base.wape, 2),
           num(base.mae) + " entries off per station",
         ],
         [
           "Activity error",
           pct(act.wape, 2),
           num(Math.abs(delta), 2) +
             " points " +
             (delta > 0 ? "lower" : "higher"),
         ],
         [
           "Hourly error",
           pct(base.tv, 2) + " → " + pct(act.tv, 2),
           "Typical profile vs activity",
         ],
       ])
     : '<div class="panel">Forecasts locked. The 2022 results are hidden.</div>'
 }
 <section class="panel"><div class="row wrap compared"><div class="grow"><h2>Average entries per weekday</h2><p>Select a station for hourly patterns and prediction ranges.</p></div><small>${score ? "Closer prediction in green" : "Predictions only"}</small></div>
 <div class="scroll"><table class="stationTable"><thead><tr><th>Station</th><th>Current</th><th>Activity</th>${score ? "<th>Observed</th><th>Activity vs observed</th>" : ""}</tr></thead><tbody>
 ${subset
   .map((k) => {
     const t = rows[k],
       y = obs?.[k]?.actual,
       d = t.activity.daily - y,
       improved = Math.abs(d) < Math.abs(t.current.daily - y);
     return `<tr data-key="${k}"><td><span class="line l${t.line}">${t.line}</span><button class="link">${t.name}</button></td><td class="${score && !improved ? "win" : ""}">${num(t.current.daily)}</td><td class="${score && improved ? "win" : ""}">${num(t.activity.daily)}</td>${score ? `<td>${num(y)}</td><td>${d > 0 ? "+" : ""}${pct(d / y)}</td>` : ""}</tr>`;
   })
   .join("")}
 ${score ? `<tr><td>Total</td><td>${num(base.predicted)}</td><td>${num(act.predicted)}</td><td>${num(score.observed)}</td><td>${pct(act.predicted / score.observed - 1)}</td></tr>` : ""}
 </tbody></table></div>
 <p>${score ? "The top scores use absolute station errors. The table shows signed differences, which can cancel in the total." : ""} Both models use a November 2023 timetable proxy.</p></section>
 <div class="cols"><section class="panel" id="clockpanel"></section><section class="panel" id="uncertainty"></section></div>
 ${
   score
     ? `<section class="panel"><h3>How stable is the comparison?</h3><p>${act.inside["80"]} of ${subset.length} stations fell inside the activity model’s 80% ranges and ${act.inside["95"]} inside its 95% ranges. Four stations across two projects give limited evidence about future accuracy.</p>${reversals.length ? `<p>Omitting any one of these stations reverses the overall ranking across the two lines — ${reversals.map((k) => rows[k].name).join(" or ")}.</p>` : ""}
 <details class="sep"><summary>Repeat the combined score leaving out each station</summary><div class="scroll"><table><tr><th>Station omitted</th><th>Current error</th><th>Activity error</th></tr>${order.map((k) => `<tr><td>${rows[k].name}</td><td>${pct(s.omit[k].current.wape, 2)}</td><td>${pct(s.omit[k].activity.wape, 2)}</td></tr>`).join("")}</table></div></details></section>`
     : ""
 }`;
  $("lines")
    .querySelectorAll("button")
    .forEach(
      (b) =>
        (b.onclick = () => {
          line = +b.dataset.i;
          test();
        }),
    );
  document.querySelectorAll("[data-key]").forEach(
    (t) =>
      (t.onclick = () => {
        key = t.dataset.key;
        station();
      }),
  );
  station();
}
function method() {
  const p = r.population;
  $("view").innerHTML = `<div class="cols sources"><section class="panel">
 <h2>From travel diaries to rail entries</h2>
 <p>${num(p.respondents)} survey respondents lived in Île-de-France. Of ${num(p.weekdays)} weekday diaries with trips, ${num(p.complete)} had complete local journeys that started and ended at home within one day. Stay-home rates use weekday flags from ${num(p.inactivity)} people.</p>
 <h3>1 &nbsp; Build the day</h3><p>Match survey days by age band and residential ring to ${num(p.cells)} populated 200 m cells. Place regular jobs using census commuting flows. Use ${num(p.facilities)} facilities, residential cells and reported distances to locate other activities. Times and travel modes come from survey patterns. The locations are synthetic and durations are not recomputed for each new address.</p>
 ${data.fastWalks != null ? `<p class="detail"><b>Location check</b><br>${pct(data.fastWalks)} of simulated walks would require more than 10 km/h even in a straight line. Treat individual itineraries as survey patterns. Their reassigned destinations can be too far away for the time available.</p>` : ""}
 <h3>2 &nbsp; Estimate rail demand</h3><p>Each trip can use nearby rail stations or another mode. Rail travel time, walking, feeder access, service frequency and survey behavior determine the share assigned to each gate. The activity model adds these journeys to the current model’s residential, employment and service predictors.</p>
 <h3>3 &nbsp; Test two extensions</h3><p>Both models use the same ${r.training.current.stations} established stations in 2021 and the same opening-year uptake assumptions. The comparator is the three-agent average before Line 11 calibration. We used the ${r.timetable} timetable for both, with the four new stations removed during training. This is a retrospective test with later service information.</p>
 <h3>4 &nbsp; Score predictions</h3><p>Daily error is total absolute station error divided by total observed entries. Hourly error is the average share of entries that would need to move to other hours to match observed weekday profiles. Each station has equal weight in this second score.</p>
 <p>Counts measure ticket validations, including repeat trips. They cannot establish the reason for travel, new ridership caused by construction, or time saved.</p>
 </section><div class="stack"><section class="panel"><h2>Source archives</h2><p>Direct downloads from SDES, INSEE and Île-de-France Mobilités.</p>
 ${Object.entries({
   "emp.zip": "2019 travel survey",
   "grid.zip": "2019 population grid",
   "mob.zip": "2019 home and work flows",
   "bpe.zip": "2021 facilities",
   "ferre-2021.zip": "2021 ticket validations",
   "paris-2023.zip": "2023 timetable",
 })
   .map(([k, n]) => `<a href="${r.sources[k].url}">${n} ↗</a><br>`)
   .join("")}
 ${s ? `<a href="${s.source}">2022 held-out validations ↗</a>` : ""}</section>
 <section class="panel"><h3>Forecast record</h3><p>Seed ${p.seed} · ${num(p.legs)} simulated trips</p><small>SHA-256</small><p><code>${data.sha}</code></p><p>${data.sourcesMatch ? "Forecast code matches the saved run." : "Local code differs from the saved run."}</p>
 <details><summary>Test dates</summary><p>${r.test_days.join(" · ")}</p></details></section></div></div>`;
}
function render() {
  const pageKey = ["#test", "#method"].includes(location.hash)
    ? location.hash
    : "#population";
  document
    .querySelectorAll("#pages a")
    .forEach((a) =>
      a.hash === pageKey
        ? a.setAttribute("aria-current", "page")
        : a.removeAttribute("aria-current"),
    );
  ({ "#test": test, "#method": method, "#population": population })[pageKey]();
  $("foot").textContent =
    "Île-de-France · Synthetic resident days · SDES, INSEE and Île-de-France Mobilités";
}
window.addEventListener("hashchange", render);
render();
