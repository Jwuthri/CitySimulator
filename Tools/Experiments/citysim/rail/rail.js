"use strict";
const $ = (s) => document.querySelector(s),
  esc = (s) =>
    String(s).replace(
      /[&<>"]/g,
      (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c],
    );
const number = (x) => Math.round(x).toLocaleString("en-US"),
  signed = (x) =>
    (x > 0 ? "+" : "") +
    x.toLocaleString("en-US", { maximumFractionDigits: 1 }),
  tone = (x) => (x < 0 ? "negative" : "positive");
const table = (labels, rows) =>
  '<div class="scroll"><table><thead><tr>' +
  labels.map((k) => "<th>" + esc(k) + "</th>").join("") +
  "</tr></thead><tbody>" +
  rows.join("") +
  "</tbody></table></div>";
const row = (items, current = false) =>
  '<tr class="' +
  (current ? "pick" : "") +
  '">' +
  items.map((k) => "<td>" + k + "</td>").join("") +
  "</tr>";
const pair = (name, v) =>
  '<div class="pair"><span>' + esc(name) + "</span><b>" + esc(v) + "</b></div>";
const value = (x) => '<b class="' + tone(x) + '">' + signed(x) + "</b>";
let report,
  study,
  geo,
  trials,
  selected,
  focusSite = false,
  markers = [],
  round = 0;
const canvas = $("#drawing"),
  ctx = canvas.getContext("2d");
const finalist = (id) => report.results.find((x) => x.proposal.id === id);
function draw() {
  if (!geo) return;
  const W = canvas.clientWidth,
    H = canvas.clientHeight,
    ratio = window.devicePixelRatio || 1;
  canvas.width = W * ratio;
  canvas.height = H * ratio;
  ctx.scale(ratio, ratio);
  const current = trials[selected].site;
  const zoom = focusSite
    ? Math.min(W / 2650, H / 2100)
    : Math.min(W / 19300, H / 14100);
  const x0 = focusSite ? current.lon : 2.347,
    y0 = focusSite ? current.lat : 48.858;
  const xy = ([lat, lon]) => [
    (lon - x0) * 73250 * zoom + W / 2,
    (y0 - lat) * 111320 * zoom + H / 2,
  ];
  function line(points, color, width, fill) {
    ctx.beginPath();
    points.forEach((p, i) => {
      const [x, y] = xy(p);
      if (!i) ctx.moveTo(x, y);
      else ctx.lineTo(x, y);
    });
    if (fill) {
      ctx.fillStyle = fill;
      ctx.fill();
    }
    ctx.strokeStyle = color;
    ctx.lineWidth = width;
    ctx.stroke();
  }
  function dot(x, y, r, color, border = "#fff", width = 1.5) {
    ctx.beginPath();
    ctx.arc(x, y, r, 0, 2 * Math.PI);
    ctx.fillStyle = color;
    ctx.fill();
    ctx.lineWidth = width;
    ctx.strokeStyle = border;
    ctx.stroke();
  }
  function label(str, x, y, size = 11, color = "#657a83") {
    ctx.font = "600 " + size + "px -apple-system,BlinkMacSystemFont,sans-serif";
    ctx.textAlign = "center";
    const half = ctx.measureText(str).width / 2 + 4;
    x = Math.min(W - half, Math.max(x, half));
    ctx.lineWidth = 4;
    ctx.lineJoin = "round";
    ctx.strokeStyle = "#ffffffec";
    ctx.strokeText(str, x, y);
    ctx.fillStyle = color;
    ctx.fillText(str, x, y);
  }
  for (const [, areas] of geo.areas)
    for (const a of areas) line(a, "#cedbd9", 0.95, "#fff");
  for (const a of geo.rivers) line(a, "#a2d6f0", Math.max(3, zoom * 75));
  for (const track of geo.tracks)
    for (const a of track) line(a, "#c9d5db", 1.25);
  const [cx, cy] = xy([current.lat, current.lon]);
  const labelY = focusSite || cy < 40 ? cy + 30 : cy - 20;
  if (focusSite) {
    dot(cx, cy, 600 * zoom, "#0b9c7815", "#72b7a6");
    label("600 m", cx, cy + 600 * zoom + 15);
  }
  for (const a of geo.tracks[current.track])
    line(a, "#098672", focusSite ? 5 : 3);
  const labels = [];
  for (const [name, kind, lat, lon] of geo.stations) {
    const [x, y] = xy([lat, lon]);
    if (x < 0 || y < 0 || x > W || y > H || (!focusSite && !kind)) continue;
    dot(x, y, focusSite ? 4 : 2.6, "white", kind ? "#6d8894" : "#99aab1", 1.25);
    if (focusSite)
      labels.push({ name, x, y, distance: Math.hypot(x - cx, y - cy) });
  }
  if (!focusSite) {
    for (const [name, lat, lon] of [
      ["Bois de Boulogne", 48.861, 2.248],
      ["Bois de Vincennes", 48.827, 2.446],
      ["PARIS", 48.855, 2.343],
      ["Montmartre", 48.889, 2.337],
      ["Gare de Lyon", 48.844, 2.375],
    ]) {
      const [x, y] = xy([lat, lon]);
      if (
        (W > 475 || name === "PARIS") &&
        (Math.abs(x - cx) > 95 || Math.abs(y - labelY) > 17)
      )
        label(name, x, y, 11);
    }
  } else {
    const placed = [
      { x: cx, y: labelY, half: current.name.length * 4 },
      { x: cx, y: cy + 600 * zoom + 15, half: 20 },
    ];
    for (const s of labels.sort((a, b) => a.distance - b.distance)) {
      ctx.font = "600 11px -apple-system,BlinkMacSystemFont,sans-serif";
      const half = ctx.measureText(s.name).width / 2 + 5;
      const x = Math.min(W - half, Math.max(s.x, half));
      const y = s.y - 9;
      if (
        s.y < 21 ||
        (Math.abs(y - cy) < 17 && Math.abs(x - cx) < half + 12) ||
        placed.some(
          (p) =>
            p.name === s.name ||
            (Math.abs(x - p.x) < half + p.half && Math.abs(y - p.y) < 17),
        )
      )
        continue;
      label(s.name, x, y);
      placed.push({ x, y, half, name: s.name });
    }
  }
  const shown = trials.filter((t) => !round || t.round <= round);
  markers = shown.map((t) => ({ id: t.id, p: xy([t.site.lat, t.site.lon]) }));
  for (const {
    id,
    p: [x, y],
  } of markers)
    dot(x, y, 4.5, "#cc903b", "white", 1);
  for (const [i, r] of report.results.entries()) {
    const s = r.proposal.site,
      [x, y] = xy([s.lat, s.lon]);
    if (r.proposal.id === selected || !shown.includes(trials[r.proposal.id]))
      continue;
    dot(x, y, 11, "#133549");
    ctx.fillStyle = "white";
    ctx.font = "bold 11px sans-serif";
    ctx.textAlign = "center";
    ctx.fillText(i + 1, x, y + 4);
  }
  dot(cx, cy, 13, "#087462", "white", 2);
  dot(cx, cy, 4, "white");
  label(current.name, cx, labelY, 13, "#095c51");
  const scale = focusSite ? 250 : 2000;
  ctx.fillStyle = "#405d6b";
  ctx.fillRect(14, H - 14, zoom * scale, 2);
  label(focusSite ? "250 m" : "2 km", 14 + (zoom * scale) / 2, H - 21, 10);
}
function marker(e) {
  const r = canvas.getBoundingClientRect(),
    x = e.clientX - r.left,
    y = e.clientY - r.top;
  let near = null,
    best = 14;
  for (const m of markers) {
    const d = Math.hypot(m.p[0] - x, m.p[1] - y);
    if (d < best) {
      near = m;
      best = d;
    }
  }
  return near;
}
canvas.onmousemove = (e) => {
  const m = marker(e),
    tip = $("#tooltip");
  tip.hidden = !m;
  canvas.style.cursor = m ? "pointer" : "default";
  if (!m) return;
  const t = trials[m.id];
  tip.textContent = t.site.line + " · " + t.site.name + " · Round " + t.round;
  tip.style.left =
    Math.max(3, Math.min(m.p[0] + 10, canvas.clientWidth - 195)) + "px";
  tip.style.top = Math.max(3, m.p[1] - 56) + "px";
};
canvas.onmouseleave = () => ($("#tooltip").hidden = true);
canvas.onclick = (e) => {
  const m = marker(e);
  if (m) choose(m.id);
};
function mapMode(v) {
  focusSite = v;
  $("#focus").classList.toggle("active", v);
  $("#city").classList.toggle("active", !v);
  draw();
}
function osm(s) {
  return (
    "https://www.openstreetmap.org/?mlat=" +
    s.lat +
    "&mlon=" +
    s.lon +
    "#map=17/" +
    s.lat +
    "/" +
    s.lon
  );
}
function details() {
  const h = trials[selected],
    s = h.site,
    r = finalist(selected),
    m = r?.total;
  const siteUrl = osm(s);
  const count = s.service.map((pair) => pair[0] + pair[1]);
  $("#detail").innerHTML =
    "<small>" +
    esc(s.line) +
    " · " +
    (r ? "FULL REPLAY" : "SCREEN ONLY") +
    "</small><h2>" +
    esc(s.name) +
    "</h2><p>" +
    esc(s.ends.join(" ↔ ")) +
    '</p><p><a target="_blank" rel="noopener" href="' +
    siteUrl +
    '">' +
    s.lat.toFixed(5) +
    ", " +
    s.lon.toFixed(5) +
    " ↗</a></p>" +
    pair("Train calls · AM / return scans", count.join(" / ")) +
    pair("Trip ends within 600 m", number(s.nearby)) +
    pair("Proposed by", h.agent + " · Round " + h.round) +
    (s.parent !== undefined
      ? pair(
          "Moved from",
          trials[s.parent].site.name +
            " · " +
            number(Math.abs(s.at - trials[s.parent].site.at)) +
            " m",
        )
      : "") +
    "<p>Nearby métro or tram · " +
    esc(s.hubs.join(", ") || "None within 350 m") +
    "</p>" +
    (r
      ? '<div class="highlight"><small>NET PASSENGER-HOURS SAVED</small><h2>' +
        value(m.hours) +
        "</h2>" +
        pair("Faster trips", number(m.faster)) +
        pair("Slower trips", number(m.slower)) +
        "</div>"
      : '<div class="highlight"><small>SCREENING ESTIMATE · HOURS</small><h2>' +
        value(h.hours) +
        "</h2>Sample error · " +
        number(h.se) +
        " h<p>Partial market, before capacity checks.</p></div>");
  if (!r) {
    $("#impact").innerHTML =
      '<div class="panel"><h2>Screening only</h2><p>This location has no full rider comparison. Select a finalist for boarding outcomes.</p></div>';
    return;
  }
  const metric = (k, label, fn = number) =>
    row([label, ...[...r.peaks, m].map((x) => fn(x[k]))]);
  const change = (a) => number(a[0]) + " → " + number(a[1]);
  $("#impact").innerHTML =
    '<div class="grid"><div class="panel"><h2>Who gains time?</h2><p>Positive values mean hours saved against the existing timetable.</p>' +
    table(
      ["Home department", "Faster", "Slower", "Net hours"],
      m.zones.map((z) =>
        row([esc(z.dept), number(z.faster), number(z.slower), value(z.hours)]),
      ),
    ) +
    "<p>Morning and return trips are counted separately. A person may experience both a gain and a loss.</p></div>" +
    '<div class="panel"><h2>Capacity and connections</h2><p>Arrows compare the existing timetable with the added stop.</p>' +
    table(
      ["Trip measure", "Morning", "Return", "Combined"],
      [
        metric("scheduled_hours", "Hours saved · timetable", value),
        metric("hours", "Hours saved · with capacity", value),
        metric("wait_hours", "Waiting hours saved", value),
        metric("planned_users", "Plan to use stop"),
        metric("saved_5", "Gain ≥5 min"),
        metric("lost_5", "Lose ≥5 min"),
        metric("missed", "Miss transfer", change),
        metric("denied", "Refused boarding", change),
        metric("crowded", "Ride at ≥90% load", change),
        metric("gained_access", "Newly served"),
        metric("lost_access", "Newly unserved"),
      ],
    ) +
    "<p>Waiting time is part of the journey. Adding it to the total would count it twice.</p></div></div>";
  const alternatives = [0, 1, 2].map((i) =>
    report.results.reduce(
      (best, result) =>
        result.total.sensitivity[i] > best.hours
          ? {
              hours: result.total.sensitivity[i],
              name: result.proposal.site.name,
              id: result.proposal.id,
            }
          : best,
      { name: "Current timetable", hours: 0, id: null },
    ),
  );
  $("#impact").insertAdjacentHTML(
    "beforeend",
    '<div class="panel"><h2>Would the recommendation change?</h2><p>Each column shows net passenger-hours saved across the same journeys. Only the cost of an unserved journey changes. The main ranking uses four hours.</p>' +
      table(
        ["Location", "3 h", "4 h · default", "5 h"],
        [
          ...report.results.map((t) =>
            row(
              [
                esc(t.proposal.site.line + " · " + t.proposal.site.name),
                ...t.total.sensitivity.map(value),
              ],
              t.proposal.id === selected,
            ),
          ),
          row([
            "Best option",
            ...alternatives.map((x) => "<b>" + esc(x.name) + "</b>"),
          ]),
        ],
      ) +
      "</div>",
  );
  if (r.breakdown) {
    const b = r.breakdown;
    $("#impact").insertAdjacentHTML(
      "afterbegin",
      '<div class="panel"><h2>Where the hours come from</h2><p>Across all requests, earlier arrivals save ' +
        number(b.benefit) +
        " passenger-hours and later arrivals cost " +
        number(b.cost) +
        ". Both totals include the penalty for journeys without service.</p>" +
        pair("Trips planning to use the new stop", signed(b.users) + " h") +
        pair(
          "All other trips, including through-riders",
          signed(b.other) + " h",
        ) +
        "</div>",
    );
  }
}
function describeTrial(t) {
  const goal = {
    Access:
      "looks for many nearby trip ends with relatively few additional train stops",
    Interchange: "looks for transfers to nearby métro, tram and other services",
    Explorer: "tests less certain forecasts to learn about unfamiliar options",
    Refiner:
      "favors promising forecasts and variations on previously tested locations",
  }[t.agent];
  const parent = trials[t.site.parent];
  const prior = study.rounds[t.round - 1].validated?.length || 0;
  const outcome = finalist(t.id);
  const lineage = parent
    ? " The agents shifted " +
      number(Math.abs(t.site.at - parent.site.at)) +
      ' m along the line from <button data-site="' +
      parent.id +
      '">round ' +
      parent.round +
      " · " +
      esc(parent.site.name) +
      "</button>."
    : "";
  const forecast =
    t.prediction === null
      ? "The first round starts without prior results."
      : "The model used " +
        trials.findIndex((other) => other.round === t.round) +
        " earlier trials" +
        (prior ? ", including " + prior + " full replays" : "") +
        " to predict " +
        signed(t.prediction) +
        " hours saved.";
  return (
    "<small>" +
    esc(t.site.line) +
    " · " +
    esc(t.site.name) +
    " · Round " +
    t.round +
    "</small><p>" +
    esc(t.agent) +
    " " +
    goal +
    "." +
    lineage +
    "</p><p>" +
    forecast +
    " Screening estimated " +
    value(t.hours) +
    " h." +
    (outcome
      ? " Replaying all requests with boarding limits gave " +
        value(outcome.total.hours) +
        " h."
      : "") +
    "</p>"
  );
}
function historyTable() {
  const rows = trials.filter((t) => !round || t.round === round);
  $("#feedback").innerHTML = describeTrial(trials[selected]);
  $("#curve").innerHTML = study.rounds
    .map(
      (t) =>
        '<button data-round="' +
        t.number +
        '" class="' +
        (t.number === round ? "chosen" : "") +
        '"><small>ROUND ' +
        t.number +
        "</small><b>" +
        value(t.best) +
        "</b>best so far</button>",
    )
    .join("");
  $("#explain").textContent =
    "Estimated net hours saved before capacity checks. Each round learns from the completed batches. Choose a round to see its proposals and the map up to that point.";
  $("#trials").innerHTML =
    "<h2>Proposals</h2><p>Forecasts are made before each batch. Sample errors cover the screened groups only.</p>" +
    table(
      [
        "Round",
        "Agent",
        "Line",
        "Location",
        "Forecast · h",
        "Screen · h",
        "Sample error · h",
        "Replay · h",
      ],
      rows.map((t) =>
        row(
          [
            t.round,
            esc(t.agent),
            esc(t.site.line),
            '<button data-site="' +
              t.id +
              '">' +
              esc(t.site.name) +
              "</button>",
            t.prediction === null ? "—" : signed(t.prediction),
            value(t.hours),
            number(t.se),
            finalist(t.id) ? value(finalist(t.id).total.hours) : "—",
          ],
          t.id === selected,
        ),
      ),
    );
}
function choose(id) {
  if (!trials[id]) return;
  selected = id;
  if (round && trials[id].round > round) {
    round = 0;
    $("#round").value = "0";
  }
  document
    .querySelectorAll("#rank button")
    .forEach((b) =>
      b.classList.toggle("current", Number(b.dataset.site) === id),
    );
  if (location.protocol !== "file:")
    history.replaceState(null, "", "?trial=" + id);
  details();
  historyTable();
  draw();
}
function setRound(id) {
  round = id;
  $("#round").value = id;
  const group = trials.filter((t) => t.round === id);
  if (group.length)
    choose(group.reduce((a, b) => (a.hours > b.hours ? a : b)).id);
  else choose(report.results[0].proposal.id);
}
function init(d) {
  if (d.error) throw Error(d.error);
  report = d;
  study = d.study;
  trials = study.history;
  geo = d.geography;
  const m = study.meta;
  const next = d.upcoming;
  if (next?.proposals.length) {
    $("#next").hidden = false;
    $("#next").innerHTML =
      "<summary>What the agents would try next · Round " +
      next.number +
      "</summary>" +
      "<p>The model replaced " +
      next.validated.length +
      " screening estimates with full replay results. These proposed stops have forecasts only. Select a location to view it on OpenStreetMap.</p>" +
      table(
        ["Agent", "Line", "Proposed location", "Pattern", "Forecast · h"],
        next.proposals.map(({ agent, site, prediction }) =>
          row([
            esc(agent),
            esc(site.line),
            '<a target="_blank" rel="noopener" href="' +
              osm(site) +
              '">' +
              esc(site.name) +
              " ↗</a>",
            esc(site.ends.join(" ↔ ")),
            value(prediction),
          ]),
        ),
      );
  }
  $("#winner").textContent =
    d.selected === null
      ? "Keep the current timetable"
      : trials[d.selected].site.line + " · " + trials[d.selected].site.name;
  const top = d.results[0].total.sensitivity;
  const changes = [0, 2].some((i) =>
    d.selected === null
      ? d.results.some((r) => r.total.sensitivity[i] > 0)
      : top[i] <= 0 || d.results.some((r) => r.total.sensitivity[i] > top[i]),
  );
  if (changes)
    $("#winner").insertAdjacentHTML(
      "afterend",
      "<span>Ranking changes with the cost of an unserved trip.</span>",
    );
  $("#status").textContent =
    study.rounds.length +
    " rounds · " +
    trials.length +
    " proposals tested · " +
    d.results.length +
    " full replays · " +
    m.day.replaceAll("-", "‑");
  $("#rank").innerHTML = d.results
    .map(
      ({ proposal: t, total: x }, i) =>
        '<button data-site="' +
        t.id +
        '"><small>' +
        esc(t.site.line) +
        " · " +
        (i + 1) +
        '</small><b class="ellipsis">' +
        esc(t.site.name) +
        '</b><b class="big ' +
        tone(x.hours) +
        '">' +
        signed(x.hours) +
        "</b><span>net hours saved</span></button>",
    )
    .join("");
  $("#round").innerHTML =
    '<option value="0">All rounds</option>' +
    study.rounds
      .map(
        (t) =>
          '<option value="' + t.number + '">Round ' + t.number + "</option>",
      )
      .join("");
  $("#methods").innerHTML =
    "<h2>What the agents tested</h2><p>They searched inside Paris for a new RER or Transilien station on an existing alignment. " +
    number(study.pool.length) +
    " initial location and stopping-pattern combinations passed the spacing and service checks. Only trains serving the specified adjacent pair stop here, with " +
    m.seconds +
    " seconds added per train. Departures at the beginning of each trip stay fixed.</p>" +
    "<p>Access favors nearby demand. Interchange seeks connections. Explorer prioritizes uncertainty. Refiner moves promising sites along the track. Each batch updates a shared statistical model using previous experiments.</p>" +
    "<h2>How the ranking works</h2><p>Screening replans a sample of nearby journeys and affected itineraries. Finalists favor stronger estimates with less sampling noise and distinct lines. Each finalist gets a full timetable and boarding replay of " +
    number(d.results[0].total.requests) +
    " represented journey requests. The score counts net hours saved by arriving earlier, with four hours assigned to an unserved trip. No construction is recommended if every finalist loses time.</p>" +
    "<p>Train calls include the routing and retry time after each departure window. The two timetable windows overlap, so counts should not be added to estimate daily frequency. Walk access within 600 m includes a 90-second entrance allowance. Transfers within 350 m include two minutes plus walking. Service patterns, straight-line walks, transfer timing and the synthetic commute demand can change the ranking. Sites are named after nearby stops. Terrain, platform construction, engineering constraints, crowding at entrances and cost are unverified. This search does not cover every possible site.</p>";
  const id = new URLSearchParams(location.search).get("trial");
  choose(
    id !== null && trials[Number(id)] ? Number(id) : d.results[0].proposal.id,
  );
  $("#focus").onclick = () => mapMode(true);
  $("#city").onclick = () => mapMode(false);
  $("#round").onchange = (e) => setRound(Number(e.target.value));
  document.addEventListener("click", (e) => {
    const button = e.target.closest("button");
    if (!button) return;
    if (button.dataset.site !== undefined) {
      choose(Number(button.dataset.site));
      if (button.closest("#trials"))
        $("#map").scrollIntoView({ block: "center" });
    }
    if (button.dataset.round) setRound(Number(button.dataset.round));
    if (button.closest("nav")) {
      const tab = [...$("nav").children].indexOf(button);
      document
        .querySelectorAll("section")
        .forEach((el, i) => (el.hidden = i !== tab));
      document
        .querySelectorAll("nav button")
        .forEach((el, i) => el.classList.toggle("active", i === tab));
      if (tab !== 1 && round) {
        round = 0;
        $("#round").value = "0";
        historyTable();
        draw();
      }
    }
  });
  new ResizeObserver(draw).observe($("#map"));
}
const snapshot = $("#snapshot");
if (snapshot)
  document.querySelectorAll("header a").forEach((el) => (el.hidden = true));
const loadReport = snapshot
  ? Promise.resolve().then(() => JSON.parse(snapshot.textContent))
  : fetch("/rail-data").then((r) => r.json());
loadReport.then(init).catch((e) => ($("#status").textContent = e.message));
