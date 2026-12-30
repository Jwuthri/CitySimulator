const el = (id) => document.getElementById(id);
const { run, results, sha, purposes } = JSON.parse(el("data").textContent);
const pop = run.population,
  sum = (a) => a.reduce((x, y) => x + y, 0),
  num = (x) => x.toLocaleString("en-US");
const pp = (x) => (x * 100).toFixed(2) + " pp",
  pct = (x) =>
    x == null ? "—" : (x > 0 ? "+" : "") + (100 * x).toFixed(1) + "%";
const esc = (s) => String(s).replaceAll("&", "&amp;").replaceAll("<", "&lt;");
el("intro").textContent =
  num(pop.residents) +
  " simulated residents · " +
  num(pop.legs) +
  " sampled trips · " +
  (sum(pop.hourly.flat()) / 1e6).toFixed(1) +
  "M estimated trips";
purposes.forEach((p, i) => el("kind").add(new Option(p, i)));
let hour = 8;
function chart() {
  const k = +el("kind").value;
  const values = pop.hourly.map((row) => (k < 0 ? sum(row) : row[k]));
  function select(h) {
    hour = h;
    Array.from(el("bars").children).forEach((b, i) =>
      b.classList.toggle("chosen", i === h),
    );
    const row = pop.hourly[h];
    const best = row.indexOf(Math.max(...row));
    el("hourly").textContent =
      h +
      ":00 · " +
      num(values[h]) +
      " estimated departures · " +
      (k < 0 ? "Most common destination — " + purposes[best] : purposes[k]);
  }
  el("bars").replaceChildren(
    ...values.map((n, i) => {
      const b = document.createElement("button");
      b.title = i + ":00 · " + num(n);
      b.setAttribute("aria-label", b.title);
      b.innerHTML = `<i style="height:${Math.max(2, (110 * n) / Math.max(...values))}px"></i>${i}`;
      b.onclick = () => select(i);
      return b;
    }),
  );
  select(hour);
}
el("kind").onchange = chart;
chart();
function render() {
  const scope = el("scope").value;
  const g = results?.groups[scope];
  const rows = run.rows
    .map((r, i) => ({ ...r, s: results?.rows[i] }))
    .filter(
      (r) =>
        r.day &&
        (!results || r.s.errors) &&
        (scope === "all" ||
          (scope === "verified"
            ? r.opening
            : !r.opening &&
              (scope === "primary" ||
                (r.added > 0 && r.status === "Persistent")))),
    );
  let html = "";
  if (g?.n) {
    html = `<div class="cards"><div>Morning model<b>${pp(g.mae.morning)}</b></div><div>Full day<b>${pp(g.mae.adjusted)}</b></div><div>Lower error on<b>${g.wins} of ${g.n}</b></div></div>
 <p>Mean absolute error in percentage points. Lower is better. The earlier catchment model scored ${pp(g.mae.previous)}. Predicting no change scored ${pp(g.zero)}.</p>`;
    if (g.n >= 10)
      html += `<p>Estimated error reduction ${pp(g.gain)} · 95% paired bootstrap interval ${pp(g.interval[0])} to ${pp(g.interval[1])}.</p>`;
  }
  html += `<p>${scope === "verified" ? "Official notices confirm these extensions. Earlier studies used other months on both routes as comparisons." : "Schedule changes can include reroutes and restorations. The persistent filter requires additional boarding points and continued service."} The estimate compares weekday ticket validations with peer growth.</p>
 <div class="titles"><b>Bus · month</b><span>Morning</span><span>Full day</span><span>Estimate</span></div>`;
  for (const r of rows) {
    const a = r.day.before,
      b = r.day.after,
      s = r.s;
    const peak = b.byHour.indexOf(Math.max(...b.byHour));
    html += `<details><summary><b>› ${esc(r.line)} <small>${r.end.slice(0, 4)}-${r.end.slice(4)}</small></b><span>${pct(r.pred.morning)}</span><span>${pct(r.pred.adjusted)}</span><span>${pct(s?.impact)}</span></summary>
 <article><b>${esc(r.operator)} · ${esc(r.group)}</b> · ${esc(r.status)}
 ${r.opening ? `<p><a href="${esc(r.source)}">${r.opening} · ${esc(r.terminal)} ↗</a></p>` : ""}
 ${s ? `<p>${Math.round(s.observed)} validations per weekday vs ${Math.round(s.without)} expected from ${s.peers} peers. Full-day error ${pp(s.errors.adjusted)}.</p>` : ""}
 <p>${r.day.n} sampled trips · ${b.reachable} have transit paths after the change · ${b.alternatives} have a second path.</p>
 <p>${b.users ? `Peak departure ${peak}:00 · Most common destination among predicted riders — ${purposes[b.byPurpose.indexOf(Math.max(...b.byPurpose))]}` : "No sampled riders predicted on this line after the change."}</p>
 <p>Weekdays with at least a 20% scheduled service drop relative to the snapshot · ${a.schedule.low.length} of ${a.schedule.days} before · ${b.schedule.low.length} of ${b.schedule.days} after.</p></article></details>`;
  }
  el("view").innerHTML = html;
}
el("scope").onchange = render;
render();
el("method").innerHTML =
  `<h2>How to read this</h2><p>Trips come from French mobility survey diaries and INSEE home-to-work flows. Workplace assignments use ${num(pop.sites)} geolocated facilities as proxies. Scheduled routes include walking, waiting and transfers. The model uses weekday service calendars and selected station closures. Unreported cancellations, crowding and individual delays are absent.</p><p>Forecast ${sha.slice(0, 12)} · ${run.rows.length} screened · ${run.training} earlier training cases.</p>`;
