#!/usr/bin/env python3
"""Compare redirect latency for cache misses (PostgreSQL) and cache hits (Redis).

Creates N links, follows each one twice and groups the timings by the X-Cache header:
the first request is a MISS (read from PostgreSQL, then cached), the second a HIT.

Two numbers per request:
  server  - time inside the API, from the Server-Timing header written by RequestTimingMiddleware
  client  - full round trip measured here (includes network and HTTP overhead)

Usage (standard library only, Python 3.9+):
  CREATE_LINK_LIMIT_PER_MINUTE=1000 docker compose up -d --build
  python3 scripts/benchmark.py --links 500
"""

import argparse
import http.client
import json
import re
import statistics
import sys
import time
import urllib.parse

SERVER_TIMING = re.compile(r"dur=([0-9.]+)")


def request(conn, method, path, body=None):
    headers = {"Content-Type": "application/json"} if body is not None else {}
    start = time.perf_counter()
    conn.request(method, path, body=json.dumps(body) if body is not None else None, headers=headers)
    response = conn.getresponse()
    payload = response.read()  # always read the body so the keep-alive connection can be reused
    elapsed_ms = (time.perf_counter() - start) * 1000
    return response, payload, elapsed_ms


def percentile(values, p):
    ordered = sorted(values)
    index = min(len(ordered) - 1, round(p / 100 * (len(ordered) - 1)))
    return ordered[index]


def summarise(values):
    return statistics.mean(values), percentile(values, 50), percentile(values, 95)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--base-url", default="http://localhost:8080")
    parser.add_argument("--links", type=int, default=200, help="number of links to create and follow")
    parser.add_argument("--warmup", type=int, default=50, help="unmeasured requests to warm up the JIT and pools")
    args = parser.parse_args()

    url = urllib.parse.urlparse(args.base_url)
    conn = http.client.HTTPConnection(url.hostname, url.port or 80, timeout=10)

    codes = []
    for i in range(args.links + args.warmup):
        response, payload, _ = request(conn, "POST", "/links", {"url": f"https://example.com/benchmark/{i}"})
        if response.status == 429:
            sys.exit("Hit the link creation rate limit. Start the stack with "
                     "CREATE_LINK_LIMIT_PER_MINUTE=1000 docker compose up -d --build")
        if response.status != 201:
            sys.exit(f"POST /links failed with {response.status}: {payload[:200]!r}")
        codes.append(json.loads(payload)["code"])

    warmup, measured = codes[:args.warmup], codes[args.warmup:]
    for code in warmup:
        request(conn, "GET", f"/{code}")
        request(conn, "GET", f"/{code}")

    timings = {"MISS": {"server": [], "client": []}, "HIT": {"server": [], "client": []}}
    for code in measured:
        for _ in range(2):  # first request misses, second hits
            response, _, client_ms = request(conn, "GET", f"/{code}")
            cache = response.getheader("X-Cache", "?")
            match = SERVER_TIMING.search(response.getheader("Server-Timing", ""))
            if response.status != 302 or cache not in timings or not match:
                sys.exit(f"Unexpected response for /{code}: {response.status}, X-Cache={cache}")
            timings[cache]["server"].append(float(match.group(1)))
            timings[cache]["client"].append(client_ms)

    print(f"Redirect latency over {len(measured)} links (ms)\n")
    print("| Cache | Server avg | Server p50 | Server p95 | Round trip avg | Round trip p95 |")
    print("| --- | ---: | ---: | ---: | ---: | ---: |")
    for cache in ("MISS", "HIT"):
        s_avg, s_p50, s_p95 = summarise(timings[cache]["server"])
        c_avg, _, c_p95 = summarise(timings[cache]["client"])
        label = "Miss (PostgreSQL)" if cache == "MISS" else "Hit (Redis)"
        print(f"| {label} | {s_avg:.2f} | {s_p50:.2f} | {s_p95:.2f} | {c_avg:.2f} | {c_p95:.2f} |")

    miss = statistics.mean(timings["MISS"]["server"])
    hit = statistics.mean(timings["HIT"]["server"])
    print(f"\nA cache hit is {miss / hit:.1f}x faster inside the API ({miss:.2f} ms vs {hit:.2f} ms).")


if __name__ == "__main__":
    main()
