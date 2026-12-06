#!/usr/bin/env python3
"""Prepare data only from the pinned Debian Liberation 2.1.5-3 font files.

Usage: python generate-font-metrics.py FONT_DIRECTORY OUTPUT_JSON
Requires FontTools 4.63.0 only on the preparation machine.
The source fonts are not copied or distributed by this tool.
"""
import argparse
import hashlib
import json
from pathlib import Path
from fontTools.ttLib import TTFont

PINNED = {
    "LiberationSans-Regular.ttf": "bade59d822652f76e6941aa87b40a87c13d1cc70db98ededb5011127efafd1d3",
    "LiberationSans-Bold.ttf": "1b5f2da6f4cadce4c05b9ecebe3a6fcd374eb95ae443605e799f4c3287978939",
    "LiberationSans-Italic.ttf": "93ff5260834141b6f9d8f2b846d427f3a5dc492dbdce8ebdad406e38a38f34bb",
    "LiberationSans-BoldItalic.ttf": "352e9dc2be89f210dbd3c0fd5dfaf97135de70e0beb5f22378601861462493a7",
    "LiberationMono-Regular.ttf": "5883330d94debd992952cd8f0571b225f478c2d797d3f36c7521b0a5c9bde0f2",
    "LiberationMono-Bold.ttf": "ddce09ee3483b2d5faf61f0baba8592e76e0ac6dd4ab36683e5334c288bf5eef",
    "LiberationMono-Italic.ttf": "016743fc425a1b61eb349c72c02f3da6a1349d1da7a5d9aded27321397eed955",
    "LiberationMono-BoldItalic.ttf": "2ec6f3e5bd9b24c7fb04c229a1ee64f600e4072c03a041c96c2d62974c2ede2c",
}


def generate(font_dir):
    faces = {}
    for family, role in (("Sans", "sans"), ("Mono", "mono")):
        for variant, name in (("regular", "Regular"), ("bold", "Bold"), ("italic", "Italic"), ("bold-italic", "BoldItalic")):
            filename = f"Liberation{family}-{name}.ttf"
            path = font_dir / filename
            digest = hashlib.sha256(path.read_bytes()).hexdigest()
            if digest != PINNED[filename]:
                raise ValueError(f"Unexpected source file hash: {filename}: {digest}")
            with TTFont(path) as font:
                cmap = font.getBestCmap()
                hmtx = font["hmtx"].metrics
                hhea = font["hhea"]
                advances = {str(cp): hmtx[glyph][0] for cp, glyph in sorted(cmap.items())
                            if 0 <= cp <= 0x10ffff and not 0xd800 <= cp <= 0xdfff and glyph != ".notdef"}
                faces[f"{role}-{variant}"] = {
                    "sourceFile": filename,
                    "sourceSha256": digest,
                    "unitsPerEm": font["head"].unitsPerEm,
                    "ascent": hhea.ascent,
                    "descent": hhea.descent,
                    "lineGap": hhea.lineGap,
                    "advances": advances,
                }
    return {"version": 1, "sourcePackage": "Debian fonts-liberation 1:2.1.5-3", "license": "OFL-1.1", "faces": faces}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("font_directory", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    result = generate(args.font_directory)
    data = (json.dumps(result, ensure_ascii=True, separators=(",", ":")) + "\n").encode("utf-8")
    args.output.write_bytes(data)
    print(f"{len(result['faces'])} faces, {len(data)} bytes, SHA-256 {hashlib.sha256(data).hexdigest()}")


if __name__ == "__main__":
    main()
