const $ = (id) => document.getElementById(id),
  {
    run: r,
    scores: s,
    sha,
    examples,
    live,
    matches,
  } = JSON.parse($("data").textContent);
const periods = ["opening", "spring"],
  labels = ["Opening week", "March 2021"],
  models = ["regional", "activity", "household"],
  titles = ["Regional", "Activity", "Household", "Observed"],
  colors = ["#95aebc", "#8758a6", "#0b947f", "#17394f"];
const num = (v, d = 0) =>
    v.toLocaleString("en-US", {
      minimumFractionDigits: d,
      maximumFractionDigits: d,
    }),
  pct = (v, d = 2) => num(v * 100, d) + "%",
  clock = (t) =>
    [Math.floor(t / 60), t % 60]
      .map((n) => String(n).padStart(2, "0"))
      .join(":");
const cards = (rows) =>
  `<div class="summary">${rows.map(([label, value, note, warn]) => `<div><small>${label}</small><b class="${warn ? "bad" : ""}">${value}</b><span>${note}</span></div>`).join("")}</div>`;
const toggle = (opts, index, group) =>
  `<div class="switch" id="${group}">${opts.map((name, j) => `<button data-j="${j}" aria-pressed="${index === j}" class="${index === j ? "on" : ""}">${name}</button>`).join("")}</div>`;
const bind = (id, handle) =>
  $(id)
    .querySelectorAll("button")
    .forEach((b) => (b.onclick = () => handle(+b.dataset.j)));
let period = 0,
  shared = 0,
  selected = "School drop-off",
  day = 1,
  found = null;
function profile(w, k) {
  const row = r.stations[w][k],
    y = s?.scores[w].means[k],
    series = models.map((m) => row[m].daily);
  if (s) series.push(y);
  return `<div class="profile"><h3><span class="tag14">14</span>${row.name}</h3>
 ${series.map((val, j) => `<div class="strip"><span>${titles[j]}</span><i><u style="background:${colors[j]};width:${pct(val / Math.max(...series))}"></u></i><b>${num(val)}</b></div>`).join("")}
 <details class="hint"><summary>Prediction ranges${s ? " and daily counts" : ""}</summary>
 ${models.map((m, j) => `<p>${titles[j]} · 80% range ${row[m].range80.map((v) => num(v)).join(" – ")}</p>`).join("")}
 ${s ? `<p>${s.observations[w][k].ids.join(" · ")}</p><table>${r.dates[w].map((date, i) => `<tr><td>${date}</td><td>${num(s.observations[w][k].daily[i])}</td></tr>`).join("")}</table>` : ""}</details></div>`;
}
function test() {
  const w = periods[period],
    group = shared ? "shared" : "new",
    result = s?.scores[w],
    a = result?.[group];
  const gates = ["M71475", "M71545", "M72126", "M72168"],
    pick = gates.filter((k) => r.stations[w][k]?.shared === Boolean(shared));
  const difference = a ? (a.household.wape - a.activity.wape) * 100 : 0;
  $("view").innerHTML =
    `<div class="reload"><div><h2>Station demand</h2><p>${period ? "2–18 March 2021" : "15–18 December 2020"} · ${r.dates[w].length} weekdays · ${pick.length} ${shared ? "shared" : "new"} Métro ${pick.length === 1 ? "station" : "stations"}</p></div>${toggle(labels, period, "period")}</div>
 ${
   s
     ? cards([
         [
           "Activity error",
           pct(a.activity.wape),
           num(a.activity.predicted) + " predicted entries",
         ],
         [
           "Household error",
           pct(a.household.wape),
           num(a.household.predicted) + " predicted entries",
         ],
         [
           "Change in error",
           (difference > 0 ? "+" : "") + num(difference, 2) + " pp",
           difference > 0 ? "Higher error" : "Lower error",
           difference > 0,
         ],
       ])
     : '<div class="panel">Forecasts locked · Held-out results hidden</div>'
 }
 <div class="accuracy"><section class="panel">
 <div class="reload"><h2>Daily entries</h2>${toggle(["New stations", "Shared with Line 13"], shared, "category")}</div>
 ${pick.map((k) => profile(w, k)).join("")}
 ${s ? `<p class="fact">Observed <b>${num(a.observed)}</b> entries per weekday. ${a.household.inside80} of ${pick.length} observed station averages fell inside the household model’s 80% ranges.</p>` : ""}
 <p>${shared ? "These stations already served Line 13. Counts cover the entire Métro station." : "The main score includes the two new Métro stations. Existing rail operators at those locations are excluded."}</p></section>
 <div class="stack"><section class="panel"><h3>Line 14 north</h3>
 <div class="dotMap">${gates.map((k) => `<span aria-disabled="${!r.stations[w][k]}"><b></b>${r.stations.spring[k].name}</span>`).join("")}</div>
 <p>${period ? "All four stations served." : "Trains passed through Porte de Clichy until January 2021."}</p>
 ${s ? `<div class="sep"><h3>Regional context</h3><strong class="context">${pct(result.market - 1, 1)}</strong><p>Change in entries at ${result.controls} other Métro stations versus the 2019 training period. The forecasts have no pandemic adjustment.</p></div>` : ""}
 </section>
 <section class="panel"><h3>How to read the score</h3><p>Lower is better. We add up absolute errors at each station and divide by total observed entries. The change is in percentage points.</p>
 ${s ? `<p class="fact">The earlier regional model scored ${pct(a.regional.wape)} on the same stations.</p>` : ""}
 <p>The three models use the same training gates and a reconstructed timetable. <a href="#method">Review the study</a></p></section></div></div>`;
  bind("period", (i) => {
    period = i;
    test();
  });
  bind("category", (i) => {
    shared = i;
    test();
  });
}
function trip(t, w) {
  const p = t[w],
    old = t.train,
    changed = p.mode !== old.mode || p.depart !== old.depart || p.moved;
  return `<div class="${w !== "train" && changed ? "changed" : ""}">${clock(p.depart)} – ${clock(p.arrive)}<span>${p.vehicle ? "Car " + p.vehicle : p.mode}</span><span>${num(p.metres / 1000, 1)} km direct</span>${p.moved ? "<span>New destination</span>" : ""}</div>`;
}
function family() {
  const h = found || examples[selected],
    w = periods[day],
    b = r.behavior[w],
    v = b.effect;
  $("view").innerHTML =
    `<div class="reload"><div><h2>Household schedules</h2><p>Modeled weekday changes after the extension · Synthetic trips</p></div>${toggle(labels, day, "state")}</div>
 ${cards([
   ["Mode changes", num(v.mode), "Trips by a different mode"],
   ["Departure shifts", num(v.departure), "Trips starting at a new time"],
   ["New destinations", num(v.destination), "Trips to a different site"],
 ])}
 <section class="panel"><div class="reload"><div class="labels"><label for="example">Example</label><select id="example">${Object.keys(
   examples,
 )
   .map(
     (k) =>
       `<option ${selected === k && !found ? "selected" : ""}>${k}</option>`,
   )
   .join("")}</select></div>
 <form id="lookup" ${!live || location.protocol === "file:" ? "hidden" : ""}><label for="who">Resident ID</label><input id="who" type="number" min="0" max="${r.population.agents - 1}" required value="${h.id}"><button>Find</button></form></div>
 <p id="message">${h.region} · Home area ${h.commune} · ${h.vehicles} household ${h.vehicles === 1 ? "car" : "cars"}</p>
 <div class="families">${h.members
   .map(
     (m) => `<div class="panel"><h3>Resident ${m.id} · Age ${m.age}</h3>
 ${
   m.trips.length
     ? `<div class="leg heading"><div>Purpose</div><div>Before</div><div>${labels[day]}</div></div>
 ${m.trips.map((t) => `<div class="leg"><b>${t.purpose}${t.joint >= 0 ? `<em>With ${t.joint}</em>` : ""}</b>${trip(t, "train")}${trip(t, w)}</div>`).join("")}`
     : "<p>Stays home today.</p>"
 }</div>`,
   )
   .join("")}</div>
 <p>Green highlights a change in mode, destination or departure. Examples were selected on the fully open March network. Totals count simulated trips before population weighting and can overlap.</p></section>
 <div class="panel"><div class="reload"><h3>What changed in the model</h3><a href="/activity">Original activity lab ↗</a></div>
 <p>${num(b.households)} synthetic households share a home and vehicle allowance. ${num(b.joint)} school drop-offs have an adult and a child traveling together. ${num(r.behavior.denied)} initial car requests were blocked by household availability.</p>
 <p class="fact">Walks requiring over 10 km/h fell from ${pct(r.behavior.oldWalk, 1)} to ${pct(b.walk, 1)} after recalculating durations. This checks internal consistency. It cannot verify individual routes.</p></div>`;
  bind("state", (j) => {
    day = j;
    family();
  });
  if (found) $("example").selectedIndex = -1;
  $("example").onchange = (e) => {
    selected = e.target.value;
    found = null;
    family();
  };
  $("lookup").onsubmit = async (e) => {
    e.preventDefault();
    const message = $("message");
    try {
      const response = await fetch(
        "/tours-person?id=" + Number($("who").value),
      );
      if (!response.ok) throw Error();
      const next = await response.json();
      if (message === $("message")) {
        found = next;
        family();
      }
    } catch {
      message.textContent =
        "Resident unavailable. Select an example or another ID.";
    }
  };
}
function method() {
  $("view").innerHTML =
    `<div class="cols sources"><section class="panel"><h2>What the test measures</h2>
 <p>We fitted all three forecasts to ${r.training.activity.stations} established station areas in 2019. We froze the predictions before reading the selected validation dates. The opening-week test covers two new Métro stations. March repeats that comparison on the same project. Station entries cannot establish how many extra people traveled because the line opened.</p>
 <h3>From diaries to households</h3><p>${num(r.population.agents)} synthetic residents aged six and up follow complete weekday diaries. Schools, regular workplaces and other activities use candidate sites from the real facilities inventory. Site choice accounts for available time, mode, congestion and the next activity.</p>
 <p>Adults share homes within a population cell. The model matches children to nearby adults and synchronizes compatible morning school trips. Survey household data supplies vehicle availability. ${num(r.behavior.spring.unmatched)} children lack a nearby match. The model does not infer their real family links.</p>
 <h3>Responding to a new line</h3><p>Two rounds of road-load feedback can change travel modes, flexible destinations and start times by 20 minutes in either direction. Arrival delays propagate to later stops. The model holds jobs, homes and schools fixed between network scenarios.</p>
 <h3>Limits</h3><p>Both windows were affected by pandemic conditions. The models use 2019 demand, 2021 facilities, a November 2023 timetable and a later street map. Driving times approximate corridors with road speeds and half-hour traffic in 2 km cells. This is a retrospective study with provisional ranges based on errors at established stations.</p>
 ${s ? "<p>In both test files, the label CLICHY ST-OUEN and code 1229 use the Porte de Clichy area. IDFM’s 2022 and 2023 records confirm the correct area for that code. Scoring assigns it to Saint-Ouen and keeps 689 at Porte de Clichy.</p>" : ""}
 </section><div class="stack"><div class="panel"><h3>Forecast lock</h3><p><code>${sha}</code></p><p>${matches ? "Source code matches the recorded run." : "Local source has changed since this run."}</p><p>Fixed seed ${r.population.seed}</p></div><div class="panel"><h3>Input archives</h3>${Object.entries(
   { ...r.sources, ...s?.sources },
 )
   .map(
     ([k, v]) =>
       `<a href="${v.url}">${k === "roads.npz" ? "OpenStreetMap region" : k} ↗</a><br>`,
   )
   .join("")}</div></div></div>`;
}
function render() {
  const hash = ["#method", "#families"].includes(location.hash)
    ? location.hash
    : "#test";
  document
    .querySelectorAll("#pages a")
    .forEach((a) =>
      a.hash === hash
        ? a.setAttribute("aria-current", "page")
        : a.removeAttribute("aria-current"),
    );
  ({ "#families": family, "#method": method, "#test": test })[hash]();
}
window.addEventListener("hashchange", render);
render();
