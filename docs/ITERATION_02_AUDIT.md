# Audit výchozího stavu iterace 2

Ověřeno v pracovním stromu před implementací 2.1 dne 29. 11. 2026. Repozitář obsahoval existující necommitované změny a soubory z iterace 1; byly zachovány. Před změnou prošlo sestavení a všech 47 testů (`dotnet test ... -p:OutDir=C:/dev/TeachingApp/.test-output/`).

- Doména a `TeachingAppDbContext` obsahovaly roky, semestry, předměty, verze a lekce. Lekce měla UUID, pořadí, název a osnovu; SQLite už zajišťovala jedinečnost pořadí v rámci verze. Chybělo transakční přeřazení i lokální cesta lekce.
- Migrační inicializátor používá SQL migrace `0001`–`0005`, transakce a evidenci verzí; při každém připojení infrastruktura zapíná cizí klíče. Tabulky `materials`, `material_revisions` a `publications` již existovaly ve sdíleném schématu, avšak neměly odpovídající doménový model/služby pro tuto etapu.
- `local_course_paths` a `local_material_paths` uchovávají lokální relativní cesty. `CourseDirectoryService` ověřuje existenci kořene, hranice cest a reparse pointy; žádná operace nemaže zdrojové soubory.
- Navigace umožňuje Přehled, Předměty, Nastavení a Akademické roky. Lekce a materiály jsou zatím budoucí moduly/záložky; jejich UI není součástí této etapy.
- V dostupném pracovním stromu nebyl nalezen `tools/notebook-exporter` ani žádný Python exportér. Starší README jej popisovalo, skutečný export proto nelze považovat za funkční; průzkum a implementace patří do TA-66 a násl.
- Živá integrace STAG je odložená a není závislostí iterace 2. Testovací import z iterace 1 je výslovně označený a není ostrou integrací.

## Výsledek etapy 2.1

Migrace `0006_content_model` přidává místní cestu lekce, hlavní notebook, místní stav materiálu a exportní záznamy. Metadata záměru zveřejnění zůstávají oddělená od tabulky skutečných publikací. Migrace vytváří pro existující materiály výchozí lokální metadata s vypnutým požadavkem zveřejnění. Testy zahrnují přechod ze schématu 0005 bez ztráty předmětů, materiálů, cest a nastavení a kontrolu cizích klíčů. Nové DTO a repozitáře/služby jsou přípravou pro další etapy, nikoliv hotové UI správy lekcí nebo exportů.
