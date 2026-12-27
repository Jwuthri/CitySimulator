// The map and tab controls are shared with the timetable explorer.
let demand,
  scenario = "baseline",
  layer = "queues",
  focusPoint = null,
  riderId = null;
const signed = (n) => (n > 0 ? "+" : "") + fmt(n);
const metric = (name, amount) => '<div class="metric">' + html(name) + "<b>" + html(amount) + "</b></div>";
const lineName = (l) => modes[l.mode] + " " + l.line;
const sourceNote =
  '<p class="hint">INSEE RP 2022 · 2024 commune boundaries · Île-de-France Mobilités weekday rail validations, Q1 2025 (ODbL). Locations within areas, departures and vehicle assignments are modeled.</p>';

function drawDemand() {
  if (!marks.length) return;
  const max = marks[0].amount || 1;
  const fill = layer === "queues" ? "#cf522c" : layer === "jobs" ? "#5b55bb" : "#007e79";
  for (let i = marks.length - 1; i >= 0; i--) {
    let s = marks[i],
      [x, y] = pixel(project([s.lat, s.lon]));
    if (x < -20 || x > w + 20 || y < -20 || y > h + 20 || !s.amount) continue;
    let r = 2 + Math.sqrt(s.amount / max) * 18;
    ctx.beginPath();
    ctx.arc(x, y, r, 0, Math.PI * 2);
    ctx.strokeStyle = "white";
    ctx.lineWidth = 1.4;
    ctx.fillStyle = fill;
    ctx.globalAlpha = 0.76;
    ctx.fill();
    ctx.stroke();
    ctx.globalAlpha = 1;
    hit.push({ s, x, y, r });
  }
  hit.reverse();
  let labels = [];
  for (const { s, x, y, r } of hit) {
    const t = s.name.replace(/ Arrondissement$/, "");
    const tw = ctx.measureText(t).width;
    let tx = x > w * 0.72 ? x - tw - r - 3 : x + r + 3;
    if (
      s !== focusPoint &&
      (labels.length >= 14 ||
        labels.some(([a, b, c]) => Math.abs(b - y) < 21 && a < tx + tw + 10 && tx < a + c + 10))
    )
      continue;
    labels.push([tx, y, tw]);
    ctx.lineWidth = 4;
    ctx.strokeStyle = "white";
    ctx.strokeText(t, tx, y);
    ctx.fillStyle = "#142f40";
    ctx.fillText(t, tx, y);
  }
}

async function loadDemand() {
  const seq = ++active;
  busy("Reading morning simulation…");
  tracks = [];
  marks = [];
  $("form").innerHTML = "";
  $("results").innerHTML = "";
  try {
    demand ||= await get("crowding");
    if (seq !== active) return;
    scenario = demand.runs[scenario] ? scenario : Object.keys(demand.runs)[0];
    renderDemand();
  } catch (e) {
    if (seq === active) {
      busy("");
      $("results").textContent = e.message;
      title("Passenger simulation", "Prepare the regional demand first.");
      draw();
    }
  }
}

function locate(s) {
  focusPoint = s;
  cx = project([s.lat, s.lon])[0];
  cy = project([s.lat, s.lon])[1];
  z = Math.max(40, z);
  draw();
  const detail = $("choice");
  if (layer === "queues") {
    const l = s.line;
    title(s.name, fmt(s.amount) + " denied boarding attempts · " + s.id);
    detail.innerHTML =
      '<div class="meta"><small>Worst departure here</small><h2>' +
      html(lineName(l)) +
      " · " +
      l.departure +
      "</h2>" +
      metric("On board", s.load + " / " + s.capacity) +
      metric("Left behind", s.worst) +
      "</div>";
  } else {
    title(s.name, "INSEE " + s.id + " · 2022");
    detail.innerHTML =
      '<div class="meta"><h2>' +
      html(s.name) +
      "</h2>" +
      metric("Employed residents", fmt(Math.round(s.resident_workers))) +
      metric("Jobs here", fmt(Math.round(s.jobs))) +
      metric("Transit from here", fmt(Math.round(s.transit_home))) +
      metric("Transit to here", fmt(Math.round(s.transit_work))) +
      "</div>";
  }
  $("results").scrollTop = 0;
}

function renderDemand() {
  active++;
  busy("");
  focusPoint = null;
  tracks = [];
  marks = [];
  const r = demand.runs[scenario],
    s = r.summary,
    baseSummary = demand.runs.baseline?.summary;
  $("sample-header").textContent =
    r.meta.day + "  ·  Morning simulation  ·  1 rider = " + r.meta.weight + " people";
  const choice = options(
    Object.keys(demand.runs).map((k) => [k, k === "baseline" ? "Baseline" : "100-place buses"]),
    scenario,
  );
  $("form").innerHTML =
    '<label for="layer">View</label><select id="layer">' +
    options(
      [
        ["queues", "Boarding pressure"],
        ["rider", "Follow a passenger"],
        ["home", "Where workers live"],
        ["jobs", "Where people work"],
      ],
      layer,
    ) +
    "</select>" +
    (layer === "queues" || layer === "rider"
      ? '<label for="branch">Capacity scenario</label><select id="branch">' + choice + "</select>"
      : "");
  $("layer").onchange = () => {
    layer = $("layer").value;
    renderDemand();
  };
  if ($("branch"))
    $("branch").onchange = () => {
      scenario = $("branch").value;
      renderDemand();
    };
  const box = $("results");
  box.scrollTop = 0;
  if (layer === "rider") {
    riderId ??= r.examples[0]?.id ?? 0;
    box.innerHTML =
      '<form id="rider-form"><input type="number" min="0" max="' +
      (s.representatives - 1) +
      '" aria-label="Representative ID" id="rider-id" value="' +
      riderId +
      '" required><button>Trace</button></form><div id="trace"></div>';
    $("rider-form").onsubmit = (e) => {
      e.preventDefault();
      riderId = Number($("rider-id").value);
      tracePassenger();
    };
    tracePassenger();
    return;
  }
  cy = 0;
  cx = 0;
  z = Math.min(w / 42, h / 34);
  let content = '<div id="choice"></div>';
  if (layer === "queues") {
    marks = r.platforms.map((t) => ({ ...t, amount: t.denied }));
    title("Boarding pressure", "Larger circles mean more denied boardings, including repeat attempts");
    $("info").textContent = "Select a platform · Simulated departures from 05:00 to 11:00 plus onward travel";
    const delta =
      baseSummary && scenario !== "baseline"
        ? metric("Change in people denied", signed(s.passengers_denied - baseSummary.passengers_denied))
        : "";
    content +=
      '<div class="meta"><small>' +
      fmt(s.passengers) +
      " requested trips</small>" +
      stats([
        [fmt(s.passengers_denied), "left behind"],
        [fmt(s.passengers_missed), "missed a connection"],
      ]) +
      delta +
      "</div>" +
      '<button class="primary" id="follow">Trace a passenger →</button>' +
      "<details><summary>Travel outcomes</summary>" +
      metric("Boardings denied, incl. retries", fmt(s.denied_boardings)) +
      metric("Arrived", fmt(s.arrived)) +
      metric("Arrived late", fmt(s.delayed)) +
      metric("Stranded after planning", fmt(s.stranded)) +
      metric("No route or access", fmt(s.no_itinerary + s.no_access)) +
      metric(
        "Median wait, completed",
        s.wait_seconds_among_arrivals ? mins(s.wait_seconds_among_arrivals.p50) : "—",
      ) +
      metric(
        "95th percentile wait",
        s.wait_seconds_among_arrivals ? mins(s.wait_seconds_among_arrivals.p95) : "—",
      ) +
      '<p class="hint">A missed change means the rider reached a transfer too late. A full vehicle can turn away the same person several times.</p></details>' +
      "<details><summary>Lines with most denied boardings</summary>" +
      r.routes
        .slice(0, 15)
        .map((x) => metric(modes[x.mode] + " " + x.name + " · " + x.capacity + " places", fmt(x.denied)))
        .join("") +
      "</details>" +
      '<div class="tag">PLATFORM · DENIED ATTEMPTS</div>';
  } else {
    marks = Object.entries(demand.zones)
      .map(([id, t]) => ({
        ...t,
        id,
        lat: t.center[0],
        lon: t.center[1],
        amount: Math.round(t[layer === "home" ? "resident_workers" : "jobs"]),
      }))
      .sort((a, b) => b.amount - a.amount);
    const v = layer === "home" ? "Employed residents" : "Workplaces";
    title(v, "INSEE 2022 · Select a commune or arrondissement");
    $("info").textContent = "All commute modes · Symbol area reflects the estimated count";
    content +=
      "<h2>" +
      v +
      '</h2><p>All modes, including trips across regional borders. Transit counts in the area details include only flows within Île-de-France.</p><br><input type="search" aria-label="Search area" placeholder="Find a commune or arrondissement" id="area-search">';
  }
  box.innerHTML = content + '<div id="ranking"></div>' + sourceNote;
  const rank = () => {
    const filter = ($("area-search")?.value || "").toLowerCase();
    const targets = marks
      .filter((t) => t.name.toLowerCase().includes(filter) || t.id.includes(filter))
      .slice(0, 30);
    $("ranking").innerHTML = targets
      .map(
        (t) =>
          '<button class="row"><span class="grow">' +
          html(t.name) +
          "<br><i>" +
          html(t.id) +
          "</i></span>" +
          fmt(t.amount) +
          " ›</button>",
      )
      .join("");
    $("ranking")
      .querySelectorAll("button")
      .forEach((b, i) => (b.onclick = () => locate(targets[i])));
  };
  rank();
  if ($("area-search")) $("area-search").oninput = rank;
  if ($("follow"))
    $("follow").onclick = () => {
      layer = "rider";
      riderId = r.examples[0]?.id ?? 0;
      renderDemand();
    };
  draw();
}

async function tracePassenger() {
  let seq = ++active;
  busy("Loading passenger journey…");
  const trace = $("trace");
  trace.innerHTML = "";
  try {
    const p = await get("rider", { id: riderId, scenario });
    if (seq !== active) return;
    const name = (k) => demand.zones[k]?.name || k;
    title(name(p.home) + " → " + name(p.work), "Representative " + p.id + " · " + p.weight + " passengers");
    $("info").textContent = "Scheduled routes · Times include transfer walks and waiting";
    let content =
      '<p class="hint">Leaves at ' +
      p.request +
      " · " +
      html(p.status.replaceAll("_", " ")) +
      "</p>" +
      '<div class="meta">' +
      stats([
        [p.scheduled || "—", "scheduled"],
        [p.arrival || "—", "simulated"],
      ]) +
      metric("Arrival delay", p.delay_seconds == null ? "—" : mins(p.delay_seconds)) +
      metric("Recorded wait", p.wait_seconds == null ? "—" : mins(p.wait_seconds)) +
      "</div>";
    marks = [];
    tracks = [];
    const vehicles = [];
    function inspect(t, label) {
      const index = vehicles.push(t) - 1;
      return (
        '<details data-vehicle="' +
        index +
        '"><summary>' +
        html(label) +
        " · " +
        t.departure +
        "</summary><div></div></details>"
      );
    }
    for (let l of p.legs) {
      const actual = l.actual,
        s = l.planned;
      const color = actual ? ink(net.routes.find((v) => v.id === s.route)) : "#97a8ac";
      tracks.push([
        l.points.length ? l.points.map(project) : [l.origin, l.destination].map((t) => project([t.lat, t.lon])),
        color,
      ]);
      marks.push(l.origin, l.destination);
      content +=
        '<div class="timeline">' +
        badge(lineName(s)) +
        " <b>" +
        html(l.origin.name) +
        "</b>" +
        (l.ready ? "<p>Ready " + l.ready + " · Planned " + s.departure + "</p>" : "<p>Not reached</p>") +
        (l.missed ? '<p class="warn">Missed connection</p>' : "") +
        (l.denied.length
          ? '<p class="warn">Full at ' + l.denied.map((t) => t.departure).join(", ") + "</p>"
          : "") +
        (actual
          ? "<p>Boarded " +
            actual.departure +
            " · " +
            mins(actual.wait_seconds) +
            " wait</p><p>" +
            fmt(actual.passengers) +
            " / " +
            fmt(actual.capacity) +
            " aboard</p><p>" +
            actual.arrival +
            " · " +
            html(l.destination.name) +
            "</p>"
          : l.ready
            ? "<p>No later eligible service in the retry window.</p>"
            : "") +
        (l.denied.length ? inspect(l.denied[0], "First full vehicle") : "") +
        (actual ? inspect(actual, "Vehicle load") : "") +
        "</div>";
    }
    const examples = demand.runs[scenario].examples;
    content +=
      '<p class="hint">Other simulated passengers</p>' +
      examples
        .map(
          (e) =>
            '<button data-rider="' +
            e.id +
            '" class="row">' +
            html("#" + e.id + " · " + name(e.home)) +
            " ›</button>",
        )
        .join("") +
      sourceNote;
    trace.innerHTML = content;
    for (let d of trace.querySelectorAll("[data-vehicle]")) {
      d.ontoggle = async () => {
        const body = d.querySelector("div");
        if (!d.open || body.childNodes.length) return;
        body.textContent = "Reading the vehicle manifest…";
        try {
          const t = vehicles[d.dataset.vehicle];
          const run = await get("vehicle", { scenario, trip: t.trip, service: t.service });
          const cap = run.capacity;
          body.innerHTML =
            run.calls
              .map(
                (c) =>
                  '<div class="call">' +
                  metric(c.departure.slice(0, 5) + "  " + c.name, fmt(c.load) + " / " + fmt(cap)) +
                  '<div class="track"><div style="width:' +
                  (100 * c.load) / cap +
                  "%;background:" +
                  (c.load >= 0.9 * cap ? "#cb542d" : "#007e79") +
                  '"></div></div>' +
                  "<p>" +
                  fmt(c.boarded) +
                  " on · " +
                  fmt(c.alighted) +
                  " off" +
                  (c.denied ? ' · <span class="warn">' + fmt(c.denied) + " left behind</span>" : "") +
                  "</p></div>",
              )
              .join("") +
            "<p>" +
            run.arrival +
            " · " +
            html(run.end) +
            "</p>";
        } catch (e) {
          body.textContent = e.message;
        }
      };
    }
    trace.querySelectorAll("[data-rider]").forEach(
      (b) =>
        (b.onclick = () => {
          riderId = Number(b.dataset.rider);
          renderDemand();
        }),
    );
    if (!marks.length)
      marks = [p.origin, p.destination].map(([lat, lon], i) => ({ name: name(i ? p.work : p.home), lat, lon }));
    fit();
  } catch (e) {
    if (seq === active) trace.textContent = e.message;
  } finally {
    if (seq === active) busy("");
  }
}
