#!/usr/bin/env python3
"""Generate the independent YADG Heroicons resource from an exact upstream checkout.

Usage: python eng/graphics/import-heroicons.py UPSTREAM_CHECKOUT OUTPUT_JSON
Standard library only. Offline; never downloads or copies executable content.
"""
import argparse
import hashlib
import json
import re
from pathlib import Path
import xml.etree.ElementTree as ET

REVISION = "0435d4ca364a608cc75e2f8683d374e55abbae26"
NS = "{http://www.w3.org/2000/svg}"
ROOT_ATTRS = {
    "fill": "none", "viewBox": "0 0 24 24", "stroke-width": "1.5",
    "stroke": "currentColor", "aria-hidden": "true", "data-slot": "icon",
}
PATH_ATTRS = {"stroke-linejoin": "round"}
LINE_CAPS = {"round", "butt"}
PATH_DATA = re.compile(r"[Mm][MmZzLlHhVvCcSsQqTtAa0-9., +\-eE]+")
NAME = re.compile(r"[a-z][a-z0-9-]*")

def git_blob(data):
    return hashlib.sha1(b"blob " + str(len(data)).encode("ascii") + b"\0" + data).hexdigest()

def verified(path, expected):
    data = path.read_bytes()
    if git_blob(data) != expected:
        raise ValueError(f"Upstream blob mismatch: {path}")
    return data

def extract(data):
    # Trusted pinned inputs only, still reject DTDs/entities/processing instructions.
    if b"<!" in data or b"<?" in data:
        raise ValueError("Unexpected XML declaration, directive, or entity")
    root = ET.fromstring(data)
    if root.tag != NS + "svg" or root.attrib != ROOT_ATTRS:
        raise ValueError("Unexpected SVG root or paint attributes")
    if (root.text or "").strip():
        raise ValueError("Unexpected SVG text")
    paths = []
    for child in root:
        attrs = dict(child.attrib)
        d = attrs.pop("d", "")
        # Missing stroke-linecap has the SVG default butt (upstream bold.svg).
        line_cap = attrs.pop("stroke-linecap", "butt")
        if (child.tag != NS + "path" or attrs != PATH_ATTRS or len(child)
                or line_cap not in LINE_CAPS
                or (child.text or "").strip() or (child.tail or "").strip()
                or not PATH_DATA.fullmatch(d)):
            raise ValueError("Unexpected path element or attributes")
        paths.append({"d": d, "strokeLinecap": line_cap})
    if not paths:
        raise ValueError("Empty icon")
    return paths

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("upstream_checkout", type=Path)
    parser.add_argument("output_json", type=Path)
    args = parser.parse_args()
    manifest = json.loads(Path(__file__).with_name("heroicons-outline-manifest.json").read_text(encoding="utf-8"))
    if manifest["revision"] != REVISION or len(manifest["files"]) != 324:
        raise ValueError("Unexpected manifest")
    verified(args.upstream_checkout / "LICENSE", manifest["licenseBlob"])
    folder = args.upstream_checkout / "optimized/24/outline"
    actual = {f"optimized/24/outline/{path.name}" for path in folder.glob("*.svg")}
    if actual != set(manifest["files"]):
        raise ValueError("Upstream outline file inventory differs from manifest")
    icons = {}
    for relative, expected in sorted(manifest["files"].items()):
        path = args.upstream_checkout / relative
        name = path.stem
        if not NAME.fullmatch(name) or name in icons:
            raise ValueError(f"Invalid or duplicate name: {name}")
        try:
            icons[name] = extract(verified(path, expected))
        except ValueError as exc:
            raise ValueError(f"{relative}: {exc}") from exc
    result = {"version": 1, "sourceRevision": REVISION, "viewBox": [0, 0, 24, 24], "icons": icons}
    data = (json.dumps(result, ensure_ascii=True, separators=(",", ":")) + "\n").encode("utf-8")
    args.output_json.write_bytes(data)
    print(f"{len(icons)} icons; {len(data)} bytes; SHA-256 {hashlib.sha256(data).hexdigest()}")

if __name__ == "__main__":
    main()
