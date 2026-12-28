const $ = (id) => document.getElementById(id);
const snapshot = JSON.parse($("data").textContent);
let state,
  selected = null,
  tab = "projects",
  scenario = "",
  detail = "",
  study = "",
  token = "",
  polling = false;
const fmt = (n, d = 0) =>
  Number(n).toLocaleString("en-GB", {
    maximumFractionDigits: d,
    minimumFractionDigits: d,
  });
const money = (n, d = 1) =>
  (n < 0 ? "−" : "") + "€" + fmt(Math.abs(n) / 1e6, d) + "M";
const esc = (s) =>
  String(s)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
const gain = (n) =>
  n == null
    ? "—"
    : `<span class="${n < 0 ? "neg" : "pos"}">${n > 0 ? "+" : ""}${fmt(n)}</span>`;
const span = (s) => `<span class="sub">${s}</span>`;
const chip = (s) => `<span class="chip">${s}</span>`;
const table = (names, rows) =>
  `<div class="scroll"><table><thead><tr>${names.map((x) => `<th>${x}</th>`).join("")}</tr></thead><tbody>${rows.join("")}</tbody></table></div>`;
const row = (cells, cls = "") =>
  `<tr class="${cls}">${cells.map((x) => `<td>${x}</td>`).join("")}</tr>`;
const high = () => $("overrun").checked;
const cost = (p) => (high() ? p.high : p.cost);
const cap = (p) => p.capex * (high() ? 1.2 : 1);
const op = (p) => p.opex * (high() ? 1.15 : 1);
const empty = {
  id: 0,
  ids: [],
  agent: "Keep reserve",
  cost: 0,
  high: 0,
  capex: 0,
  opex: 0,
  results: {},
  combined: {},
};
const routeSort = (a, b) =>
  a.line.localeCompare(b.line, "en", { numeric: true });
const picks = (ids) =>
  ids
    .map((k) => state.library[k])
    .sort((a, b) => a.kind.localeCompare(b.kind) || routeSort(a, b));
const ranking = () =>
  state.trials
    .slice()
    .sort(
      (a, b) =>
        (b.score ?? -Infinity) - (a.score ?? -Infinity) ||
        a.cost - b.cost ||
        a.id - b.id,
    );
const passed = (p) =>
  state.core.validation?.passes &&
  p.validation?.passes &&
  p.high <= state.high_cap &&
  p.score > 0;
const optionName = (p) =>
  p.id
    ? `#${p.id} · ${p.agent} · ${money(cost(p))}${state.chosen === p.id ? " · Recommended" : ""}`
    : "Core only · Keep reserve";
const interval = (v) => (v ? `${fmt(v.low)}–${fmt(v.high)}` : "—");

function overview(p) {
  const c = state.core,
    spend = cost(c) + cost(p),
    free = state.limit - spend;
  $("budget").innerHTML =
    `<small>Five years · ${high() ? "Cost overruns" : "2025 euros"}</small>
 <h2>${money(spend)} <span>of €500M</span></h2>
 <div class="band"><i style="width:${(cost(c) * 100) / state.limit}%"></i><i style="width:${(cost(p) * 100) / state.limit}%"></i></div>
 <div class="balances">${[
   [cost(c), "Repriced core"],
   [cost(p), "Extension"],
   [free, free < 0 ? "Over budget" : "Uncommitted"],
 ]
   .map(([v, label]) => `<div><b>${money(v)}</b><span>${label}</span></div>`)
   .join("")}</div>
 <p>${money(cap(c) + cap(p))} upfront + ${money(op(c) + op(p), 2)} per year</p>`;
  const hasTest = !!(p.id ? p.validation : c.validation);
  const before = hasTest ? c.validation.mean : c.results.base?.hours;
  const ext = p.id ? (hasTest ? p.validation.mean : p.results.base?.hours) : 0;
  const total = (before || 0) + (ext || 0);
  const bar = (label, x, cls) =>
    `<div class="row"><span>${label}</span><div class="meter ${cls}"><i style="width:${Math.max(0, ((x || 0) / Math.max(1, Math.abs(total), Math.abs(before || 0))) * 100)}%"></i></div><b>${x == null ? "—" : fmt(x)}</b></div>`;
  const measure = p.id ? p.total_validation : c.validation;
  $("impact").innerHTML =
    `<small>${hasTest ? `Mean of ${measure.n} stress tests` : "Training Monday"} · vs unchanged</small>
 <h2>${before == null || ext == null ? "…" : fmt(total)} <span>passenger-hours saved / day</span></h2>
 ${bar("Core plan", before, "")}${bar("Extension", ext, "add")}
 <p>${hasTest ? `95% interval for the simulated mean · ${interval(measure)} h` : "Preliminary estimate. No held-out average available."}</p>`;
  let alert = free < 0 || cost(p) > state.topup;
  $("decision").className = alert ? "warning" : "";
  let message = alert
    ? "This selection exceeds the budget in this cost case."
    : p.id === 0
      ? "Reserve the full extension allowance."
      : p.id === state.chosen
        ? "Recommended after validation."
        : p.high > state.high_cap
          ? "Above the overrun limit."
          : p.validation
            ? passed(p)
              ? "Also passes the safeguards."
              : "Does not pass validation."
            : "Awaiting validation or outside the shortlist.";
  if (c.validation && !c.validation.passes)
    message = "Core plan failed validation. Do not commit.";
  const buffer = state.topup - cost(p);
  $("decision").innerHTML =
    `<b>${message}</b> ${money(Math.abs(buffer), 2)} ${buffer < 0 ? "over" : "left in"} the €152M extension allowance. ${high() ? "Capital +20%, running costs +15%." : "The difference between €348M and the repriced core stays in reserve."}`;
}

function link(k) {
  const [name, , href] = state.sources[k];
  return `<a href="${esc(href)}" target="_blank" rel="noopener">${esc(name)} ↗</a>`;
}
function breakdown(x) {
  const civil = x.kind === "priority";
  const days = state.volumes[x.route];
  const rows = Object.entries(days).map(([d, v]) => {
    const a = v[x.kind === "frequency" ? "extra" : "scheduled"];
    return `${d} · ${a.runs} runs · ${fmt(a.km)} km × ${state.calendar[d]} days`;
  });
  return `<tr class="breakdown"><td colspan="5"><b>${esc(x.ends.join(" – "))}</b> · ${esc(x.route)}
 <p>${fmt(x.units, civil ? 3 : 0)} ${x.unit} × €${fmt(x.capital_rate, 2)} upfront. ${fmt(x.basis, civil ? 3 : 0)} ${civil ? "corridor" : "service"} km × €${fmt(x.operating_rate, 3)} annually. Rates shown before overruns.</p>
 <p>${rows.join("<br>")}</p>
 ${state.screen[x.id] != null ? `<p>Monday gain when added alone to the core · ${gain(state.screen[x.id])} passenger-hours. Other changes may affect this gain.</p>` : ""}<p>${x.sources.map(link).join(" &nbsp; · &nbsp; ")}</p></td></tr>`;
}
function listProjects(pack) {
  const items = picks(pack.ids);
  return (
    `<div class="totals">${chip(money(cap(pack), 2) + " upfront")}${chip(money(op(pack), 2) + " / year")}${chip(money(cost(pack), 2) + " over five years")}</div>` +
    table(
      ["Line", "Intervention", "Quantity", "Annual cost", "Five years"],
      items.map(
        (x) =>
          row([
            `<button class="link" data-line="${esc(x.id)}" aria-expanded="${x.id === detail}">${esc(x.line)} ${x.id === detail ? "−" : "+"}</button>`,
            esc(x.detail),
            `${x.units} ${x.unit}`,
            money(op(x), 2),
            `<b>${money(cost(x), 2)}</b>`,
          ]) + (detail === x.id ? breakdown(x) : ""),
      ),
    )
  );
}
function projects(p) {
  const items = picks(p.ids);
  const lines = (kind) => items.filter((x) => x.kind === kind).length;
  const text = [
    [lines("capacity"), "capacity upgrades"],
    [lines("frequency"), "frequency upgrades"],
    [lines("priority"), "priority corridors"],
  ]
    .filter((a) => a[0])
    .map((a) => a.join(" "))
    .join(" · ");
  return p.id
    ? `<h3>Extension #${p.id} · ${p.agent}</h3><p>${text}. Select a line for quantities and sources.</p>${listProjects(p)}
 <details><summary>Original nine projects · ${money(cost(state.core), 2)}</summary>${listProjects(state.core)}</details>`
    : `<h3>The original nine projects</h3><p>Unchanged service specification. Select a line to inspect its price.</p>${listProjects(state.core)}`;
}
function tests(p) {
  const cases = state.cases.filter(
    (x) => state.core.results[x.id] && (!p.id || p.results[x.id]),
  );
  const c =
    cases.find((x) => x.id === scenario) ||
    cases.find((x) => x.hold) ||
    cases[0];
  if (!c) return "Waiting for paired replays.";
  const base = state.core.results[c.id],
    ext = p.results[c.id],
    combined = p.combined[c.id];
  const results = [base, ext, combined];
  const held = state.cases.filter((test) => test.hold);
  const performance = (obj, label) => {
    if (!obj.validation) return "";
    const wins = held.filter((test) => obj.results[test.id].hours > 0).length;
    return chip(
      label +
        " · " +
        wins +
        "/" +
        held.length +
        " positive days · " +
        (obj.validation.passes ? "passed" : "failed"),
    );
  };
  const metrics = [
    ["Passenger-hours saved", "hours"],
    ["Paris residents · h", "paris"],
    ["Suburban residents · h", "suburbs"],
    ["Waiting hours avoided", "waiting"],
    ["Faster journeys", "faster"],
    ["Slower journeys", "slower"],
    ["Newly served", "gained"],
    ["Newly unserved", "lost"],
    ["Denied boarding¹", "denied"],
    ["Missed transfers¹", "missed"],
    ["Crowded journeys¹", "crowded"],
    ["Unserved¹", "unserved"],
  ];
  const compare = metrics.map(([name, k]) =>
    row([
      name,
      ...results.map((r) =>
        !r
          ? "—"
          : Array.isArray(r[k])
            ? r[k].map((n) => fmt(n)).join(" → ")
            : ["hours", "paris", "suburbs", "waiting"].includes(k)
              ? gain(r[k])
              : fmt(r[k]),
      ),
    ]),
  );
  return `<div class="row"><h3 class="grow">Paired journeys</h3><select id="case" aria-label="Scenario">${cases.map((x) => `<option value="${x.id}" ${x.id === c.id ? "selected" : ""}>${x.label} · ${x.hold ? "Held out" : "Training"}</option>`).join("")}</select></div>
 <div class="totals">${performance(state.core, "Core")}${performance(p, "Extension")}</div>
 <p>${c.date} · ${fmt(base.requests)} trips · ${c.shuffle ? "resampled cohort" : c.share * 100 + "% of cohort"} · +${c.growth}% suburban demand · bus times +${c.rain}% · +${c.buffer}s transfers · rail capacity −${c.loss}%</p>
 ${table(["Measure", "Core vs unchanged", "Extra vs core", "Combined vs unchanged"], compare)}
 <p>¹ Journeys before → after. Crowding starts at 90% load. Joint outcomes are recorded on held-out days. The same traveler can be affected on both legs.</p>
 <div class="note">Unserved journeys count as four hours. ${ext ? `At three or five hours, the extra gain becomes ${fmt(ext.penalties[0])} or ${fmt(ext.penalties[2])} passenger-hours.` : ""} Waiting is included in journey time.</div>
 <h3>All tests · passenger-hours saved</h3>${table(
   ["Service day", "Group", "Core", "Increment", "Together"],
   cases.map((x) => {
     const y = state.core.results[x.id],
       z = p.results[x.id];
     return row(
       [
         `<button class="link" data-case="${x.id}">${x.label}</button>`,
         x.hold ? "Held out" : "Training",
         gain(y.hours),
         gain(z?.hours),
         gain(y.hours + (z?.hours || 0)),
       ],
       x === c ? "sel" : "",
     );
   }),
 )}`;
}
function search(p) {
  const trials = ranking();
  const finalists = trials.filter((x) => state.shortlist.includes(x.id));
  const recommended = trials.find((x) => x.id === state.chosen);
  const relative = (x) => {
    if (!x.validation || !recommended || x.id === recommended.id) return "—";
    const changes = state.cases
      .filter((c) => c.id.startsWith("draw"))
      .map((c) => x.results[c.id].hours - recommended.results[c.id].hours);
    const wins = changes.filter((v) => v > 0).length;
    return (
      gain(x.validation.mean - recommended.validation.mean) +
      span(wins + "/" + changes.length + " ahead")
    );
  };
  const label = (x) =>
    `<button class="link" data-pick="${x.id}">#${x.id} · ${x.agent}</button>${state.chosen === x.id ? '<span class="tag">Recommended</span>' : ""}`;
  const panel = finalists.length
    ? `<h3>Locked finalists</h3><p>Ranked before validation. Stress gains are incremental to the nine-project plan. Wins count improvements over that plan. The next column compares packages on the same draws.</p>${table(
        [
          "Extension",
          "Central",
          "Overrun",
          "Mean h",
          "95% interval",
          "Wins",
          "vs recommended · h",
          "Decision",
        ],
        finalists.map((x) =>
          row(
            [
              label(x),
              money(x.cost, 2),
              money(x.high, 2),
              gain(x.validation?.mean),
              interval(x.validation),
              x.validation ? x.validation.wins + "/" + x.validation.n : "—",
              relative(x),
              x.high > state.high_cap
                ? "Overrun risk"
                : !x.validation
                  ? "Testing"
                  : passed(x)
                    ? "Passed"
                    : "Failed",
            ],
            x.id === p.id ? "sel" : "",
          ),
        ),
      )}
 <div class="note">${recommended ? `#${recommended.id} ranks highest in training among packages that pass both cost and commute checks. ` : ""}The overrun limit applies to the extension and the whole programme. The agents can leave money unspent.</div>`
    : "";
  const singles = Object.entries(state.screen)
    .sort((a, b) => b[1] - a[1])
    .map(([id, h]) => {
      const x = state.library[id];
      return row([esc(x.line), esc(x.detail), money(cost(x), 2), gain(h)]);
    });
  return (
    panel +
    `<h3>Portfolio search · ${trials.length} combinations</h3><p>Early packages use gains from individual trials. Later rounds learn from joint simulations. Higher scores reward average and worst-case time savings across three training days.</p>
 ${table(
   [
     "Extension",
     "Round",
     "Price basis",
     "Changes",
     "Five years",
     "Forecast",
     "Score",
     "Lowest gain",
   ],
   trials.map((x) =>
     row(
       [
         label(x),
         x.round,
         x.pricing === "high" || x.agent === "Reserve" ? "Overrun" : "Central",
         x.ids.length,
         money(cost(x), 2),
         gain(x.prediction),
         gain(x.score),
         gain(x.worst),
       ],
       x.id === p.id ? "sel" : "",
     ),
   ),
 )}
 <details><summary>Individual tests · ${singles.length} additions</summary><p>Incremental Monday hours when each project runs alone alongside the core. Effects can overlap.</p>${table(["Line", "Change", "Five years", "Hours"], singles)}</details>`
  );
}
function coverage() {
  if (!state.coverage) return "";
  const rows = Object.entries(state.coverage).map(([day, v]) =>
    row([
      day,
      v.reference,
      fmt(v.runs),
      fmt(v.reference_runs),
      fmt(v.buses),
      fmt(v.reference_buses),
    ]),
  );
  return `<details><summary>Timetable coverage · ${rows.length} days checked</summary>
  <p>Each test day needs service on all study lines running on the reference day and at least 95% of the reference trip counts for buses and for the full network. Counts include all daily scheduled runs.</p>
  ${table(["Test day", "Reference", "All runs", "Reference runs", "Buses", "Reference buses"], rows)}</details>`;
}
function prices() {
  return `<h3>How the agents price a project</h3>
 <p>Constant 2025 euros. Upfront spending plus five years of incremental operations, with no discounting or fare offsets. General inflation index by year · ${Object.entries(
   state.cpi,
 )
   .map(([y, x]) => y + " = " + x)
   .join(", ")}.</p>
 <div class="note">Screening estimates. Check depot space, vehicle compatibility, station lengths, crew availability, land, utilities and timetable feasibility before committing capital.</div>
 <p>Fleet counts use peak overlapping trips plus ${state.layover / 60} minutes to turn around and ${state.reserve * 100}% spares. Annual service uses one Tuesday, Saturday and Sunday weighted by 261, 52 and 52 days. Distances follow timetable shapes. Extra service counts only the inserted runs.</p>
 <p>Larger buses replace the full scheduled fleet. Assume a 15% running cost premium with the same drivers. Additional departures pay the full per-km rate. Bus priority prices dedicated lanes across the longest observed run, including annual upkeep. Its modeled 12% running time reduction is a scenario assumption.</p>
 <p>Line R uses 11 trainset equivalents for 25% more capacity on a 42-unit fleet, plus 25% of regional energy and maintenance per km. Tram capacity uses a quarter of peak stock and a 7.5% operating premium. T2 counts paired units. These are capacity equivalents. No platform lengthening or new rail paths are funded.</p>
 <p>These benchmarks cover buses, trams and the original line R change. New stations, metro and other heavy rail designs need separate cost studies. Agents do not assign zero cost to them.</p>
 <h3>Published benchmarks</h3>${Object.entries(state.sources)
   .map(
     ([k, [, info]]) =>
       `<div class="source">${link(k)}<p>${esc(info)}</p></div>`,
   )
   .join("")}
 ${coverage()}
 <h3>Validation rule</h3>
 <p>Use the same commuter and return trip draws across branches. Freeze finalists before three challenge days and ${state.options.repeats} resampled disruptions. Require nonnegative hours in Paris and the suburbs in every held-out case, plus a positive lower bound on the stress mean. Intervals describe simulated variability under these assumptions. They do not measure uncertainty in real outcomes.</p>`;
}
function render() {
  const s = state;
  $("study").hidden = !s?.library;
  if (!s?.library) return;
  const trials = ranking();
  const pick = selected ?? s.chosen ?? trials[0]?.id ?? 0;
  const p = trials.find((x) => x.id === pick) || empty;
  const items = [
    ...trials.filter((x) => s.shortlist.includes(x.id)),
    empty,
    ...trials.filter((x) => !s.shortlist.includes(x.id)),
  ];
  $("package").innerHTML = items
    .map(
      (x) =>
        `<option value="${x.id}" ${x.id === p.id ? "selected" : ""}>${optionName(x)}</option>`,
    )
    .join("");
  $("status").textContent =
    `${s.completed} comparisons · ${s.shortlist.length} finalists · ${s.status}`;
  overview(p);
  document
    .querySelectorAll("nav button")
    .forEach((b) => b.classList.toggle("on", tab === b.dataset.tab));
  const opened =
    $("content").dataset.tab === tab &&
    $("content").querySelector("details")?.open;
  $("content").dataset.tab = tab;
  $("content").innerHTML = { projects, tests, search, prices }[tab](p);
  const section = $("content").querySelector("details");
  if (section && opened) section.open = true;
  const mark = $("case");
  if (mark)
    mark.onchange = () => {
      scenario = mark.value;
      render();
    };
  $("meta").textContent =
    `Study ${s.id} · seed ${s.options.seed} · paired AM and PM journeys · fixed route choices · synthetic demand · four-hour penalty for unserved journeys.${snapshot ? " Saved report." : ""}`;
}
function pick(id) {
  selected = Number(id);
  detail = "";
  render();
}
$("package").onchange = (e) => pick(e.target.value);
$("overrun").onchange = render;
document.addEventListener("click", (e) => {
  const x = e.target.closest("button")?.dataset;
  if (!x) return;
  if (x.tab) {
    tab = x.tab;
    detail = "";
    render();
  }
  if (x.line) {
    detail = x.line === detail ? "" : x.line;
    render();
  }
  if (x.case) {
    scenario = x.case;
    render();
    $("content").scrollIntoView();
  }
  if (x.pick) {
    tab = "projects";
    pick(x.pick);
    $("budget").scrollIntoView({ block: "center" });
  }
});
async function poll() {
  if (polling) return;
  polling = true;
  const params = new URLSearchParams({ since: token, id: study });
  try {
    const res = await fetch("/investment-data?" + params),
      data = await res.json();
    if (!res.ok) throw Error(data.error || "Could not read study");
    if (params.get("id") !== study) return;
    $("start").disabled = data.busy;
    if (data.unchanged) return;
    if (data.run?.id !== state?.id) {
      selected = null;
      detail = "";
      tab = "projects";
      scenario = "";
    }
    state = data.run;
    token = state ? `${state.id}/${state.revision}/${state.status}` : "";
    $("archive").hidden = data.runs.length < 2;
    $("archive").innerHTML = data.runs
      .map(
        (x) =>
          `<option ${state?.id === x ? "selected" : ""}>${esc(x)}</option>`,
      )
      .join("");
    $("notice").textContent = !state
      ? "Start a validation to measure costs and screen additional projects."
      : state.status === "complete"
        ? ""
        : state.status + " · " + state.message;
    render();
  } catch (e) {
    $("notice").textContent = e.message;
    token = "";
  } finally {
    polling = false;
  }
}
if (snapshot) {
  state = snapshot;
  $("notice").textContent = "";
  document
    .querySelectorAll("header a")
    .forEach(
      (a) => (a.href = "http://127.0.0.1:8765" + a.getAttribute("href")),
    );
  render();
} else {
  $("start").hidden = false;
  $("start").onclick = () => {
    $("seed").value = 10000 + Math.floor(Math.random() * 9990000);
    $("rerun").showModal();
  };
  $("cancel").onclick = () => $("rerun").close();
  $("settings").onsubmit = async (e) => {
    e.preventDefault();
    $("rerun").close();
    $("start").disabled = true;
    try {
      const res = await fetch("/control-action", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          action: "invest",
          seed: Number($("seed").value),
        }),
      });
      if (!res.ok) throw Error((await res.json()).error);
      study = "";
      token = "";
      $("notice").textContent = "Starting a new validation…";
    } catch (error) {
      $("notice").textContent = error.message;
      $("start").disabled = false;
    }
  };
  $("archive").onchange = (e) => {
    study = e.target.value;
    token = "";
    poll();
  };
  poll();
  setInterval(poll, 2000);
}
