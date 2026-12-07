# Research — Native graphics typography options

Status: candidate comparison, not dependency selection or implementation authority. Last verified 2026-12-06. Companion to [layout](native-graphics-layout.md) and [connections](native-graphics-connections.md).

## Resource preparation — 2026-12-06

The complete data-only font metrics resource has now been generated from the exact Debian fonts-liberation 1:2.1.5-3 installed binaries, with all eight input hashes matching the earlier experiment. See [resource preparation](../../eng/graphics/README.md) for the actual resource, generator, original OFL notice and checks. No font binary or runtime font dependency added. The following earlier experiment is retained as historical evidence.

## Preferred direction — precomputed metrics (2026-12-06)

Owner prefers an 80/20 implementation: restricted English/German typography, native SVG text, precomputed metrics rather than a runtime font or SVG engine. This supersedes the backend and outline preferences recorded in the historical comparison. Final metric-data provenance, line-box/spacing defaults and supported theme contract still require promotion into project authority; this is research, not a ready milestone.

### resvg assessment

[resvg](https://github.com/linebender/resvg) supports static SVG and exposes Rust, C and CLI interfaces. [CLI implementation](https://github.com/linebender/resvg/blob/main/crates/resvg/src/main.rs) documents `--query-all`, `--use-font-file`, `--use-fonts-dir` and `--skip-system-fonts`. Its [changelog](https://github.com/linebender/resvg/blob/main/CHANGELOG.md) documents `resvg_get_node_bbox` and `resvg_get_node_stroke_bbox`; [usvg Text API](https://docs.rs/usvg/latest/usvg/struct.Text.html) distinguishes object bounds from tight content bounds. Querying geometry does not require producing a raster image. resvg is MIT/Apache-2.0 licensed; exact dependency notices would need review if distributed. The CLI has relatively simple deployment according to its README, but using C API in YADG would require native assets, ABI bindings, per-platform packaging and verification. Geometry remains engine/font-dependent, not proof of Office rendering. No resvg executable, Rust SDK or .NET SDK was available in the planner container; no resvg invocation or installed-tool integration was tested. The earlier librsvg probe is independent evidence, not a resvg result.

Disposition: retain resvg as an optional independent planner/development-time SVG inspection tool (e.g. `resvg --query-all graphic.svg`), not a runtime dependency, mandatory verification step, new canonical command or milestone prerequisite. No need to install or package it just for v1. Use known font files explicitly for a reproducible optional comparison where available.

### Observed precomputed-metrics probe

Linux planner container; installed Liberation fonts 2.1.5 (eight static faces); FontTools 4.63.0; Pillow 12.3.0 with RAQM enabled. Extract Unicode cmap, hmtx advance widths and head.unitsPerEm using FontTools, compare sum of advances at size 160 to Pillow RAQM getlength at same face and size, divide both lengths by 10 to report nominal size 16. NFC-normalize only measurement input to handle composed German characters. No kerning adjustment, no glyph shaping in estimate; no rendering, no ink-box measurement. All 17 sample strings supported in all 8 faces. Metric sum is not an ink box. Reference uses same exact font bytes; no Arial/Courier substitution or Office test.

| Face | SHA-256 of local TTF | hhea ascent/descent/lineGap | Observed relative error range |
|---|---|---|---|
| Sans Regular | bade59d822652f76e6941aa87b40a87c13d1cc70db98ededb5011127efafd1d3 | 1854/-434/67 | 0 to +4.776% |
| Sans Bold | 1b5f2da6f4cadce4c05b9ecebe3a6fcd374eb95ae443605e799f4c3287978939 | 1854/-434/67 | 0 to +3.644% |
| Sans Italic | 93ff5260834141b6f9d8f2b846d427f3a5dc492dbdce8ebdad406e38a38f34bb | 1854/-434/67 | 0 to +3.485% |
| Sans BoldItalic | 352e9dc2be89f210dbd3c0fd5dfaf97135de70e0beb5f22378601861462493a7 | 1854/-434/67 | 0 to +3.459% |
| Mono Regular | 5883330d94debd992952cd8f0571b225f478c2d797d3f36c7521b0a5c9bde0f2 | 1705/-615/0 | 0% |
| Mono Bold | ddce09ee3483b2d5faf61f0baba8592e76e0ac6dd4ab36683e5334c288bf5eef | 1705/-615/0 | 0% |
| Mono Italic | 016743fc425a1b61eb349c72c02f3da6a1349d1da7a5d9aded27321397eed955 | 1705/-615/0 | 0% |
| Mono BoldItalic | 2ec6f3e5bd9b24c7fb04c229a1ee64f600e4072c03a041c96c2d62974c2ede2c | 1705/-615/0 | 0% |

All unitsPerEm = 2048. Across 136 comparisons, minimum signed error 0%, maximum +4.77615%, mean absolute relative error 0.23340%. Error = (estimated/reference - 1)*100. These are sample statistics, not error bounds, evidence of ink containment or proof of cross-consumer accuracy.

| Sans Regular sample at nominal 16 | Sum of advances | Shaped advance |
|---|---:|---:|
| Quarterly interest payments | 196.523 | 196.523 |
| Zinszahlungen und Fälligkeiten | 220.586 | 220.586 |
| Señor Bibernetto | 120.078 | 120.078 |
| 1.234,56 € · ±100 bp → Δ × | 196.930 | 196.047 |
| CashflowIdentity_K002_Interest_Q1 | 256.156 | 256.156 |
| AVATAR To Wa ffi office | 175.156 | 167.172 |
| A followed by two spaces | 19.562 | 18.680 |

Reproduction (investigative script; not a new product prerequisite or regression test):
```python
from pathlib import Path
from fontTools.ttLib import TTFont
from PIL import ImageFont
import unicodedata

texts = [
    "Quarterly interest payments",
    "Zinszahlungen und Fälligkeiten",
    "Señor Bibernetto",
    "1.234,56 € · ±100 bp → Δ ×",
    "CashflowIdentity_K002_Interest_Q1",
    "Vertragsänderung und Rückzahlungsverpflichtung",
    "AVATAR To Wa ffi office",
    "Überprüfung der Größenverhältnisse",
    "A  ", "gypq", "1.000 BT",
    "Wasserbau – jährliche Zinszahlung",
    "Fälligkeit: 31.03.2027",
    "ÄÖÜ äöü ß ẞ",
    "−100 bp ≤ 5 % ≥ 3 %",
    "K002/Q1 → K003/Y1",
    "A\\u0308nderung",
]
base = Path("/usr/share/fonts/truetype/liberation")
for family in ("Sans", "Mono"):
    for style in ("Regular", "Bold", "Italic", "BoldItalic"):
        path = base / f"Liberation{family}-{style}.ttf"
        font = TTFont(path)
        cmap = font.getBestCmap()
        metrics = font["hmtx"].metrics
        em = font["head"].unitsPerEm
        reference = ImageFont.truetype(
            str(path), size=160, layout_engine=ImageFont.Layout.RAQM)
        for text in texts:
            s = unicodedata.normalize("NFC", text)
            estimate = sum(metrics[cmap[ord(c)]][0] for c in s)*160/em
            actual = reference.getlength(s)
            print(family, style, repr(s), estimate/10, actual/10,
                  100*(estimate/actual-1))
```

### Proposed v1 measurement policy

- Two font roles initially: sans (Arial, Liberation Sans, sans-serif), mono (Courier New, Liberation Mono, monospace). Four static weight/slant faces per family. Headings, paragraphs, labels and metrics share sans; inline code uses mono. Serif is not a requirement. Theme selects size, style and role, not arbitrary families. SVG consumer chooses available fonts from declared stack; fallback is an approximation, not identical glyph geometry.
- Generate metric data offline from chosen open-license font release, preferably Liberation 2.1.5 consistent with probe or another explicitly pinned/rechecked release. Use all usable Unicode cmap entries rather than maintaining a hand-authored alphabet. Store face identity, source/license, hash, unitsPerEm, advance widths, ascent/descent and lineGap (optionally conservative per-face overhang). See [hmtx](https://learn.microsoft.com/en-us/typography/opentype/spec/hmtx) and [hhea](https://learn.microsoft.com/en-us/typography/opentype/spec/hhea). Review metric-data redistribution and carry appropriate attribution/notice. The final package should contain data only, no font binaries, font parser, Python runtime, font installation or downloads.
- Runtime pure managed lookup over Unicode scalars, scale by fontSize/unitsPerEm; NFC for measurement only; preserve authored display text and whitespace semantics. Sum styled run widths, including spaces, at candidate line boundaries. No kerning tables, ligature calculation or full Unicode shaping. Greedy word wrapping at supported breaks, respect hard breaks and nonbreaking spaces. For a long indivisible token, grow layout and warn as previously agreed; don't split arbitrary identifiers, hyphenate automatically or shrink text. Exact break set and list indentation rules to be consolidated with grammar.
- For unsupported scalar, conservative provisional estimate (e.g. 1em) and deduplicated nonblocking warning; emit original Unicode intact. Do not claim support beyond English/German Latin text and included technical characters. Font fallback or missing glyph rendering in consumer remains a limitation. Normal fonts on consumer required for visual fidelity; no detection claim from metric data.
- Start with a modest configurable width allowance (proposal: 5% of line advance plus separate small edge allowance for ink overhang) and line height around 1.3em for ordinary single-size lines; see [theme design](native-graphics-theme.md) for the provisional 5% advance margin, 0.08em per-edge allowance and 1.3em line box algorithm. For mixed runs, calculate common baseline from largest required ascent and descent at their sizes, then add leading. Margin is provisional, not validated guarantee. Consistent baseline/height is independent of which glyphs happen to occur. Reserve padding and explicit spacing; align using actual SVG text-anchor for centered/end-aligned lines where possible. Emit positioned native SVG text/tspan, no glyph outlines.
- Keep layout and measuring functions separate in the code, but one built-in metric implementation; do not introduce plugin infrastructure or maintain a second runtime measurement backend. A small representative render review can calibrate actual default spacing and fallback behavior. No dedicated dependency-selection spike is required for this choice; no resvg gate. Future refinements only when concrete graphics reveal a need.

This design is sufficient to move toward theme/style design. Remaining owner review concerns: default font roles, provisional safety spacing, exact line-break subset and metric provenance/notice. No font metrics were committed as production data, no font files redistributed, no product code/package/validation requirements changed.

## Revised direction — SVG-native text and bounded measurement

Owner clarified that the initial language target is English and German and that the need is estimating text geometry, not rendering our own glyphs. This narrows the previous investigation. The original candidate comparison and outline experiment below are historical alternatives, not the current recommendation.

- Emit native SVG text/tspan with explicit line positions. Consumer handles glyph rendering. Do not require glyph outlines, HarfBuzz integration, RichTextKit, a comprehensive paragraph engine, bundled fonts or an external renderer merely to measure Latin text.
- Proposed supported font roles: sans (Arial / Liberation Sans), mono (Courier New / Liberation Mono), optional serif (Times New Roman / Liberation Serif). Regular, bold, italic and bold-italic variants, known supported sizes. The Liberation families are metrically compatible alternatives, not identical shapes or a guarantee of matching fonts on every host. Exact font selection/fallback and distribution policy remain a decision; no arbitrary font files bundled. Retain Unicode source, support Latin-script English/German (including umlauts, sharp s, accented names), financial and technical symbols. Other scripts outside initial measurement guarantee; do not delete them.
- YADG retains wrapping, line-box sizing, layout, connections and warning/recovery policy. Use actual measurement when convenient, conservative line height and width tolerance. A visible ink bounding box is not necessarily a logical advance or line box. Preserve spaces and descenders; calculate baseline and line spacing consistently. Avoid guessing missing semantic text. Font substitutions and approximate geometry are documented limitations, not reasons for routine build failure.

### SVG geometry-query alternatives (provider contracts)

| Candidate | Verified API or capability | Assessment |
|---|---|---|
| librsvg | [get_geometry_for_element](https://gnome.pages.gitlab.gnome.org/librsvg/Rsvg-2.0/method.Handle.get_geometry_for_element.html), [get_geometry_for_layer](https://gnome.pages.gitlab.gnome.org/librsvg/Rsvg-2.0/method.Handle.get_geometry_for_layer.html) return ink/logical rectangles for a selected SVG element, without raster output. | Direct fit for measurement or final geometry validation. Observed local probe below. Native library and dependent font stack/Windows deployment need review. |
| resvg/usvg | [C API changelog 0.50.0](https://github.com/linebender/resvg/blob/main/CHANGELOG.md) documents resvg_get_node_bbox and resvg_get_node_stroke_bbox; [CLI source](https://docs.rs/crate/resvg/0.49.0/source/src/main.rs) documents query-all and font selection; [usvg Text](https://docs.rs/usvg/latest/usvg/struct.Text.html) distinguishes text bounding box from tight content bounds. | Strong static-SVG option with C interop. Need actual native binaries/package, verified version, licensing and geometry semantics. No .NET wrapper capability assumed. No runtime test performed. |
| Svg.Skia | [.NET package](https://www.nuget.org/packages/Svg.Skia) and [repository](https://github.com/wieslawsoltes/Svg.Skia) provide SVG parsing/rendering and scene geometry. | Interesting .NET-facing candidate, but public per-text geometry contract not established in this investigation. SKPicture.CullRect is a culling bound, not a tight per-element text box. Do not adopt based on canvas bounds alone. |
| SVG.NET | [SvgTextBase.Bounds](https://svg-net.github.io/SVG/api/Svg.SvgTextBase.html). | Direct managed API surface; System.Drawing rendering dependency is a cross-platform limitation. |
| Chromium/browser DOM | [getBBox](https://developer.mozilla.org/en-US/docs/Web/API/SVGGraphicsElement/getBBox), [getComputedTextLength](https://developer.mozilla.org/en-US/docs/Web/API/SVGTextContentElement/getComputedTextLength). | Excellent geometry reference, but requiring a browser runtime for every build is disproportionate. |
| Inkscape CLI | [query-all](https://man.archlinux.org/man/inkscape.1.en) reports geometry per ID. | Optional independent development/reference probe, not a mandatory external build dependency. |

### Observed local geometry experiment, 2026-12-06

Linux planner container; librsvg 2.60.0 already installed, fontconfig resolves Liberation Sans to LiberationSans-Regular.ttf. No .NET SDK in this container. Loaded the following synthetic SVG from UTF-8 bytes using rsvg_handle_new_from_data through Python ctypes; queried each ID with rsvg_handle_get_geometry_for_layer and viewport (0,0,1000,300), then released the handle. No rasterization, no font downloads.

```xml
<svg xmlns="http://www.w3.org/2000/svg" width="1000" height="300" viewBox="0 0 1000 300">
  <g font-family="Liberation Sans" font-size="16">
    <text id="en" x="20" y="30">Quarterly interest payments</text>
    <text id="de" x="20" y="60">Zinszahlungen und Fälligkeiten</text>
    <text id="mixed" x="20" y="90">Vertrag <tspan font-weight="bold">K001</tspan> · <tspan font-style="italic">fällig</tspan></text>
    <text id="symbols" x="20" y="120">1.234,56 € · ±100 bp → Δ ×</text>
    <text id="digits" x="20" y="150">1.234,56</text>
    <text id="desc" x="20" y="180">gypq</text>
    <text id="upper" x="20" y="210">AAAA</text>
    <text id="space" x="20" y="240" xml:space="preserve">A  </text>
  </g>
</svg>
```

All eight queries returned success. Ink and logical rectangles coincided for these cases, rounded to three decimal places:

| ID | x | y | width | height |
|---|---:|---:|---:|---:|
| en | 20.766 | 18.406 | 195.180 | 14.922 |
| de | 20.516 | 48.406 | 219.031 | 14.922 |
| mixed | 20.078 | 78.406 | 141.195 | 14.922 |
| symbols | 21.219 | 108.406 | 193.734 | 14.922 |
| digits | 21.219 | 138.828 | 60.367 | 13.219 |
| desc | 20.672 | 171.391 | 33.000 | 11.938 |
| upper | 20.031 | 198.984 | 42.625 | 11.016 |
| space | 20.031 | 228.984 | 10.609 | 11.016 |

This establishes that direct SVG geometry queries work for the probe, not that every glyph/font matched or that Word uses these same bounds. The measured height varies with actual glyphs; the trailing-space case illustrates why visible bounds alone are not sufficient for line advance. Font file version/hash and actual fallback per glyph were not captured; results are illustrative, not golden assertions. No Windows/native .NET package, throughput, Office/LibreOffice compatibility or final SVG layout tested.

### Proposed next decision

Compare a lightweight restricted font-metrics implementation (potentially offline-generated advance/line metrics for selected open-license faces) with an SVG geometry-query backend. Measure whole candidate lines with styled spans, not each isolated glyph; include advance and whitespace/overhang handling. If adopting a geometry engine, keep it behind a narrow text measurement interface; parse a small generated probe SVG, cache repeated text/style requests, and optionally query IDs in final SVG for nonblocking warnings. Do not repeatedly render a whole document to fit each cell. Retain SVG text output, no rasterization or outline conversion. Use a modest calibrated safety allowance; only a representative comparison can justify a particular margin. An optional full-SVG geometry verifier may be useful even if the default measurement service is simple. No production library selected, no mandatory experiment milestone, no new dependency or change to existing specs.

## Historical candidate comparison (before scope refinement)

## Question and constraints

Which .NET typography backend can provide reliable mixed-style text measurement, line breaking, positioned glyphs and optionally glyph contours, without delegating the new graphics composition model to another renderer?

At YADG revision `b9afb2066d3d414cb9e961ca84b5f885791a9bef`, Directory.Build.props targets net10.0, Yadg.Core references Markdig 0.38.0 and pinned DiagramForge, and Yadg.Cli is an x64 PackAsTool executable with MIT package license. See [core project](https://github.com/carlrabbit/yadg/blob/b9afb2066d3d414cb9e961ca84b5f885791a9bef/src/Yadg.Core/Yadg.Core.csproj), [CLI project](https://github.com/carlrabbit/yadg/blob/b9afb2066d3d414cb9e961ca84b5f885791a9bef/src/Yadg.Cli/Yadg.Cli.csproj), and [license](https://github.com/carlrabbit/yadg/blob/b9afb2066d3d414cb9e961ca84b5f885791a9bef/LICENSE). New graphics must remain Office-independent, in-process and offline at authoring time. Avoid runtime font downloads, an external browser/renderer, SDK installation or additional build secrets where practical. Actual installed-tool native dependency behavior has not been tested.

## Candidate evidence

| Candidate | Observed provider contract (2026-12-06) | Planning assessment (inferred) |
|---|---|---|
| SixLabors.Fonts | [TextLayout](https://docs.sixlabors.com/articles/fonts/textlayout.html), [measurement](https://docs.sixlabors.com/articles/fonts/measuringtext.html), [shaping](https://github.com/SixLabors/docs/blob/main/articles/fonts/shaping.md): managed OpenType layout, styled TextRuns, wrapping, fallback, advance and ink metrics. [Fonts 3.0 announcement](https://sixlabors.com/posts/announcing-fonts-300/), [licensing documentation](https://docs.sixlabors.com/articles/fonts/index.html): split license; direct references require a build-time key starting at 2.2.0 and 3.0.0. Open-source projects can apply; do not assume eligibility or license availability. | Excellent text-layout fit. Build-key policy is a material complication for MIT tool and independent builds; do not pin an obsolete version merely to avoid licensing. No license acquisition authorized. |
| SkiaSharp + HarfBuzzSharp via SkiaSharp.HarfBuzz | [SKFont](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skfont), [SKShaper](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.harfbuzz.skshaper), [glyph paths](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skfont.getglyphpath), [package deployment](https://github.com/mono/SkiaSharp/blob/main/documentation/dev/packages.md): font metrics/contours, shaping, managed bindings to native libraries; package graph/native assets depend on application/RID. [SkiaSharp license](https://github.com/mono/SkiaSharp), [HarfBuzz license](https://github.com/harfbuzz/harfbuzz/blob/main/COPYING) are permissive MIT-style; audit transitive notices at selected versions. | Preferred candidate for a focused experiment. No Office/runtime process dependency, but native packaging must be proved; shaping alone is not full paragraph layout, bidi, font fallback or wrapping. |
| Topten.RichTextKit | [Repository](https://github.com/toptensoftware/RichTextKit) documents styled text, HarfBuzz, fallback, bidi and Unicode line breaking. [NuGet](https://www.nuget.org/packages/Topten.RichTextKit) exists; cached package/version listings disagree, so no exact version assumed. | Candidate addition if it exposes reliable line/run geometry and matches selected SkiaSharp/HarfBuzz versions. Do not assume its Skia canvas output provides the desired safe SVG text/outline output. Verify license and platform support before selection. |
| LayoutFarm Typography | [Repository](https://github.com/LayoutFarm/Typography) describes OpenFont, GlyphLayout and TextBreak modules. | Managed alternative with more assembly/integration responsibility; no packaging or runtime probe performed. |
| VectSharp | [Text docs](https://giorgiobianchini.com/VectSharp/text.html) expose fonts and text-to-path SVG output, with documented font/OpenType limits; [NuGet 2.6.1](https://www.nuget.org/packages/VectSharp/2.6.1) identifies LGPL-3.0-only. | Vector output alternative, but a broader drawing framework and licensing/feature fit less attractive than focused typography backend. |
| System.Drawing.Common | [Microsoft compatibility contract](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/7.0/system-drawing) removes Unix-support switch from .NET 7 onward. | Reject as default backend for Office-independent cross-platform authoring. WPF/desktop UI dependencies likewise not needed. |

No latest-version guarantee: choose exact supported compatible package versions in planning and revalidate APIs, licensing, native assets and package dependencies at those versions. Observed provider documentation is not proof of YADG runtime behavior. No code experiment, native package restore, font license application or Office test was performed.

## Proposed text architecture (not adopted)

Separate an internal typography service from composition and SVG writer. Model resolved font faces, styled text runs, line layout, baseline/ascent/descent, logical advance, ink bounds, positioned glyphs and original text. Measure intrinsic widths and actual wrapped height from the same shaped content used for rendering. Use one consistent coordinate unit and deterministic font selection. Do not use SKFont.MeasureText in isolation as a substitute for shaped rich text. Do not implement OpenType, kerning or glyph shaping in YADG. Restrict v1 paragraph/text policy to an explicitly supported scope (e.g. Western European documentation, symbols, numbers and identifiers with legal break opportunities), decide Unicode line breaking and bidi support before contract promotion. RichTextKit is optional investigation, not an automatic new dependency.

## Font selection and output fidelity

Two independent decisions: which font bytes to use for measurement, and how to emit measured text in SVG.

- System-installed faces are convenient, but actual face/version/fallback differs across hosts. Do not rely on an unverified family-name match. Explicitly identify the font face and resolve fallback with diagnostics; missing glyphs must not silently disappear.
- A bundled redistribution-safe static sans-serif/monospace family with regular/bold/italic variants makes the default portable and avoids external font downloads. [Liberation fonts](https://github.com/liberationfonts/liberation-fonts) are a candidate under SIL OFL 1.1; verify exact files, coverage, license/notice and font fallback at selection. [Microsoft font redistribution guidance](https://learn.microsoft.com/en-us/typography/fonts/font-faq) is a reason not to assume Office font files may be bundled. No particular family or font asset has been selected or committed.
- SVG text retains text/searchability in SVG-aware consumers, is compact, and names font families. It can be measured with one face and rendered with different metrics by another app. Document embedding does not by itself guarantee selectable/editable text or that Office's document-font embedding applies to SVG.
- SVG glyph outlines encode shaped glyph positions and contours as paths, removing downstream font selection and shaping from the visual geometry. Text remains in authoritative DSL and can be represented in existing figure accessibility metadata; paths alone lose normal text selection/search in the graphic, and may increase output size. This is still vector output. Do not assume all Office/PDF conversion behavior; use representative consumer evidence.
- Prefer evaluating outlines as the default for embedded graphics because document visual fidelity is central; this revisits the earlier preference for SVG text and requires owner acceptance and a probe. Initially one canonical output mode, rather than maintaining two full rendering modes. A separate SVG text export can be evaluated later. No embedded font data URLs, external font references or arbitrary CSS.

## Small decision experiment before implementation readiness

Use a bounded, standalone .NET 10 experiment, not an implementation milestone for the entire graphics DSL. Planner should define exact package versions, test face identities, commands and evidence when requested. A baseline implementer should only implement a small deterministic test harness, with no choice of material policy delegated.

Representative synthetic content: Bibernetto heading with mixed regular/bold/italic text, a long German description and a long unbroken identifier; dates, decimal values, BT, plus/minus, arrows and multiplication sign; wrapped table cells and right-aligned numeric values. Measure advance and ink bounds, baselines, multiline wrapping and check chosen font/fallback. Render a small SVG with text and outlines as experimental alternatives, inspect it at actual intended placement size. Include a narrow-width case to verify that warnings/recovery preserve content. No need to implement grid, connectors, DSL parser or another graph engine for this experiment.

Check package restore/build and installed-tool execution using relevant actual host/runtime/native assets; document package versions, dependencies, licenses and font hashes; compare output size and fidelity of alternatives. Reuse existing YADG SVG embedding capability and inspect representative consumer output for materially new glyph/path geometry (focus on available authorized Office/LibreOffice host, not blanket full native application matrix). Report limitations and sample outputs; do not claim cross-platform or native consumer success without evidence. Planning reviews results and selects backend, fonts, text/outline mode and wrapping scope before a ready graphics milestone.

## Authority and revalidation

No dependency or implementation changes; no new build credential, font distribution, release gate or host provisioning. Revalidate when candidate versions/license, supported runtime/host, chosen font, text scope or native SVG consumer behavior changes. Promotion to normal specs/architecture/engineering and ready milestone is required for actual implementation.
