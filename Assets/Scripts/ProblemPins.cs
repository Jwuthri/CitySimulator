using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<(int lot, BuildingIssue issue, int amount)> problems = new();
        bool problemsDirty;
        static readonly string[] IssueTitles = {
            "No street access", "No power or water", "Power outage", "Water outage",
            "School at capacity", "Treatment delays", "Parking shortage", "Looking for work", "Short of staff"
        };
        static readonly int[] IssueIcons = { 1, 45, 6, 7, 8, 9, 42, 44, 19 };
        static Color IssueColor(BuildingIssue issue) => issue <= BuildingIssue.Water ? Rose : Gold;

        sealed class ProblemPin
        {
            public Vector2 point;
            public int lot, count, kinds;
            public BuildingIssue primary;
            public readonly int[] totals = new int[IssueTitles.Length];
            public readonly int[] amounts = new int[IssueTitles.Length];
        }

        readonly List<ProblemPin> pins = new();
        int[] pinCells = System.Array.Empty<int>();

        void ProblemPins()
        {
            if (Event.current.type != EventType.Repaint ||
                panel != Panel.None || tool != 0 || dockMenu >= 0 || typing || query != null || tourPlan != null) return;
            // Wait for today's parking assignments. At midnight the native tables
            // belong to the next day's jobs, so only replay an existing snapshot.
            if (problemsDirty)
            {
                if (midnightPending) return;
                sim.ReadProblems(problems, traffic.Parking.missedByAddress);
                problemsDirty = false;
            }
            if (problems.Count == 0) return;

            // Bucket by projected roof, so tilting the camera also groups distant rows.
            // Check neighboring cells to avoid overlapping badges across cell boundaries.
            float spacing = Lerp(54, 168, InverseLerp(155, 1050, distance));
            int columns = CeilToInt(W / spacing) + 2;
            int cells = columns * (CeilToInt(H / spacing) + 2);
            if (pinCells.Length < cells) pinCells = new int[cells];
            else System.Array.Clear(pinCells, 0, pinCells.Length);
            int used = 0;
            foreach (var p in problems)
            {
                var v = cam.WorldToScreenPoint(SearchPosition(p.lot));
                float x = v.x / scale, y = H - v.y / scale - 22;
                if (v.z <= 0 || x < 24 || x > W-49 || y < 112 || y > H-145) continue;
                var bounds = R(x-19,y-19,65,45);
                if (x < 210 && y > H-310) continue;
                bool covered = false;
                for (int h = 0; h < hitCount; h++)
                    if (hits[h].Overlaps(bounds)) { covered = true; break; }
                if (covered) continue;

                int cell = 1 + (int)(x / spacing) + (1 + (int)(y / spacing)) * columns;
                ProblemPin pin = null;
                for (int row = cell-columns; row <= cell+columns && pin == null; row += columns)
                for (int k = row-1; k <= row+1; k++)
                {
                    if (pinCells[k] == 0) continue;
                    var near = pins[pinCells[k]-1];
                    if (Abs(x-near.point.x) < spacing && Abs(y-near.point.y) < spacing) { pin = near; break; }
                }
                if (pin == null)
                {
                    if (pins.Count == used) pins.Add(new ProblemPin());
                    pin = pins[used++];
                    pinCells[cell] = used;
                    pin.point = new Vector2(x,y);
                    pin.lot = p.lot;
                    pin.count = pin.kinds = 0;
                    pin.primary = p.issue;
                    System.Array.Clear(pin.totals,0,pin.totals.Length);
                    System.Array.Clear(pin.amounts,0,pin.amounts.Length);
                }
                if (p.issue < pin.primary) pin.primary = p.issue;
                if (pin.totals[(int)p.issue]++ == 0) pin.kinds++;
                pin.amounts[(int)p.issue] += p.amount;
                pin.count++;
            }

            ProblemPin hovered = null;
            for (int i = 0; i < used; i++)
            {
                var pin = pins[i];
                float x = pin.point.x, y = pin.point.y;
                var color = IssueColor(pin.primary);
                float extra = pin.count == 1 ? 0 : pin.count < 10 ? 17 : pin.count < 100 ? 23 : 32;
                var r = R(x-16,y-16,32+extra,32);
                bool over = r.Contains(mouseUI);
                if (over) hovered = pin;
                Icon(37,x,y+17,15,Ink);
                Fill(r,Solid(0x102838),16);
                if (over) Outline(r,White,16);
                Fill(R(x-13,y-13,26,26),color,13);
                Icon(IssueIcons[(int)pin.primary],x,y,19,Ink);
                if (extra > 0) Txt(R(x+12,y-15,extra+1,30),pin.count > 999 ? "999+" : pin.count.ToString(),12,White,true,1);
            }
            if (hovered != null) ProblemTip(hovered);
        }

        void ProblemTip(ProblemPin pin)
        {
            bool single = pin.count == 1;
            const float width = 374;
            float row = Min(84,(H-290)/pin.kinds);
            float height = 46 + pin.kinds * row;
            float x = pin.point.x + (single ? 27 : 58);
            if (x + width > W-84) x = pin.point.x - width - 27;
            float y = Clamp(pin.point.y - 32, 100, H - height - 142);
            if (x < SearchBar.xMax + 8) y = Max(y,SearchBar.yMax + 8);
            var box = R(x,y,width,height);
            Fill(box,Solid(0x102838,249),14);
            Outline(box,Solid(0xd3eef6,146),14);
            string header = single ? LotTitle(pin.lot) + "   ·   " + Location(pin.lot) : $"{pin.count:N0} buildings nearby";
            Txt(R(x+17,y+5,width-34,30),header,13,Muted,true);
            y += 37;
            for (int i = 0; i < pin.totals.Length; i++)
            {
                int count = pin.totals[i];
                if (count == 0) continue;
                var kind = (BuildingIssue)i;
                var color = IssueColor(kind);
                Fill(R(x+16,y,width-32,1),Line);
                float line = row / 3;
                Icon(IssueIcons[i],x+26,y+line*.6f,20,color);
                Txt(R(x+45,y+line*.1f,252,line),IssueTitles[i],16,color,true);
                if (pin.kinds > 1) Txt(R(x+287,y+line*.1f,69,line),count.ToString("N0"),15,White,true,2);
                var (cause, fix) = ProblemAdvice(kind,single ? pin.lot : -1,pin.amounts[i]);
                Txt(R(x+17,y+line,340,line),cause,14,White);
                Txt(R(x+17,y+line*1.9f,340,line),fix,14,Mint,true);
                y += row;
            }
        }

        (string cause, string fix) ProblemAdvice(BuildingIssue issue, int lot, int amount)
        {
            // The passive HUD can repaint while the next day's native reports are being written.
            bool live = lot >= 0 && !midnightPending;
            switch (issue)
            {
                case BuildingIssue.Road:
                    return ("No street is within reach over dry land.", Remedy(Permit.Road,Kind.Empty));
                case BuildingIssue.Both:
                    return ("This grid cannot supply either utility.", Remedy(Permit.Both,Kind.Empty));
                case BuildingIssue.Power:
                case BuildingIssue.Water:
                    bool power = issue == BuildingIssue.Power;
                    string cause = power ? "Demand exceeds local power generation." : "Demand exceeds the local water supply.";
                    if (live)
                    {
                        sim.CapacityAt(lot,power ? Kind.Power : Kind.Water,out int used,out int supply);
                        cause = $"Local demand is {used:N0} units. Supply is {supply:N0}.";
                    }
                    return (cause, power ? "Connect a power plant to these streets." : "Add a water facility on this network.");
                case BuildingIssue.School:
                    return (amount == 1 ? "One pupil has no seat." : $"{amount:N0} pupils have no seats.",
                        live && sim.Report(lot).Crew.Vacancies > 0 ? "Hire teachers to open more classrooms." :
                        live && Catalog.Funding(tiles[lot])<100 ? "Raise the staff budget to hire more teachers." : "Expand the school or build one nearby.");
                case BuildingIssue.Clinic:
                    return (amount == 1 ? "One patient faces a harmful wait." : $"{amount:N0} patients face harmful waits.",
                        live && Catalog.Funding(tiles[lot])<100 ? "Raise the staff budget and cover more shifts." : "Staff more shifts or add a nearby clinic.");
                case BuildingIssue.Parking:
                    return (amount == 1 ? "One driver found no suitable space." : $"{amount:N0} drivers found no suitable space.",
                        "Add parking here or a public lot nearby.");
                case BuildingIssue.Jobs:
                    return (amount == 1 ? "One adult here has no job." : $"{amount:N0} adults here have no job.",
                        "Zone shops or industry on these streets.");
                case BuildingIssue.Staff:
                    return (lot < 0 ? $"Open positions across these sites   {amount:N0}" :
                        $"Open positions   {amount:N0} of {Catalog.JobCapacity(tiles[lot]):N0}",
                        live && sim.Report(lot).ManualHiring ? "Hire staff or switch to automatic hiring." : "Connect more homes to this network.");
                default: throw new System.ArgumentOutOfRangeException(nameof(issue));
            }
        }
    }
}
