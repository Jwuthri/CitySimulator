const $ = (id) => document.getElementById(id);
const esc = (s) =>
  String(s).replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;").replaceAll('"', "&quot;");
const fmt = (x, places = 0) => (x == null ? "—" : x.toLocaleString("en-US", { maximumFractionDigits: places }));
const names = {
  affected: "Riders left behind",
  missed: "Missed a connection",
  mean_wait: "Mean transit wait",
  added_car_trips: "Added car trips",
  denied: "Denied boarding attempts",
  crowded_segments: "Crowded vehicle segments",
  mean_travel: "Mean commute time",
  changed: "Changed routines",
  stranded: "Stranded passengers",
  late: "Late to work",
  saved_hours: "Net passenger hours saved",
  extra_car_km: "Added car kilometres",
  road_pressure_pct: "Peak road delay increase",
};
const labels = {
  affected: "People denied boarding at least once.",
  missed: "People who reached at least one transfer too late.",
  mean_wait: "Total platform wait per completed transit commute.",
  added_car_trips: "Former transit riders now driving, in addition to background demand.",
  denied: "Each unsuccessful boarding is counted, including retries.",
  crowded_segments: "Vehicle runs between successive stops at 90% occupancy or above.",
  mean_travel: "Minutes per completed trip, across all modes.",
  changed: "People using a different plan from their starting routine.",
  stranded: "A planned itinerary could not be completed within the retry window.",
  late: "Arrival after the modeled work deadline, among completed trips.",
  saved_hours: "Fixed minus adaptive travel time for passengers arriving in both runs.",
  extra_car_km: "Newly driven distances estimated from origin and destination areas.",
  road_pressure_pct:
    "Largest modeled increase in driving time as a percentage of free-flow time, by destination and half hour.",
};
const number = (key, x) =>
  x == null
    ? "—"
    : key.startsWith("mean")
      ? fmt(x, 2) + " min"
      : key === "road_pressure_pct"
        ? fmt(x, 1) + "%"
        : fmt(x);
const signed = (key, x) => (x > 0 ? "+" : "") + number(key, x);
let report,
  periods,
  metric = "affected",
  size = 1,
  idx,
  latest = 0;
const mean = (items) => items.reduce((a, b) => a + b, 0) / items.length;
function summarize() {
  periods = [];
  for (let i = 0; i < report.days.length; i += size) {
    const rows = report.days.slice(i, i + size),
      label = (size === 1 ? "Day " : size === 5 ? "Week " : "Month ") + (1 + periods.length);
    const point = { label, start: i, end: i + rows.length };
    for (const key in rows[0]) if (typeof rows[0][key] === "number") point[key] = mean(rows.map((r) => r[key]));
    for (const k of ["bike", "walk"]) point[k] = mean(rows.map((r) => r.modes[k]));
    periods.push(point);
  }
  idx = periods.length - 1;
  document
    .querySelectorAll("#bucket button")
    .forEach((b) => b.classList.toggle("active", +b.dataset.size === size));
  render();
}
function graphic() {
  const svg = $("graph"),
    w = svg.clientWidth,
    h = svg.clientHeight;
  if (!w) return;
  const reference = report.days[0][metric],
    vals = periods.map((d) => d[metric]);
  const high = Math.max(1, reference, ...vals) * 1.08,
    low = Math.min(0, ...vals);
  const x = (i) => 52 + ((w - 70) * i) / Math.max(1, vals.length - 1),
    y = (v) => h - 26 - ((h - 40) * (v - low)) / (high - low);
  let out =
    '<defs><linearGradient id="shade" x1="0" x2="0" y1="0" y2="1"><stop offset="0%" stop-color="#2bb69e" stop-opacity=".24"/><stop offset="100%" stop-color="#2bb69e" stop-opacity=".025"/></linearGradient></defs>';
  const text = (x, y, v, anchor) =>
    '<text x="' +
    x +
    '" y="' +
    y +
    '" font-size="11" fill="#5e7382" text-anchor="' +
    anchor +
    '">' +
    v +
    "</text>";
  for (let i = 0; i < 5; i++) {
    const v = low + ((high - low) * i) / 4,
      cy = y(v);
    out +=
      '<path d="M52 ' +
      cy +
      " H" +
      (w - 15) +
      '" stroke="#dfebea"/>' +
      text(
        44,
        cy + 3,
        Intl.NumberFormat("en", { notation: "compact", maximumFractionDigits: 1 }).format(v),
        "end",
      );
  }
  const path = vals.map((v, i) => (i ? "L" : "M") + x(i) + " " + y(v)).join(" ");
  out += '<path d="' + path + " L" + x(vals.length - 1) + " " + (h - 26) + ' H52 Z" fill="url(#shade)"/>';
  out +=
    '<path d="M52 ' +
    y(reference) +
    " H" +
    (w - 15) +
    '" stroke="#aa632c" stroke-width="2" stroke-dasharray="6 5"/>';
  out += '<path d="' + path + '" fill="none" stroke="#00786e" stroke-width="3" stroke-linejoin="round"/>';
  const step = Math.max(1, Math.ceil(vals.length / Math.max(2, w / 90)));
  periods.forEach((p, i) => {
    if (
      i === 0 ||
      i === vals.length - 1 ||
      ((i + 1) % step === 0 && i < vals.length - 1 - step * 0.6 && i >= step * 0.55)
    )
      out += text(x(i), h - 4, p.label, i === vals.length - 1 ? "end" : "middle");
  });
  out +=
    '<path d="M' +
    x(idx) +
    " 9 V" +
    (h - 26) +
    '" stroke="#6f9494" stroke-dasharray="3 4"/><circle cx="' +
    x(idx) +
    '" cy="' +
    y(vals[idx]) +
    '" r="6" fill="#00786e" stroke="#fff" stroke-width="2"/>';
  svg.innerHTML = out;
  svg.onpointerdown = (e) => {
    idx = Math.max(
      0,
      Math.min(
        vals.length - 1,
        Math.round(((e.clientX - svg.getBoundingClientRect().left - 52) / (w - 70)) * (vals.length - 1)),
      ),
    );
    render();
  };
}
const item = (k, v, c = "") =>
  '<div class="item"><span>' + esc(k) + '</span><b class="' + c + '">' + esc(v) + "</b></div>";
function lines() {
  const p = periods[idx],
    sort = $("sort").value;
  const items = report.lines.map((l) => {
    let now = mean(l.denied.slice(p.start, p.end));
    return { label: l.label, now, base: l.denied[0], delta: now - l.denied[0] };
  });
  let data = items
    .filter((l) => (sort === "less" ? l.delta < 0 : sort === "more" ? l.delta > 0 : l.now > 0))
    .sort((a, b) =>
      sort === "less" ? a.delta - b.delta : sort === "more" ? b.delta - a.delta : b.now - a.now,
    );
  $("lines").innerHTML =
    data
      .slice(0, 7)
      .map((l) =>
        item(
          l.label.replace("rer", "RER").replace(/^./, (c) => c.toUpperCase()),
          fmt(l.base) + " → " + fmt(l.now) + "  (" + signed("denied", l.delta) + ")",
          l.delta > 0 ? "bad" : "good",
        ),
      )
      .join("") || "<p>No lines in this group during the selected period.</p>";
}
function render() {
  const p = periods[idx],
    b = report.days[0];
  $("cards").innerHTML = Object.keys(names)
    .slice(0, 4)
    .map(
      (k) =>
        '<button class="card ' +
        (metric === k ? "on" : "") +
        '" data-key="' +
        k +
        '"><strong>' +
        names[k] +
        "</strong><b>" +
        number(k, p[k]) +
        '</b><div class="sub">Fixed &nbsp; ' +
        number(k, b[k]) +
        "</div></button>",
    )
    .join("");
  $("cards")
    .querySelectorAll("button")
    .forEach(
      (k) =>
        (k.onclick = () => {
          metric = k.dataset.key;
          render();
        }),
    );
  $("scrub").max = periods.length - 1;
  $("scrub").value = idx;
  $("metric").value = metric;
  $("period").textContent = p.label;
  $("point").textContent = p.label + " · " + number(metric, p[metric]) + " vs " + number(metric, b[metric]);
  $("context").textContent =
    labels[metric] +
    " " +
    (size === 1
      ? "Select a point or move the slider."
      : "Daily average over days " + (p.start + 1) + "–" + p.end + ".");
  const bars = [
    ["Left earlier", p.earlier],
    ["Left later", p.later],
    ["Changed transit lines", p.route_changed],
    ["Changed main mode", p.mode_changed],
  ];
  const max = Math.max(...bars.map((a) => a[1]), 1);
  $("moves").innerHTML =
    bars
      .map(
        ([k, v]) =>
          '<div class="flex"><span>' +
          k +
          "</span><b>" +
          fmt(v) +
          '</b></div><div class="bar"><i style="width:' +
          (v * 100) / max +
          '%"></i></div>',
      )
      .join("") +
    item("Switched to cycling", fmt(p.bike)) +
    item("Switched to walking", fmt(p.walk));
  $("balance").innerHTML =
    item("Saved passenger hours", fmt(p.saved_hours), "good") +
    item("Earlier arrivals", fmt(p.improved)) +
    item("Later arrivals", fmt(p.worse)) +
    item("Newly completed trips", fmt(p.recovered)) +
    item("Newly unfinished trips", fmt(p.lost)) +
    item("Additional car km", fmt(p.extra_car_km)) +
    item("Peak road delay increase", number("road_pressure_pct", p.road_pressure_pct));
  graphic();
  lines();
}
async function get(path) {
  let r = await fetch(path),
    d = await r.json();
  if (!r.ok) throw Error(d.error);
  return d;
}
async function showDiary() {
  $("diary").hidden = false;
  $("study").hidden = true;
  $("overview").classList.remove("active");
  $("passenger").classList.add("active");
  const request = ++latest;
  $("entry").textContent = "Reading commute history…";
  try {
    const p = await get("/diary?id=" + encodeURIComponent($("rid").value));
    if (request !== latest) return;
    const changes = p.days.filter((v, i) => i && p.days[i - 1].choice !== v.choice).length;
    $("entry").innerHTML =
      '<div class="flex"><h2>' +
      esc(p.home) +
      " → " +
      esc(p.work) +
      '</h2><span class="pill">' +
      changes +
      (changes === 1 ? " routine change" : " routine changes") +
      "</span></div>" +
      "<p>Target arrival " +
      p.target +
      ". Highlighted rows show switches. The score combines time, waiting, crowding and schedule penalties in equivalent minutes. Lower is better.</p>" +
      '<div id="log"><table><thead><tr><th>Day</th><th>Routine</th><th>Leave</th><th>Lines or mode</th><th>Wait</th><th>Denied</th><th>Missed</th><th>Arrival</th><th>Score before → after</th></tr></thead><tbody>' +
      p.days
        .map(
          (r, i) =>
            '<tr class="' +
            (i && p.days[i - 1].choice !== r.choice ? "switch" : "") +
            '"><td>' +
            r.day +
            "</td><td>" +
            r.choice +
            "</td><td>" +
            r.depart.slice(0, 5) +
            '</td><td class="route">' +
            esc(r.path.map((l) => l.line.replace("rer", "RER")).join(" → ") || r.mode) +
            "</td><td>" +
            fmt(r.wait / 60, 1) +
            " min</td><td>" +
            r.denied +
            "</td><td>" +
            r.missed +
            '</td><td class="' +
            (r.late || !r.arrival ? "bad" : "good") +
            '">' +
            (r.arrival || r.status) +
            "</td><td>" +
            r.before +
            " → " +
            r.after +
            "</td></tr>",
        )
        .join("") +
      "</tbody></table></div>";
  } catch (e) {
    $("entry").textContent = e.message;
  }
}
async function start() {
  report = await get("/workdays");
  const r = report.days[0],
    c = report.config;
  $("notice").hidden = true;
  $("study").hidden = false;
  $("subtitle").textContent =
    fmt(r.requests) +
    " morning trips · " +
    report.days.length +
    " workdays · " +
    report.meta.day +
    " timetable repeated";
  $("assume").textContent =
    (report.verified_control ? "Verified against the fixed run. " : "Fixed values repeat day one. ") +
    "After a poor commute, " +
    fmt(c.review * 100) +
    "% of affected riders review their plans on an average day. Their latest experience accounts for " +
    fmt(c.alpha * 100) +
    "% of the updated cost. Unused estimates move " +
    fmt(c.decay * 100) +
    "% toward their timetable estimates per day.";
  $("metric").innerHTML = Object.entries(names)
    .map(([k, label]) => '<option value="' + k + '">' + label + "</option>")
    .join("");
  $("bucket")
    .querySelectorAll("button")
    .forEach(
      (b) =>
        (b.onclick = () => {
          size = +b.dataset.size;
          summarize();
        }),
    );
  $("sort").onchange = lines;
  $("scrub").oninput = () => {
    idx = +$("scrub").value;
    render();
  };
  $("metric").onchange = () => {
    metric = $("metric").value;
    render();
  };
  $("overview").onclick = () => {
    $("study").hidden = false;
    $("diary").hidden = true;
    $("overview").classList.add("active");
    $("passenger").classList.remove("active");
    graphic();
  };
  $("passenger").onclick = showDiary;
  $("rid").max = r.requests / report.meta.weight - 1;
  $("rid").value = report.examples[0]?.id || 0;
  $("lookup").onsubmit = (e) => {
    e.preventDefault();
    showDiary();
  };
  $("examples").innerHTML = report.examples
    .map((e) => '<button data-id="' + e.id + '">' + esc(e.label) + "</button>")
    .join("");
  $("examples")
    .querySelectorAll("button")
    .forEach(
      (b) =>
        (b.onclick = () => {
          $("rid").value = b.dataset.id;
          showDiary();
        }),
    );
  summarize();
  new ResizeObserver(() => graphic()).observe($("graph"));
}
start().catch((err) => {
  $("notice").textContent = err.message;
});
