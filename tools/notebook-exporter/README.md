# Lokální export notebooků

Exportér zpracovává nbformat 4 bez spuštění kódu buněk. Nabízí HTML prezentaci vyučujícího, PDF studijní text, PDF prezentaci studentů a studentský IPYNB. V aplikaci je dostupný na kartě **Prezentace** tlačítkem Exportovat. Jednotlivé profily hlásí chyby samostatně a lze je zrušit.

## Instalace prostředí na Windows

Použijte Python 3.14 a v této složce spusťte následující příkazy. Pokud launcher `py` instalaci nenajde, nahraďte první příkaz cestou ke svému interpretru, například `& "C:\cesta\Python314\python.exe" -m venv .venv`.

```powershell
py -3.14 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements-lock.txt
$env:PLAYWRIGHT_BROWSERS_PATH = (Join-Path (Resolve-Path .venv) 'browsers')
.\.venv\Scripts\python.exe -m playwright install chromium
.\.venv\Scripts\python.exe exporter.py --diagnose
```

Do Nastavení aplikace zadejte absolutní cestu k `.venv\Scripts\python.exe` a použijte **Ověřit prostředí exportu**. Diagnostika kontroluje Python, verze přímých závislostí a Chromium; instalace se při běžném exportu nikdy nespouští. `requirements-lock.txt` zaznamenává všechny závislosti ověřené na Windows s Pythonem 3.14; `requirements.txt` uvádí přímé závislosti. Chromium patří do složky `browsers` virtuálního prostředí. Učitelská HTML prezentace používá šablonu TeachingPresenteru a lokální obrázky má vložené přímo v souboru. PDF se připravují v dočasném adresáři pomocí nbconvert a Chromium.

## Studentské výstupy

Buňky označené `teacher-only` a buňky slideshow typu `notes` se odstraní. Ostatní kód a uložené výstupy zůstávají podle zvolených pravidel zachovány. Proto před sdílením zkontrolujte obsah všech zachovaných buněk a výstupů; označení buňky jako veřejné samo o sobě nezaručuje, že neobsahuje citlivé údaje. Metadata notebooku a buněk jsou odstraněna s výjimkou typu slideshow; metadata výstupů a nepoužité přílohy se odstraní. Originální soubor se nemění. Vzdálené obrázky nejsou podporované; nahraďte je lokálním obrázkem nebo přílohou. Lokální obrázky použité ve studentském IPYNB se vloží jako přílohy. Soubory odkazované z kódu se automaticky nepřidávají. Při tvorbě PDF se aktivní HTML a JavaScript ve výstupech zneškodní; aktivní widgety se zobrazí jako textové upozornění. Podpora diagramů Mermaid není součástí offline výstupu.

## Kontrakt procesu

```powershell
.\.venv\Scripts\python.exe exporter.py --input C:\cesta\prednaska.ipynb --profile student-ipynb --staging C:\docasny-adresar
```

Profily jsou `teacher-html`, `student-handout-pdf`, `student-slides-pdf` a `student-ipynb`. Na stdout vrací jediný JSON s výsledkem a SHA-256 vstupu a výstupu; kód 0 znamená úspěch, 1 chybu exportu a 2 neúspěšnou diagnostiku. Export zapisuje do dočasného adresáře; aplikace ověří odpověď i hashe a přesune pouze výsledný soubor do `export` v adresáři lekce. Existující soubor nahradí až po potvrzení. Změněný zdroj přeruší export. Nové i aktualizované výstupy mají zveřejnění vypnuté.

Pro notebook `prednaska.ipynb` vznikají podle zvolených profilů soubory `prednaska_prezentace.html`, `prednaska_student.pdf` (studijní text), `prednaska_student_prezentace.pdf` a `prednaska_student.ipynb`.

Testy Python části: `.\.venv\Scripts\python.exe -m unittest discover -s . -p 'test_*.py'`. Pro ověření textu PDF test využije `pdftotext`, pokud je dostupný. .NET integrační test vyžaduje proměnnou `TEACHINGAPP_EXPORT_TEST_PYTHON` s cestou k interpreteru.



