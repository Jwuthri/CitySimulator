"use strict";
const $ = (id) => document.getElementById(id);
const objectives = {
  commute: "Regional commute time",
  suburbs:
    "Suburban priority · double weight for suburban hours in the mean benefit",
  connections:
    "Connections · add 30 minutes per avoided missed transfer journey",
  access: "Access · add one hour per net newly served journey",
};
function objective() {
  const s = $("goal").value.trim().toLowerCase();
  const tags = [];
  if (/prioriti[sz]e.*suburb|suburban|banlieue|focus.*suburb/.test(s))
    tags.push("suburbs");
  if (/missed|connections|transfers|correspondances/.test(s))
    tags.push("connections");
  if (/unserved|access|stranded|coverage/.test(s)) tags.push("access");
  if (!tags.length && /commut|time|travel|journey|trajet|durée/.test(s))
    tags.push("commute");
  const goal = tags.length === 1 ? tags[0] : null;
  $("goalhint").textContent = goal
    ? "Matched objective · " + objectives[goal]
    : "Choose one objective from the suggestions.";
  $("goal").setCustomValidity(goal ? "" : "Choose a supported objective");
  return goal;
}
$("goal").oninput = objective;
objective();
const snapshot = JSON.parse($("snapshot")?.textContent || "null");
const esc = (s) =>
  String(s).replace(
    /[&<>"']/g,
    (c) =>
      ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[
        c
      ],
  );
const num = (x) => Math.round(x).toLocaleString("en-US"),
  signed = (x) => (x > 0 ? "+" : "") + num(x),
  eur = (x) => "€" + num(x) + "M",
  tone = (x) => (x < 0 ? "neg" : "pos"),
  val = (x) => '<span class="' + tone(x) + '">' + signed(x) + "</span>";
const colors = {
  station: "#9d5694",
  frequency: "#3976b6",
  capacity: "#0b947e",
  priority: "#dc8e35",
};
const kinds = {
  capacity: "Capacity",
  frequency: "Frequency",
  priority: "Bus priority",
  station: "New station",
};
const agents = ["Interchange", "Capacity", "Frequency", "Explorer"];
const agentColor = [
  colors.station,
  colors.capacity,
  colors.frequency,
  colors.priority,
];
const regions = {
  75: "Paris",
  77: "Seine-et-Marne",
  78: "Yvelines",
  91: "Essonne",
  92: "Hauts-de-Seine",
  93: "Seine-Saint-Denis",
  94: "Val-de-Marne",
  95: "Val-d’Oise",
};
const dot = (c) => '<i class="dot" style="--color:' + c + '"></i>';
const pair = (x, y) =>
  '<div class="row"><span class="grow">' + x + "</span><b>" + y + "</b></div>";
const cell = (v, t = "td") => "<" + t + ">" + v + "</" + t + ">";
const table = (cols, rows) =>
  '<div class="scroll"><table><thead><tr>' +
  cols.map((x) => cell(x, "th")).join("") +
  "</tr></thead><tbody>" +
  rows.join("") +
  "</tbody></table></div>";
const tr = (a, attrs = "") =>
  "<tr " + attrs + ">" + a.map((x) => cell(x)).join("") + "</tr>";
const opt = (id, label) =>
  '<option value="' + esc(id) + '">' + esc(label) + "</option>";
const elapsed = (s) =>
  Math.floor(s / 60) + "m " + String(Math.floor(s % 60)).padStart(2, "0") + "s";
const readable = (id) =>
  id.slice(6, 8) +
  "/" +
  id.slice(4, 6) +
  " · " +
  id.slice(9, 11) +
  ":" +
  id.slice(11, 13) +
  ":" +
  id.slice(13, 15) +
  " UTC";
let raw,
  state,
  data,
  geo,
  lookup,
  chosen = null,
  sc = "base",
  activeItem = null,
  manual = false,
  playing = null,
  frame = 0,
  archive = "",
  since = "",
  queued = false,
  refreshing = false,
  who = "gain",
  personKey = "",
  priorID = "";
let center = [48.864, 2.346],
  span = 55000,
  heat = false,
  paths = [],
  areas = [],
  drag = null;
const canvas = $("canvas"),
  ctx = canvas.getContext("2d");
function put(id, s) {
  if ($(id).innerHTML !== s) $(id).innerHTML = s;
}
function options(id, items, value) {
  const el = $(id);
  if (el.dataset.values !== items) {
    el.innerHTML = items;
    el.dataset.values = items;
  }
  el.value = value;
}
function warn(s = "") {
  $("error").hidden = !s;
  $("error").textContent = s;
}
async function request(url, body) {
  const r = await fetch(
    url,
    body
      ? {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(body),
        }
      : {},
  );
  const json = await r.json();
  if (!r.ok || json.error)
    throw Error(json.error || "Local simulator unavailable");
  return json;
}
function current() {
  return state?.trials.find((x) => x.id === chosen);
}
function items() {
  return (current()?.ids || []).map((x) => lookup[x]);
}
function metrics() {
  return current()?.results[sc];
}
function fit(points) {
  const lat = points.map((p) => p[0]),
    lon = points.map((p) => p[1]),
    bounds = (a) => [Math.min(...a), Math.max(...a)],
    [a, b] = bounds(lat),
    [c, d] = bounds(lon);
  center = [(a + b) / 2, (c + d) / 2];
  span = Math.max(
    7500,
    (b - a) * 111320 * 1.22,
    (((d - c) * 73250 * canvas.clientHeight) / canvas.clientWidth) * 1.22,
  );
  draw();
}
function reset() {
  activeItem = null;
  center = [48.864, 2.346];
  span = 55000;
  const points = items().flatMap((x) => x.points);
  if (heat) {
    center = [48.68, 2.5];
    span = Math.max(
      146000,
      (205000 * canvas.clientHeight) / canvas.clientWidth,
    );
  } else if (points.length && canvas.clientWidth)
    fit([...points, [48.705, 2.17], [49.005, 2.532]]);
  draw();
}
function draw() {
  if (!geo || !state || !canvas.clientWidth) return;
  const w = canvas.clientWidth,
    h = canvas.clientHeight,
    dpr = Math.min(2, window.devicePixelRatio || 1),
    z = h / span;
  canvas.width = w * dpr;
  canvas.height = h * dpr;
  ctx.scale(dpr, dpr);
  const xy = (p) => [
    w / 2 + (p[1] - center[1]) * 73250 * z,
    h / 2 + (center[0] - p[0]) * 111320 * z,
  ];
  function line(pts, color, width, fill) {
    const path = new Path2D();
    pts.forEach((p, i) => {
      const [x, y] = xy(p);
      if (i) path.lineTo(x, y);
      else path.moveTo(x, y);
    });
    if (fill) {
      ctx.fillStyle = fill;
      ctx.fill(path);
    }
    ctx.strokeStyle = color;
    ctx.lineWidth = width;
    ctx.lineJoin = "round";
    ctx.lineCap = "round";
    ctx.stroke(path);
    return path;
  }
  function circ(x, y, r, c, b = 1.4) {
    ctx.beginPath();
    ctx.arc(x, y, r, 0, Math.PI * 2);
    ctx.fillStyle = c;
    ctx.fill();
    if (b) {
      ctx.strokeStyle = "white";
      ctx.lineWidth = b;
      ctx.stroke();
    }
  }
  function label(t, x, y, c, size = 11) {
    ctx.font = "600 " + size + "px -apple-system, sans-serif";
    ctx.textAlign = "center";
    ctx.lineWidth = 3.5;
    ctx.strokeStyle = "#ffffffec";
    ctx.strokeText(t, x, y);
    ctx.fillStyle = c;
    ctx.fillText(t, x, y);
  }
  areas = [];
  paths = [];
  const home = metrics()?.byhome || {},
    max = Math.max(1, ...Object.values(home).map((v) => Math.abs(v[0])));
  for (const [id, polys] of Object.entries(geo.zones)) {
    const val = home[id]?.[0] || 0;
    const f =
      heat && val
        ? (val > 0 ? "rgba(11,151,124," : "rgba(218,103,61,") +
          (0.09 + 0.65 * Math.sqrt(Math.abs(val) / max)) +
          ")"
        : "#fcfdfd";
    for (const poly of polys) areas.push([line(poly, "#c6d5d8", 1, f), id]);
  }
  for (const p of geo.rivers)
    line(p, "#aed9ee", Math.max(1, Math.min(5, 85 * z)));
  for (const [id, a, b] of [
    [75, 48.858, 2.344],
    [77, 48.698, 2.98],
    [78, 48.814, 1.9],
    [91, 48.514, 2.24],
    [92, 48.825, 2.205],
    [93, 48.95, 2.54],
    [94, 48.764, 2.509],
    [95, 49.075, 2.21],
  ]) {
    const [x, y] = xy([a, b]);
    if (!heat && id !== 75) continue;
    if (heat && w < 460 && [75, 92, 93, 94].includes(id)) continue;
    label(
      id === 75 ? "PARIS" : regions[id],
      x,
      y,
      "#506b7b",
      id === 75 ? 12 : 11,
    );
    if (heat && home[id])
      label(signed(home[id][0]) + " h", x, y + 14, "#1c5049");
  }
  if (!heat && span < 105000)
    for (const [place, a, b] of [
      ["Saint-Denis", 48.937, 2.357],
      ["Versailles", 48.804, 2.127],
      ["Créteil", 48.79, 2.455],
      ["Nanterre", 48.891, 2.204],
      ["Massy", 48.73, 2.272],
      ["Meaux", 48.961, 2.879],
      ["Melun", 48.54, 2.655],
      ["Cergy", 49.037, 2.075],
      ["Montreuil", 48.862, 2.45],
      ["Argenteuil", 48.947, 2.247],
      ["Évry", 48.625, 2.439],
      ["Roissy", 49.004, 2.516],
    ]) {
      const [x, y] = xy([a, b]);
      if (
        x > 30 &&
        x < w - 30 &&
        y > 15 &&
        y < h - 8 &&
        (span < 94000 ||
          ["Versailles", "Meaux", "Melun", "Évry", "Cergy"].includes(place))
      )
        label(place, x, y, "#718692");
    }
  for (const item of items().sort(
    (a, b) => Number(a.id === activeItem) - Number(b.id === activeItem),
  )) {
    const points = item.points,
      color = colors[item.kind];
    ctx.globalAlpha =
      activeItem && activeItem !== item.id ? 0.25 : heat ? 0.37 : 1;
    if (points.length > 1) {
      const thick = item.id === activeItem ? 5 : 3;
      line(points, "#ffffffed", thick + 2.5);
      const path = line(points, color, thick);
      paths.push([path, item]);
      for (const p of [points[0], points.at(-1)]) circ(...xy(p), 3.8, color);
    } else {
      const [x, y] = xy(points[0]);
      circ(x, y, 9, color, 2);
      circ(x, y, 3, "white", 0);
      label(item.name, x, y - 15, color, 12);
      const path = new Path2D();
      path.arc(x, y, 8, 0, Math.PI * 2);
      paths.push([path, item]);
    }
    ctx.globalAlpha = 1;
  }
  const step = span < 18000 ? 1 : span < 100000 ? 5 : 20;
  const px = step * 1000 * z;
  ctx.fillStyle = "#48606e";
  ctx.fillRect(12, h - 12, px, 2);
  label(step + " km", 12 + px / 2, h - 18, "#48606e", 10);
  put(
    "legend",
    heat
      ? "<span>" +
          dot("#149779") +
          "Hours saved</span><span>" +
          dot("#da673d") +
          "Hours lost</span>By home department"
      : Object.keys(colors)
          .filter((k) => items().some((p) => p.kind === k))
          .map((k) => "<span>" + dot(colors[k]) + kinds[k] + "</span>")
          .join("") + "<span>Drag to pan</span>",
  );
}
function hit(e) {
  const r = canvas.getBoundingClientRect(),
    x = e.clientX - r.left,
    y = e.clientY - r.top;
  ctx.save();
  ctx.resetTransform();
  ctx.lineWidth = 14;
  const item = [...paths]
    .reverse()
    .find(([p]) => ctx.isPointInStroke(p, x, y))?.[1];
  const dep = areas.find(([p]) => ctx.isPointInPath(p, x, y))?.[1];
  ctx.restore();
  return { item, dep, x, y };
}
canvas.onpointerdown = (e) => {
  drag = { x: e.clientX, y: e.clientY, center };
  canvas.setPointerCapture(e.pointerId);
};
canvas.onpointermove = (e) => {
  const tip = $("tip");
  if (drag) {
    tip.hidden = true;
    const m = span / canvas.clientHeight;
    center = [
      drag.center[0] + ((e.clientY - drag.y) * m) / 111320,
      drag.center[1] - ((e.clientX - drag.x) * m) / 73250,
    ];
    draw();
    return;
  }
  const { item, dep, x, y } = hit(e);
  const d = metrics()?.byhome[dep];
  tip.hidden = !item && !dep;
  tip.textContent = item
    ? item.line + " · " + item.detail + " · " + eur(item.cost)
    : regions[dep] + (d ? " · " + signed(d[0]) + " h" : "");
  tip.style.left =
    Math.max(2, Math.min(x + 10, canvas.clientWidth - 230)) + "px";
  tip.style.top = Math.max(2, y - 52) + "px";
};
canvas.onpointerup = (e) => {
  if (drag && Math.hypot(e.clientX - drag.x, e.clientY - drag.y) < 4) {
    const x = hit(e).item;
    if (x) focus(x.id);
  }
  drag = null;
};
canvas.onpointercancel = () => (drag = null);
canvas.onpointerleave = () => ($("tip").hidden = true);
function focus(id) {
  if (activeItem === id) reset();
  else {
    activeItem = id;
    fit(lookup[id].points);
  }
  mix(current());
}
$("plus").onclick = () => {
  span = Math.max(3500, span / 1.45);
  draw();
};
$("minus").onclick = () => {
  span = Math.min(360000, span * 1.45);
  draw();
};
$("reset").onclick = () => {
  reset();
  mix(current());
};
for (const id of ["network", "impact"])
  $(id).onclick = () => {
    heat = id === "impact";
    $("impact").classList.toggle("on", heat);
    $("network").classList.toggle("on", !heat);
    reset();
    mix(current());
  };
new ResizeObserver(draw).observe(canvas);
function mix(p) {
  if (!p) return;
  const progress = state.options.budget,
    list = items(),
    total = (k) =>
      list.filter((x) => x.kind === k).reduce((s, x) => s + x.cost, 0);
  put("count", list.length + " projects");
  put(
    "budget",
    pair(
      "<b>" + eur(p.cost) + "</b> / " + eur(progress),
      eur(progress - p.cost) + " left",
    ) +
      '<div class="track">' +
      Object.keys(colors)
        .filter((k) => total(k))
        .map(
          (k) =>
            '<span style="background:' +
            colors[k] +
            ";width:" +
            (total(k) * 100) / progress +
            '%"></span>',
        )
        .join("") +
      "</div>",
  );
  const context = state.cases.find((x) => x.id === sc);
  const service = state.cases.find(
    (x) => x.date === context?.date && x.rain === context?.rain && x.services,
  )?.services;
  put(
    "items",
    list
      .sort((a, b) =>
        p.marginals
          ? (p.marginals[b.id] || 0) - (p.marginals[a.id] || 0)
          : b.cost - a.cost,
      )
      .map((x) => {
        const amount = p.marginals?.[x.id];
        const zoom = x.id === activeItem;
        const more = zoom
          ? '<span class="muted">' +
            esc(x.ends.join(" ↔ ")) +
            "<br>" +
            esc(x.why) +
            (service && x.kind !== "capacity"
              ? "<br>Runs changed in AM / return scans · " +
                service.map((t) => t[x.id] || 0).join(" / ")
              : "") +
            "</span>"
          : "";
        return (
          '<button data-project="' +
          esc(x.id) +
          '" class="item ' +
          (zoom ? "selected" : "") +
          '">' +
          dot(colors[x.kind]) +
          '<span class="grow"><strong>' +
          esc(x.line + (x.kind === "station" ? " · " + x.name : "")) +
          '</strong><span class="muted">' +
          esc(x.detail) +
          "</span>" +
          more +
          '</span><span style="text-align:right">' +
          eur(x.cost) +
          (amount !== undefined
            ? '<span class="muted">' + val(amount) + " h</span>"
            : "") +
          "</span></button>"
        );
      })
      .join(""),
  );
  const why = p.marginals
    ? "Each project’s hours show the weekday benefit lost when it is removed. Effects interact and cannot be added."
    : "Select a project to locate its service and inspect the route. Prices are five-year assumptions.";
  put("why", why);
}
function leader() {
  const scored = state.trials
    .filter((t) => t.score !== undefined)
    .sort((a, b) => b.score - a.score || a.cost - b.cost || a.id - b.id);
  return (
    state.chosen ||
    scored[0]?.id ||
    state.trials.find((x) => x.results.base)?.id ||
    state.trials[0]?.id
  );
}
function pick(id, keep = false) {
  if (!state?.trials.some((p) => p.id === id)) return;
  chosen = id;
  manual = true;
  if (!keep && !current().results[sc]) sc = "base";
  reset();
  render();
}
function historyLog() {
  put(
    "history",
    state.events
      .slice()
      .reverse()
      .map(
        ([s, msg]) =>
          "<div><span>" + elapsed(s) + "</span>" + esc(msg) + "</div>",
      )
      .join(""),
  );
}
function live() {
  const busy =
      data.busy &&
      ["running", "paused"].includes(state.status) &&
      state.id === data.latest &&
      !playing,
    live = playing ? "replay" : state.status;
  $("live").className = live;
  $("live").textContent = {
    complete: "Complete",
    running: "Live",
    stopped: "Stopped",
    failed: "Failed",
    paused: "Paused",
    interrupted: "Interrupted",
    replay: "Replay",
  }[live];
  put(
    "phase",
    {
      setup: "Preparing network",
      search: "Search · Round " + state.round + " of " + state.options.rounds,
      validation: "Testing finalists on unseen scenarios",
      audit: "Checking individual contributions",
      value: "Testing lower-cost alternative",
      complete:
        state.trials.length +
        " packages · " +
        state.cases.length +
        " scenarios",
    }[state.phase],
  );
  put(
    "progress",
    state.completed +
      " / " +
      state.expected +
      " comparisons &nbsp; · &nbsp; " +
      elapsed(state.updated - state.start),
  );
  $("fill").style.width =
    Math.min(100, (100 * state.completed) / state.expected) + "%";
  $("pause").hidden = $("stop").hidden = !busy;
  $("pause").textContent = live === "paused" ? "Resume" : "Pause";
  put("message", esc(state.events.at(-1)?.[1] || ""));
  if ($("events").open) historyLog();
  const batch = state.trials.filter((p) => p.round === state.round);
  put(
    "agents",
    batch
      .map((p) => {
        const hot = state.active.includes(p.id),
          result = p.results[state.case] || p.results.base;
        const status = hot
          ? "Testing " +
            (state.cases.find((x) => x.id === state.case)?.label || "")
          : p.score != null
            ? "Score " + signed(p.score)
            : result
              ? signed(result.hours) + " h"
              : "Ready";
        return (
          '<button class="' +
          (hot ? "hot" : "") +
          '" data-id="' +
          p.id +
          '">' +
          dot(agentColor[agents.indexOf(p.agent)]) +
          esc(p.agent) +
          " · #" +
          p.id +
          '<span class="muted">' +
          eur(p.cost) +
          " · " +
          esc(status) +
          "</span></button>"
        );
      })
      .join(""),
  );
}
function chart(p) {
  const done = state.trials.filter((x) => x.score !== undefined);
  if (!done.length) {
    put("chart", "Waiting for the first completed round.");
    put(
      "learning",
      "Each policy proposes an affordable package before sharing its results.",
    );
    return;
  }
  const min = Math.min(0, ...done.map((x) => x.score)),
    max = Math.max(1, ...done.map((x) => x.score)),
    n = Math.max(...done.map((x) => x.round)),
    X = (r) => (n === 1 ? 211 : 65 + (302 * (r - 1)) / (n - 1)),
    Y = (v) => 145 - (126 * (v - min)) / (max - min);
  let svg = "",
    best = -Infinity,
    pts = [];
  for (const v of [max, (max + min) / 2, min])
    svg +=
      '<path d="M47 ' +
      Y(v) +
      'H387" stroke="#e5edef"/><text x="1" y="' +
      (Y(v) + 4) +
      '">' +
      num(v) +
      "</text>";
  for (let i = 1; i <= n; i++) {
    const group = done.filter((t) => t.round === i);
    best = Math.max(best, ...group.map((t) => t.score));
    pts.push([X(i), Y(best)]);
    if (n <= 8 || i % 3 === 1)
      svg +=
        '<text x="' + X(i) + '" y="164" text-anchor="middle">R' + i + "</text>";
  }
  svg +=
    '<polyline fill="none" stroke-width="2" stroke="#6ebdaa" points="' +
    pts.map((x) => x.join(",")).join(" ") +
    '"/>';
  for (const t of done)
    svg +=
      '<circle data-id="' +
      t.id +
      '" style="cursor:pointer" cx="' +
      (X(t.round) + (agents.indexOf(t.agent) - 1.5) * 3) +
      '" cy="' +
      Y(t.score) +
      '" r="' +
      (p.id === t.id ? 6 : 4.5) +
      '" stroke="' +
      (p.id === t.id ? "#172e3d" : "#fff") +
      '" fill="' +
      agentColor[agents.indexOf(t.agent)] +
      '"><title>#' +
      t.id +
      " · " +
      signed(t.score) +
      "</title></circle>";
  put(
    "chart",
    '<svg viewBox="0 0 390 175" font-size="10" fill="#637987" aria-label="Best scores by round">' +
      svg +
      "</svg>",
  );
  const parent = state.trials.find((t) => t.id === p.parent);
  const label = (ids) =>
    ids
      .map((x) =>
        esc(lookup[x].line + " " + kinds[lookup[x].kind].toLowerCase()),
      )
      .join(", ") || "none";
  put(
    "learning",
    "<strong>" +
      esc(p.agent) +
      " · Round " +
      p.round +
      "</strong><br>" +
      (parent
        ? 'Adapted <button class="link" data-id="' +
          parent.id +
          '">#' +
          parent.id +
          "</button>. Added " +
          label(p.added) +
          ". Removed " +
          label(p.removed) +
          ". "
        : "Started from a fresh combination. ") +
      (p.prediction === null
        ? "Initial round without forecasts."
        : "Predicted score " + signed(p.prediction) + ". ") +
      (p.score !== undefined
        ? " Measured score " + signed(p.score) + "."
        : " Evaluation in progress."),
  );
}
function comparisons(p, m) {
  const rivals = state.trials.filter((x) => x.uncertainty && x.id !== p.id);
  const draws = Object.keys(p.results).filter((k) => k.startsWith("draw"));
  put(
    "headtohead",
    !p.uncertainty || !rivals.length
      ? ""
      : "<h3>How often does #" +
          p.id +
          " beat the other finalists?</h3><p>Differences use identical commuter samples and disruptions. A positive difference favors the selected package.</p>" +
          table(
            [
              "Other finalist",
              "Wins / draws",
              "Mean difference · h",
              "Worst difference · h",
            ],
            rivals.map((t) => {
              const diff = draws.map(
                (k) => p.results[k].hours - t.results[k].hours,
              );
              return tr([
                '<button class="link" data-id="' +
                  t.id +
                  '">#' +
                  t.id +
                  " " +
                  esc(t.agent) +
                  "</button>",
                diff.filter((x) => x > 0).length + " / " + diff.length,
                val(diff.reduce((a, b) => a + b, 0) / diff.length),
                val(Math.min(...diff)),
              ]);
            }),
          ),
  );

  const a = p.uncertainty;
  put(
    "confidence",
    "<h3>Reliability · #" +
      p.id +
      "</h3>" +
      (a
        ? '<div class="notice"><b>' +
          a.wins +
          " / " +
          a.n +
          " stress draws saved time</b> · Mean " +
          signed(a.mean) +
          " h · 95% interval for the mean " +
          signed(a.low) +
          " to " +
          signed(a.high) +
          " h. " +
          (a.passes ? "Meets" : "Does not meet") +
          " the regional safeguards. This reflects variation inside the model only.</div>"
        : "<p>" +
          (state.shortlist.includes(p.id)
            ? "Validation is underway."
            : "Unseen tests are reserved for the three highest scores.") +
          "</p>"),
  );
  const rows = state.cases
    .filter((c) => p.results[c.id])
    .map((c) => {
      const r = p.results[c.id],
        details = [
          c.date,
          c.rain ? "Bus +" + c.rain + "%, transfer +" + c.buffer + "s" : "",
          c.growth ? "Suburbs +" + c.growth + "%" : "",
          c.loss ? "Rail capacity −" + c.loss + "%" : "",
          c.share < 1 ? "45% sample" : "",
        ].filter(Boolean);
      return tr(
        [
          '<button class="link" data-case="' +
            c.id +
            '">' +
            esc(c.label) +
            "</button>",
          details.join(" · "),
          num(r.requests),
          val(r.paris),
          val(r.suburbs),
          val(r.hours),
        ],
        'data-case="' + c.id + '" class="' + (sc === c.id ? "sel" : "") + '"',
      );
    });
  put(
    "stress",
    table(
      ["Scenario", "Conditions", "Journeys", "Paris h", "Suburbs h", "Total h"],
      rows,
    ) +
      "<p>Values compare each package with the unchanged network under identical conditions. Select a row to explore that scenario.</p>",
  );
  if (!m) {
    put("quality", "Pending");
    put("areas", "Pending");
    return;
  }
  const row = (k, label) =>
    tr([label, num(m[k][0]), num(m[k][1]), signed(m[k][1] - m[k][0])]);
  put(
    "quality",
    table(
      ["Journeys", "Current", "Package", "Change"],
      [
        row("unserved", "Unserved"),
        row("denied", "Refused boarding"),
        row("missed", "Missed transfer"),
        row("crowded", "Board at ≥90% load"),
        row("trip_hours", "Total hours¹"),
      ],
    ) +
      "<p>¹ Each unserved request costs four hours. Using three, four or five hours gives " +
      m.penalties.map((x) => val(x)).join(" / ") +
      " net hours saved.</p><p>Morning " +
      val(m.peaks[0].hours) +
      " h · Return " +
      val(m.peaks[1].hours) +
      " h · Waiting time saved " +
      val(m.waiting) +
      " h.</p>",
  );
  put(
    "areas",
    table(
      ["Department", "Faster", "Slower", "Net h"],
      Object.entries(m.byhome).map(([id, x]) =>
        tr([esc(regions[id] || id), num(x[2]), num(x[3]), val(x[0])]),
      ),
    ),
  );
}
function economy(p) {
  const alt = state.alternative;
  const panel = $("economy");
  panel.hidden = !(alt && state.chosen === p.id && !playing);
  if (panel.hidden) return;
  const m = alt.results.base;
  const rows = state.cases
    .filter((c) => c.id in alt.results)
    .map((c) => {
      const a = p.results[c.id],
        b = alt.results[c.id];
      return tr([
        esc(c.label),
        signed(a.hours),
        signed(b.hours),
        val(b.hours - a.hours),
        signed(b.unserved[1] - a.unserved[1]),
      ]);
    });
  const lines = alt.removed.map((k) => esc(lookup[k].line)).join(", ");
  const ratio =
    m && p.results.base.hours > 0
      ? ((m.hours / p.results.base.hours) * 100).toFixed(2)
      : null;
  const opened = panel.querySelector("details")?.open;
  put(
    "economy",
    "<details " +
      (opened ? "open" : "") +
      "><summary>Lower-cost test · " +
      eur(alt.cost) +
      " instead of " +
      eur(p.cost) +
      (ratio ? " · " + ratio + "% of weekday savings" : "") +
      "</summary>" +
      "<p>Removing " +
      lines +
      " together frees " +
      eur(p.cost - alt.cost) +
      ". The agents tested this after selection because each project individually contributed less than 0.1% of weekday savings. The comparison reuses the same scenarios. It is exploratory.</p>" +
      (state.id === "20261227-223336-e41d47" && !snapshot
        ? '<p><a href="/investment">Review real costs and new tests of this plan →</a></p>'
        : "") +
      (alt.uncertainty
        ? "<p>Stress mean " +
          signed(alt.uncertainty.mean) +
          " h · " +
          alt.uncertainty.wins +
          " of " +
          alt.uncertainty.n +
          " draws improve on current service.</p>"
        : "") +
      table(
        [
          "Scenario",
          eur(p.cost) + " · h",
          eur(alt.cost) + " · h",
          "Difference · h",
          "Change in unserved trips",
        ],
        rows,
      ) +
      "</details>",
  );
}
function render() {
  if (!state) return;
  live();
  const p = current();
  $("study").hidden = !p;
  if (!p) return;
  economy(p);
  const recommended = state.chosen === p.id,
    top = leader() === p.id;
  put(
    "selection",
    state.chosen === 0
      ? "KEEP CURRENT SERVICE · INSPECTING ALTERNATIVE"
      : recommended
        ? "RECOMMENDED PORTFOLIO"
        : top
          ? "PROVISIONAL LEADER"
          : "INSPECTING PORTFOLIO",
  );
  put("plan", "Package #" + p.id + " · " + esc(p.agent));
  options(
    "package",
    state.trials
      .map((x) => opt(x.id, "#" + x.id + " · " + x.agent + " · " + eur(x.cost)))
      .join(""),
    p.id,
  );
  const choices = state.cases.filter((c) => p.results[c.id] || c.id === "base");
  if (!choices.some((c) => c.id === sc)) sc = "base";
  options("scenario", choices.map((c) => opt(c.id, c.label)).join(""), sc);
  const m = metrics(),
    a = (label, main, hint) =>
      '<div class="tile"><small>' +
      label +
      "</small><b>" +
      main +
      "</b><span>" +
      hint +
      "</span></div>";
  put(
    "kpis",
    m
      ? a(
          "Net hours saved",
          signed(m.hours),
          num(m.requests) + " journeys · both peaks",
        ) +
          a(
            "Faster journeys",
            num(m.faster),
            num(m.slower) + " slower journeys",
          ) +
          a("Newly served", num(m.gained), num(m.lost) + " newly unserved") +
          a(
            "Suburban gain",
            signed(m.suburbs) + " h",
            "Paris " + signed(m.paris) + " h",
          )
      : a("Net hours saved", "Pending", "Waiting for the matched replay"),
  );
  mix(p);
  draw();
  const ranked = [...state.trials].sort(
    (a, b) =>
      (b.score ?? -Infinity) - (a.score ?? -Infinity) ||
      a.cost - b.cost ||
      a.id - b.id,
  );
  put(
    "ranking",
    table(
      ["Package", "Projects", "Cost", "Weekday h", "Score"],
      ranked.map((t) =>
        tr(
          [
            '<button data-id="' +
              t.id +
              '" class="link">' +
              (state.chosen === t.id ? "★ " : "") +
              "#" +
              t.id +
              " " +
              esc(t.agent) +
              "</button>",
            t.ids.length,
            eur(t.cost),
            t.results.base ? val(t.results.base.hours) : "—",
            t.score != null ? val(t.score) : "—",
          ],
          'class="' + (p.id === t.id ? "sel" : "") + '" data-id="' + t.id + '"',
        ),
      ),
    ) +
      "<p>The score rewards time saved across three scenarios and penalizes regional losses. Only finalists face unseen tests.</p>",
  );
  chart(p);
  comparisons(p, m);
  put(
    "sources",
    "The " +
      (state.identity?.day || "") +
      " synthetic transit sample is built from INSEE commute flows and Île-de-France Mobilités timetables. The two daily windows count requests separately. The same commuter is resampled together for both directions when a return is available.",
  );
  put(
    "costs",
    table(
      ["Investment", "Bus", "Tram", "Metro", "Rail"],
      [
        tr(["Vehicle capacity", "24", "68", "140", "150–180"]),
        tr(["Extra departures", "30", "80", "165", "—"]),
        tr(["Bus priority", "36", "—", "—", "—"]),
        tr(["Station", "—", "—", "—", "265"]),
      ],
    ),
  );
  if (!$("riders").hidden) inspect(who);
}
function show() {
  const before = chosen;
  if (!manual || !current()) chosen = leader();
  lookup = Object.fromEntries(state.projects.map((p) => [p.id, p]));
  if (chosen != null) $("study").hidden = false;
  if (before !== chosen) reset();
  render();
}
async function poll() {
  if (refreshing || playing) return;
  refreshing = true;
  const id = archive;
  try {
    const packet =
      snapshot ||
      (await request("/control-data?" + new URLSearchParams({ id, since })));
    if (playing || id !== archive) return;
    const pending = queued && packet.latest === priorID;
    if (!pending) queued = false;
    data = packet;
    $("start").disabled = data.busy || queued;
    $("archive").hidden = data.runs.length < 2;
    options(
      "archive",
      opt("", "Latest search") +
        data.runs.map((id) => opt(id, readable(id))).join(""),
      archive,
    );
    if (packet.unchanged || pending) return;
    raw = packet.run;
    if (!raw) {
      put("intro", "Start a regional search to compare investment packages.");
      return;
    }
    if (raw.id !== state?.id) {
      chosen = null;
      manual = false;
      sc = "base";
      personKey = "";
    }
    state = raw;
    since = [raw.id, raw.revision, raw.status].join("/");
    put(
      "intro",
      esc(objectives[raw.options.goal || "commute"]) +
        " · " +
        eur(raw.options.budget) +
        " budget · " +
        raw.options.workers +
        " parallel workers · " +
        raw.options.repeats +
        " stress draws · Seed " +
        raw.options.seed,
    );
    $("replay").hidden = raw.status !== "complete";
    $("run").hidden = false;
    show();
  } catch (e) {
    warn(e.message);
  } finally {
    refreshing = false;
  }
}
function stopReplay() {
  clearInterval(playing);
  playing = null;
  state = raw;
  manual = false;
  chosen = null;
  $("replay").textContent = "▷ Replay";
  $("archive").disabled = false;
  $("start").disabled = data.busy;
  show();
}
function replay() {
  if (playing) {
    stopReplay();
    return;
  }
  const entries = raw.events
    .map((e, i) => [i, e[1].match(/ · #(\d+) · ([^·]+) · /)])
    .filter((x) => x[1]);
  if (!entries.length) return;
  $("replay").textContent = "End replay";
  $("start").disabled = true;
  $("archive").disabled = true;
  manual = false;
  frame = 0;
  playing = setInterval(() => {
    if (frame >= entries.length) {
      stopReplay();
      return;
    }
    const [index, match] = entries[frame++],
      id = Number(match[1]),
      cs = raw.cases.find((c) => c.label === match[2]),
      round = cs.hold ? raw.round : raw.trials.find((p) => p.id === id).round;
    const trials = raw.trials
      .filter((x) => x.round <= round)
      .map((x) => {
        const results = {};
        for (const [, r] of entries.slice(0, frame))
          if (Number(r[1]) === x.id) {
            const key = raw.cases.find((c) => c.label === r[2]).id;
            results[key] = x.results[key];
          }
        return {
          ...x,
          results,
          score: results.rain ? x.score : undefined,
          uncertainty: null,
          marginals: null,
        };
      });
    state = {
      ...raw,
      round,
      phase: cs.hold ? "validation" : "search",
      events: raw.events.slice(0, index + 1),
      active: [id],
      case: cs.id,
      completed: frame,
      expected: entries.length,
      updated: raw.start + raw.events[index][0],
      trials,
      shortlist: cs.hold ? raw.shortlist : [],
      chosen: null,
    };
    show();
  }, 650);
}
async function command(action, opts = {}) {
  warn();
  try {
    if (action === "start") {
      priorID = data.latest;
      queued = true;
      $("start").disabled = true;
    }
    await request("/control-action", { action, ...opts });
    if (action === "start") {
      archive = "";
      since = "";
      put("intro", "Starting a new search…");
      $("settings").close();
    } else put("message", "Command received · applies at the next checkpoint");
  } catch (e) {
    queued = false;
    $("start").disabled = data.busy;
    warn(e.message);
    $("settings").close();
  }
}
async function inspect(input) {
  if (snapshot) {
    put(
      "persondata",
      '<p><a href="http://127.0.0.1:8765/control">Use the local control center for individual journey records ↗</a></p>',
    );
    return;
  }
  who = input;
  const p = current();
  if (!p?.results.base || playing) {
    put("persondata", "Available after weekday replay.");
    return;
  }
  const args = new URLSearchParams({
    id: state.id,
    trial: p.id,
    window: $("window").value,
    who: input,
  }).toString();
  if (args === personKey) return;
  personKey = args;
  try {
    const x = await request("/control-person?" + args);
    if (args !== personKey) return;
    $("person").value = x.id;
    $("person").max = x.count - 1;
    const time = (v) => (v < 0 ? "Unserved" : Math.round(v / 60) + " min");
    const values = (k, f = (a) => num(a)) => [f(x.before[k]), f(x.after[k])];
    const t = Math.floor(x.depart / 60);
    put(
      "persondata",
      "<h3>" +
        esc(x.origin) +
        " → " +
        esc(x.destination) +
        "</h3><p>Journey #" +
        x.id +
        " · Request " +
        Math.floor(t / 60) +
        ":" +
        String(t % 60).padStart(2, "0") +
        " · Package #" +
        p.id +
        "</p>" +
        table(
          ["Outcome", "Current", "Package"],
          [
            tr(["Duration", ...values(0, time)]),
            tr(["Waiting", ...values(1, time)]),
            tr(["Missed connections", ...values(2)]),
            tr(["Boarding refusals", ...values(3)]),
            tr([
              "Peak load at boarding",
              ...values(4, (x) => num(x / 10) + "%"),
            ]),
          ],
        ),
    );
  } catch (e) {
    if (args === personKey) put("persondata", esc(e.message));
  }
}
$("window").onchange = () => inspect("gain");
$("gain").onclick = () => inspect("gain");
$("loss").onclick = () => inspect("loss");
$("inspect").onsubmit = (e) => {
  e.preventDefault();
  inspect($("person").value || "gain");
};
$("start").onclick = () => {
  $("seed").value = state ? (state.options.seed + 1) % 10000000 : 411;
  $("settings").showModal();
};
$("launch").onsubmit = (e) => {
  e.preventDefault();
  command("start", {
    rounds: +$("rounds").value,
    workers: +$("workers").value,
    budget: +$("money").value,
    repeats: +$("repeats").value,
    seed: +$("seed").value,
    goal: objective(),
  });
};
$("pause").onclick = () =>
  command(state.status === "paused" ? "resume" : "pause", { id: state.id });
$("stop").onclick = () => {
  if (
    confirm(
      "End this search at the next checkpoint? Finished observations will remain available.",
    )
  )
    command("stop", { id: state.id });
};
$("replay").onclick = replay;
$("journal").onclick = () => {
  historyLog();
  $("events").showModal();
};
$("archive").onchange = (e) => {
  archive = e.target.value;
  since = "";
  poll();
};
$("package").onchange = (e) => pick(+e.target.value);
$("scenario").onchange = (e) => {
  sc = e.target.value;
  render();
};
document.addEventListener("click", (e) => {
  const x = e.target.closest("button,tr,circle");
  if (!x) return;
  if (x.dataset.close !== undefined) x.closest("dialog").close();
  if (x.dataset.project) focus(x.dataset.project);
  if (x.dataset.id) {
    pick(+x.dataset.id);
    if (x.closest("#ranking") || x.closest("#learning"))
      document
        .querySelector(".titlebar")
        .scrollIntoView({ block: "start", behavior: "smooth" });
  }
  if (x.dataset.case) {
    sc = x.dataset.case;
    render();
  }
  if (x.dataset.tab) {
    for (const b of document.querySelectorAll("nav button")) {
      b.classList.toggle("on", b === x);
      $(b.dataset.tab).hidden = x !== b;
    }
    render();
  }
});
if (snapshot) {
  geo = snapshot.geo;
  $("start").hidden = true;
  document
    .querySelectorAll("header a")
    .forEach(
      (a) => (a.href = "http://127.0.0.1:8765" + a.getAttribute("href")),
    );
  $("inspect").hidden = true;
} else {
  request("/control-map")
    .then((d) => {
      geo = d;
      draw();
    })
    .catch((e) => warn(e.message));
  setInterval(poll, 1350);
}
poll();
