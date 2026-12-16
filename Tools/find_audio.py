#!/usr/bin/env python3
"""Searches OpenGameArt for CC0 audio.  usage: find_audio.py "thunder" "wind loop" ...
Prints, for each query, the CC0 results with their downloadable files."""
import re, sys, urllib.request, urllib.parse, html

UA = {"User-Agent": "Mozilla/5.0 (Dreamscape student project asset search)"}

def get(url):
    try:
        return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=25).read().decode("utf-8", "replace")
    except Exception as e:
        return ""

for q in sys.argv[1:]:
    page = get("https://opengameart.org/art-search-advanced?keys=" + urllib.parse.quote(q) + "&sort_by=count&sort_order=DESC")
    slugs = []
    for s in re.findall(r'href="/content/([a-z0-9\-]+)"', page):
        if s not in slugs:
            slugs.append(s)
    print("==", q, len(slugs))
    shown = 0
    for s in slugs[:14]:
        p = get("https://opengameart.org/content/" + s)
        lic = re.search(r'field-name-field-art-licenses.*?</div></div></div>', p, re.S)
        lics = re.findall(r'>([A-Za-z0-9\-\. ]+)</a>', lic.group(0)) if lic else []
        lictxt = re.sub(r'<[^>]+>', ' ', lic.group(0)) if lic else ""
        if "CC0" not in lictxt or any(x in lictxt for x in ("CC-BY", "GPL", "OGA-BY")):
            continue
        files = re.findall(r'href="(https://opengameart\.org/sites/default/files/[^"]+\.(?:ogg|wav|mp3|flac|zip))"[^>]*>[^<]*</a>\s*([0-9\.]+ [KM]b)?', p)
        if not files:
            continue
        print(" ", s, "|", "; ".join(html.unescape(u.split("/files/")[1]) + " " + (sz or "") for u, sz in files[:5]))
        shown += 1
        if shown >= 6:
            break
