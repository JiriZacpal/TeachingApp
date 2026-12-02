"""TeachingApp notebook export contract. Never executes notebook code."""
import argparse
import base64
import mimetypes
import copy
import hashlib
import html
import importlib.metadata
import json
import os
from pathlib import Path
import re
import sys
import shutil
from urllib.parse import urlsplit, unquote

local_browsers = Path(sys.prefix) / "browsers"
if local_browsers.is_dir():
    os.environ.setdefault("PLAYWRIGHT_BROWSERS_PATH", str(local_browsers))

REQUIRED = {"nbformat": "5.10.4", "nbconvert": "7.16.6", "playwright": "1.51.0"}


def student_trace_metadata(meta):
    """Keep only the explicitly public trace fields, never unrelated teacher metadata."""
    teacher = meta.get("teacherapp")
    if not isinstance(teacher, dict) or teacher.get("type") != "trace":
        return None
    trace = teacher.get("trace")
    if not isinstance(trace, dict) or not isinstance(trace.get("steps"), list) or not trace["steps"]:
        raise ValueError("Trace nemá platný seznam kroků.")
    steps = []
    for step in trace["steps"]:
        if not isinstance(step, dict) or isinstance(step.get("line"), bool) or not isinstance(step.get("line"), int) or step["line"] < 1:
            raise ValueError("Trace obsahuje neplatné číslo řádku.")
        clean = {"line": step["line"]}
        for key in ("caption", "output", "returned"):
            if key in step:
                if not isinstance(step[key], str):
                    raise ValueError("Trace obsahuje neplatný text kroku.")
                clean[key] = step[key]
        for key in ("globals", "locals"):
            if key in step:
                value = step[key]
                if value is not None and (not isinstance(value, dict) or any(not isinstance(k, str) or not isinstance(v, str) for k, v in value.items())):
                    raise ValueError("Trace obsahuje neplatné hodnoty proměnných.")
                clean[key] = value
        steps.append(clean)
    clean_trace = {"steps": steps}
    if isinstance(trace.get("note"), str):
        clean_trace["note"] = trace["note"]
    return {"type": "trace", "trace": clean_trace}


def diagnose():
    checks = [{"name": "python", "ok": sys.version_info >= (3, 10), "actual": sys.version.split()[0], "expected": ">=3.10"}]
    for package, expected in REQUIRED.items():
        try:
            version = importlib.metadata.version(package)
            checks.append({"name": package, "ok": version == expected, "actual": version, "expected": expected})
        except importlib.metadata.PackageNotFoundError:
            checks.append({"name": package, "ok": False, "actual": None, "expected": expected})
    try:
        from playwright.sync_api import sync_playwright
        with sync_playwright() as p:
            executable = p.chromium.executable_path
            checks.append({"name": "chromium", "ok": os.path.isfile(executable), "actual": executable})
    except Exception as exc:
        checks.append({"name": "chromium", "ok": False, "actual": str(exc)})
    return {"ok": all(c["ok"] for c in checks), "checks": checks,
            "repair": "Viz notebook-exporter/README.md: nainstalujte requirements.txt a spusťte playwright install chromium."}


def static_student_diagrams(cell):
    if cell.get('cell_type') != 'markdown' or '<svg' not in cell.source:
        return
    presenter_dir = Path(__file__).resolve().parent.parent / 'TeachingPresenter'
    if not (presenter_dir / 'svg_diagrams.py').is_file():
        raise FileNotFoundError('Chybí svg_diagrams.py v TeachingPresenteru.')
    sys.path.insert(0, str(presenter_dir))
    try:
        from svg_diagrams import static_notebook_cell
        static_notebook_cell(cell)
    finally:
        sys.path.pop(0)


def student_notebook(source):
    """Conservative metadata allowlist; retained cell source and output data stay intact."""
    import nbformat
    result = copy.deepcopy(source)
    for key in list(result):
        if key not in {"nbformat", "nbformat_minor", "metadata", "cells"}:
            del result[key]
    result.metadata = {}
    retained = []
    for original in result.cells:
        meta = original.get("metadata", {})
        slide = meta.get("slideshow", {}).get("slide_type", "-")
        tags = meta.get("tags", [])
        if "teacher-only" in tags or slide == "notes":
            continue
        trace = student_trace_metadata(meta)
        allowed_cell = {"cell_type", "id", "source", "metadata"}
        if original.cell_type == "markdown":
            allowed_cell.add("attachments")
        if original.cell_type == "code":
            allowed_cell.update({"execution_count", "outputs"})
        for key in list(original):
            if key not in allowed_cell:
                del original[key]
        original.metadata = {}
        if trace is not None:
            original.metadata["teacherapp"] = trace
        if slide in ("slide", "subslide", "fragment", "skip", "-"):
            original.metadata["slideshow"] = {"slide_type": slide}
        if original.cell_type == "markdown" and "attachments" in original:
            # Keep only attachments actually referenced in the retained Markdown.
            decoded_source = unquote(original.source)
            original.attachments = {name: value for name, value in original.attachments.items()
                                    if re.search(r"attachment:" + re.escape(name) + r"(?=$|[\s)\]>'\"])", decoded_source)}
            if not original.attachments:
                del original["attachments"]
        if original.cell_type == "code":
            for output in original.get("outputs", []):
                allowed_output = {"output_type", "name", "text", "data", "metadata", "execution_count", "ename", "evalue", "traceback"}
                for key in list(output):
                    if key not in allowed_output:
                        del output[key]
                if "metadata" in output:
                    output.metadata = {}
        static_student_diagrams(original)
        retained.append(original)
    result.cells = retained
    nbformat.validate(result)
    return result



def embed_student_images(notebook, source_path):
    """Keep explicitly referenced Markdown images with the exported notebook."""
    root = source_path.resolve().parent
    def embed(cell, url):
        parsed = urlsplit(url)
        if parsed.scheme in {"attachment", "data"}:
            return url
        if parsed.scheme or parsed.netloc:
            raise ValueError("Studentský notebook obsahuje vzdálený obrázek: " + url)
        relative = Path(unquote(parsed.path))
        if relative.is_absolute() or not relative.parts or ".." in relative.parts:
            raise ValueError("Obrázek musí být uvnitř složky notebooku: " + url)
        image = (root / relative).resolve()
        try:
            image.relative_to(root)
        except ValueError:
            raise ValueError("Obrázek vede mimo složku notebooku: " + url)
        if not image.is_file():
            raise FileNotFoundError("Obrázek nebyl nalezen: " + url)
        mime = mimetypes.guess_type(image.name)[0]
        if not mime or not mime.startswith("image/"):
            raise ValueError("Nepodporovaný typ obrázku: " + url)
        content = image.read_bytes()
        name = "image-" + hashlib.sha256(content).hexdigest()[:20] + image.suffix.lower()
        cell.setdefault("attachments", {})[name] = {mime: base64.b64encode(content).decode("ascii")}
        return "attachment:" + name
    markdown_image = re.compile(r"(!\[[^\]]*\]\()(<[^>]+>|[^\s)]+)([^)]*\))")
    html_image = re.compile(r"(<img\b[^>]*\bsrc=[\"'])([^\"']+)([\"'])", re.IGNORECASE)
    for cell in notebook.cells:
        if cell.cell_type != "markdown":
            continue
        cell.source = markdown_image.sub(lambda m: m.group(1) + embed(cell, m.group(2).strip("<>")) + m.group(3), cell.source)
        cell.source = html_image.sub(lambda m: m.group(1) + embed(cell, m.group(2)) + m.group(3), cell.source)
    return notebook


def input_fingerprint(source_bytes, profile, rendered_body=b""):
    digest = hashlib.sha256()
    for item in (b"TeachingApp-export-v2", profile.encode("utf-8"), source_bytes, Path(__file__).read_bytes(), rendered_body):
        digest.update(len(item).to_bytes(8, "big"))
        digest.update(item)
    lock = Path(__file__).parent / "requirements-lock.txt"
    if lock.exists():
        digest.update(lock.read_bytes())
    for folder in (Path(__file__).resolve().parent.parent / 'TeachingPresenter',):
        if (folder / 'svg_diagrams.py').is_file():
            for name in ('svg_diagrams.py', 'presenter.py', 'theme.py'):
                item = folder / name
                if item.is_file():
                    digest.update(name.encode('utf-8'))
                    digest.update(hashlib.sha256(item.read_bytes()).digest())
            break
    if profile != "student-ipynb":
        base = Path(__file__).parent
        for name in ("assets/jquery.min.js", "assets/require.min.js", "assets/mathjax/MathJax.js", "reveal/dist/reveal.js", "reveal/dist/reveal.css", "reveal/plugin/notes/notes.js"):
            path = base / name
            if path.is_file():
                digest.update(name.encode("utf-8"))
                digest.update(hashlib.sha256(path.read_bytes()).digest())
    return digest.hexdigest()


def export_student_ipynb(source_path, staging):
    import nbformat
    source_bytes = source_path.read_bytes()
    raw = json.loads(source_bytes.decode("utf-8-sig"))
    if not isinstance(raw, dict) or raw.get("nbformat") != 4:
        raise ValueError("Podporován je pouze nbformat 4.")
    notebook = nbformat.reads(source_bytes.decode("utf-8-sig"), as_version=4)
    nbformat.validate(notebook)
    filtered = embed_student_images(student_notebook(notebook), source_path)
    nbformat.validate(filtered)
    staging.mkdir(parents=True, exist_ok=True)
    destination = staging / (source_path.stem + "_student.ipynb")
    with destination.open("x", encoding="utf-8", newline="\n") as output:
        nbformat.write(filtered, output, version=4)
    nbformat.validate(nbformat.read(destination, as_version=4))
    if hashlib.sha256(source_path.read_bytes()).digest() != hashlib.sha256(source_bytes).digest():
        destination.unlink(missing_ok=True)
        raise RuntimeError("Zdrojový notebook se během exportu změnil.")
    return {"ok": True, "profile": "student-ipynb", "output": destination.name,
            "input_sha256": hashlib.sha256(source_bytes).hexdigest(),
            "input_fingerprint": input_fingerprint(source_bytes, "student-ipynb", destination.read_bytes()),
            "output_sha256": hashlib.sha256(destination.read_bytes()).hexdigest()}





def prepare_student_render(notebook):
    """Render raw cells and active outputs as text; never execute notebook output code."""
    for cell in notebook.cells:
        trace = cell.get("metadata", {}).get("teacherapp", {}).get("trace")
        if cell.cell_type == "markdown" and trace:
            captions = ["%d. %s" % (step["line"], html.escape(step.get("caption", ""))) for step in trace["steps"]]
            cell.source += "\n\n### Průběh vykonávání\n\n" + "\n".join(captions) + "\n"
        if cell.cell_type == "raw":
            cell.source = html.escape(cell.source)
        if cell.cell_type != "code":
            continue
        for output in cell.get("outputs", []):
            data = output.get("data", {})
            for mime in list(data):
                if mime in {"application/javascript", "application/vnd.jupyter.widget-view+json", "application/vnd.jupyter.widget-state+json"}:
                    data.setdefault("text/plain", "[Active output omitted from PDF]")
                    del data[mime]
            svg = data.get("image/svg+xml")
            if svg:
                text = "".join(svg) if isinstance(svg, list) else svg
                if re.search(r"<\s*(?:script|foreignObject)\b|\son[a-z]+\s*=|(?:javascript|https?|file):", text, re.IGNORECASE):
                    raise ValueError("SVG output contains active or external content.")
    return notebook


def sanitize_rendered_student_html(body):
    """Clean user-rendered HTML, leaving nbconvert and Reveal runtime scripts intact."""
    import bleach
    from bs4 import BeautifulSoup
    tags = set(bleach.sanitizer.ALLOWED_TAGS) | {"p", "div", "span", "img", "pre", "code", "h1", "h2", "h3", "h4", "h5", "h6", "table", "thead", "tbody", "tfoot", "tr", "th", "td", "hr", "br", "blockquote", "del", "sup", "sub", "dl", "dt", "dd", "details", "summary"}
    attributes = {"*": ["class", "id", "title"], "a": ["href", "name", "title"], "img": ["src", "alt", "width", "height", "title"], "td": ["colspan", "rowspan"], "th": ["colspan", "rowspan"]}
    soup = BeautifulSoup(body, "html.parser")
    for node in soup.select(".jp-RenderedHTMLCommon"):
        cleaned = bleach.clean(node.decode_contents(), tags=tags, attributes=attributes, protocols={"http", "https", "mailto", "data"}, strip=True)
        node.clear()
        fragment = BeautifulSoup(cleaned, "html.parser")
        node.append(fragment)
    return str(soup)


def copy_teacher_assets(body, source_path, staging):
    # Copy only explicit local references from retained teacher HTML. Never copy a whole source tree.
    from bs4 import BeautifulSoup
    root = source_path.resolve().parent
    copied = []
    for node in BeautifulSoup(body, "html.parser").find_all(["img", "script", "link", "audio", "video", "source", "a"]):
        value = node.get("src") or node.get("href")
        if not value or value.startswith("#"):
            continue
        parsed = urlsplit(value)
        if parsed.scheme or parsed.netloc:
            if parsed.scheme.lower() == "file" or len(parsed.scheme) == 1:
                raise ValueError("Absolutní lokální cesta není v prezentaci povolena: " + value)
            if node.name in {"img", "script", "link", "audio", "video", "source"} and parsed.scheme not in {"data", "blob"}:
                raise ValueError("Prezentace obsahuje vzdálený zdroj: " + value)
            continue
        relative = Path(unquote(parsed.path))
        if not relative.parts:
            continue
        if relative.parts[0] in {"assets", "reveal"} and (staging / relative).is_file():
            continue
        if relative.is_absolute() or any(part in {"..", "."} for part in relative.parts):
            raise ValueError("Cesta zdroje musí být uvnitř složky notebooku: " + value)
        original = (root / relative).resolve()
        try:
            original.relative_to(root)
        except ValueError:
            raise ValueError("Cesta zdroje vede mimo složku notebooku: " + value)
        if not original.is_file():
            raise FileNotFoundError("Lokální zdroj nebyl nalezen: " + value)
        target = staging / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        if not target.exists():
            shutil.copy2(original, target)
        copied.append(target)
    return copied


def export_rendered(source_path, staging, profile):
    import nbformat
    from nbconvert import HTMLExporter, SlidesExporter
    source_bytes = source_path.read_bytes()
    raw = json.loads(source_bytes.decode("utf-8-sig"))
    if not isinstance(raw, dict) or raw.get("nbformat") != 4:
        raise ValueError("Podporován je pouze nbformat 4.")
    notebook = nbformat.reads(source_bytes.decode("utf-8-sig"), as_version=4)
    nbformat.validate(notebook)
    if profile == "teacher-html":
        presenter_dir = Path(__file__).resolve().parent.parent / "TeachingPresenter"
        if not (presenter_dir / "presenter.py").is_file():
            raise FileNotFoundError("Chybí šablona TeachingPresenteru.")
        sys.path.insert(0, str(presenter_dir))
        import presenter
        prepared = embed_student_images(copy.deepcopy(notebook), source_path)
        original_reader = presenter.read_nb
        try:
            presenter.read_nb = lambda _: prepared
            body, _, _ = presenter.build(source_path, student=False, evaluate=False, editable=False)
        finally:
            presenter.read_nb = original_reader
        staging.mkdir(parents=True, exist_ok=True)
        output = staging / (source_path.stem + "_prezentace.html")
        output.write_text(body, encoding="utf-8")
        if hashlib.sha256(source_path.read_bytes()).digest() != hashlib.sha256(source_bytes).digest():
            raise RuntimeError("Zdrojový notebook se během exportu změnil.")
        return {"ok": True, "profile": profile, "output": output.name,
                "input_sha256": hashlib.sha256(source_bytes).hexdigest(),
                "input_fingerprint": input_fingerprint(source_bytes, profile, body.encode("utf-8")),
                "output_sha256": hashlib.sha256(output.read_bytes()).hexdigest()}
    if profile != "teacher-html":
        notebook = prepare_student_render(student_notebook(notebook))
    staging.mkdir(parents=True, exist_ok=True)
    slides = profile in ("teacher-html", "student-slides-pdf")
    if slides:
        reveal = Path(__file__).parent / "reveal"
        if not (reveal / "dist" / "reveal.js").is_file():
            raise FileNotFoundError("Chybí lokální Reveal.js, viz návod exportéru.")
        shutil.copytree(reveal / "dist", staging / "reveal" / "dist")
        shutil.copytree(reveal / "plugin", staging / "reveal" / "plugin")
        renderer = SlidesExporter(reveal_url_prefix="reveal")
    else:
        renderer = HTMLExporter()
    assets = Path(__file__).parent / "assets"
    if not (assets / "require.min.js").is_file() or not (assets / "jquery.min.js").is_file() or not (assets / "mathjax" / "MathJax.js").is_file():
        raise FileNotFoundError("Chybí offline závislosti exportéru.")
    shutil.copytree(assets, staging / "assets")
    renderer.jquery_url = "assets/jquery.min.js"
    renderer.require_js_url = "assets/require.min.js"
    renderer.mathjax_url = "assets/mathjax/MathJax.js?config=TeX-AMS_CHTML-full,Safe"
    renderer.exclude_input_prompt = True
    renderer.exclude_output_prompt = True
    renderer.sanitize_html = False
    renderer.embed_images = True
    body, resources = renderer.from_notebook_node(notebook, resources={"metadata": {"path": str(source_path.parent)}})
    if profile != "teacher-html":
        body = sanitize_rendered_student_html(body)
    theme = """<style>
.reveal .slides { text-align: left; color: #20303b; font-family: Calibri, Arial, sans-serif; }
.reveal .slides section { border-top: 8px solid #006090; padding-top: 28px; }
.reveal h1, .reveal h2, .reveal h3 { color: #006090; text-transform: none; }
.reveal pre { white-space: pre-wrap; overflow-wrap: anywhere; }
@media print {
  @page { size: A4; margin: 19mm 18mm 20mm; }
  body { font-family: Calibri, Arial, sans-serif; font-size: 10pt; line-height: 1.45; color: #20303b; }
  .jp-RenderedHTMLCommon h1, .jp-RenderedHTMLCommon h2, .jp-RenderedHTMLCommon h3 { color: #006090 !important; break-after: avoid; }
  .jp-RenderedHTMLCommon h1 { font-size: 23pt; }
  .jp-RenderedHTMLCommon h2 { font-size: 15pt; border-bottom: 1px solid #b9d1df; padding-bottom: 4pt; margin-top: 16pt; }
  .jp-RenderedHTMLCommon h3 { font-size: 12pt; }
  pre { font-size: 9pt; line-height: 1.4; background: #f0f3f5; padding: 8pt; white-space: pre-wrap; overflow-wrap: anywhere; break-inside: avoid; }
  table { width: 100%; border-collapse: collapse; font-size: 9pt; }
  td, th { border: 1px solid #bacbd5; padding: 5pt; } th { background: #e5eff5; }
}
</style>"""
    body = body.replace("</head>", theme + "</head>", 1)
    # Remove optional CDN-only modules; offline exports never load remote scripts.
    body = re.sub(r'<script type="module">\s*import mermaid.*?</script>', '', body, flags=re.DOTALL)
    body = re.sub(r'<script src="https://cdnjs\.cloudflare\.com/ajax/libs/mathjax/[^" ]+"[^>]*>\s*</script>', '', body, flags=re.DOTALL)
    if re.search(r'<img\b[^>]*\bsrc=["\'](?:https?:)?//', body, re.IGNORECASE):
        raise ValueError("Notebook obsahuje vzdálený obrázek; před exportem jej uložte lokálně nebo jako přílohu.")
    # External scripts and images can leak data or silently break offline exports.
    # Refuse unresolved local paths rather than copying arbitrary notebook resources.
    resource_signature = b""
    if profile == "teacher-html":
        copied_assets = copy_teacher_assets(body, source_path, staging)
        for asset in sorted(set(copied_assets)):
            resource_signature += str(asset.relative_to(staging)).replace("\\", "/").encode("utf-8") + b"\0" + hashlib.sha256(asset.read_bytes()).digest()
    html_path = staging / ("teacher.html" if profile == "teacher-html" else "render.html")
    with html_path.open("x", encoding="utf-8", newline="\n") as f:
        f.write(body)
    if profile != "teacher-html":
        from playwright.sync_api import sync_playwright
        with sync_playwright() as playwright:
            try:
                browser = playwright.chromium.launch()
            except Exception as exc:
                raise RuntimeError("Chromium pro PDF nelze spustit. Ověřte Python prostředí a nainstalujte pro něj prohlížeč podle notebook-exporter/README.md (playwright install chromium). " + str(exc)) from exc
            try:
                page = browser.new_page()
                page.route("http://**/*", lambda route: route.abort())
                page.route("https://**/*", lambda route: route.abort())
                page.goto(html_path.resolve().as_uri() + ("?print-pdf" if slides else ""), wait_until="networkidle")
                page.emulate_media(media="print")
                if slides:
                    page.wait_for_timeout(1000)
                else:
                    page.add_style_tag(content="@page{size:A4;margin:18mm} body{font-family:Calibri,Arial,sans-serif;color:#20303b} pre{white-space:pre-wrap!important;overflow-wrap:anywhere!important} img{max-width:100%} h1,h2,h3{break-after:avoid} img,pre,table{break-inside:avoid}")
                output = staging / (source_path.stem + ("_student_prezentace.pdf" if slides else "_student.pdf"))
                page.pdf(path=str(output), format="A4", landscape=slides, print_background=True)
            finally:
                browser.close()
        if not output.read_bytes().startswith(b"%PDF-"):
            raise ValueError("Výsledný PDF není platný.")
        # Intermediate HTML is not a deliverable and may contain public source code.
        html_path.unlink()
        shutil.rmtree(staging / "assets")
        if (staging / "reveal").exists():
            shutil.rmtree(staging / "reveal")
    else:
        output = html_path
    if hashlib.sha256(source_path.read_bytes()).digest() != hashlib.sha256(source_bytes).digest():
        raise RuntimeError("Zdrojový notebook se během exportu změnil.")
    return {"ok": True, "profile": profile, "output": output.name,
            "input_sha256": hashlib.sha256(source_bytes).hexdigest(),
            "input_fingerprint": input_fingerprint(source_bytes, profile, body.encode("utf-8") + resource_signature),
            "output_sha256": hashlib.sha256(output.read_bytes()).hexdigest()}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--diagnose", action="store_true")
    parser.add_argument("--input", type=Path)
    parser.add_argument("--profile", choices=["student-ipynb", "teacher-html", "student-handout-pdf", "student-slides-pdf"])
    parser.add_argument("--staging", type=Path)
    args = parser.parse_args()
    try:
        if args.diagnose:
            result = diagnose()
            code = 0 if result["ok"] else 2
        elif args.input and args.profile and args.staging:
            if args.input.resolve().parent == args.staging.resolve():
                raise ValueError("Staging nesmí být složkou zdrojového notebooku.")
            result = (export_student_ipynb(args.input, args.staging) if args.profile == "student-ipynb" else export_rendered(args.input, args.staging, args.profile))
            code = 0
        else:
            raise ValueError("Zadejte --diagnose nebo --input, --profile a --staging.")
    except Exception as exc:
        result = {"ok": False, "error": type(exc).__name__, "message": str(exc)}
        code = 1
    print(json.dumps(result, ensure_ascii=False))
    return code


if __name__ == "__main__":
    sys.exit(main())







