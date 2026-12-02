import copy
import importlib.util
from pathlib import Path
import tempfile
import unittest

import nbformat

spec = importlib.util.spec_from_file_location("exporter", Path(__file__).with_name("exporter.py"))
exporter = importlib.util.module_from_spec(spec)
spec.loader.exec_module(exporter)


class StudentExportTests(unittest.TestCase):
    def test_svg_diagrams_are_animated_in_teacher_html_and_static_in_student_notebook(self):
        from playwright.sync_api import sync_playwright
        svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" aria-label="Schéma"><rect x="1" y="1" width="10" height="10" class="fragment"/></svg>'
        notebook = nbformat.v4.new_notebook(cells=[nbformat.v4.new_markdown_cell('# Schéma\n\n' + svg, metadata={"slideshow": {"slide_type": "slide"}})])
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder); source = root / 'source.ipynb'; nbformat.write(notebook, source)
            teacher = exporter.export_rendered(source, root / 'teacher', 'teacher-html')
            student = exporter.export_student_ipynb(source, root / 'student')
            filtered = nbformat.read(root / 'student' / student['output'], as_version=4)
            self.assertIn('attachment:', filtered.cells[0].source)
            self.assertTrue(filtered.cells[0].attachments)
            with sync_playwright() as p:
                browser = p.chromium.launch()
                try:
                    page = browser.new_page()
                    page.goto((root / 'teacher' / teacher['output']).as_uri())
                    fragment = page.locator('.slide.active svg .fragment')
                    self.assertEqual(fragment.count(), 1)
                    self.assertFalse(fragment.is_visible())
                    page.keyboard.press('ArrowRight')
                    self.assertTrue(fragment.is_visible())
                finally:
                    browser.close()

    def test_practice_output_does_not_reveal_speaker_notes(self):
        from playwright.sync_api import sync_playwright
        notebook = nbformat.v4.new_notebook(cells=[
            nbformat.v4.new_code_cell("print('hello')", metadata={"slideshow": {"slide_type": "slide"}, "teacherapp": {"type": "practice", "speaker_notes": "PRIVATE_SPEAKER_NOTE"}}, outputs=[nbformat.v4.new_output("stream", name="stdout", text="stored result")]),
            nbformat.v4.new_markdown_cell("PRIVATE_SLIDE_NOTE", metadata={"slideshow": {"slide_type": "notes"}}),
        ])
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder); source = root / "source.ipynb"; nbformat.write(notebook, source)
            result = exporter.export_rendered(source, root / "export", "teacher-html")
            html = (root / "export" / result["output"]).read_text(encoding="utf-8").replace('<head>', '<head><meta name="presenter-token" content="test">', 1)
            with sync_playwright() as p:
                browser = p.chromium.launch()
                try:
                    page = browser.new_page()
                    def respond(route):
                        if route.request.url.endswith('/api/action'):
                            route.fulfill(json={"output": "live result"})
                        else:
                            route.fulfill(body=html, content_type="text/html; charset=utf-8")
                    page.route("http://presenter.test/**", respond)
                    page.goto("http://presenter.test/")
                    page.locator('[data-action="run"]').click()
                    self.assertEqual(page.locator('.slide.active .output').inner_text(), 'live result')
                    self.assertNotIn('PRIVATE_SPEAKER_NOTE', page.locator('.slide.active').inner_text())
                    self.assertNotIn('PRIVATE_SLIDE_NOTE', page.locator('.slide.active').inner_text())
                    page.locator('[data-action="reveal"]').click()
                    page.locator('[data-action="reveal"]').click()
                    self.assertEqual(page.locator('.slide.active .output').inner_text(), 'stored result')
                    self.assertNotIn('PRIVATE_SPEAKER_NOTE', page.locator('.slide.active').inner_text())
                    self.assertFalse(page.locator('#notes').is_visible())
                    page.keyboard.press('n')
                    self.assertIn('PRIVATE_SPEAKER_NOTE', page.locator('#notes').inner_text())
                    self.assertIn('PRIVATE_SLIDE_NOTE', page.locator('#notes').inner_text())
                finally:
                    browser.close()

    def test_public_trace_survives_sanitization_and_pdf_render_without_private_fields(self):
        trace = {"type": "trace", "secret": "HIDDEN_TEACHER_FIELD", "trace": {"steps": [
            {"line": 1, "caption": "Nastav hodnotu", "globals": {"x": "1"}, "locals": None, "output": "", "returned": "", "secret": "HIDDEN_STEP_FIELD"}
        ]}}
        notebook = nbformat.v4.new_notebook(cells=[
            nbformat.v4.new_markdown_cell("```python\nx = 1\n```", metadata={"teacherapp": trace}),
            nbformat.v4.new_markdown_cell("PRIVATE_TRACE", metadata={"tags": ["teacher-only"], "teacherapp": trace}),
        ])
        original = copy.deepcopy(notebook)
        filtered = exporter.student_notebook(notebook)
        self.assertEqual(len(filtered.cells), 1)
        serialized = nbformat.writes(filtered)
        self.assertIn("Nastav hodnotu", serialized)
        self.assertNotIn("HIDDEN_TEACHER_FIELD", serialized)
        self.assertNotIn("HIDDEN_STEP_FIELD", serialized)
        self.assertNotIn("PRIVATE_TRACE", serialized)
        exporter.prepare_student_render(filtered)
        self.assertIn("Nastav hodnotu", filtered.cells[0].source)
        self.assertEqual(notebook, original)

    def test_teacher_trace_is_interactive_in_offline_html(self):
        from playwright.sync_api import sync_playwright
        notebook = nbformat.v4.new_notebook(cells=[nbformat.v4.new_markdown_cell(
            "# Krokování\n```python\nx = 1\nx = 2\n```", metadata={"slideshow": {"slide_type": "slide"}, "teacherapp": {"type": "trace", "trace": {"steps": [
                {"line": 1, "caption": "První krok", "globals": {"x": "1"}, "locals": None, "output": "", "returned": ""},
                {"line": 2, "caption": "Druhý krok", "globals": {"x": "2"}, "locals": None, "output": "", "returned": ""}
            ]}}})])
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder); source = root / "source.ipynb"; nbformat.write(notebook, source)
            result = exporter.export_rendered(source, root / "export", "teacher-html")
            with sync_playwright() as p:
                browser = p.chromium.launch()
                try:
                    page = browser.new_page()
                    page.route("http://**/*", lambda route: route.abort())
                    page.route("https://**/*", lambda route: route.abort())
                    page.goto((root / "export" / result["output"]).as_uri(), wait_until="load")
                    self.assertEqual(page.locator(".trace-caption").inner_text(), "První krok")
                    page.locator('[data-trace="next"]').click()
                    self.assertEqual(page.locator(".trace-caption").inner_text(), "Druhý krok")
                finally:
                    browser.close()

    def test_filters_private_cells_and_metadata_but_keeps_public_code_output(self):
        notebook = nbformat.v4.new_notebook(metadata={"secret": "ROOT_SECRET"}, cells=[
            nbformat.v4.new_markdown_cell("PRIVATE_SECRET", metadata={"tags": ["teacher-only"]}),
            nbformat.v4.new_markdown_cell("NOTES_SECRET", metadata={"slideshow": {"slide_type": "notes"}}),
            nbformat.v4.new_code_cell("print('ok')", metadata={"secret": "CELL_SECRET"}, outputs=[nbformat.v4.new_output("stream", name="stdout", text="ok")]),
            nbformat.v4.new_markdown_cell("![x](attachment:used.png)", attachments={"used.png": {"image/png": "YWJj"}, "unused.png": {"image/png": "SECRET_ATTACHMENT"}}),
        ])
        original = copy.deepcopy(notebook)
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "source.ipynb"
            (Path(folder) / "local.png").write_bytes(b"image-data")
            notebook.cells.append(nbformat.v4.new_markdown_cell("![local](local.png)"))
            original = copy.deepcopy(notebook)
            nbformat.write(notebook, path)
            result = exporter.export_student_ipynb(path, Path(folder) / "stage")
            self.assertTrue(result["ok"])
            serialized = (Path(folder) / "stage" / result["output"]).read_text(encoding="utf-8")
            for secret in ("PRIVATE_SECRET", "NOTES_SECRET", "ROOT_SECRET", "CELL_SECRET", "SECRET_ATTACHMENT"):
                self.assertNotIn(secret, serialized)
            filtered = nbformat.reads(serialized, as_version=4)
            self.assertEqual(filtered.cells[0].source, "print('ok')")
            self.assertEqual(filtered.cells[0].outputs[0].text, "ok")
            self.assertTrue(filtered.cells[-1].source.startswith("![local](attachment:image-"))
            self.assertTrue(filtered.cells[-1].attachments)
            self.assertEqual(notebook, original)
            with self.assertRaises(FileExistsError):
                exporter.export_student_ipynb(path, Path(folder) / "stage")


    def test_student_html_sanitization_keeps_images_and_removes_active_content(self):
        body = '<div class="jp-RenderedHTMLCommon"><h2>Heading</h2><img src="data:image/png;base64,YWJj" onerror="alert(1)"><script>alert(2)</script></div>'
        clean = exporter.sanitize_rendered_student_html(body)
        self.assertIn("<h2>Heading</h2>", clean)
        self.assertIn("data:image/png;base64,YWJj", clean)
        self.assertNotIn("onerror", clean)
        self.assertNotIn("<script>", clean)

    def test_teacher_assets_are_limited_to_source_folder(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            source = root / "source.ipynb"
            source.touch()
            (root / "assets").mkdir()
            (root / "assets" / "data.csv").write_text("content", encoding="utf-8")
            stage = root / "stage"
            stage.mkdir()
            copied = exporter.copy_teacher_assets('<a href="assets/data.csv">data</a>', source, stage)
            self.assertEqual(copied[0].read_text(encoding="utf-8"), "content")
            with self.assertRaises(ValueError):
                exporter.copy_teacher_assets('<a href="../secret.txt">secret</a>', source, stage)
            with self.assertRaises(ValueError):
                exporter.copy_teacher_assets('<a href="file:///C:/secret.txt">secret</a>', source, stage)

    def test_html_and_student_pdfs_use_filtered_notebook(self):
        import os
        import sys
        from playwright.sync_api import sync_playwright
        os.environ.setdefault("PLAYWRIGHT_BROWSERS_PATH", str(Path(sys.prefix) / "browsers"))
        notebook = nbformat.v4.new_notebook(cells=[
            nbformat.v4.new_markdown_cell("# Public slide", metadata={"slideshow": {"slide_type": "slide"}}),
            nbformat.v4.new_markdown_cell("PUBLIC_FRAGMENT", metadata={"slideshow": {"slide_type": "fragment"}}),
            nbformat.v4.new_markdown_cell("![image](attachment:pixel.png)", attachments={"pixel.png": {"image/png": "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+X3ioAAAAASUVORK5CYII="}}),
            nbformat.v4.new_markdown_cell("SECRET_NOTES", metadata={"slideshow": {"slide_type": "notes"}}),
            nbformat.v4.new_markdown_cell("SKIPPED_SLIDE", metadata={"slideshow": {"slide_type": "skip"}}),
            nbformat.v4.new_markdown_cell("PUBLIC_SUBSLIDE", metadata={"slideshow": {"slide_type": "subslide"}}),
            nbformat.v4.new_markdown_cell("SECRET_TEACHER", metadata={"tags": ["teacher-only"]}),
        ])
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "source.ipynb"
            (Path(folder) / "public-resource.txt").write_text("public file", encoding="utf-8")
            notebook.cells[0].source += "\n\n[Resource](public-resource.txt)"
            nbformat.write(notebook, path)
            teacher = exporter.export_rendered(path, Path(folder) / "teacher", "teacher-html")
            html = (Path(folder) / "teacher" / teacher["output"]).read_text(encoding="utf-8")
            self.assertEqual(["source_prezentace.html"], [p.name for p in (Path(folder) / "teacher").iterdir()])
            self.assertIn("SECRET_TEACHER", html)
            self.assertIn('data-notes="SECRET_NOTES"', html)
            self.assertNotIn("SKIPPED_SLIDE", html)
            self.assertIn("PUBLIC_SUBSLIDE", html)
            self.assertIn("data:image/png;base64,", html)
            with sync_playwright() as p:
                browser = p.chromium.launch()
                page = browser.new_page()
                page.route("http://**/*", lambda route: route.abort())
                page.route("https://**/*", lambda route: route.abort())
                page.goto((Path(folder) / "teacher" / teacher["output"]).as_uri(), wait_until="networkidle")
                self.assertGreater(page.locator(".slide.active").count(), 0)
                fragment = page.locator(".fragment")
                self.assertFalse(fragment.is_visible())
                page.keyboard.press("ArrowRight")
                self.assertTrue(fragment.is_visible())
                page.keyboard.press("ArrowRight")
                page.keyboard.press("n")
                self.assertIn("SECRET_NOTES", page.locator("#notes").inner_text())
                browser.close()
            for profile in ("student-handout-pdf", "student-slides-pdf"):
                staging = Path(folder) / profile
                result = exporter.export_rendered(path, staging, profile)
                self.assertTrue((staging / result["output"]).read_bytes().startswith(b"%PDF-"))
                self.assertEqual([result["output"]], sorted(p.name for p in staging.iterdir()))
                import shutil, subprocess
                pdftotext = shutil.which("pdftotext")
                if pdftotext:
                    text = subprocess.check_output([pdftotext, "-enc", "UTF-8", str(staging / result["output"]), "-"], text=True, encoding="utf-8")
                    self.assertIn("PUBLIC_FRAGMENT", text)
                    self.assertNotIn("SECRET_TEACHER", text)
                    self.assertNotIn("SECRET_NOTES", text)
                pdfimages = shutil.which("pdfimages")
                if pdfimages:
                    listing = subprocess.check_output([pdfimages, "-list", str(staging / result["output"])], text=True, encoding="utf-8")
                    self.assertRegex(listing, r"(?m)^\s*\d+\s+\d+\s+image\s")


if __name__ == "__main__":
    unittest.main()
