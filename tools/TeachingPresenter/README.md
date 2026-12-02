# TeachingPresenter 0.1
Společný nástroj IS / ZPP2 / JCS2. Notebook je zdrojem, exporty se nepřepisují ručně. Python 3.10+; pro C# .NET SDK 10; pro odkazy VS Code příkaz `code` na PATH.

## Instalace (PowerShell)
```powershell
python -m pip install -r C:\dev\TeachingPresenter\requirements.txt
```
Pro PDF potřebuje WeasyPrint také systémové knihovny (na Windows může být nutné doinstalovat Pango přes MSYS2). HTML a server fungují bez importu WeasyPrint.

## Použití
Příklad: nastavte `$tool` a `$lesson` na skutečné cesty.
```powershell
$tool = 'C:\dev\TeachingPresenter\presenter.py'
$lesson = 'D:\vyuka\LS\ZPP2\zpp2_01_parametry_funkce\zpp2_01_parametry_funkce.ipynb'
python $tool serve $lesson --allow-edit --evaluate
python $tool html $lesson --teacher --evaluate
python $tool pdf $lesson
```
`serve` otevře prohlížeč, běží do Ctrl+C. `--allow-edit` dovoluje upravit kód ve snímku. Bez něj se spouští pouze registrovaný kód z notebooku. `--evaluate` vypočítá chybějící uložené výstupy Python procvičování; uložené výstupy mají přednost. Upravíte-li buňku, smažte její staré výstupy. `html` bez `--teacher` vynechává snímky typu solution a poznámky/odpovědi; `pdf` bez `--teacher` tvoří studijní text. `export` provede oba exporty se stejnou volbou `--teacher`. `--output` označuje cílový adresář; výchozí je `export` vedle notebooku. Offline HTML umí navigaci, kopírování a (učitelská verze) odhalení uložených výsledků, ale nikoli živý běh.

## Notebook: metadata
`metadata.presentation`: title, header, footer, duration. `cell.metadata.slideshow.slide_type`: slide/subslide (nový snímek), fragment nebo jiné (připojit k předchozímu), skip/notes (vynechat v prezentaci). `cell.metadata.teacherapp`: type (title, section, theory, example, practice, exercise, solution, summary, assignment, study, pdf_only, teacher_notes), duration v minutách, speaker_notes, run, links, language. Kód: buňka code nebo Markdown fenced blok s jazykem python/csharp. V případě více bloků na snímku se pro běh spojí v pořadí; samostatné alternativy je vhodné rozdělit na snímky. Python běží v novém procesu, bez předchozích proměnných. C# potřebuje explicitní `run` (např. `demo-03`), který vyhledá `priklady/kratke/demo-03.cs` nebo projekt `priklady/demo-03/*.csproj`; pokud soubor chybí, použije zobrazený kód. `links`: např. `[["priklad-02",128]]` nebo `[{"path":"priklady/demo.py","line":5}]`. Pro projekt s více soubory použijte přesnou cestu v links; starší ID složky vybírá první soubor podle názvu. Příklady musí být spustitelné samostatně; úryvky, neúplné a úmyslně chybné příklady mohou skončit chybou. Zachovává se původní obsah, automatické opravy kódu se neprovádějí. Obrázky podporovány jako notebook attachments (rastrové) nebo vložené data URI; lokální externí obrázky v živém režimu zatím nejsou obsluhovány. PDF je souvislý text, nikoli tisk snímků.

## Bezpečnost
Spouštějte pouze vlastní důvěryhodné notebooky/projekty. Programy běží s právy uživatele, nejde o sandbox. Server naslouchá pouze na 127.0.0.1, ověřuje Host, Origin a náhodný token a přijímá jen registrované akce. `--allow-edit` umožňuje vykonání upraveného zdrojového kódu. Nepoužívat na veřejné síti, nevystavovat port přes proxy. Timeout je 8 s pro Python, 60 s pro C#, 90 s pro projekty; není zárukou ukončení potomků procesu. Konzolové ukázky mají uzavřený stdin, interaktivní vstup ani GUI nejsou podporovány. PDF renderer může načítat odkázané zdroje, proto exportujte pouze důvěryhodné dokumenty. Studentský export není redakční nástroj: pokud je řešení přímo v textu, zůstane v něm; zkontrolujte výstup před sdílením.

## Integrace do TeachingApp
Použijte ProcessStartInfo s UseShellExecute=false, ArgumentList (nikoli skládání příkazové řádky), přesměrovaný stdout/stderr. `python presenter.py serve <ipynb> --no-browser --port 0 --allow-edit` vypíše JSON `{"event":"ready","url":"http://127.0.0.1:.../","slides":51}`. Po načtení otevřete URL v běžném prohlížeči nebo WebView2; ukončení procesu při zavření prezentace. Exporty vypíší JSON `{"event":"exported","files":[...]}`; nenulový návratový kód znamená chybu. Stdout čtěte po řádcích, stderr asynchronně. V nastavení aplikace evidujte cestu k Pythonu a nástroji. Doporučené služby: IPresentationService (export, start, stop), samostatný adaptér procesu; později lze runner nahradit .NET implementací bez změny notebooků. CLI je první integrační rozhraní, nejde o již integrovaný modul.

## Ověření
Export HTML i PDF na třech existujících noteboocích (IS 42 snímků, JCS2 36, ZPP2 51). HTTP běh Pythonu a editace ověřeny, neplatný token odmítnut. JCS2 registrace 13 krátkých C# ukázek, 3 spuštění projektu, 8 odkazů na soubor/řádek. .NET SDK a Windows VS Code nebyly v testovacím prostředí dostupné. Vizuálně zkontrolována první stránka PDF ZPP2; neproběhl úplný vizuální audit všech snímků.

## Trace slide (0.1.2)
Markdown buňka s typem `trace` a jedním blokem Python kódu. Metadata `teacherapp.trace.steps` obsahují line (1-based), caption, globals, locals (null mimo funkci), output a returned. Hodnoty jsou řetězce; shodné hodnoty se v tomto zjednodušeném diagramu zobrazují jako jeden objekt. Ruční kroky fungují offline; PDF obsahuje kód a popis kroků.
