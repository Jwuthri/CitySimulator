"""Import one upcoming home match from football-data.org into Tidehaven."""
import argparse
import datetime as dt
import json
import os
from pathlib import Path
from urllib.request import Request, urlopen

DEFAULT = Path.home() / "Library/Application Support/Harbor Works/Tidehaven/fixture.json"


def upcoming(data, team, now):
    for game in sorted(data["matches"], key=lambda m: m["utcDate"]):
        if game["status"] not in ("TIMED", "SCHEDULED") or game["homeTeam"]["id"] != team:
            continue
        start = dt.datetime.fromisoformat(game["utcDate"].replace("Z", "+00:00")).astimezone()
        if start <= now:
            continue
        def label(side):
            club = game[side + "Team"]
            name = club.get("shortName") or club.get("name") or club.get("tla")
            if not name:
                raise ValueError("Fixture teams have not been confirmed")
            return (club.get("tla") if len(name) > 10 and club.get("tla") else name)[:12]
        local = start.hour * 60 + start.minute
        # Avoid cross-midnight return trips in the city calendar.
        minute = local if 540 <= local <= 1200 else 1080
        print(f"Real kickoff {start:%Y-%m-%d %H:%M %Z}. City kickoff {minute//60:02}:{minute%60:02}.")
        return dict(home=label("home"), away=label("away"), minute=minute, date=str(start.date()))
    raise ValueError("No upcoming home match found in the response")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("team", type=int, help="football-data.org team ID")
    parser.add_argument("--file", type=Path, help="read a saved API response offline")
    parser.add_argument("--output", type=Path, default=DEFAULT)
    args = parser.parse_args()
    now = dt.datetime.now(dt.timezone.utc)
    try:
        if args.file:
            data = json.loads(args.file.read_text())
        else:
            token = os.getenv("FOOTBALL_DATA_TOKEN")
            if not token:
                parser.error("Set FOOTBALL_DATA_TOKEN or pass --file")
            url = (f"https://api.football-data.org/v4/teams/{args.team}/matches"
                   f"?dateFrom={now.date()}&dateTo={(now + dt.timedelta(days=90)).date()}")
            with urlopen(Request(url, headers={"X-Auth-Token": token}), timeout=15) as response:
                data = json.load(response)
        event = upcoming(data, args.team, now)
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(event), encoding="utf-8")
        print(f"{event['home']} v {event['away']} saved to {args.output}")
    except (OSError, ValueError, KeyError, TypeError) as exc:
        parser.error(str(exc))


if __name__ == "__main__":
    main()
