const { run, sha, results } = JSON.parse(
  document.getElementById("data").textContent,
);
const scope = document.querySelector("#scope"),
  fit = document.querySelector("#fit");
const fmt = (x) => (x == null ? "—" : (100 * x).toFixed(2) + " pp");
const pct = (x) =>
  x == null ? "—" : (x > 0 ? "+" : "") + (100 * x).toFixed(1) + "%";
const esc = (x) => String(x).replaceAll("&", "&amp;").replaceAll("<", "&lt;");
const all = run.rows.map((r, i) => ({ ...r, s: results?.rows[i] }));
const active = (r) => r.trips.before.onLine + r.trips.after.onLine > 0;
function trip(label, s) {
  const m = s.minutes;
  return `<p><b>${label}</b> · ${s.served} paths found · ${s.onLine} use this line${m ? " · " + m.map((v, i) => v.toFixed(1) + [" min walking + transfer buffer", " min waiting", " min riding", " transfers"][i]).join(" · ") : ""}</p>`;
}
function draw() {
  const suffix = fit.value,
    base = "previous" + suffix,
    key = "choice" + suffix;
  const rows = all.filter(
    (r) =>
      r.trips &&
      (!results || r.s.errors) &&
      (scope.value === "all" ||
        (scope.value === "persistent" ? r.status === "Persistent" : active(r))),
  );
  const n = rows.length;
  const error = (k) =>
    n ? rows.reduce((a, r) => a + r.s.errors[k], 0) / n : null;
  const c = run.calibration;
  let html = "";
  if (results && n) {
    const win = rows.filter((r) => r.s.errors[key] < r.s.errors[base]).length;
    html = `<div class="cards"><div>Previous<b>${fmt(error(base))}</b></div><div>Door to door<b>${fmt(error(key))}</b></div><div>Lower error on<b>${win} of ${n}</b></div></div>
 <p>Mean absolute error in percentage points. Lower is better. With default passenger preferences the journey model scored ${fmt(error("doors" + suffix))}.</p>`;
  }
  html += `<h2>Passenger behavior</h2><div class="note">Transit share error fell from <b>${fmt(c.defaultRMSE)}</b> to <b>${fmt(c.fitRMSE)}</b> on ${c.holdout} simulated commute requests from held-out OD pairs (RMSE). The model uses INSEE 2022 municipal flows and sampled locations within each municipality. Line responses were fitted separately on ${run.training} earlier cases.
 <p>${rows.filter((r) => !active(r)).length} of ${n} selected lines had no sampled users in either morning. The sampled-riders filter is exploratory. Night service is poorly represented.</p></div>
 <h2>${n} service changes</h2><p>Expand a line to compare journeys. Estimated impact compares weekday validations with peer growth. Schedule changes include reroutes and restored service. These estimates cannot isolate the causal effect of construction.</p>
 <div class="titles"><b>Bus · month</b><span>Previous</span><span>New</span><span>Estimate</span></div>`;
  for (const r of rows) {
    const t = r.trips,
      s = r.s;
    html += `<details><summary><b>› ${esc(r.line)} <small>${r.end.slice(0, 4)}-${r.end.slice(4)}</small></b><span>${pct(r.pred[base])}</span><span>${pct(r.pred[key])}</span><span>${pct(s?.impact)}</span></summary><article><b>${esc(r.operator)} · ${esc(r.group)} · ${esc(r.status)}</b> · ${r.distance} m beyond earlier boarding points
 ${s ? `<p>${s.observed.toFixed(0)} daily validations vs ${s.without.toFixed(0)} expected from ${s.peers} peers. New forecast error ${fmt(s.errors[key])}.</p>` : ""}
 <p>${t.n} sampled commutes. Times below average paths using this line.</p>
 ${trip("Before", t.before)}${trip("After", t.after)}
 <p>${t.both} reachable on both schedules${t.minutesSaved == null ? "" : " · " + Math.abs(t.minutesSaved).toFixed(2) + " min " + (t.minutesSaved >= 0 ? "faster" : "slower") + " on average across these paths"}.</p></article></details>`;
  }
  html += `<p>Forecast ${sha.slice(0, 12)} · ${run.excluded.length} previously accessed windows excluded · ${all.filter((r) => r.s?.reason || r.reason).length} without sufficient data</p>`;
  document.querySelector("#view").innerHTML = html;
}
scope.onchange = fit.onchange = draw;
draw();
