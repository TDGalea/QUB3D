#!/usr/bin/env python3
"""QUB3D's global arcade leaderboard: a small HTTP service behind nginx (/api/), kept in SQLite.

  qub3d_scores.py serve                 run the service (systemd: qub3d-scores.service)
  qub3d_scores.py list [N]              the top N entries (default 30), every score, with ids
  qub3d_scores.py recent [N]            the latest N entries
  qub3d_scores.py delete ID [ID ...]    hide entries (they stay in the database, marked hidden)
  qub3d_scores.py restore ID [ID ...]   un-hide them
  qub3d_scores.py rejected [N]          the latest rejected submissions, with the reason

API
  GET  /api/scores?limit=10   best score per name, highest first: [{name, score, level, platform, date}]
  POST /api/scores            {id, name, score, level, duration (whole seconds), pieces, platform, version, sig}
                              -> {rank} (the name's place on the board after this score)

Only Python's standard library, so nothing to install. Settings come from the environment:
QUB3D_SCORES_DB (default /var/lib/qub3d-scores/scores.db), QUB3D_SCORES_KEY (path of the file
holding the signing key shared with the game builds), QUB3D_SCORES_PORT (default 8765),
QUB3D_BLOCKED (path of BlockedNames.txt).
Python 3.8 (Ubuntu 20.04) compatible.
"""
import hashlib
import hmac
import json
import os
import re
import sqlite3
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

DB = os.environ.get("QUB3D_SCORES_DB", "/var/lib/qub3d-scores/scores.db")
KEY_FILE = os.environ.get("QUB3D_SCORES_KEY", "/etc/qub3d-scores/key")
PORT = int(os.environ.get("QUB3D_SCORES_PORT", "8765"))
BLOCKED = os.environ.get("QUB3D_BLOCKED", os.path.join(os.path.dirname(os.path.abspath(__file__)), "BlockedNames.txt"))

# ---------------------------------------------------------------- the game's rules (GameMode.cs)

MAX_LEVEL = 16


def level_start_score(level):
    return sum(50 * k + 135 for k in range(1, level))


def level_for_score(score):
    level = 1
    while level < MAX_LEVEL and score >= level_start_score(level + 1):
        level += 1
    return level


# How fast a real game can score. Each clear takes the best part of a second to play out and is
# worth 150 points per cube group (times its chain step), so these are generous: they're there to
# catch the impossible, not the lucky. Tune from `rejected` if real games are ever caught.
MAX_POINTS_PER_SECOND = 150
MAX_POINTS_PER_PIECE = 1000
SLACK = 1000
MAX_SCORE = 10000000
PLATFORMS = {"ANDROID", "FIRE TV", "MAC", "WINDOWS", "LINUX", "WEB", "EDITOR"}


def implausible(score, level, duration, pieces):
    """Why a score can't be real, or None."""
    if score <= 0 or score > MAX_SCORE:
        return "score out of range"
    if score % 50:
        return "score not a multiple of 50"
    if level != level_for_score(score):
        return "level %d doesn't match score (expected %d)" % (level, level_for_score(score))
    if duration <= 0 or pieces <= 0:
        return "no play recorded"
    if score > MAX_POINTS_PER_SECOND * duration + SLACK:
        return "too fast: %d points in %.0f s" % (score, duration)
    if score > MAX_POINTS_PER_PIECE * pieces + SLACK:
        return "too many points for %d pieces" % pieces
    return None


# ---------------------------------------------------------------- names

LOOKALIKE = str.maketrans("0134578", "OIEASTB")


def load_blocked():
    part, whole = [], set()
    try:
        with open(BLOCKED, encoding="utf-8") as f:
            for line in f:
                bits = line.split()
                if len(bits) == 2 and bits[0] in ("part", "whole"):
                    (part.append if bits[0] == "part" else whole.add)(bits[1].upper())
    except OSError as e:
        print("blocked names unavailable: %s" % e, file=sys.stderr, flush=True)
    return part, whole


BLOCKED_PART, BLOCKED_WHOLE = load_blocked()


def name_problem(name):
    if not re.fullmatch(r"[A-Z0-9 ]{1,5}", name) or not name.strip():
        return "bad name"
    squashed = name.replace(" ", "")
    # Digits read as letters (SH1T), and digits left out (F4CK -> FCK).
    for plain in (squashed.translate(LOOKALIKE), re.sub(r"[0-9]", "", squashed)):
        if plain in BLOCKED_WHOLE or any(w in plain for w in BLOCKED_PART):
            return "name not allowed"
    return None


# ---------------------------------------------------------------- storage

_local = threading.local()


def db():
    c = getattr(_local, "db", None)
    if c is None:
        c = sqlite3.connect(DB, timeout=10)
        c.row_factory = sqlite3.Row
        c.execute("PRAGMA journal_mode=WAL")
        _local.db = c
    return c


def init_db():
    os.makedirs(os.path.dirname(DB), exist_ok=True)
    with db() as c:
        c.executescript("""
            CREATE TABLE IF NOT EXISTS scores (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, score INTEGER NOT NULL, level INTEGER NOT NULL,
                duration REAL NOT NULL, pieces INTEGER NOT NULL, platform TEXT NOT NULL, version TEXT NOT NULL,
                created INTEGER NOT NULL, hidden INTEGER NOT NULL DEFAULT 0);
            CREATE INDEX IF NOT EXISTS scores_rank ON scores (hidden, score DESC);
            CREATE TABLE IF NOT EXISTS rejected (
                created INTEGER NOT NULL, reason TEXT NOT NULL, body TEXT NOT NULL);
        """)


# The best score per name (a name's later equal score doesn't displace its first).
BOARD_SQL = """
    SELECT name, score, level, platform, created FROM (
        SELECT name, score, level, platform, created,
               ROW_NUMBER() OVER (PARTITION BY name ORDER BY score DESC, created ASC) AS n
        FROM scores WHERE hidden = 0)
    WHERE n = 1 ORDER BY score DESC, created ASC LIMIT ?"""


def board(limit):
    return [{"name": r["name"], "score": r["score"], "level": r["level"], "platform": r["platform"],
             "date": time.strftime("%Y-%m-%d", time.gmtime(r["created"]))}
            for r in db().execute(BOARD_SQL, (limit,))]


def rank_of(name):
    best = db().execute("SELECT MAX(score) FROM scores WHERE hidden = 0 AND name = ?", (name,)).fetchone()[0]
    if best is None:
        return 0
    ahead = db().execute("""SELECT COUNT(*) FROM (SELECT name, MAX(score) AS s FROM scores WHERE hidden = 0
                            GROUP BY name) WHERE s > ?""", (best,)).fetchone()[0]
    return ahead + 1


def reject(reason, body):
    print("rejected: %s: %s" % (reason, body), flush=True)
    with db() as c:
        c.execute("INSERT INTO rejected VALUES (?, ?, ?)", (int(time.time()), reason, body[:500]))
        c.execute("DELETE FROM rejected WHERE rowid NOT IN (SELECT rowid FROM rejected ORDER BY created DESC LIMIT 1000)")


# ---------------------------------------------------------------- signing

def load_key():
    try:
        with open(KEY_FILE, "rb") as f:
            return f.read().strip()
    except OSError as e:
        print("signing key unavailable: %s" % e, file=sys.stderr, flush=True)
        return None


KEY = None


def signed_text(d):
    # Must match GlobalScores.cs.
    return "%s|%s|%d|%d|%d|%d|%s|%s" % (d["id"], d["name"], d["score"], d["level"],
                                        d["duration"], d["pieces"], d["platform"], d["version"])


# ---------------------------------------------------------------- rate limit (per address, memory only)

_recent = {}
_recent_lock = threading.Lock()
PER_MINUTE = 10


def too_often(addr):
    now = time.time()
    with _recent_lock:
        times = [t for t in _recent.get(addr, []) if now - t < 60]
        times.append(now)
        _recent[addr] = times
        if len(_recent) > 10000:
            for a in [a for a, ts in _recent.items() if now - ts[-1] > 60]:
                del _recent[a]
        return len(times) > PER_MINUTE


# ---------------------------------------------------------------- HTTP

class Handler(BaseHTTPRequestHandler):
    server_version = "qub3d-scores"

    def log_message(self, fmt, *args):
        pass                                                # nginx keeps the access log

    def reply(self, code, obj):
        body = json.dumps(obj).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-cache")
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        u = urlparse(self.path)
        if u.path != "/api/scores":
            return self.reply(404, {"error": "not found"})
        try:
            limit = max(1, min(100, int(parse_qs(u.query).get("limit", ["10"])[0])))
        except ValueError:
            limit = 10
        self.reply(200, board(limit))

    def do_POST(self):
        if urlparse(self.path).path != "/api/scores":
            return self.reply(404, {"error": "not found"})
        addr = self.headers.get("X-Real-IP") or self.client_address[0]
        if too_often(addr):
            return self.reply(429, {"error": "too many submissions"})
        length = int(self.headers.get("Content-Length") or 0)
        if length <= 0 or length > 2000:
            return self.reply(400, {"error": "bad request"})
        raw = self.rfile.read(length).decode("utf-8", "replace")
        try:
            d = json.loads(raw)
            d = {"id": str(d["id"])[:40], "name": str(d["name"]).upper()[:5], "score": int(d["score"]),
                 "level": int(d["level"]), "duration": int(d["duration"]), "pieces": int(d["pieces"]),
                 "platform": str(d["platform"]).upper()[:10], "version": str(d["version"])[:10],
                 "sig": str(d["sig"])}
        except (ValueError, KeyError, TypeError):
            return self.reply(400, {"error": "bad request"})
        if not re.fullmatch(r"[A-Za-z0-9-]{8,40}", d["id"]):
            return self.reply(400, {"error": "bad request"})
        if KEY is None or not hmac.compare_digest(
                hmac.new(KEY, signed_text(d).encode(), hashlib.sha256).hexdigest(), d["sig"].lower()):
            reject("bad signature", raw)
            return self.reply(403, {"error": "rejected"})
        # A retry of one already taken: same answer as before.
        if db().execute("SELECT 1 FROM scores WHERE id = ?", (d["id"],)).fetchone():
            return self.reply(200, {"rank": rank_of(d["name"])})
        problem = name_problem(d["name"])
        if problem:
            reject(problem, raw)
            return self.reply(422, {"error": problem})
        if d["platform"] not in PLATFORMS:
            d["platform"] = "OTHER"
        why = implausible(d["score"], d["level"], d["duration"], d["pieces"])
        if why:
            reject(why, raw)
            return self.reply(422, {"error": "rejected"})
        with db() as c:
            c.execute("INSERT INTO scores (id, name, score, level, duration, pieces, platform, version, created) "
                      "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
                      (d["id"], d["name"], d["score"], d["level"], d["duration"], d["pieces"], d["platform"],
                       d["version"], int(time.time())))
        self.reply(200, {"rank": rank_of(d["name"])})


# ---------------------------------------------------------------- admin

def show(rows):
    for r in rows:
        print("%-36s %-5s %9d  LV %-2d %6.0fs %5d pcs  %-8s %-5s %s%s" % (
            r["id"], r["name"], r["score"], r["level"], r["duration"], r["pieces"], r["platform"], r["version"],
            time.strftime("%Y-%m-%d %H:%M", time.gmtime(r["created"])), "  HIDDEN" if r["hidden"] else ""))


def main(argv):
    global KEY
    cmd = argv[1] if len(argv) > 1 else "serve"
    init_db()
    if cmd == "serve":
        KEY = load_key()
        srv = ThreadingHTTPServer(("127.0.0.1", PORT), Handler)
        print("listening on 127.0.0.1:%d, %d blocked words" % (PORT, len(BLOCKED_PART) + len(BLOCKED_WHOLE)), flush=True)
        srv.serve_forever()
    elif cmd in ("list", "recent"):
        n = int(argv[2]) if len(argv) > 2 else 30
        order = "score DESC" if cmd == "list" else "created DESC"
        show(db().execute("SELECT * FROM scores ORDER BY %s LIMIT ?" % order, (n,)))
    elif cmd in ("delete", "restore") and len(argv) > 2:
        with db() as c:
            for i in argv[2:]:
                n = c.execute("UPDATE scores SET hidden = ? WHERE id = ?", (1 if cmd == "delete" else 0, i)).rowcount
                print(("%s %s" % ("hidden" if cmd == "delete" else "restored", i)) if n else "no entry " + i)
    elif cmd == "rejected":
        n = int(argv[2]) if len(argv) > 2 else 20
        for r in db().execute("SELECT * FROM rejected ORDER BY created DESC LIMIT ?", (n,)):
            print(time.strftime("%Y-%m-%d %H:%M", time.gmtime(r["created"])), r["reason"], r["body"])
    else:
        print(__doc__)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
