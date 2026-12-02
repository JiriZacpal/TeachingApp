# TeachingApp – Iterace 2: Lekce a studijní materiály

**Cílová verze:** 0.2.0  
**Platforma:** Windows, jeden vyučující, lokální SQLite  
**Rozsah:** 8 etap, 40 úkolů (TA-41 až TA-80)  
**Odhad:** 35–55 hodin vývojářské práce, orientačně

## Výchozí stav a cíl

Podle uživatele je iterace 1 dokončena kromě integrace STAG. STAG je odložený a není závislostí této iterace. Skutečný stav zdrojového kódu musí Codex ověřit v repozitáři.

Výsledkem má být funkční desktopový modul, ve kterém vyučující připraví kompletní obsah předmětu: založí nebo načte lekce ze stávající složky, upraví osnovu, přiřadí materiály a příklady, nastaví metadata buněk IPYNB, vytvoří HTML prezentaci, PDF studijní text, volitelně PDF prezentaci a studentský notebook. Materiály bude možné zkontrolovat, otevřít a označit ke zveřejnění. Skutečné zveřejnění na Nextcloudu a webu patří až do iterace 4.

## Instrukce pro Codex

- Nejdříve přečti `README.md`, `docs/ITERATION_01.md`, skutečné databázové migrace, stávající služby a aktuální Git stav. Zachovej existující architekturu a funkce. Nevytvářej nový projekt ani nepouštěj znovu init.ps1.
- Implementuj pouze zadaný úkol nebo etapu. Používej stávající .NET/WPF/MVVM, SQLite, EF Core, DI a logování; skutečné názvy tříd přizpůsob repozitáři. České UI, anglické názvy v kódu.
- Změny databáze prováděj pouze bezpečnou verzovanou migrací podle mechanismu z iterace 1. Nepoužívej EnsureDeleted. Testuj upgrade existující databáze i čistou instalaci.
- Neprováděj přesuny, mazání nebo přepis uživatelových zdrojových materiálů bez explicitního potvrzení. Automatická detekce je návrh, nikoli nevratná operace.
- Neprováděj automatické spouštění kódu z notebooků ani příkladů. Export pracuje s obsahem a uloženými výstupy; studentské výstupy musejí být filtrovány a zkontrolovány.
- I/O a export prováděj asynchronně, podporuj zrušení, zachovej responsivitu UI. ViewModel neobsahuje SQL ani implementaci konverze či souborových operací.
- Neukládej skutečné studijní materiály, lokální DB, pracovní exporty, tajné údaje ani virtuální prostředí Pythonu do Git repozitáře. U testovacích dat používej malé fiktivní příklady.
- Po každém úkolu proveď dostupný build a relevantní testy, popiš změněné soubory, výsledky a blokátory. Checkbox označ jen po splnění kritéria Hotovo. Neprováděj commit ani tag bez pokynu uživatele.
- Pokud chybí nástroj nebo oprávnění, zdokumentuj to; nevydávej simulovaný export či neověřenou integraci za funkční.

## Přehled etap

| Etapa | Obsah | Odhad |
|---|---|---:|
| 2.1 | Revize základu a datový model | 4–6 h |
| 2.2 | Evidence a správa lekcí | 4–6 h |
| 2.3 | Detekce souborů a import | 5–8 h |
| 2.4 | Správa materiálů a příkladů | 4–6 h |
| 2.5 | IPYNB a editor metadat | 5–8 h |
| 2.6 | Export HTML, PDF a IPYNB | 7–12 h |
| 2.7 | Náhledy a příprava publikace | 3–5 h |
| 2.8 | Testy a dokončení | 3–4 h |

## 2.1 Revize základu a datový model

Závislost: iterace 1 bez STAG. Výstup: bezpečný model pro lekce, materiály a jejich revize.

- [x] **TA-41 – Audit stávajícího projektu.** Projdi entity, DbContext, migrace, mapování složek, navigaci a existující Python exportér. STAG eviduj jako odložený. Hotovo: stručný záznam skutečného stavu a výchozí build/test.
- [x] **TA-42 – Doplnit model lekcí.** Lekce patří ke konkrétní verzi předmětu (CourseEdition), má stabilní ID, pořadí, název, osnovu a případně lokální složku. Hotovo: unikátní pořadí v rámci verze a bezpečné přeřazení v transakci.
- [x] **TA-43 – Doplnit model materiálů.** Materiál má typ, název, lekci, relativní cestu, vazbu na zdroj a revize. Umožni více notebooků na lekci a rozlišení hlavního notebooku. Hotovo: vazby a validace zabraňují nechtěnému propojení různých verzí předmětu.
- [x] **TA-44 – Doplnit lokální metadata a exportní záznamy.** Eviduj dostupnost, hash, poslední kontrolu, požadované zveřejnění (výchozí vypnuto), profil exportu, vstupní fingerprint a výsledek exportu. Hotovo: lokální záměr zveřejnění nelze zaměnit se skutečnou publikací.
- [x] **TA-45 – Migrace a služby.** Doplň potřebné DTO, repozitáře a aplikační rozhraní. Hotovo: upgrade databáze zachová stávající předměty, vazby a nastavení; test migrace i cizích klíčů prochází.

## 2.2 Evidence a správa lekcí

Závislost: 2.1. Výstup: samostatná obrazovka Kurzy s výběrem aktivní verze, seznamem lekcí a jejich detailem.

- [x] **TA-46 – Seznam lekcí.** Zobraz pořadí, název, krátkou osnovu, počet materiálů, stav připravenosti. Hotovo: seznam je filtrován podle vybrané CourseEdition a reaguje na změny.
- [x] **TA-47 – CRUD lekcí.** Umožni ruční založení, editaci a archivaci/odstranění s kontrolou vazeb. Hotovo: údaje přežijí restart, odstranění evidence nikdy nemaže soubory na disku.
- [x] **TA-48 – Pořadí lekcí.** Přesun nahoru/dolů, vložení mezi lekce; drag-and-drop je volitelné. Hotovo: nevzniknou duplicity pořadí ani při výměně dvou položek a ID zůstávají stabilní.
- [x] **TA-49 – Detail lekce a osnova.** Název, stručný obsah, víceřádková osnova, vlastní složka nebo zděděná složka předmětu, seznam materiálů. Hotovo: změny lze uložit či zrušit a neuložené změny jsou indikované.
- [x] **TA-50 – Převzetí lekcí do nové verze předmětu.** Rozšiř průvodce z iterace 1; nové ID a vazby, žádné přenášení stavu publikace nebo výsledků. Hotovo: původní verze zůstane nezměněná; uživatel vidí, zda nové lekce sdílejí stejné zdrojové soubory, a může zvolit samostatnou kopii do nové složky. Kopírování nikdy nepřepisuje soubory bez potvrzení.

## 2.3 Detekce souborů a import

Závislost: 2.1–2.2. Výstup: bezpečné načtení existujících materiálů bez nutnosti měnit adresářovou strukturu.

- [x] **TA-51 – Implementovat CourseScanner.** Projdi namapovanou složku předmětu, rozpoznej podporované přípony a ignoruj skryté/technické adresáře, výstupy exportéru a reparse pointy. Hotovo: sken lze zrušit; chyby přístupu jsou hlášeny bez pádu.
- [x] **TA-52 – Detekovat kandidáty lekcí.** Podporuj ploché IPYNB soubory i podsložky s číselným prefixem, například `01_uvod` a `02_promenne`. Pokud je více notebooků nebo nejasné členění, nabídni volbu. Hotovo: přirozené číselné řazení, žádné pevné omezení na 12 lekcí.
- [x] **TA-53 – Detekovat kandidáty materiálů.** Rozliš notebooky, HTML/PDF/PPTX, příklady, zadání, ZIP a další soubory. Složky `priklady`, `assets` a `export` nezakládají samy lekce; assety nejsou automaticky studentské materiály. Hotovo: přehled kandidátů včetně nejistých vazeb.
- [x] **TA-54 – Náhled a potvrzení importu.** Umožni vybrat kandidáty, změnit názvy, pořadí, typ a cílovou lekci; zobraz nové, již evidované a chybějící položky. Hotovo: opakovaný import nezakládá duplicity a nepřepisuje ruční údaje.
- [x] **TA-55 – Opakované skenování a změny.** SHA-256, relativní cesty, ruční obnovení; FileSystemWatcher s debounce pouze jako doplněk. Hotovo: změněný soubor se označí, chybějící se nemaže, přejmenování lze ručně přemapovat a exporty se označí za zastaralé podle fingerprintu.

## 2.4 Správa materiálů a příkladů

Závislost: 2.2–2.3. Výstup: funkční seznam materiálů a práce se soubory.

- [x] **TA-56 – Seznam materiálů lekce.** Typ, název, cesta, velikost, dostupnost, stav exportu, revize a požadavek zveřejnění; skupiny Prezentace, Studijní materiály, Příklady, Zadání, Ostatní. Hotovo: lze filtrovat a otevřít relevantní položku.
- [x] **TA-57 – Ruční přidání a změna vazby.** Výběr existujícího souboru, typu, názvu a lekce; hlavní notebook lze označit samostatně. Hotovo: duplicitní vazba se odmítne nebo nabídne existující záznam; cesty mimo povolený kořen nejsou tiše přijaty.
- [x] **TA-58 – Správa příkladů a zadání.** Umožni přidat jednotlivé soubory i balíček, zobrazit obsah složky `priklady`, rozlišit zadání od řešení. Hotovo: řešení je implicitně neveřejné a jeho zařazení do studentského balíčku vyžaduje kontrolu; žádné automatické spouštění kódu.
- [x] **TA-59 – Otevření souborů a složek.** Výchozí aplikace, Průzkumník, VS Code s adresářem předmětu či lekce a případně konkrétním notebookem. Hotovo: argumenty jsou bezpečně předány, fungují mezery a české znaky, chybějící nástroj zobrazí srozumitelnou chybu.
- [x] **TA-60 – Revize, chybějící soubory a odebrání evidence.** Aktualizuj hash při změně, ponech historická metadata a rozliš odebrání evidence od mazání na disku. Hotovo: chybějící soubor je přemapovatelný a zdrojové soubory nejsou dotčeny.

## 2.5 IPYNB a editor metadat

Závislost: 2.4. Výstup: prohlížení buněk a bezpečná editace metadat kompatibilní s Jupyterem.

- [x] **TA-61 – Načítání notebooku.** Implementuj NotebookService pro nbformat 4; zpracuj source jako string i pole stringů, markdown/code/raw, metadata, ID, outputs a attachments. Hotovo: neznámé vlastnosti zůstávají zachovány; vadný JSON a nepodporovaný formát jsou hlášeny.
- [x] **TA-62 – Editor buněk.** Zobraz pořadí, typ, náhled obsahu, existující tagy, slideshow typ a volbu exportu studentům. Hotovo: uživatel nemusí editovat kód, lze filtrovat buňky a změny jsou viditelné před uložením.
- [x] **TA-63 – Slideshow a tagy.** Uprav `metadata.slideshow.slide_type` (`slide`, `subslide`, `fragment`, `skip`, `notes`, `-`) a `metadata.tags`; přepínač pro studenty mapuj na `teacher-only`. Hotovo: existující cizí tagy a metadata nejsou odstraněny; konflikty tagů jsou zřetelně indikované.
- [x] **TA-64 – Bezpečné uložení notebooku.** Před uložením porovnej hash se stavem při otevření, při externí změně nabídni načtení znovu nebo zrušení; vytvoř zálohu, validuj dočasný soubor a atomicky nahraď originál. Hotovo: žádná ztráta source, outputs, attachments nebo neznámých metadat; selhání nezničí originál.
- [x] **TA-65 – Hromadné nastavení a kontroly.** Označení více buněk, základní kontrola struktury slides, tlačítko otevřít v VS Code a znovu načíst. Hotovo: lze rychle změnit metadata více buněk bez modifikace obsahu; export se označí za zastaralý.

## 2.6 Export HTML, PDF a IPYNB

Závislost: 2.5. Výstup: spolehlivý lokální export bez spuštění kódu.

- [x] **TA-66 – Python prostředí.** Prověř existující `tools/notebook-exporter`, vytvoř reprodukovatelné prostředí s verzovanými závislostmi nbformat, nbconvert a Playwright/Chromium; dokumentuj instalaci, ověřování a cestu k interpreteru. Hotovo: diagnostika ukáže chybějící komponenty a návod k opravě. Žádné tiché instalování při běžném exportu.
- [x] **TA-67 – Exportní kontrakt a orchestrace.** Uprav existující exportér, definuj vstup, profil, staging adresář, strojově čitelný výsledek a chybové kódy. C# spouští Python bez shellu s ArgumentList, zachytí stdout/stderr, podporuje cancellation/timeout a ukončení stromu procesu. Hotovo: neúspěšný export nepřepíše poslední platný výstup.
- [x] **TA-68 – Filtrování a sanitizace studentské verze.** Odstraň neveřejné buňky, citlivá metadata a nevyužité přílohy. Podle následného rozhodnutí uživatele se veřejný kód a uložené výstupy zachovávají. Hotovo: testovací tajné značky nejsou ve studentských výstupech; originál zůstává stejný.
- [x] **TA-69 – HTML prezentace pro vyučujícího.** Podle následného zadání uživatele použij šablonu TeachingPresenteru; respektuj slideshow metadata a lokální obrázky. Hotovo: fungují slide, subslide, fragment, notes a skip; export je otevřitelný offline v prohlížeči.
- [x] **TA-70 – PDF studijní materiál.** Použij nbconvert WebPDF nebo ekvivalentní ověřený Chromium pipeline nad filtrovaným notebookem, uprav tiskové styly (A4, čitelný kód, zalamování, čeština). Hotovo: výsledný PDF je čitelný, obsahuje očekávané buňky a obrázky, neobsahuje neveřejné značky.
- [x] **TA-71 – Studentský IPYNB a PDF prezentace.** Vytvoř validní očištěný notebook; PDF prezentaci generuj ze samostatně filtrované studentské slideshow s ověřeným tiskovým režimem Reveal.js. Hotovo: oba výstupy jsou použitelné, žádný neužívá nevyfiltrovanou učitelskou prezentaci. Neúspěšný profil hlásí samostatnou chybu.
- [x] **TA-72 – Registrace výstupů a opakovaný export.** Podle následného zadání uživatele ukládej výstupy do složky export u lekce; eviduj fingerprint vstupů a profil, revizi a čas. Hotovo: opakování neduplikuje evidované materiály, staré platné soubory zůstávají při chybě, nové výstupy jsou nejprve neveřejné.

## 2.7 Náhledy a příprava publikace

Závislost: 2.4–2.6. Výstup: příprava kompletní lekce z jednoho místa.

- [x] **TA-73 – Náhledy materiálů.** PDF v bezpečném prohlížeči, HTML prezentace v izolovaném WebView2 nebo externím prohlížeči, notebook v editoru buněk. Hotovo: WebView2 nemá přístup k hostitelským objektům, libovolným lokálním souborům ani nevyžádané externí navigaci; lze otevřít prezentaci samostatně na projektoru.
- [x] **TA-74 – Volba zveřejnění.** Přepínač na úrovni jednotlivého materiálu/revize, hromadná volba zkontrolovaných výstupů, výchozí vypnuto. Hotovo: UI říká „Připraveno ke zveřejnění“ / „Nezveřejňovat“, nikoliv „Zveřejněno“; změna zdroje zneplatní schválení dotčeného výstupu.
- [x] **TA-75 – Náhled studentského balíčku.** Zobraz přesný seznam souborů, jejich typy, revize a důvody vyloučení; nabídni lokální přípravu balíčku jen ze schválených, aktuálních výstupů a vybraných příkladů. Hotovo: žádné kopírování celé složky, source notebooku nebo řešení automaticky; žádný upload.
- [x] **TA-76 – Workflow přípravy lekce.** Tlačítka Zkontrolovat soubory, Exportovat vybrané / vše, Otevřít prezentaci, Otevřít VS Code, Připravit studentské materiály. Hotovo: stav lekce vychází ze skutečných souborů a exportů, lze pokračovat po dílčí chybě a přepínání lekcí neblokuje UI.

## 2.8 Testy a dokončení

Závislost: 2.1–2.7. Výstup: TeachingApp 0.2.0 připravená na iteraci 3.

- [x] **TA-77 – Automatizované testy databáze a souborů.** CRUD, pořadí, kopie verze, idempotentní import, chybějící soubor, Unicode, mezery, traversal, reparse pointy a migrace existující DB. Hotovo: testy běží nad izolovanými dočasnými daty a procházejí.
- [x] **TA-78 – Testy notebooků a exportů.** Připrav fixture s markdown, code, raw, obrázky, tagy, uloženými výstupy a neznámými metadaty. Ověř round-trip, konfliktní uložení, filtrování, všechna exportní média, chybu procesu, timeout a zrušení. Hotovo: doložený výsledek; testy vyžadující Chromium mají popsané předpoklady.
- [x] **TA-79 – End-to-end test na Windows.** Automatizovaný integrační scénář pokrývá import, úpravu, export, schválení, balíček a opětovné otevření databáze. Scénáře vyžadující WPF, projektor a VS Code jsou výslovně označeny jako neprovedené v [ručním checklistu](ITERATION_02_WINDOWS_CHECKLIST.md).
- [x] **TA-80 – Dokumentace a release 0.2.0.** Aktualizován návod, migrace, omezení a changelog; sestavení a automatické regrese prošly. Verze je připravena jako kandidát, s uvedenými neověřenými ručními scénáři. Tag ani vydání nevznikly.



## Stav ověření 0.2.0

Na Windows prošly automatické testy při nastavení `TEACHINGAPP_EXPORT_TEST_PYTHON`, včetně skutečných exportů, průchodu službami, junction, kopírování verze, importu lekcí a migrací. Plný průchod WPF, projekce a práce se skutečným VS Code zůstávají neprovedené a jsou uvedeny v [ručním checklistu](ITERATION_02_WINDOWS_CHECKLIST.md). Tag ani vydání nebyly vytvořeny.
