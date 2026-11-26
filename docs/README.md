# TeachingApp – vývojový základ

## Instalace (Windows)
Předpoklady: .NET 10 SDK, Node.js 22.12+ (doporučeno aktuální LTS), VS Code, PowerShell 5.1/7, Python 3.11+ pro exporty. Rozbalte ZIP. V PowerShellu v rozbalené složce spusťte:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\init.ps1 -Destination D:\projekty\TeachingApp -OpenCode
```

Skript odmítne existující cílový adresář; při chybě může zůstat částečně vytvořený projekt. `-SkipRestore` vynechá instalaci balíčků (včetně volitelných .NET závislostí). Nic nenasazuje do cloudu.

## Lokální spuštění
- Desktop: `dotnet run --project desktop/src/TeachingApp.Desktop` (Windows). Zatím výchozí WPF okno.
- Web: `cd web; npm run dev` (zatím výchozí React obrazovka, ne instalovatelná PWA).
- Worker: `cd worker; npm run db:local; npm run dev`. Ověření `http://localhost:8787/api/v1/health`. Lokální Wrangler používá zástupné ID databáze; pro vzdálené prostředí je nutné vytvořit skutečnou D1 (`npx wrangler d1 create teachingapp`) a nahradit ID. Vzdálené migrace a deploy až po schválení infrastruktury a bezpečnostní implementaci.

## Databáze
`schema.sql` je výchozí společná migrace; `local.sql` je pouze pro SQLite na desktopu. V cílovém projektu je kanonická cloudová migrace `worker/migrations/0001_initial.sql`; kopii v `database/` udržujte shodnou. Další změny zavádějte verzovanými migracemi, ne přepisem již aplikované migrace. EF Core model a inicializaci desktopové DB je ještě nutné implementovat; SQL lze zkusit přes Python:

```powershell
python -c "import sqlite3,pathlib; c=sqlite3.connect('teachingapp.db'); c.executescript(pathlib.Path('database/schema.sql').read_text(encoding='utf-8')); c.executescript(pathlib.Path('database/local.sql').read_text(encoding='utf-8')); c.close()"
```

Zapínejte FK na každém SQLite spojení. UUID generujte klientsky. Časy ukládejte jednotně v UTC ISO 8601 (výchozí CURRENT_TIMESTAMP normalizujte na hranici API); lokální čas rozvrhu interpretujte v Europe/Prague. Body jsou celá čísla v setinách (200 = 2 body). Importy STAG párujte podle externích ID, identitu studenta ověřte proti skutečnému stabilnímu identifikátoru STAG. Zrušení zápisů neznamená smazání historie. Pravidla zápočtu JSON validujte typově v API, počítejte nad ukončenými relevantními termíny, rozlišujte neznámou docházku a absenci a zveřejňujte předběžný stav odděleně od udělení zápočtu.

## Export notebooku
V adresáři tools/notebook-exporter vytvořte `python -m venv .venv`, pak `.\.venv\Scripts\python.exe -m pip install -r requirements.txt` a `.\.venv\Scripts\python.exe -m playwright install chromium`. Spusťte `python export_notebook.py cesta.ipynb export pdf` (použijte Python z venv). Typy: slides, pdf, notebook. Slides jsou učitelský výstup, nikdy ho automaticky nepublikujte studentům. Studentský PDF/IPYNB odstraňuje vybrané tagy a všechny uložené výstupy kódu. Obrázky/relativní přílohy a metadata vyžadují kontrolu; skript není bezpečnostní sanitizér. Kód se nespouští. Export ověřte před zveřejněním.

## Zásady implementace
- D1 je autoritativní sdílený stav, SQLite lokální kopie, TaskHub vlastník úkolů, STAG vlastník oficiálních výsledků. Záznam změny a business operace musí být atomické; `applied_operations` zajišťuje idempotenci, `entity_versions` optimistické zamykání, `sync_changes` kurzor. Tyto mechanismy schéma připravuje, ale samo je neprovádí. Offline outbox je lokální.
- Losování: jediný INSERT SELECT nad dostupnými otázkami s unikátními omezeními, ověření identity a stavu kandidáta; opakovaný požadavek vrací již přidělený slot. Žádné offline losování.
- API musí kontrolovat členství a oprávnění, vazbu bodů na skutečnou skupinu studenta, vazbu aktivity na bodový záznam, rozsahy bodů, archivaci materiálů a neměnnost auditní historie. SQL kontroluje řadu, nikoli všechny doménové invarianty.
- Před cloudem ověřte povolení UPOL, identitu/SSO, STAG API, Nextcloud, TaskHub API. Nepublikujte neveřejné soubory ani výsledky bez autorizace. Žádné osobní údaje do Gitu. Pro ostrý provoz zálohy, audit, retenční pravidla, testy obnovy a bezpečnosti.
- První funkční etapa: EF Core model a inicializace SQLite, seznam předmětů, verze předmětů, lekce, lokální cesty. Další: materiály, rozvrh, poté synchronizace a web.
