"use strict";
const $ = (q) => document.querySelector(q),
  all = (q) => document.querySelectorAll(q);
const map = $("canvas"),
  ctx = map.getContext("2d"),
  panel = $("#panel"),
  slider = $("#slot");
let person,
  data,
  rows = [],
  street,
  streetId,
  bus,
  tab = "roads",
  layer = 0,
  slot = +slider.value,
  day,
  drag,
  request = 0,
  selection = 0,
  timer;
let cx = 0,
  cy = 0,
  scale = 0.048,
  width,
  height;
const num = (x) => Math.round(x).toLocaleString("en-US"),
  signed = (x) => (x > 0 ? "+" : "") + num(x);
const escape = (s) =>
  String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
const time = (t) =>
  String(Math.floor(t / 3600)).padStart(2, "0") + ":" + String(Math.floor((t % 3600) / 60)).padStart(2, "0");
const stamp = (i) => time(data.start + data.bin * i);
const delay = (v) =>
  (v < 0 ? "−" : "") +
  (Math.abs(v) >= 90 ? (Math.abs(v) / 60).toFixed(1) + " min" : Math.abs(v).toFixed(1) + " s");
function message(s) {
  $("#message").textContent = s;
}
function error(e) {
  message(e.message);
}
async function get(name, args = {}) {
  const r = await fetch("/traffic-" + name + "?" + new URLSearchParams(args));
  const x = await r.json();
  if (!r.ok) throw new Error(x.error || "Street data unavailable");
  return x;
}
function pair(label, value) {
  return '<div class="pair"><span>' + label + "</span><b>" + value + "</b></div>";
}
function metric(title, value, detail) {
  return (
    '<div class="metric"><small>' + title + "</small><b>" + value + "</b><span>" + detail + "</span></div>"
  );
}
const palette = ["#4adab9", "#ffe187", "#ff9854", "#ff5471"];
const keys = [
  ["≤ −1 s", "1–5 s", "5–30 s", "30 s+"],
  ["1–10 s", "10–30 s", "30–60 s", "60 s+"],
  ["5–100", "100–300", "300–600", "600+"],
];
function severity(r) {
  let v = [r[6] - r[5], r[6], r[4]][layer];
  if (layer === 0) return v <= -1 ? 0 : v >= 30 ? 3 : v >= 5 ? 2 : v >= 1 ? 1 : -1;
  return layer === 1
    ? v >= 60
      ? 3
      : v >= 30
        ? 2
        : v >= 10
          ? 1
          : v >= 1
            ? 0
            : -1
    : v >= 600
      ? 3
      : v >= 300
        ? 2
        : v >= 100
          ? 1
          : v > 0
            ? 0
            : -1;
}
function xy(x, y) {
  return [(x - cx) * scale + width / 2, (y - cy) * scale + height / 2];
}
function trace(a, i = 0) {
  ctx.moveTo(...xy(a[i], a[i + 1]));
  for (let k = i + 2; k < a.length; k += 2) ctx.lineTo(...xy(a[k], a[k + 1]));
}
function line(a, color, w) {
  if (!a.length) return;
  ctx.beginPath();
  trace(a);
  ctx.lineWidth = w;
  ctx.strokeStyle = color;
  ctx.stroke();
}
function dot(pos, color, r) {
  ctx.beginPath();
  ctx.arc(...xy(...pos), r, 0, Math.PI * 2);
  ctx.fillStyle = color;
  ctx.fill();
  ctx.lineWidth = 1.3;
  ctx.strokeStyle = "#0b2030";
  ctx.stroke();
}
function render() {
  ctx.clearRect(0, 0, width, height);
  if (!data) return;
  ctx.lineCap = "round";
  ctx.lineJoin = "round";
  ctx.beginPath();
  for (const river of data.water) trace(river);
  ctx.lineWidth = Math.max(1.2, Math.min(27, scale * 83));
  ctx.strokeStyle = "#1e6384";
  ctx.stroke();
  const groups = [[], [], [], [], [], [], []];
  for (const r of rows) {
    const k = severity(r);
    groups[k < 0 ? (r[1] > 4 ? 0 : r[1] > 1 ? 1 : 2) : 3 + k].push(r);
  }
  for (let g = 0; g < groups.length; g++) {
    ctx.beginPath();
    for (const r of groups[g]) trace(r, 7);
    ctx.lineWidth = [0.72, 1.03, 1.6, 2, 2.15, 2.55, 3.15][g] * Math.max(0.75, Math.min(2, 0.7 + scale * 1.6));
    ctx.strokeStyle = ["#294457", "#3a5769", "#597184", ...palette][g];
    ctx.stroke();
  }
  const labels = [];
  ctx.textAlign = "center";
  ctx.font = "600 12px system-ui";
  ctx.lineWidth = 3.5;
  ctx.strokeStyle = "#102839";
  ctx.fillStyle = "#ccdae1";
  for (const [name, x, y] of data.towns) {
    let [u, v] = xy(x, y);
    if (
      u < 10 ||
      v < 18 ||
      u > width - 10 ||
      v > height - 40 ||
      labels.some(([i, j]) => Math.abs(i - u) < 126 && Math.abs(j - v) < 62)
    )
      continue;
    const label = name.replace(/Paris (\d+)e Arrondissement/, "Paris $1ᵉ");
    ctx.strokeText(label, u, v);
    ctx.fillText(label, u, v);
    labels.push([u, v]);
  }
  if (layer === 0 && scale <= 0.15) {
    for (const r of groups[6]) {
      const [u, v] = xy(...r.slice(-2));
      ctx.beginPath();
      ctx.arc(u, v, 5.5, 0, Math.PI * 2);
      ctx.fillStyle = "#ff547138";
      ctx.fill();
      ctx.beginPath();
      ctx.arc(u, v, 2.3, 0, Math.PI * 2);
      ctx.fillStyle = "#ff657e";
      ctx.fill();
    }
  }
  if (scale > 0.15) for (const r of rows) if (r[2] === 1) dot(r.slice(-2), "#ffdb7f", 3);
  if (bus)
    for (const [, , lag, a] of bus.stops) {
      if (a.length) {
        line(a, "#0c1e29", 7);
        line(a, lag >= 60 ? "#ff7987" : "#6bf4dc", 4);
        dot(a.slice(-2), "white", 3);
      }
    }
  if (person) {
    for (const a of person.paths[person.control[day].trace]) line(a, "#73eff0", 6);
    for (const a of person.paths[person.feedback[day].trace]) line(a, "#ec98ff", 3);
    for (const p of person.anchors) dot(p, "white", 5);
  }
  if (street) {
    line(street.shape, "#0a2539", 10);
    line(street.shape, "#fff", 5);
    dot(street.shape.slice(0, 2), "#7ae4cf", 5);
    dot(street.ends, "white", 6);
  }
}
function legend() {
  $("#key").innerHTML =
    keys[layer].map((v, i) => '<span><i style="background:' + palette[i] + '"></i>' + v + "</span>").join("") +
    (scale > 0.15 ? "<span>● Lights</span>" : "<span>Zoom for lights</span>");
}
function refresh() {
  clearTimeout(timer);
  const id = ++request;
  if (!data) return;
  legend();
  render();
  timer = setTimeout(async () => {
    try {
      const w = Math.ceil((width * 1.1) / scale),
        h = Math.ceil((height * 1.1) / scale);
      const next = await get("map", { x: Math.round(cx - w / 2), y: Math.round(cy - h / 2), w, h, slot });
      if (id === request) {
        rows = next;
        render();
        message(rows.length ? "" : "No mapped roads here. Reset to Paris with ⌂.");
      }
    } catch (e) {
      if (id === request) error(e);
    }
  }, 100);
}
function resize() {
  width = map.clientWidth;
  height = map.clientHeight;
  const dpr = window.devicePixelRatio || 1;
  map.width = width * dpr;
  map.height = height * dpr;
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  refresh();
}
function zoom(by, x = width / 2, y = height / 2) {
  const next = Math.max(0.004, Math.min(2, scale * by));
  cx += (x - width / 2) * (1 / scale - 1 / next);
  cy += (y - height / 2) * (1 / scale - 1 / next);
  scale = next;
  refresh();
}
map.onwheel = (e) => {
  e.preventDefault();
  zoom(Math.exp(-Math.sign(e.deltaY) * 0.24), e.offsetX, e.offsetY);
};
map.onpointerdown = (e) => {
  map.setPointerCapture(e.pointerId);
  drag = [cx, cy, e.clientX, e.clientY];
};
map.onpointermove = (e) => {
  if (drag) {
    cx = drag[0] - (e.clientX - drag[2]) / scale;
    cy = drag[1] - (e.clientY - drag[3]) / scale;
    refresh();
  }
};
map.onpointercancel = () => {
  drag = null;
};
map.onpointerup = (e) => {
  if (!drag) return;
  const moved = Math.hypot(e.clientX - drag[2], e.clientY - drag[3]);
  drag = null;
  if (moved > 4) return;
  let best = 12,
    hit,
    hitLevel = -2;
  for (const r of rows) {
    for (let j = 7; j + 3 < r.length; j += 2) {
      const [a, b] = xy(r[j], r[j + 1]),
        [c, d] = xy(r[j + 2], r[j + 3]);
      const x = e.offsetX - a,
        y = e.offsetY - b,
        u = c - a,
        v = d - b;
      const t = Math.max(0, Math.min(1, (x * u + y * v) / (u * u + v * v || 1)));
      const dist = Math.hypot(x - t * u, y - t * v);
      if (dist < best || (dist === best && severity(r) > hitLevel)) {
        best = dist;
        hit = r[0];
        hitLevel = severity(r);
      }
    }
  }
  if (hit !== undefined) selectStreet(hit, false);
};
function setSlot(s) {
  if (!data) return;
  slot = Math.max(0, Math.min(data.bins - 1, s));
  slider.value = slot;
  $("#period").textContent = stamp(slot) + " – " + stamp(slot + 1);
  if (street) detail();
  refresh();
}
slider.oninput = () => setSlot(+slider.value);
$("#prev").onclick = () => setSlot(slot - 1);
$("#next").onclick = () => setSlot(slot + 1);
$("#plus").onclick = () => zoom(1.7);
$("#minus").onclick = () => zoom(1 / 1.7);
$("#home").onclick = () => {
  cx = cy = 0;
  scale = width / 19000;
  refresh();
};
all("[data-layer]").forEach(
  (b) =>
    (b.onclick = () => {
      layer = +b.dataset.layer;
      all("[data-layer]").forEach((c) => c.classList.toggle("active", c === b));
      legend();
      render();
    }),
);
function chart(values, current, labels) {
  const peak = Math.max(...values, 1);
  return (
    '<div class="chart">' +
    values
      .map(
        (v, i) =>
          '<button data-bar="' +
          i +
          '" class="' +
          (current === i ? "selected" : "") +
          '" title="' +
          labels[i] +
          '" aria-label="' +
          labels[i] +
          '"><span style="height:' +
          (100 * v) / peak +
          '%"></span></button>',
      )
      .join("") +
    '</div><div class="split axis"><span>' +
    labels[0].split(" · ")[0] +
    "</span><span>" +
    labels.at(-1).split(" · ")[0] +
    "</span></div>"
  );
}
function title(s) {
  return "<h2>" + escape(s) + "</h2>";
}
function row(attr, name, sub, val) {
  return (
    '<button class="row" ' +
    attr +
    "><span>" +
    escape(name) +
    "<small>" +
    escape(sub) +
    "</small></span><b>" +
    val +
    "</b></button>"
  );
}
function activate(name) {
  tab = name;
  selection++;
  person = null;
  street = null;
  bus = null;
  message("");
  panel.scrollTop = 0;
  all("[data-tab]").forEach((b) => b.classList.toggle("active", b.dataset.tab === name));
  render();
}
function roads() {
  activate("roads");
  panel.innerHTML =
    title("Where queues grew") +
    '<p>Largest increase in average queue time on one approach, at its peak difference. Select a road to inspect both scenarios.</p><input id="search" aria-label="Find a street" placeholder="Find a street by name"><div id="results"></div>';
  const list = (items) => {
    $("#results").innerHTML =
      items
        .map(([id, name, town, v, i]) =>
          row('data-street="' + id + '" data-time="' + i + '"', name, town + " · " + stamp(i), "+" + delay(v)),
        )
        .join("") || "<p>No street found.</p>";
  };
  list(data.hot);
  let seq = 0;
  $("#search").oninput = async (e) => {
    const q = e.target.value.trim(),
      s = ++seq;
    try {
      const items = q ? await get("search", { q }) : data.hot;
      if (s === seq && $("#results")) list(items);
    } catch (e) {
      error(e);
    }
  };
}
async function selectStreet(id, focus, period = slot) {
  activate("roads");
  const key = selection;
  try {
    const result = await get("road", { id });
    if (key !== selection) return;
    street = result;
    streetId = id;
    if (focus) {
      [cx, cy] = street.ends;
      scale = Math.max(0.2, Math.min(0.6, width / (2.5 * street.length)));
    }
    setSlot(period);
  } catch (e) {
    error(e);
  }
}
function detail() {
  const s = street,
    d = s.test[slot] - s.base[slot],
    val = (d > 0 ? "+" : "") + delay(d);
  panel.innerHTML =
    '<div class="split"><button class="action" data-back="roads">← Street list</button>' +
    (s.reverse !== null
      ? '<button class="action" data-reverse="' + s.reverse + '">Reverse direction ↔</button>'
      : "") +
    "</div>" +
    title(s.name) +
    "<p>Near " +
    escape(s.town) +
    " · " +
    num(s.length) +
    " m · " +
    escape(s.kind.replaceAll("_", " ")) +
    "<br>Mint start → white exit</p>" +
    '<div class="split"><b>' +
    stamp(slot) +
    ' · Queue delay</b><span class="badge">' +
    val +
    "</span></div>" +
    pair("Background → extra cars", delay(s.base[slot]) + " → " + delay(s.test[slot])) +
    pair("Approach volume", num(s.old[slot]) + " → " + num(s.new[slot])) +
    "<h3>Queue time with extra cars</h3>" +
    chart(
      s.test,
      slot,
      s.test.map((v, i) => stamp(i) + " · " + delay(v)),
    ) +
    pair(
      "Directional lanes",
      s.lanes + (s.mapped ? " · mapped" : s.continued ? " · estimated from neighbor" : " · estimated"),
    ) +
    pair("Reserved for buses", s.reserved) +
    pair("Speed", s.speed + " km/h" + (s.limit ? " · mapped" : " · estimated")) +
    pair("Exit control", s.control) +
    pair("Model capacity", num(s.capacity) + " cars/h") +
    '<p><a target="_blank" rel="noopener" href="https://www.openstreetmap.org/way/' +
    s.way +
    '">OpenStreetMap way ' +
    s.way +
    " ↗</a></p>";
}
function buses() {
  activate("buses");
  panel.innerHTML =
    title("Bus reliability") +
    "<p>Trips at least a minute late at their last modeled stop. Select a line to trace its most delayed trip.</p>" +
    pair("Late bus trips", num(data.late_trips) + " / " + num(data.trips)) +
    pair("Riders missing a transfer", num(data.before.missed) + " → " + num(data.after.missed)) +
    '<p>All transit riders · background → extra cars. A transfer with no spare time can fail after a one-second delay.</p><input id="line" aria-label="Find a bus" placeholder="Find a bus line"><div id="routes"></div>';
  function list(q) {
    $("#routes").innerHTML =
      data.lines
        .map((r, i) => [r, i])
        .filter(([r]) => r.name.toLowerCase().includes(q))
        .slice(0, 60)
        .map(([r, i]) =>
          row(
            'data-bus="' + i + '"',
            "Bus " + r.name,
            delay(r.seconds) + " mean terminal delay",
            num(r.late) + " / " + num(r.trips),
          ),
        )
        .join("") || "<p>No matching bus.</p>";
  }
  list("");
  $("#line").oninput = (e) => list(e.target.value.toLowerCase().trim());
}
function frame(a) {
  if (a.length) {
    let left = Infinity,
      right = -Infinity,
      top = Infinity,
      bottom = -Infinity;
    for (let i = 0; i < a.length; i += 2) {
      left = Math.min(left, a[i]);
      right = Math.max(right, a[i]);
      top = Math.min(top, a[i + 1]);
      bottom = Math.max(bottom, a[i + 1]);
    }
    cx = (left + right) / 2;
    cy = (top + bottom) / 2;
    scale = Math.max(
      0.004,
      Math.min(0.6, (width * 0.76) / (right - left || 1), (height * 0.56) / (bottom - top || 1)),
    );
  }
}
async function traceBus(i) {
  const key = ++selection;
  const r = data.lines[i];
  message("Loading scheduled trip…");
  try {
    const result = await get("bus", { id: r.id });
    if (key !== selection) return;
    bus = result;
    const a = bus.stops.flatMap((s) => s[3]);
    frame(a);
    setSlot(Math.floor((bus.depart - data.start) / data.bin));
    panel.innerHTML =
      '<button class="action" data-back="buses">← All lines</button>' +
      title("Bus " + r.name) +
      "<p>" +
      time(bus.depart) +
      " · From " +
      escape(bus.origin) +
      "</p>" +
      pair("Mean terminal delay", delay(r.seconds)) +
      pair("At least 1 min late", num(r.late) + " of " + num(r.trips)) +
      "<h3>Most delayed trip</h3><p>Scheduled arrivals and simulated delay. Pink sections end at least one minute late. Gaps indicate unmatched streets.</p>" +
      bus.stops
        .map(([name, t, lag, path], j) =>
          row('data-stop="' + j + '"', name, time(t) + (path.length ? "" : " · Unmatched"), delay(lag)),
        )
        .join("");
    panel.scrollTop = 0;
  } catch (e) {
    error(e);
  }
}
function choices() {
  activate("choices");
  day = data.days.length - 1;
  if (day < 0) {
    panel.innerHTML = "<p>Run at least one follow-up day to compare choices.</p>";
    return;
  }
  showDay();
}
function showDay() {
  const days = data.days,
    r = days[day],
    a = r.control,
    b = r.feedback;
  const compare = (name, k) => pair(name, num(a[k]) + " → " + num(b[k]));
  panel.innerHTML =
    '<div class="split">' +
    title("How people adapted") +
    '<button class="badge" id="rider">One rider ↗</button></div>' +
    "<p>Two branches start after day " +
    data.day +
    ". In the control, new drivers experience background traffic but add no queues. In the other branch they consume road capacity.</p>" +
    '<div class="split"><b>Different travel modes</b><span class="badge">Day ' +
    b.day +
    "</span></div>" +
    chart(
      days.map((d) => d.modes),
      day,
      days.map((d) => "Day " + d.feedback.day + " · " + num(d.modes)),
    ) +
    pair("Different mode", num(r.modes)) +
    pair("Different departure", num(r.departures)) +
    pair("Driving only with feedback", num(r.to_car)) +
    pair("Driving only in control", num(r.from_car)) +
    "<h3>Control → with traffic</h3>" +
    compare("Added drivers", "added_car_trips") +
    compare("Missed a transfer", "missed") +
    compare("Stranded", "stranded") +
    compare("Late for work", "late") +
    "<h3>Mode totals</h3>" +
    Object.keys(a.modes)
      .filter((k) => a.modes[k] || b.modes[k])
      .map((k) => pair(escape(k.toUpperCase()), num(a.modes[k]) + " → " + num(b.modes[k])))
      .join("") +
    "<p>The street map stays on the fixed day " +
    data.day +
    " comparison. Select a bar to inspect another workday.</p>";
}
async function loadPerson(id) {
  const key = ++selection;
  message("Loading paired journeys…");
  try {
    const result = await get("person", id === undefined ? {} : { id });
    if (selection !== key) return;
    person = result;
    showPerson();
    panel.scrollTop = 0;
    message("");
  } catch (e) {
    error(e);
  }
}
function showPerson() {
  const p = person,
    ctrl = p.control[day],
    test = p.feedback[day];
  frame([...p.anchors.flat(), ...p.paths[ctrl.trace].flat(), ...p.paths[test.trace].flat()]);
  setSlot(Math.floor((test.depart - data.start) / data.bin));
  const arrival = (t) => (t >= 0 ? time(t) : t === -3 ? "Stranded" : "No route");
  const outcome = (v) => escape(v.path.join(" → ") || v.mode);
  const differences = p.feedback.map(
    (x, i) => +(x.choice !== p.control[i].choice || x.mode !== p.control[i].mode),
  );
  panel.innerHTML =
    '<button class="action" data-back="choices">← All commuters</button><form class="split" id="lookup"><label for="rid">Rider</label><input type="number" required min="0" id="rid" style="margin:0" value="' +
    p.id +
    '"><button class="badge">Find</button></form><h3>' +
    escape(p.home) +
    " → " +
    escape(p.work) +
    "</h3><p>Day " +
    data.day +
    " · Background → extra traffic</p>" +
    pair("Arrival", arrival(p.before) + " → " + arrival(p.after)) +
    pair("Missed transfers", p.missed_before + " → " + p.missed_after) +
    "<h3>Decisions that differ</h3>" +
    chart(
      differences,
      day,
      differences.map((d, i) => "Day " + p.feedback[i].day + " · " + (d ? "Different" : "Same")),
    ) +
    "<h3>Day " +
    test.day +
    " · Control → with traffic</h3>" +
    pair('<i style="background:#269aa8"></i> Control trip', outcome(ctrl)) +
    pair('<i style="background:#ce73e5"></i> With traffic', outcome(test)) +
    pair("Departure", time(ctrl.depart) + " → " + time(test.depart)) +
    pair("Arrival", arrival(ctrl.arrival) + " → " + arrival(test.arrival)) +
    pair("Platform wait", delay(ctrl.wait) + " → " + delay(test.wait)) +
    pair("Missed transfers", ctrl.missed + " → " + test.missed) +
    "<p>Bars mark different choices. White dots show synthetic endpoints. Lines show only planned car and bus paths over day " +
    data.day +
    " traffic.</p>";
  $("#lookup").onsubmit = (e) => {
    e.preventDefault();
    loadPerson($("#rid").value);
  };
}
const views = { roads, buses, choices };
all("[data-tab]").forEach(
  (b) =>
    (b.onclick = () => {
      if (data) views[b.dataset.tab]();
    }),
);
panel.onclick = (e) => {
  const b = e.target.closest("button");
  if (!b) return;
  const d = b.dataset;
  if (b.id === "rider") loadPerson();
  if (d.back) views[d.back]();
  if (d.street !== undefined) selectStreet(+d.street, true, +d.time);
  if (d.reverse !== undefined) selectStreet(+d.reverse, false);
  if (d.bar !== undefined) {
    if (street) setSlot(+d.bar);
    else {
      day = +d.bar;
      person ? showPerson() : showDay();
    }
  }
  if (d.bus !== undefined) traceBus(+d.bus);
  if (d.stop !== undefined) {
    const [, t, , shape] = bus.stops[d.stop];
    if (shape.length) {
      [cx, cy] = shape.slice(-2);
      scale = 0.35;
    }
    setSlot(Math.floor((t - data.start) / data.bin));
  }
};
$("#methods").onclick = () => $("dialog").showModal();
$("dialog button").onclick = () => $("dialog").close();
async function start() {
  data = await get("data");
  const d = data,
    n = d.network,
    f = d.paths;
  $("#stats").innerHTML =
    metric(
      "Extra cars",
      "+" + num(d.added_car_trips),
      "Day " + d.day + " · " + num(d.background) + " existing",
    ) +
    metric("Existing drivers", signed(d.seconds) + " s", "Mean added driving time") +
    metric("Bus trips ≥ 1 min late", num(d.late_trips), "Of " + num(d.trips) + " scheduled trips") +
    metric(
      "Riders missing transfers",
      signed(d.after.missed - d.before.missed),
      "Net change in riders affected",
    );
  $("#notes").innerHTML =
    "<p>Simulated weekday morning · " +
    escape(d.date) +
    " · Paris local time. The map compares the same travelers and services with and without new car demand. Each representative counts for " +
    f.weight +
    " people.</p>" +
    "<p>Background trips use INSEE 2022 home and work areas, sampled near stations. One motor commuter is treated as one car. Departure times, addresses and route choices are simulated. Freight, visitors and non-work traffic are excluded.</p>" +
    "<p>" +
    num(n.intersections) +
    " intersections and " +
    num(n.signals) +
    " signal nodes come from OpenStreetMap. " +
    Math.round((100 * n.lane_tags) / n.links) +
    "% of directed links have lane counts from tags. Estimates use adjoining lanes where the same carriageway continues or road class defaults. Lights use estimated " +
    d.cycle +
    " s cycles.</p>" +
    "<p>Queue time measures the mean extra wait to exit a road, beyond a normal red light. Queues do not spill upstream and cars stay on their assigned routes. Severe localized delays can be exaggerated. This map shows the original experiment. Open Calibration for the fitted comparison.</p>" +
    "<p>Street paths cover " +
    ((100 * f.matched) / f.bus_segments).toFixed(1) +
    "% of scheduled bus segments. Buses inherit changes in shared-lane queues, with some recovery. Mapped bus lanes bypass that delay. The map shows a subset of roads when zoomed out.</p>" +
    '<p><a href="https://www.insee.fr/fr/statistiques/8589904">INSEE</a> · <a href="https://transport.data.gouv.fr/resources/80921">Île-de-France Mobilités</a> · <a href="https://www.openstreetmap.org/copyright">OpenStreetMap (ODbL)</a></p>';
  slider.max = d.bins - 1;
  scale = Math.max(0.02, width / 19000);
  roads();
  setSlot(slot);
  const query=new URLSearchParams(location.search);
  if(query.has("edge")) await selectStreet(Number(query.get("edge")),true,Number(query.get("slot")||9));
}
new ResizeObserver(resize).observe(map);
resize();
start().catch(error);
