"use strict";
const $ = (s) => document.querySelector(s);
let data,
  split = "test",
  key = "paris";
const labels = {
  paris: "Paris counts",
  suburbs: "Suburban counts",
  congestion: "Paris congestion",
  bus: "Bus travel time",
};
const fmt = (x) => Math.round(x).toLocaleString("en-US"),
  pct = (x) => (x * 100).toFixed(1) + "%",
  dec = (v) => v.toFixed(1);
const esc = (s) =>
  String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
const pair = (name, value) => '<div class="pair"><span>' + name + "</span><b>" + value + "</b></div>";
const title = (s) => "<h2>" + s + "</h2>";
const paragraph = (s) => "<p>" + s + "</p>";
const table = (names, rows) =>
  '<div class="scroll"><table><thead><tr>' +
  names.map((x) => "<th>" + x + "</th>").join("") +
  "</tr></thead><tbody>" +
  rows.join("") +
  "</tbody></table></div>";
const row = (items, win = false) =>
  '<tr class="' + (win ? "winner" : "") + '">' + items.map((x) => "<td>" + x + "</td>").join("") + "</tr>";
const hour = (h) => String(h).padStart(2, "0") + ":00";
const mean = (a) => a.reduce((x, y) => x + y, 0) / a.length;
const legend =
  '<div class="legend"><span><i class="actual"></i>Observed</span><span><i class="before"></i>Original</span><span><i class="after"></i>Fitted</span></div>';
function plot(rows, format) {
  const max = Math.max(...rows.flatMap((r) => r.slice(1)), 0.01);
  return (
    legend +
    '<div class="plot">' +
    rows
      .map(
        ([label, ...values]) =>
          '<div class="series"><b>' +
          esc(label) +
          '</b><div class="bars">' +
          values
            .map(
              (x, i) =>
                '<div class="bar ' +
                ["actual", "before", "after"][i] +
                '" style="width:' +
                (x * 100) / max +
                '%"><span>' +
                format(x) +
                "</span></div>",
            )
            .join("") +
          "</div></div>",
      )
      .join("") +
    "</div>"
  );
}
function score(name, s) {
  if (name === "bus") return [s.mae, s.mae.toFixed(2) + " min"];
  if (name === "congestion") return [s.rmse ** 2, (s.rmse ** 2).toFixed(5)];
  return [s.wape, pct(s.wape)];
}
function refresh() {
  const scores = data.scores[split],
    s = scores[key];
  $("#status").textContent =
    (split === "test"
      ? "Independent sites, later Paris mornings and reserved bus lines"
      : "Observations used for tuning") + " · Lower error is better. Select a metric to inspect it.";
  $("#cards").innerHTML = Object.keys(labels)
    .map((k) => {
      const [prev, old] = score(k, scores[k].before),
        [cur, now] = score(k, scores[k].after);
      return (
        '<button data-k="' +
        k +
        '" class="' +
        (k === key ? "active" : "") +
        '"><small>' +
        (k === "bus" && !data.bus.direct ? "Bus time proxy" : labels[k]) +
        "</small><b>" +
        now +
        "</b><span>" +
        (k === "bus" ? "Mean absolute error" : k === "congestion" ? "Brier score" : "Weighted absolute error") +
        '</span><span><em class="' +
        (cur > prev ? "bad" : "") +
        '">' +
        (cur === prev ? "Unchanged" : cur < prev ? "↓ Improved" : "↑ Worse") +
        "</em> from " +
        old +
        "</span></button>"
      );
    })
    .join("");
  const count = key === "paris" || key === "suburbs",
    cong = key === "congestion",
    bus = key === "bus";
  const v = cong ? pct : bus ? dec : fmt;
  const values = (label, r) => [label, r.after.observed, r.before.predicted, r.after.predicted];
  let heading, copy, groups;
  if (bus) {
    heading = "Trip time by area";
    copy =
      "Mean duration in minutes. " +
      (data.bus.direct
        ? "Exact observed trips matched to timetable IDs."
        : "Airparif measured operating speeds converted to durations. Scheduled peers have similar distance in the same area. Routes are anonymous.");
    groups = ["Paris", "Inner", "Outer"].flatMap((name, i) => {
      const a = data.bus.rows.filter((x) => x.ring === i && x.split === split);
      return a.length ? [[name, ...["observed", "before", "after"].map((k) => mean(a.map((x) => x[k])))]] : [];
    });
  } else if (key === "suburbs") {
    heading = "Morning traffic by department";
    copy =
      "Mean vehicles per directional counter during the assumed 06:00–10:00 peak. DRIEAT surveys from 2022–24.";
    groups = scores.departments.map((x) => values("Dept. " + x.department, x));
  } else {
    heading = cong ? "How often is traffic saturated?" : "Morning traffic in Paris";
    copy =
      (cong
        ? "Share of Paris sensor hours marked saturated or blocked, against mean predicted probability."
        : "Mean vehicles per counter in the hour starting at each time.") +
      " " +
      (split === "test" ? "24 Nov and 1 Dec 2026." : "Five Tuesdays in September and October 2026.");
    groups = scores.hourly.map((x) => values(hour(x.hour), x[cong ? "congestion" : "volumes"]));
  }
  $("#main").innerHTML = title(heading) + paragraph(copy) + plot(groups, v);
  const d = data.profile.params;
  $("#secondary").innerHTML =
    '<div class="row">' +
    title("Fit details") +
    '<span class="chip">' +
    fmt(s.after.n) +
    (bus ? " samples" : " readings") +
    "</span></div>" +
    pair("Observed mean", v(s.after.observed)) +
    pair("Original mean", v(s.before.predicted)) +
    pair("Fitted mean", v(s.after.predicted)) +
    (count ? pair("Mean absolute error", fmt(s.before.mae) + " → " + fmt(s.after.mae)) : "") +
    (cong
      ? paragraph(
          "The Brier score is the mean squared error of predicted congestion probabilities. A small increase indicates a slightly worse fit.",
        )
      : "") +
    "<h3>Fitted parameters</h3>" +
    pair("Additional traffic", "+" + pct(d.extra)) +
    pair("Discharge capacity", "+" + pct(d.capacity - 1)) +
    pair("Bus time factors", data.profile.factors.map((x) => x.toFixed(3) + "×").join(" / ")) +
    paragraph(
      "Bus factors are ordered by Paris, inner and outer suburbs. Parameters are estimates from the training set.",
    );
  const lower = $("#lower");
  lower.hidden = false;
  if (bus) {
    lower.innerHTML =
      title("Bus timing references") +
      paragraph(
        data.bus.direct
          ? "Measured elapsed time in minutes."
          : "Each row represents a service variant. Travel time is derived from distance and speed, not a recorded stop-to-stop time for a current line. All variants of a line stay together.",
      ) +
      table(
        ["Study line", "Trip length", "Observed min", "Original min", "Fitted min", "Scheduled peers"],
        data.bus.rows
          .filter((x) => x.split === split)
          .map((r) =>
            row([
              esc(r.line) + (r.variant ? " · " + r.variant : ""),
              r.km ? dec(r.km) + " km" : "—",
              dec(r.observed),
              dec(r.before),
              dec(r.after),
              fmt(r.peers || 1),
            ]),
          ),
      );
  } else if (cong) {
    const m = data.expressways;
    lower.innerHTML =
      title("Regional expressway check") +
      paragraph(
        "Travel time relative to free flow, 06:00–10:00. The DiRIF values are approximate readings of the 2024 monthly chart. The model uses a single weekday and a different road selection, so this comparison is indicative only.",
      ) +
      plot([["Index", mean(m.months), m.before, m.after]], (x) => x.toFixed(2) + "×") +
      "<details><summary>Monthly observations</summary>" +
      table(
        ["2024", "Travel time index"],
        m.months.map((x, i) =>
          row([new Date(2024, i, 1).toLocaleString("en", { month: "long" }), x.toFixed(2) + "×"]),
        ),
      ) +
      "</details>";
  } else if (split === "test") sites();
  else lower.hidden = true;
}
function sites() {
  $("#lower").innerHTML =
    '<div class="row">' +
    title("Held-out counters") +
    '<input id="filter" placeholder="Street, department or ID" aria-label="Search counters"></div><p>Ordered by absolute error. Select a counter for individual readings and a link to its mapped direction.</p><div id="rows"></div>';
  const ordered = data.sites
    .filter((x) => (x.department === "75") === (key === "paris"))
    .sort((a, b) => Math.abs(b.means[0] - b.means[2]) - Math.abs(a.means[0] - a.means[2]));
  function show(q) {
    const list = ordered.filter((r) => [r.label, r.id, r.department].join(" ").toLowerCase().includes(q));
    $("#rows").innerHTML = list.length
      ? table(
          ["Counter", "Dept.", "Observed", "Original", "Fitted", "Bias", "Offset"],
          list.map((r) => {
            const [a, b, c] = r.means;
            return row([
              '<button class="inspect" data-site="' +
                data.sites.indexOf(r) +
                '">' +
                esc(r.label || r.id) +
                "</button> · " +
                esc(r.id),
              r.department,
              fmt(a),
              fmt(b),
              fmt(c),
              (c > a ? "+" : "") + fmt(c - a),
              r.gap + " m",
            ]);
          }),
        )
      : "No matching counter.";
  }
  show("");
  $("#filter").oninput = (e) => show(e.target.value.trim().toLowerCase());
}
function detail(r) {
  $("#place").textContent = r.label || r.id;
  $("#history").innerHTML =
    paragraph(
      esc(r.id) +
        " · " +
        r.gap +
        " m from the matched street. Select a time to locate the approach in the original experiment.",
    ) +
    table(
      ["Period", "Hour", "Vehicles", "Original", "Fitted", "Saturated", "Fitted risk"],
      r.values.map(([date, start, end, value, a, b, jam, risk]) =>
        row([
          esc(date),
          '<a href="/traffic?edge=' +
            r.edge +
            "&amp;slot=" +
            (start - 4) * 2 +
            '">' +
            hour(start) +
            "–" +
            hour(end) +
            " ↗</a>",
          fmt(value),
          fmt(a),
          fmt(b),
          jam === null ? "—" : jam ? "Yes" : "No",
          risk === null ? "—" : pct(risk),
        ]),
      ),
    ) +
    paragraph(
      r.department === "75"
        ? "The simulation repeats one weekday profile. Each date supplies independent observations for the same local hour."
        : "This survey reports a weekday morning total. Saturation labels are available only for Paris sensors.",
    );
  $("dialog").showModal();
}
function notes() {
  const d = data,
    c = d.coverage;
  $("#search").innerHTML =
    paragraph(
      "The search ranks full traffic replays by count error and congestion score. It penalizes long queues and large changes to discharge capacity. Uniform share is the fraction of additional trips spread from 05:00 to 11:00.",
    ) +
    table(
      [
        "Trial",
        "Extra trips",
        "Uniform share",
        "Capacity",
        "Paris error",
        "Suburban error",
        "95th percentile drive",
        "Score",
      ],
      d.trials.map((t, i) =>
        row(
          [
            i + 1 + (i === d.best ? " · Selected" : ""),
            pct(t.params.extra),
            pct(t.params.spread),
            pct(t.params.capacity),
            pct(t.city),
            pct(t.suburbs),
            dec(t.p95) + " min",
            t.score.toFixed(4),
          ],
          i === d.best,
        ),
      ),
    );
  $("#notes").innerHTML =
    paragraph(
      "The service day is " +
        esc(d.service) +
        ". All sensors in a reserved geographic block are excluded from training. The Paris evaluation also uses later dates. Weighted absolute error divides total absolute error by total observed traffic.",
    ) +
    paragraph(
      '<a href="https://opendata.paris.fr/explore/dataset/comptages-routiers-permanents/">Ville de Paris</a> · ' +
        fmt(c.paris_matched) +
        " of " +
        fmt(c.paris_sites) +
        " locations matched. Traffic state is a detector label. Its probability is estimated with a separate statistical model for each run. It is distinct from queue duration.",
    ) +
    paragraph(
      '<a href="https://www.data.gouv.fr/datasets/trafic-routier-moyen-journalier-des-vehicules-legers-et-poids-lourds-en-ile-de-france-2022-2024-1">DRIEAT</a> · ' +
        fmt(c.regional_matched) +
        " of " +
        fmt(c.regional_sites) +
        ' suburban records matched. Missing directions or weak road matches are excluded. <a href="' +
        esc(d.expressways.source) +
        '">DiRIF</a> provides a regional historical benchmark.',
    ) +
    paragraph(
      d.bus.direct
        ? "Local measured trips, grouped by route."
        : '<a href="' +
            esc(d.bus.source) +
            '">Airparif, figure 16</a> · 31 anonymized bus variants, measured over mixed hours. The comparison uses similar-length morning service from <a href="https://transport.data.gouv.fr/resources/80921">Île-de-France Mobilités</a>. Factors only add time to scheduled trips.',
    ) +
    paragraph(
      'Street geometry © <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>. Background paths are sampled from work trips. The model has no spillback or within-trip rerouting. These results describe a simulation and do not establish forecast accuracy.',
    );
  if (d.experiment) {
    const [a, b] = d.experiment;
    $("#experiment").innerHTML =
      "<details><summary>Impact of " +
      fmt(a.added_car_trips) +
      " extra cars · original vs fitted</summary>" +
      paragraph(
        "Each experiment compares the same travelers with and without the extra cars using its own background traffic.",
      ) +
      pair("Mean extra seconds per existing driver", dec(a.seconds) + " → " + dec(b.seconds)) +
      pair("Bus trips delayed ≥ 1 min by extra cars", fmt(a.late_trips) + " → " + fmt(b.late_trips)) +
      pair("Riders missing transfers before extra cars", fmt(a.before.missed) + " → " + fmt(b.before.missed)) +
      pair("Riders missing transfers with extra cars", fmt(a.after.missed) + " → " + fmt(b.after.missed)) +
      paragraph(
        "The bus timing adjustment can break tightly timed connections on plans built for the original schedule. Treat the transfer result as a sensitivity check.",
      ) +
      "</details>";
  }
}
document.addEventListener("click", (e) => {
  const b = e.target.closest("button");
  if (!b || !data) return;
  if (b.dataset.site !== undefined) {
    detail(data.sites[Number(b.dataset.site)]);
    return;
  }
  if (b.closest("dialog")) {
    $("dialog").close();
    return;
  }
  if (b.dataset.split) {
    split = b.dataset.split;
    document.querySelectorAll("[data-split]").forEach((x) => x.classList.toggle("active", x === b));
  }
  if (b.dataset.k) key = b.dataset.k;
  refresh();
});
fetch("/calibration-data")
  .then((x) => x.json())
  .then((x) => {
    if (x.error) throw new Error(x.error);
    data = x;
    refresh();
    notes();
  })
  .catch((e) => ($("#status").textContent = e.message));
