"use strict";
const $ = (s) => document.querySelector(s);
const fmt = (x) => Math.round(x).toLocaleString("en-US");
const dec = (x) => Number(x).toFixed(1);
const esc = (s) =>
  String(s).replace(
    /[&<>"]/g,
    (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c],
  );
const time = (s) =>
  String(Math.floor(s / 3600)).padStart(2, 0) +
  ":" +
  String(Math.floor(s / 60) % 60).padStart(2, 0);
const cards = (o) =>
  '<div class="cards">' +
  Object.entries(o)
    .map(([k, v]) => "<div>" + esc(k) + "<b>" + esc(v) + "</b></div>")
    .join("") +
  "</div>";
const pair = (k, v) =>
  '<div class="pair"><span>' + esc(k) + "</span><b>" + esc(v) + "</b></div>";
const opt = (v, k) => '<option value="' + esc(v) + '">' + esc(k) + "</option>";
const table = (cols, rows) =>
  '<div class="scroll"><table><thead><tr>' +
  cols.map((k) => "<th>" + esc(k) + "</th>").join("") +
  "</tr></thead><tbody>" +
  rows.join("") +
  "</tbody></table></div>";
const row = (values, pick = false) =>
  '<tr class="' +
  (pick ? "pick" : "") +
  '">' +
  values.map((v) => "<td>" + v + "</td>").join("") +
  "</tr>";
const colors = [
  "#bcdad7",
  "#137b70",
  "#65a7ca",
  "#f6b753",
  "#e58964",
  "#9a85bc",
  "#1e405a",
  "#bf423d",
];
let d,
  view,
  tick = 72,
  page = 0,
  branch = 1,
  goal,
  sequence = 0,
  animation;
function title(i) {
  if (i === 0) return "Typical day";
  if (i === 1) return "Disruption · no action";
  return d.trials[i].actions.map((k) => d.labels[k]).join(" + ");
}
async function get(path) {
  const res = await fetch("/day-" + path);
  const data = await res.json();
  if (data.error) throw new Error(data.error);
  return data;
}
function warn(e) {
  $("#alert").textContent = e.message;
}
function draw() {
  if (!view) return;
  const now = view.occ[tick];
  $("#time").textContent = time(tick * 900);
  $("#hour").value = tick;
  $("#live").innerHTML = Object.entries({
    "At home": now[0],
    Working: now[1],
    Traveling: now[6],
    "Without power": view.power[tick],
  })
    .map(([name, count]) => "<div>" + name + "<b>" + fmt(count) + "</b></div>")
    .join("");
  const W = Math.max(260, $("#chart").clientWidth),
    H = W < 500 ? 154 : 194,
    w = W / 96;
  const max = Math.max(1, ...view.occ.map((a) => a.reduce((x, y) => x + y, 0)));
  let svg =
    '<svg viewBox="0 0 ' +
    W +
    " " +
    (H + 28) +
    '" role="img" aria-label="Population by activity every fifteen minutes">';
  view.occ.forEach((a, i) => {
    let y = H;
    a.forEach((v, j) => {
      if (!v) return;
      const h = (H * v) / max;
      y -= h;
      svg +=
        '<rect x="' +
        i * w +
        '" y="' +
        y +
        '" width="' +
        (w + 0.2) +
        '" height="' +
        h +
        '" fill="' +
        colors[j] +
        '"/>';
    });
  });
  for (let h = 0; h <= 24; h += 4) {
    svg +=
      '<text x="' +
      (W * h) / 24 +
      '" y="' +
      (H + 18) +
      '" font-size="11" fill="#536c79" text-anchor="' +
      (h === 0 ? "start" : h === 24 ? "end" : "middle") +
      '">' +
      time(h * 3600) +
      "</text>";
  }
  const x = (tick + 0.5) * w;
  $("#chart").innerHTML =
    svg +
    '<path d="M' +
    x +
    " 0V" +
    H +
    '" stroke="#fff" stroke-width="4"/><path d="M' +
    x +
    " 0V" +
    H +
    '" stroke="#112e40" stroke-width="2"/></svg>';
  $("#legend").innerHTML = d.activities
    .map(
      (k, i) =>
        '<span><i style="background:' +
        colors[i] +
        '"></i>' +
        esc(k) +
        " <b>" +
        fmt(now[i]) +
        "</b></span>",
    )
    .join("");
}
function daily() {
  draw();
  const m = d.trials[branch].metrics,
    unit = d.meta.paths.weight;
  const h = Math.floor(tick / 4),
    s = view.stats[h];
  $("#roads").innerHTML =
    "<h2>Street traffic</h2><h3>Selected area · " +
    time(h * 3600) +
    "–" +
    time((h + 1) * 3600) +
    "</h3>" +
    pair("Vehicle crossings", fmt(s[4] * unit)) +
    pair("Through unpowered lights", fmt(s[6] * unit)) +
    pair("Blocked upstream", dec((s[1] * unit) / 3600) + " vehicle-hours") +
    "<h3>Regional day</h3>" +
    pair("Car trips", fmt(m.car_trips)) +
    pair("95th percentile trip", dec(m.car_p95) + " min") +
    pair(
      "Storage overflow",
      ((m.overflows * 100) / Math.max(1, m.crossings)).toFixed(2) +
        "% of crossings",
    ) +
    "<p>Turn delays and queues carry across hours. A circular wait or a 90-second queue can trigger overflow.</p>";
  $("#riders").innerHTML =
    "<h2>Transit commutes</h2>" +
    table(
      ["Region", "Outbound", "Return"],
      [
        ["Requests", "requests"],
        ["Missed transfer", "missed"],
        ["Denied boarding", "denied"],
        ["Unserved", "unserved"],
        ["Bus trips ≥1 min late", "delayed_buses"],
      ].map(([s, k]) => row([s, ...m.peaks.map((p) => fmt(p[k]))])),
    ) +
    "<p>Each peak counts riders affected at least once. Bus delays are additional to the healthy timetable. Tightly timed transfers can fail after a few seconds of bus delay. Treat missed connections as a sensitivity check.</p>";
}
function failures() {
  const m = d.trials[branch].metrics,
    c = view.call,
    shock = d.shock;
  const bar = (name, times) =>
    '<div class="bar"><b>' +
    name +
    '</b><div class="strip">' +
    Array.from(
      { length: 96 },
      (_, i) =>
        '<span title="' +
        time(i * 900) +
        '" class="' +
        (times.includes(i) ? "bad" : "") +
        '"></span>',
    ).join("") +
    "</div></div>";
  $("#chain").innerHTML =
    "<h2>How the disruption spreads</h2><p>" +
    esc(title(branch)) +
    "</p>" +
    cards({
      "Areas offline": m.areas,
      "Power loss · person-h": fmt(m.blackout),
      "Water loss · person-h": fmt(m.water),
      "Unpowered crossings": fmt(m.dark_crossings),
    }) +
    (view.districts.length
      ? "<p>Orange marks loss of service. Protective trips can affect neighboring zones and last past the initial event.</p>"
      : "<p>All simulated feeders operated normally in this branch.</p>") +
    view.districts
      .map(
        (a) =>
          "<h3>" +
          esc(d.names[a.area]) +
          (d.codes[a.area] === shock.zone
            ? " · primary"
            : " · neighboring feeder") +
          "</h3>" +
          bar("Power", a.offline) +
          bar("Traffic lights", a.signals) +
          bar("Water pressure", a.pumps) +
          bar("Care capacity", a.hospital) +
          '<div class="hours"><span>00:00</span><span>06:00</span><span>12:00</span><span>18:00</span><span>24:00</span></div>',
      )
      .join("");
  $("#impacts").innerHTML =
    "<h2>Other impacts</h2>" +
    pair("Work hours exposed", fmt(m.work)) +
    pair("School hours exposed", fmt(m.school)) +
    pair("At home after prolonged outage", fmt(m.housing) + " person-h") +
    pair("Traffic emissions proxy", fmt(m.idle_kg) + " kg CO₂") +
    "<p>Work and housing exposure count time spent at affected locations. The emissions estimate covers queue idling only.</p>";
  $("#care").innerHTML =
    "<h2>Emergency care</h2>" +
    pair("Regional emergency calls", fmt(m.calls)) +
    pair("90th percentile response", dec(m.ambulance_p90) + " min") +
    pair("Patients waiting for a staffed bed", fmt(view.waiting)) +
    pair("Urgent calls over 30 min¹", fmt(m.urgent_late)) +
    "<p>¹ Dispatch and treatment queue time combined. The threshold is a scenario assumption.</p>" +
    (c
      ? '<div class="highlight"><b>Call ' +
        c.id +
        " · " +
        time(c.time) +
        " · " +
        esc(d.names[c.area]) +
        "</b><p>" +
        dec(c.response / 60) +
        " min response and " +
        dec(c.queue / 60) +
        " min waiting for care. Combined change from the typical day is " +
        (c.difference > 0 ? "+" : "") +
        dec(c.difference / 60) +
        " min. This call had the largest increase without intervention (" +
        dec(c.unprotected / 60) +
        " min).</p></div>"
      : "");
}
function agents() {
  const budget = Number($("#budget").value);
  const sorted = d.trials
    .map((a, i) => ({ ...a, i }))
    .slice(1)
    .filter((a) => a.cost <= budget)
    .sort((a, b) => b.scores[goal] - a.scores[goal] || a.cost - b.cost);
  const win = sorted.find((a) => a.eligible).i,
    selected = d.trials[win],
    base = d.trials[1].metrics,
    best = selected.metrics;
  const diff = (name, k) => pair(name, fmt(base[k]) + " → " + fmt(best[k]));
  $("#policy").innerHTML =
    '<div class="highlight"><small>RECOMMENDED · ' +
    selected.cost +
    " OF " +
    budget +
    " POINTS</small><h2>" +
    esc(title(win)) +
    "</h2><p>Compared with the same disruption without intervention.</p><button class='primary' id='inspect'>Inspect recommendation</button></div>" +
    diff("Travel hours", "travel") +
    diff("Person-hours without power", "blackout") +
    diff("Person-hours without water", "water") +
    diff("Response and care queue hours", "medical") +
    diff("Stranded residents", "stranded") +
    "<p>Scoring weights per unit saved · " +
    Object.entries(d.preferences[goal])
      .map(([k, v]) => esc(k.replace("_", " ")) + " × " + v)
      .join(" · ") +
    "</p>" +
    "<p>Only plans adding at most " +
    d.limit +
    " minutes to average daily travel in the lower income group can win. Costs and preferences are illustrative.</p>";
  $("#inspect").onclick = () => {
    branch = win;
    page = 1;
    update();
  };
  $("#trials").innerHTML =
    "<h2>Agent search</h2><p>" +
    sorted.length +
    " scenarios within budget · " +
    d.assignments +
    " distinct traffic replays including the typical day. Inspect a branch to see its effects.</p>" +
    table(
      ["Package", "Cost", "Score", "Power loss · h", "Travel · h", ""],
      sorted.map((a) =>
        row(
          [
            esc(title(a.i)),
            a.cost,
            a.eligible ? dec(a.scores[goal]) : "Excluded",
            fmt(a.metrics.blackout),
            fmt(a.metrics.travel),
            '<button data-id="' + a.i + '">Inspect</button>',
          ],
          a.i === win,
        ),
      ),
    );
}
async function update() {
  const seq = ++sequence;
  $("#alert").textContent = "";
  $("#branch").value = branch;
  document
    .querySelectorAll("section")
    .forEach((s, i) => (s.hidden = page !== i));
  document
    .querySelectorAll("nav button")
    .forEach((b, i) => b.classList.toggle("active", page === i));
  try {
    if (page === 2) return agents();
    if (page === 3) {
      const [typical, incident, p] = await Promise.all(
        [0, 1, branch].map((t) =>
          get(
            "person?trial=" + t + "&id=" + encodeURIComponent($("#who").value),
          ),
        ),
      );
      const minutes = (person) =>
        dec(
          person.events
            .filter((e) => ["Walk", "Cycle", "Car", "Transit"].includes(e[2]))
            .reduce((a, e) => a + e[1] - e[0], 0) / 60,
        ) + " min";
      if (seq !== sequence) return;
      $("#person").innerHTML =
        "<h2>" +
        esc(p.role) +
        " · " +
        esc(p.home) +
        "</h2><p>Household " +
        p.household +
        " · " +
        p.income +
        " income group · represents " +
        p.weight +
        " residents</p>" +
        cards({
          "Travel · typical": minutes(typical),
          "No action": minutes(incident),
          "Selected branch": minutes(p),
        }) +
        table(
          ["Time", "Activity", "Area"],
          p.events.map((a) =>
            row([time(a[0]) + " – " + time(a[1]), esc(a[2]), esc(a[3])]),
          ),
        );
      return;
    }
    const snapshot = await get(
      "area?trial=" + branch + "&area=" + $("#area").value,
    );
    if (seq !== sequence) return;
    view = snapshot;
    if (!page) daily();
    else failures();
  } catch (e) {
    warn(e);
  }
}
function stop() {
  clearInterval(animation);
  animation = null;
  $("#play").textContent = "▶";
}
function move(i) {
  tick = Math.min(95, Math.max(0, i));
  if (view) daily();
}
get("data")
  .then((data) => {
    d = data;
    goal = d.goal;
    const s = d.shock;
    $("#status").textContent =
      fmt(d.population) +
      " residents · " +
      d.meta.service +
      " · " +
      d.names[d.codes.indexOf(s.zone)] +
      " · " +
      Math.round(100 * s.loss) +
      "% supply loss from " +
      time(s.start * 60) +
      " to " +
      time(s.end * 60);
    $("#notes").innerHTML =
      "Synthetic weekday experiment · " +
      fmt(d.representatives) +
      ' representatives. <a href="https://www.insee.fr/fr/statistiques/8290591">INSEE 2022</a> population and work flows, Île-de-France Mobilités timetable and © <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>. Household routines, utility connections and hospital operations are modeled assumptions. These results are experimental.';
    $("#area").innerHTML =
      opt(-1, "All Île-de-France") +
      d.names
        .map((name, i) => [name, i])
        .sort((a, b) => a[0].localeCompare(b[0], "fr"))
        .map(([name, i]) => opt(i, name))
        .join("");
    $("#goal").innerHTML = Object.keys(d.winners)
      .map((k) => opt(k, k))
      .join("");
    $("#goal").value = goal;
    $("#budget").innerHTML = Array.from({ length: d.budget + 1 }, (_, i) =>
      opt(i, i + " points"),
    ).join("");
    $("#budget").value = d.budget;
    $("#budget").onchange = agents;
    $("#branch").innerHTML = d.trials
      .map((a, i) => opt(i, (i === d.chosen ? "★ " : "") + title(i)))
      .join("");
    $("#who").max = d.representatives - 1;
    $("#who").value = d.examples[0];
    $("#examples").innerHTML = d.examples
      .map(
        (id, i) =>
          '<button data-who="' +
          id +
          '">' +
          [
            "Driver",
            "Commuter",
            "Student",
            "Night worker",
            "Home worker",
            "Resident",
          ][i] +
          "</button>",
      )
      .join("");
    $("nav").onclick = (e) => {
      if (e.target.tagName === "BUTTON") {
        stop();
        page = [...$("nav").children].indexOf(e.target);
        update();
      }
    };
    $("#branch").onchange = (e) => {
      branch = Number(e.target.value);
      update();
    };
    $("#area").onchange = update;
    $("#hour").oninput = (e) => move(Number(e.target.value));
    $("#play").onclick = () => {
      if (animation) return stop();
      $("#play").textContent = "Ⅱ";
      animation = setInterval(() => move((tick + 1) % 96), 400);
    };
    $("#chart").onclick = (e) => {
      const r = $("#chart").getBoundingClientRect();
      move(Math.floor((96 * (e.clientX - r.left)) / r.width));
    };
    $("#goal").onchange = (e) => {
      goal = e.target.value;
      agents();
    };
    $("#trials").onclick = (e) => {
      if (e.target.dataset.id) {
        branch = Number(e.target.dataset.id);
        page = 1;
        update();
        window.scrollTo(0, 0);
      }
    };
    $("#examples").onclick = (e) => {
      if (e.target.dataset.who) {
        $("#who").value = e.target.dataset.who;
        update();
      }
    };
    $("form").onsubmit = (e) => {
      e.preventDefault();
      update();
    };
    window.onresize = () => {
      if (!page) draw();
    };
    update();
  })
  .catch(warn);
