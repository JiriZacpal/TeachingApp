# TeachingApp – Iterace 1: Základ aplikace a předměty

**Cílová verze:** 0.1.0  
**Platforma:** Windows, jeden vyučující  
**Odhad:** 29–43 hodin vývojářské práce (orientační)  
**Rozsah:** 8 etap, 40 úkolů

## Cíl iterace

Funkční desktopová aplikace s lokální SQLite databází, evidencí akademických roků a semestrů, předmětů a jejich verzí, mapováním adresářů a základním importem předmětů ze STAGu, pokud jsou dostupná potřebná oprávnění.

## Instrukce pro Codex

- Před zahájením úkolu prozkoumej existující repozitář, solution, SQL schémata, migrace a README. Nevytvářej druhý projekt, pokud již existuje.
- Implementuj pouze zadaný úkol nebo výslovně zadanou etapu. Zachovej existující funkce, názvy a konvence, pokud nejsou v rozporu se zadáním.
- Technologie: .NET 10, C#, WPF, MVVM (CommunityToolkit.Mvvm), SQLite, EF Core, dependency injection, Serilog. React a Cloudflare Worker zatím pouze jako existující kostra.
- Dodržuj vrstvy Domain, Application, Infrastructure, Integrations a Desktop. ViewModel nesmí obsahovat SQL ani přímou komunikaci s externími API. Používej asynchronní I/O, CancellationToken a srozumitelná česká hlášení.
- Používej anglické názvy tříd a databázových objektů, české uživatelské rozhraní. Identifikátory UUID a externí identifikátory STAG eviduj odděleně.
- Existující SQL schéma je výchozí smlouvou. Případné změny proveď verzovanou migrací; nepoužívej EnsureDeleted ani nepřepisuj existující uživatelskou databázi. Zvol jediný autoritativní mechanismus migrací a nemíchej nekontrolovaně EF migrace s ručními SQL migracemi.
- Nezapisuj hesla, tokeny ani osobní údaje do repozitáře či logů. V této iteraci nepřenášej osobní údaje studentů do cloudu.
- Po každém úkolu proveď dostupné sestavení a testy. Pokud prostředí něco neumožňuje, výslovně to uveď. Označ checkbox pouze po splnění akceptačních kritérií. Uveď změněné soubory, výsledky testů a zbývající problémy. Neprováděj commit bez pokynu uživatele.
- Pokud narazíš na nesoulad návrhu a skutečného schématu, zdokumentuj jej a navrhni nejmenší bezpečnou změnu.

## Přehled etap

| Etapa | Obsah | Odhad |
|---|---|---:|
| 1.1 | Inicializace projektu | 1–2 h |
| 1.2 | Databázová a aplikační vrstva | 5–7 h |
| 1.3 | Hlavní okno a design | 4–6 h |
| 1.4 | Nastavení aplikace | 2–3 h |
| 1.5 | Akademické roky a semestry | 3–4 h |
| 1.6 | Evidence předmětů | 6–8 h |
| 1.7 | Mapování adresářů | 3–5 h |
| 1.8 | STAG, testování a dokončení | 5–8 h |

## 1.1 Inicializace projektu

Závislosti: žádné. Výstup: sestavitelné vývojové prostředí.

- [ ] **TA-01 – Spustit inicializační skript.** Založ TeachingApp pomocí `init.ps1`, pokud dosud neexistuje. Hotovo: očekávaná struktura projektů existuje bez přepsání stávajících souborů.
- [ ] **TA-02 – Ověřit sestavení projektů.** Obnov závislosti a sestav .NET solution, React a Worker. Hotovo: dostupné buildy projdou, případné blokátory jsou zdokumentovány.
- [ ] **TA-03 – Inicializovat Git.** Nastav `.gitignore` pro buildy, databáze, logy, tajné údaje a lokální konfiguraci. Hotovo: repozitář je připraven na první commit.
- [ ] **TA-04 – Ověřit vývojové prostředí.** Zkontroluj SDK, Node.js, Python, VS Code a `.vscode/tasks.json`. Současně předběžně prověř dostupnost STAG API. Hotovo: návod ke spuštění odpovídá skutečnému projektu.

## 1.2 Databázová a aplikační vrstva

Závislosti: 1.1. Výstup: funkční lokální persistence a aplikační služby.

- [x] **TA-05 – Vytvořit doménové entity.** AcademicYear, Course, CourseEdition, Lesson a výčtové typy. Samostatná entita AcademicSemester nebyla vytvořena, protože schéma používá hodnotu LS/ZS přímo v course_editions.
- [x] **TA-06 – Implementovat TeachingAppDbContext.** EF Core, SQLite, konfigurace entit, klíče a vazby. Integrační test ověřuje čtení, zápis i vynucování cizích klíčů.
- [x] **TA-07 – Implementovat inicializaci databáze.** První spuštění a verzované SQL migrace včetně převzetí úplné existující DB; neznámé nebo neúplné schéma se bezpečně odmítne. Opakované spuštění zachovává data.
- [x] **TA-08 – Vytvořit repozitáře a dotazovací služby.** Rozhraní v Application, implementace v Infrastructure s asynchronním CRUD a filtrováním.
- [x] **TA-09 – Implementovat aplikační služby.** AcademicYearService, CourseService, CourseEditionService, validace a DTO.
- [x] **TA-10 – Nastavit Dependency Injection.** Registrace služeb, DbContextFactory a hlavního ViewModelu; WPF provider se při ukončení aplikace uvolní.
- [x] **TA-11 – Implementovat logování a ošetření chyb.** Serilog a centrální WPF/Task výjimky; UI zobrazuje obecnou zprávu a log neukládá text výjimky.

## 1.3 Hlavní okno a design

Závislosti: 1.2. Výstup: jednotné rozhraní a navigace.

- [x] **TA-12 – Vytvořit MainWindow.** Hlavička, navigace, obsahová oblast a stavový řádek jsou implementované; rozhraní reaguje na změnu velikosti a DPI.
- [x] **TA-13 – Implementovat navigační službu.** Jediná obsahová oblast mění obrazovky pomocí `INavigationService` a události změny cíle.
- [x] **TA-14 – Vytvořit postranní menu.** Nabídka obsahuje Přehled, Předměty, Rozvrh, Materiály, Studenty, Hodnocení, Zkoušení, Úkoly a Nastavení. Přehled je dostupný; budoucí moduly jsou neaktivní.
- [x] **TA-15 – Definovat společné styly.** Sdílené ResourceDictionary pro barvy, typografii, tlačítka, formuláře a DataGrid.
- [x] **TA-16 – Vytvořit společné dialogy.** `DialogService` poskytuje potvrzení, informaci a chybovou zprávu v jednotném okně s možností zrušení.
- [x] **TA-17 – Vytvořit Dashboard.** Přehled načítá nejaktuálnější akademický rok a počet předmětů přes `AcademicYearService` a `CourseService`.

## 1.4 Nastavení aplikace

Závislosti: 1.2; UI využívá 1.3. Výstup: trvale uložená lokální konfigurace.

- [x] **TA-18 – Implementovat SettingsService.** Načítání a ukládání lokálního nastavení. Hotovo: nastavení přežije restart.
- [x] **TA-19 – Vytvořit obrazovku Nastavení.** Kořenová složka výuky, cesta k DB, VS Code, Python. Hotovo: uživatel může cesty vybrat a uložit; změna umístění DB nesmí potichu ztratit data.
- [x] **TA-20 – Implementovat ověření cest.** Kontrola adresářů a externích nástrojů. Hotovo: chybějící či neplatná cesta je jasně indikována.
- [x] **TA-21 – Implementovat zálohu databáze.** Použij konzistentní SQLite backup mechanismus, nikoli prosté kopírování otevřené DB. Hotovo: záloha je čitelná a prošla kontrolou integrity.

## 1.5 Akademické roky a semestry

Závislosti: 1.2–1.4. Výstup: správa historických a aktuálních období.

- [x] **TA-22 – Vytvořit správu akademických roků.** Založení, editace, archivace. Hotovo: nelze vytvořit duplicitu; historie zůstává zachována.
- [x] **TA-23 – Implementovat nastavení semestrů.** ZS/LS, začátek a konec výuky, zkouškové období. Hotovo: validace dat a uložení fungují; tabulka `academic_semesters` a archivace mají migraci `0003_academic_periods`.
- [x] **TA-24 – Implementovat globální výběr období.** Akademický rok a semestr v hlavním okně. Hotovo: výběr filtruje seznam verzí a počty na přehledu a zůstane po restartu. Další moduly použijí stejný `PeriodSelectionService`.
- [x] **TA-25 – Vytvořit průvodce novým akademickým rokem.** Výběr předmětů k převzetí; sdílená služba `ICourseEditionCopyService` transakčně založí rok, vybrané verze a jejich lekce s novými UUID. Studenti, body, docházka a výsledky se nepřenášejí. TA-31 využívá stejnou službu také pro samostatné kopírování verzí v modulu Předměty.

## 1.6 Evidence předmětů

Závislosti: 1.5 (TA-25 lze dokončit po TA-31). Výstup: funkční modul Předměty.

- [x] **TA-26 – Vytvořit seznam předmětů.** DataGrid, vyhledávání, filtry podle období a řazení. Hotovo: seznam zobrazuje skutečná data a reaguje na filtry.
- [x] **TA-27 – Vytvořit formulář předmětu.** Katedra, zkratka, název, externí ID STAG. Hotovo: povinná pole mají validaci a zrušení formuláře neukládá změny.
- [x] **TA-28 – Implementovat CRUD operace.** Založení, editace, archivace. Hotovo: změny přetrvají restart a archivace nezničí historii.
- [x] **TA-29 – Vytvořit správu verzí předmětu.** Akademický rok, semestr a zakončení (zápočet, zkouška, obojí). Hotovo: databáze zabrání duplicitní verzi téhož předmětu v období.
- [x] **TA-30 – Vytvořit detail předmětu.** Základní údaje, historie, adresář, budoucí záložky Lekce, Rozvrh, Studenti, Hodnocení, Zkoušky, Úkoly. Hotovo: funkční části zobrazují vybraný předmět a jeho verzi.
- [x] **TA-31 – Implementovat kopírování verze předmětu.** Převzetí nastavení do dalšího období; zachování zdrojové verze. Hotovo: nové UUID, žádné duplicity, žádný přenos provozních výsledků; operace je transakční.
- [x] **TA-32 – Implementovat validaci.** Povinná pole, normalizace zkratek, duplicity, referenční vazby. Hotovo: neplatné údaje odmítá služba i odpovídající databázová omezení.

## 1.7 Mapování adresářů

Závislosti: 1.4 a 1.6. Výstup: vazba předmětů na skutečné studijní soubory.

- [x] **TA-33 – Implementovat CourseDirectoryService.** Kořen `vyuka`, relativní cesty v lokální DB, bezpečné sestavení absolutních cest. Hotovo: změna kořene nevyžaduje přepis všech vazeb.
- [x] **TA-34 – Implementovat automatické mapování.** Hledání `vyuka/LS/zkratka` či `vyuka/ZS/zkratka`. Hotovo: jednoznačný výsledek se nabídne, více kandidátů vyžaduje výběr, chybějící složka se označí.
- [x] **TA-35 – Implementovat ruční mapování.** Výběr složky, změna či zrušení vazby a kontrola dostupnosti. Hotovo: vazba se uloží k verzi předmětu a nemění fyzické soubory.
- [x] **TA-36 – Implementovat otevření složky a VS Code.** Spuštění Průzkumníka a editoru s argumenty bez nebezpečného skládání shellových příkazů. Hotovo: fungují i cesty s mezerami a chybějící nástroj je ošetřen.

## 1.8 STAG, testování a dokončení

Závislosti: 1.6–1.7; průzkum API začít již v 1.1. Výstup: verze 0.1.0.

- [x] **TA-37 – Ověřit dostupnost STAG API.** Prověř skutečné služby UPOL, autentizaci, identifikátory, oprávnění a podmínky práce s daty. Hotovo: konkrétní blokátor a veřejné podklady jsou v `docs/STAG_UPOL.md`; endpointy a identifikátory UPOL zatím nejsou ověřeny.
- [ ] **TA-38 – Implementovat základní import předmětů.** IStagService, DTO, klient, náhled změn, potvrzení, idempotentní import podle ověřených identifikátorů. Stav: testovací adaptér, náhled, potvrzení a idempotentní import jsou připraveny; ostrý klient a stabilní identifikátory UPOL jsou blokovány ověřením dle `docs/STAG_UPOL.md`.
- [x] **TA-39 – Vytvořit automatizované a integrační testy.** Databázové vazby, CRUD, migrace, kopírování, mapování, import, záloha. Hotovo: izolované SQLite testy procházejí; manuální WPF a spuštění externích programů jsou v `docs/README.md` označeny jako neověřené.
- [ ] **TA-40 – Dokončit dokumentaci a vydat verzi 0.1.0.** Aktualizuj README, návod ke spuštění, známé problémy, migrace a changelog. Stav: dokumentace a changelog připraveny; živý STAG a manuální akceptační scénáře nejsou ověřené. Git tag až po splnění kritérií a schválení uživatelem.

## Datový model a rozhodnutí k ověření

Výchozí tabulky: `academic_years`, `courses`, `course_editions`, `lessons`, `local_settings`, `local_course_paths`, `external_mappings`, `audit_log`. Skutečné názvy a sloupce nejprve ověř v `database/schema.sql` a `database/local.sql`.

Navržené rozšíření `academic_semesters`:

| Sloupec | Význam |
|---|---|
| id | UUID, PK |
| academic_year_id | FK na akademický rok |
| semester_type | ZS nebo LS, unikátní v rámci roku |
| teaching_start / teaching_end | Období výuky |
| exam_start / exam_end | Zkouškové období |

Implementováno se stávající dvojicí `academic_year_id` + ZS/LS. `academic_semesters` má složený primární klíč `(academic_year_id, semester_type)` bez dalšího UUID a obsahuje pouze termíny. `course_editions` si zachovává původní vazbu, takže existující verze nevyžadují doplnění smyšlených termínů. Termíny zadává uživatel; nová migrace zachovává původní záznamy. Datum konce výuky musí předcházet začátku zkouškového, oba intervaly leží uvnitř roku a ZS/LS se nepřekrývají. Zmenšení roku nesmí vyloučit uložený semestr.

Předmět je trvalá entita; verze předmětu je konkrétní akademický rok a semestr. Lekce patří k verzi předmětu. Lokální cesta patří k verzi a není publikována do cloudu.

## Doporučená struktura C#

```text
TeachingApp.Domain/Entities/       AcademicYear, AcademicSemester, Course, CourseEdition, Lesson
TeachingApp.Domain/Enums/          SemesterType, CompletionType
TeachingApp.Application/Interfaces/  ICourseRepository, IAcademicYearRepository, ISettingsService, IStagService
TeachingApp.Application/Services/  CourseService, CourseEditionService, AcademicYearService
TeachingApp.Application/DTOs/      CourseDto, CourseEditionDto, StagCourseDto
TeachingApp.Infrastructure/Persistence/  TeachingAppDbContext, DatabaseInitializer, Configurations, Repositories
TeachingApp.Infrastructure/Services/     SettingsService, CourseDirectoryService, DatabaseBackupService
TeachingApp.Integrations/Stag/     StagClient, StagService, StagOptions
TeachingApp.Desktop/Shell/         MainWindow, MainWindowViewModel
TeachingApp.Desktop/Features/      Dashboard, Courses, AcademicYears, Settings
TeachingApp.Desktop/Resources/     Colors.xaml, Buttons.xaml, DataGrid.xaml, Typography.xaml
TeachingApp.Desktop/Services/      NavigationService, DialogService
TeachingApp.Tests/                 Jednotkové a integrační testy
```

Strukturu přizpůsob již existujícím souborům, nepřesouvej je bez důvodu.

## Akceptační scénáře (Definition of Done)

- [ ] Aplikaci lze sestavit a spustit ve Windows.
- [ ] První spuštění vytvoří databázi; další spuštění zachová data.
- [ ] Nastavení přetrvá restart.
- [ ] Lze založit a upravit akademické roky a semestry.
- [ ] Lze založit, upravit a archivovat předmět.
- [ ] Lze evidovat více historických verzí předmětu.
- [ ] Lze filtrovat předměty podle roku a semestru.
- [ ] Databáze odmítne duplicitní verzi předmětu.
- [ ] Lze automaticky i ručně namapovat složku předmětu.
- [ ] Lze otevřít složku v Průzkumníku a VS Code.
- [ ] Import ze STAGu nevytváří duplicity, pokud je dostupné API; jinak je blokátor zdokumentován a adaptér otestován.
- [ ] Lze vytvořit konzistentní zálohu SQLite.
- [ ] Automatizované testy procházejí.
- [ ] Dokumentace odpovídá skutečné implementaci.

### Manuální scénáře

1. Čistá instalace → nastavení kořene výuky → založení akademického roku → dashboard.
2. Ruční založení předmětu a verze → mapování složky → restart → ověření uložených údajů.
3. Import STAG → náhled → potvrzení → opakovaný import bez duplicity a se zachováním lokálních cest.
4. Založení dalšího akademického roku → převzetí vybraných předmětů → kontrola zachování historie.
5. Záloha → ověření integrity záložní DB bez změny původní databáze.

## Mimo rozsah iterace

| Funkce | Iterace |
|---|---|
| Automatická detekce lekcí, IPYNB metadata, HTML/PDF export | 2 |
| Rozvrhové akce, hodiny, Google Calendar | 3 |
| D1, synchronizace, Nextcloud, publikování | 4 |
| Studenti, docházka, body, mobilní PWA | 5 |
| Zkoušení a protokoly | 6 |
| TaskHub a další rozšíření | 7 |

## Ukázkové zadání pro Codex

> Přečti docs/ITERATION_01.md a existující README a SQL schémata. Implementuj úkol TA-05. Dodrž architekturu a akceptační kritéria. Neimplementuj následující úkoly. Po dokončení spusť dostupné testy a sestavení, uveď změněné soubory a případné blokátory a aktualizuj stav TA-05 pouze při jeho skutečném dokončení.

## Poznámky k realizaci

- Název TeachingApp a rozsah jednoho vyučujícího jsou potvrzené.
- Rozšíření o academic_semesters je návrh, nikoli již provedená migrace.
- Dostupnost autentizovaných metod STAG UPOL a pravidla univerzity pro cloudové zpracování dat nejsou dosud ověřeny.
- Celý plán je vývojový backlog; žádný z úkolů zde není označen jako dokončený bez ověření skutečného repozitáře.
