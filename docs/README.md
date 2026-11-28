# TeachingApp – vývojový základ

## Instalace (Windows)
Předpoklady: .NET 10 SDK, Node.js 22.12+ (doporučeno aktuální LTS), VS Code, PowerShell 5.1/7, Python 3.11+ pro exporty. Rozbalte ZIP. V PowerShellu v rozbalené složce spusťte:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\init.ps1 -Destination D:\projekty\TeachingApp -OpenCode
```

Skript odmítne existující cílový adresář; při chybě může zůstat částečně vytvořený projekt. `-SkipRestore` vynechá instalaci balíčků (včetně volitelných .NET závislostí). Nic nenasazuje do cloudu.

## Lokální spuštění
- Desktop: `dotnet run --project desktop/src/TeachingApp.Desktop` (Windows). Při startu inicializuje lokální SQLite databázi, pak otevře WPF shell s hlavní hlavičkou, postranní navigací, stavovým řádkem a Dashboardem. Budoucí moduly jsou v nabídce zatím neaktivní.
- Web: `cd web; npm run dev` (zatím výchozí React obrazovka, ne instalovatelná PWA).
- Worker: `cd worker; npm run db:local; npm run dev`. Ověření `http://localhost:8787/api/v1/health`. Lokální Wrangler používá zástupné ID databáze; pro vzdálené prostředí je nutné vytvořit skutečnou D1 (`npx wrangler d1 create teachingapp`) a nahradit ID. Vzdálené migrace a deploy až po schválení infrastruktury a bezpečnostní implementaci.

## Databáze
`worker/migrations/0001_initial.sql` je kanonické společné schéma (kopie je v `database/schema.sql`); `database/local.sql` doplňuje tabulky pouze pro SQLite. Desktop při prvním spuštění aplikuje obě SQL migrace v transakcích a eviduje je v `__teachingapp_migrations`. Další změny zavádějte novými verzovanými skripty, nikdy nepřepisujte již aplikovanou migraci. Pokud aplikace najde existující DB bez migračního záznamu, ověří úplnost známého schématu a bezpečně ji převezme; neúplnou či neznámou DB odmítne změnit. EF Core mapuje akademické roky, předměty, jejich verze a lekce. Samostatná tabulka akademických semestrů zatím neexistuje: semestr je uložen jako `LS`/`ZS` přímo ve verzi předmětu. DB a logy desktopu jsou v `%LocalAppData%\TeachingApp` (`teachingapp.db`, `logs`).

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
- Základ persistence: EF Core model a inicializace SQLite, repozitáře a aplikační služby pro akademické roky, předměty a jejich verze. Následuje UI seznamu předmětů a lekcí, lokální cesty, materiály, rozvrh, synchronizace a web.


## Lokální nastavení a záloha (1.4)

V navigaci otevřete **Nastavení**, vyberte složku výuky, `Code.exe`, `python.exe` a umístění databáze a zvolte **Uložit nastavení**. Neplatné cesty se popisují pod jednotlivými poli a brání uložení. Konfigurace je atomicky ukládána do `%LOCALAPPDATA%\TeachingApp\settings.json`. Poškozený soubor nastavení se nepřepisuje výchozí konfigurací.

Nová cesta databáze se použije při příštím spuštění. Do té doby aplikace pracuje s původní databází, která je na obrazovce výslovně uvedena. Při spuštění se data přenesou SQLite backup API, zkontrolují příkazem `PRAGMA integrity_check` a teprve potom se přepne konfigurace. Původní soubor zůstává zachován. Existující cíl nelze přepsat. Když přenos selže, zobrazí se chyba a aplikace dál používá původní databázi; cestu lze v Nastavení opravit nebo změnu zrušit nastavením původní cesty.

Tlačítko **Zálohovat databázi…** zálohuje aktuálně používanou databázi včetně potvrzených změn v SQLite WAL. Záloha se zveřejní v cílové cestě až po úspěšné kontrole integrity. Vyberte nový soubor; přepsání existující zálohy není povoleno.

Ověření: `dotnet test desktop/tests/TeachingApp.Tests/TeachingApp.Tests.csproj`. Testy nastavení pokrývají načtení po restartu, poškozenou konfiguraci, přenos databáze, ochranu existujících souborů a zálohu otevřené WAL databáze včetně čitelnosti a integrity.

## Akademické roky a semestry (1.5)

V navigaci otevřete **Akademické roky**. Zde lze založit nebo upravit rok a archivovat jej či obnovit. Názvy roků jsou jedinečné i mezi archivovanými záznamy. Archivace nemaže verze předmětů, lekce ani výsledky; před editací archivovaný rok obnovte.

Pro uložený rok zvolte ZS nebo LS a vyplňte začátek a konec výuky i zkouškového. Zkouškové následuje po výuce, termíny musí ležet uvnitř roku a ZS/LS se nesmějí překrývat. Nelze změnit hranice roku tak, aby vyloučily uložené termíny. Aplikace skutečné termíny škol nepředvyplňuje.

V horní liště hlavního okna vyberte akademický rok a semestr. Výběr se ukládá do lokálního nastavení, obnoví se po restartu a filtruje seznam verzí předmětů i počty předmětů a lekcí na přehledu. Archivované roky lze zvolit pro prohlížení historie. Budoucí seznamy mohou odebírat stejnou službu `PeriodSelectionService`.

Záložka **Průvodce novým rokem** provede zadáním nového období, výběrem verzí ze zdrojového roku a potvrzením souhrnu. Převezmou se pouze vybrané verze a jejich lekce s novými ID; studenti, body, docházka a výsledky se nepřenášejí. Rok a všechny vybrané verze vznikají v jedné transakci. Zdrojový rok zůstává zachován. Bez výběru předmětů lze založit prázdný rok; termíny semestrů se zadávají samostatně.

Migrace `0003_academic_periods` přidává archivaci a tabulku termínů se složeným klíčem roku a ZS/LS. Existující vazby verzí předmětů se nemění. Kopírovací služba je sdíleným základem pro TA-31; nyní přebírá data současného doménového modelu (verze a lekce). Budoucí konfigurace modulů bude TA-31 rozšiřovat výslovně, bez kopírování provozních výsledků.
