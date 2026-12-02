"""Turns Newman JSON reports into Postman example responses keyed by item id.

Usage: examples.py <collection.json> <report.json>[,<report.json>...] <out.json> [<manual-dir>]
Later reports replace earlier ones for the items they contain.
<manual-dir> may hold <item-id>.txt files (status line, content type, blank line, body) for responses Newman cannot read.

Captured bodies are scrubbed of this machine's user name, host name, home and temp directories, and the capture
server's address (LITEGRAPH_CAPTURE_BASE_URL, shown as http://localhost:8701). The run fails if any of them remain.
"""
import getpass
import json
import os
import re
import socket
import subprocess
import sys
import tempfile
from urllib.parse import urlparse

MAX_BODY = 6000
STATUS = {200: "OK", 201: "Created", 204: "No Content", 400: "Bad Request", 401: "Unauthorized", 404: "Not Found",
          409: "Conflict", 500: "Internal Server Error", 502: "Bad Gateway", 503: "Service Unavailable"}


def _local_identifiers():
    """Strings that identify the capturing machine or person, longest first."""
    values = set()
    candidates = [getpass.getuser(), socket.gethostname(), socket.gethostname().split(".")[0]]
    for key in ("user.name", "user.email"):
        try:
            candidates.append(subprocess.run(["git", "config", key], capture_output=True, text=True).stdout.strip())
        except OSError:
            pass
    for v in candidates:
        if v and len(v) >= 3 and v.lower() not in ("localhost", "root", "user"):
            values.add(v)
    return sorted(values, key=len, reverse=True)


IDENTIFIERS = _local_identifiers()
_DIRS = sorted({os.path.expanduser("~"), os.path.realpath(tempfile.gettempdir()), tempfile.gettempdir(), "/private/tmp", "/tmp"},
               key=len, reverse=True)
SCRUB = [(re.compile(re.escape(d) + r"[^\"'\s]*"), "/app/data") for d in _DIRS if len(d) > 1]
SCRUB.append((re.compile(r"/(Users|home)/[A-Za-z0-9_.-]+[^\"'\s]*"), "/app/data"))
SCRUB += [(re.compile(re.escape(v), re.I), "litegraph-1") for v in IDENTIFIERS]
_CAPTURE = urlparse(os.environ.get("LITEGRAPH_CAPTURE_BASE_URL", "http://localhost:8701"))
if _CAPTURE.netloc and _CAPTURE.netloc != "localhost:8701":
    SCRUB.append((re.compile(re.escape(_CAPTURE.netloc)), "localhost:8701"))
if _CAPTURE.port and _CAPTURE.port != 8701:
    SCRUB.append((re.compile(r'("Port":\s*)%d\b' % _CAPTURE.port), r"\g<1>8701"))
LEAK = re.compile("|".join([re.escape(v) for v in IDENTIFIERS] + [r"/Users/", r"/home/", r"/private/tmp"]), re.I)
# Only values that could be real secrets; tag "Key" fields and the all-zero default encryption key are not.
SECRET_KEYS = {"Password", "ConnectionString", "AccessKey", "SecretKey"}
MAX_ITEMS = 3


def scrub(text):
    for pattern, repl in SCRUB:
        text = pattern.sub(repl, text)
    return text


def redact(obj, path=()):
    if isinstance(obj, dict):
        out = {}
        for k, v in obj.items():
            if k in SECRET_KEYS and isinstance(v, str) and v and not v.startswith("*"):
                out[k] = "********"
            elif k == "Data" and isinstance(v, str) and len(v) > 200:
                out[k] = v[:120] + "...(base64 shortened)"
            else:
                out[k] = redact(v, path + (k,))
        return out
    if isinstance(obj, list):
        return [redact(x, path) for x in obj]
    return obj


def shorten(obj, max_items):
    """Shortens long arrays (and the OpenAPI paths map) so examples stay valid JSON and readable."""
    if isinstance(obj, dict):
        items = list(obj.items())
        out = {}
        for k, v in items:
            if k in ("paths", "schemas") and isinstance(v, dict) and len(v) > max_items:
                v = dict(list(v.items())[:max_items])
            out[k] = shorten(v, max_items)
        return out
    if isinstance(obj, list):
        return [shorten(x, max_items) for x in obj[:max_items]]
    if isinstance(obj, str) and len(obj) > 1500:
        return obj[:1500] + "...(shortened)"
    return obj


def lang(content_type):
    ct = (content_type or "").lower()
    if "json" in ct and "ndjson" not in ct:
        return "json"
    if "xml" in ct:
        return "xml"
    if "html" in ct:
        return "html"
    return "text"


def build_example(item, code, content_type, body):
    request = item["request"]
    original = {k: request[k] for k in ("method", "header", "url", "body") if k in request}
    if body and lang(content_type) == "json":
        try:
            parsed = redact(json.loads(body))
            text = json.dumps(parsed, indent=4, ensure_ascii=False)
            limit = 10
            while len(text) > MAX_BODY and limit >= 1:
                text = json.dumps(shorten(parsed, limit), indent=4, ensure_ascii=False)
                limit -= 3 if limit > 3 else 1
            body = text
        except ValueError:
            pass
    elif body and len(body) > MAX_BODY:
        cut = body[:MAX_BODY]
        body = cut[:cut.rfind("\n") + 1] + "... (shortened)\n"
    body = scrub(body or "")
    headers = [{"key": "Content-Type", "value": content_type}] if content_type and body else []
    return {"name": "%s %s" % (code, STATUS.get(code, "")), "originalRequest": original, "status": STATUS.get(code, ""),
            "code": code, "_postman_previewlanguage": lang(content_type), "header": headers, "cookie": [], "body": body}


def main():
    collection = json.load(open(sys.argv[1]))
    reports = [json.load(open(p)) for p in sys.argv[2].split(",")]
    manual = sys.argv[4] if len(sys.argv) > 4 else None
    items = {}

    def walk(nodes):
        for n in nodes:
            if "item" in n:
                walk(n["item"])
            else:
                items[n["id"]] = n
    walk(collection["item"])

    out = {}
    for report in reports:
      done = set()
      for ex in report["run"]["executions"]:
        iid = ex["item"]["id"]
        if iid in done or iid not in items:
            continue
        resp = ex.get("response")
        if not resp or "code" not in resp:
            continue
        ctype = next((h["value"] for h in resp.get("header", []) if h["key"].lower() == "content-type"), None)
        if ctype and ("image/" in ctype):
            continue
        raw = bytes(resp.get("stream", {}).get("data", [])).decode("utf-8", "replace") if resp.get("stream") else ""
        out[iid] = build_example(items[iid], resp["code"], ctype, raw)
        done.add(iid)

    if manual and os.path.isdir(manual):
        for f in os.listdir(manual):
            iid = f[:-4]
            if iid not in items:
                continue
            text = open(os.path.join(manual, f)).read()
            head, _, body = text.partition("\n\n")
            code_line, ctype = head.split("\n")[:2]
            out[iid] = build_example(items[iid], int(code_line), ctype, body)

    leaks = [i for i, e in out.items() if LEAK.search(e["body"])]
    if leaks:
        print("LEAKS in", leaks)
        sys.exit(1)
    json.dump(out, open(sys.argv[3], "w"), indent=1)
    print("examples:", len(out), "of", len(items), "requests")


if __name__ == "__main__":
    main()
