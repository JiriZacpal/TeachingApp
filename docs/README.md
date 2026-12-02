# TeachingApp – příprava verze 0.2.0

## Požadavky a spuštění

Windows a .NET 10 SDK. Ve složce projektu spusťte:

```powershell
dotnet restore desktop/TeachingApp.sln
dotnet run --project desktop/src/TeachingApp.Desktop/TeachingApp.Desktop.csproj
```

Konfigurace, databáze a logy jsou standardně v `%LOCALAPPDATA%\TeachingApp`. V Nastavení vyberte kořen výuky, VS Code, Python a databázi. Změna umístění databáze se provede po restartu pomocí SQLite backup API; zdrojová databáze zůstane zachována. Zálohu lze vytvořit i tlačítkem v Nastavení. Existující cílový soubor se nepřepisuje.

## Předměty a adresáře

V navigaci otevřete **Předměty**. Lze vyhledávat, filtrovat podle vybraného období, spravovat předměty a jejich verze, archivovat je a kopírovat verzi včetně lekcí. Předmět s verzemi a verzi s navázanými daty nelze trvale odstranit. Přiřazení adresáře patří k verzi a ukládá se relativně ke kořeni výuky. Automatické hledání navrhuje složky `ZS/zkratka` nebo `LS/zkratka`; přijetí návrhu vyžaduje výběr. Zrušení vazby nemaže soubory. Adresář lze otevřít v Průzkumníku nebo v nastaveném VS Code.

## Kurzy a lekce

V navigaci otevřete **Kurzy** a nahoře vyberte aktivní verzi nearchivovaného předmětu v nearchivovaném roce. Vlevo je seznam lekcí, vpravo detail vybrané lekce včetně složky a materiálů. Pomocí lišty lze lekce zakládat, upravovat, přesouvat nebo odebrat z evidence. Soubory na disku se tím nemažou. Tlačítko prohledání kurzu zobrazí návrhy materiálů a cílových lekcí; názvy, cílové lekce a pořadí lze před importem upravit. Při importu v kartě Materiály se prohledává pouze vybraná lekce.

Při kopírování verze předmětu nebo v průvodci novým rokem lze zachovat sdílené soubory, případně vybrat nadřazenou složku pro samostatnou kopii. Aplikace vytvoří novou složku bez přepisování existujících souborů. Pokud kopírování nebo databázová operace selže, již vytvořená kopie zůstává na disku a aplikace uvede její umístění. Kopírování odmítne propojené soubory a složky.
## Export notebook?

Na kartě **Prezentace** otevřete tlačítkem exportu výběr HTML prezentace, studentského notebooku a PDF. Před exportem uložte změny metadat. První nastavení Pythonu a Chromium, pravidla pro studentské soubory a omezení jsou v [návodu exportéru](../tools/notebook-exporter/README.md). Vygenerované soubory jsou výchozím nastavením neveřejné; obsah veřejných buněk včetně kódu a uložených výstupů před sdílením zkontrolujte.

## Příprava studentských materiálů

Na kartě **Prezentace** tlačítko TeachingPresenter otevře živou prezentaci v prohlížeči. Okno TeachingApp ponechte otevřené; jeho zavřením se lokální server ukončí. Používá Python nastavený v aplikaci a vyžaduje balíčky `mistune` a `Pygments` z [požadavků TeachingPresenteru](../tools/TeachingPresenter/requirements.txt). Při chybějících závislostech je nainstalujte do tohoto Pythonu ručně; při spuštění aplikace se nic neinstaluje. Tlačítka v prezentaci mohou spouštět kód notebooku s oprávněními uživatele, nejde o sandbox. Úprava kódu je volitelná a výchozí vypnutá. Stávající export studentských materiálů používá samostatný exportér s pravidly TeachingApp.

Buňky typu `trace` podle [dokumentace TeachingPresenteru](../tools/TeachingPresenter/README.md) umožňují ruční krokování v živé i exportované HTML prezentaci bez spuštění kódu. U veřejných buněk se údaje krokování zahrnou do studentského notebooku a jejich popisy do PDF; veškeré tyto údaje je proto před zveřejněním nutné zkontrolovat. Buňky `teacher-only` a poznámky se ze studentských výstupů nadále odstraňují.

Na kartě **Materiály** lze zkontrolovat soubory, spustit export vybraných profilů a otevřít HTML prezentaci samostatně v prohlížeči. PDF se otevírají v Microsoft Edge a notebook v editoru buněk. Export probíhá v samostatném okně, takže je možné přepnout na jinou lekci.

Zvolené výstupy se ukládají přímo do složky `export` v adresáři lekce. HTML prezentace používá šablonu TeachingPresenteru a obsahuje své prostředky. Před nahrazením existujícího souboru aplikace vyžádá potvrzení; ostatní existující soubory nemaže.

Po kontrole obsahu označte vybrané aktuální studentské výstupy a příklady bez řešení jako **Připraveno ke zveřejnění**. Schválení je navázáno na obsah souboru a u exportů i zdrojového notebooku; změna nebo nový export vyžadují opětovnou kontrolu. Starší exporty bez zaznamenaného hashe výstupu je nutné znovu vytvořit. Připravenost sama nic nezveřejňuje.

Tlačítko pro studentský balíček zobrazí všechny materiály, jejich stav a důvody vyloučení. V náhledu výslovně vyberte schválené soubory a uložte nový lokální ZIP. Původní notebook ani řešení se automaticky nepřidávají a žádná data se nenahrávají.

## STAG

Živé spojení s UPOL **není ověřeno ani implementováno**. Výsledek průzkumu a blokátory jsou v [STAG_UPOL.md](STAG_UPOL.md). Na obrazovce Předměty je výhradně **testovací import JSON**: tlačítkem v horní liště vyberte soubor syntetických dat, zkontrolujte náhled a potvrďte. Testovací import zapisuje do aktuální databáze, proto použijte samostatnou testovací databázi. Testovací ID nejsou ověřené identifikátory STAG. Ukázka je v [stag-test.json](stag-test.json). Zrušení náhledu nic neuloží; import je transakční a zachovává místní vazby adresářů. Konfliktní ID/zkratky a změny dat po vytvoření náhledu import zastaví.

## Databáze a migrace

Při spuštění se do SQLite postupně aplikují migrace `0001_shared_initial` až `0009_publication_approvals`. Evidují se v `__teachingapp_migrations`; další úpravy patří do nových migračních skriptů. Migrace zachovávají existující data. Neplatná stará data či konflikty normalizovaných hodnot mohou migraci zastavit; před opravou vytvořte zálohu. Migrace `0009` doplňuje evidenci schválených hashů a hashů exportovaných souborů. Historické migrace neupravujte.

## Testy a stav ověření

```powershell
dotnet test desktop/tests/TeachingApp.Tests/TeachingApp.Tests.csproj
```

Automatické testy používají izolované SQLite databáze a pokrývají migrace, vazby, CRUD, archivaci, kopírování verzí, lokální cesty, testovací import a zálohy. Pokud běžící aplikace drží soubory sestavení, testy lze sestavit do samostatné složky pomocí `-p:OutDir=C:/dev/TeachingApp/.test-output/`.

**Manuálně neověřeno:** úplný průchod WPF aplikací, včetně rozložení, přepínání lekcí při exportu, zobrazení na projektoru a otevírání skutečného Průzkumníka a VS Code. Podrobný postup pro samostatnou testovací databázi je v [checklistu pro Windows](ITERATION_02_WINDOWS_CHECKLIST.md). Živé STAG služby a práce s reálnými daty UPOL zůstávají neověřené. Web a worker nejsou dokončeným produkčním řešením.

## Vydání

Změny pro verzi 0.2.0 jsou v [CHANGELOG.md](../CHANGELOG.md). Kandidát zahrnuje automaticky ověřené části; neprovedené ruční WPF scénáře jsou výslovně uvedeny výše. Tag ani vydání zatím nevznikly.

