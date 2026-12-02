# Iterace 2: ruční ověření ve Windows

Stav: **neprovedeno**. Automatické testy pokrývají služby a export, tento seznam eviduje samostatné vizuální a interaktivní ověření. Nejde o potvrzení, že scénáře prošly.

Použijte samostatnou testovací databázi a složku výuky s fiktivními daty. V nastavení ověřte Python a Chromium podle [návodu exportéru](../tools/notebook-exporter/README.md). Nepoužívejte pracovní kurz ani skutečné studentské údaje.

- [ ] Založte testovací rok, předmět a verzi; přiřaďte složku s jedním notebookem přímo v kořeni a dalším v podsložce `02_promenne`.
- [ ] Na kartě Kurzy spusťte prohledání kurzu, zkontrolujte navržené cílové lekce, upravte název a pořadí a importujte. Sken opakujte a ověřte, že nevznikly duplicity. Vyzkoušejte také zrušení importu.
- [ ] Přepněte mezi kurzy a lekcemi, upravte osnovu a zkontrolujte, že se detail i počet materiálů mění podle výběru. Sbalte a znovu rozbalte navigaci i seznam lekcí.
- [ ] V notebooku upravte tagy a typ snímku, uložte a znovu načtěte. U druhé kopie notebooku ověřte, že externí změna zabrání přepsání a nabídne opětovné načtení.
- [ ] Vyexportujte všechny čtyři profily. Ověřte jednotlivé výsledné soubory ve složce `export`, upozornění před nahrazením a obsah HTML a PDF včetně češtiny, obrázků a veřejného kódu. Vyloučené buňky a poznámky se nesmějí objevit ve studentských souborech.
- [ ] Otevřete HTML prezentaci samostatně a vyzkoušejte zobrazení na projektoru, fragmenty, poznámky a trace. V živé prezentaci spusťte pouze vlastní důvěryhodnou ukázku a zavřením řídicího okna ověřte ukončení serveru.
- [ ] Zkontrolujte jednotlivé studentské výstupy, označte vybrané jako připravené a vytvořte lokální ZIP. Prohlédněte jeho přesný obsah; zdrojový notebook a řešení nesmějí být automaticky přidány. Změňte zdroj a ověřte zneplatnění schválení.
- [ ] Vyzkoušejte otevření složky v Průzkumníku a notebooku ve VS Code s cestou obsahující mezery a české znaky. Při exportu přepněte lekci a ověřte, že aplikace zůstává ovladatelná.
- [ ] Vytvořte sdílenou i samostatnou kopii verze. Změňte soubor v samostatné kopii a ověřte, že originál zůstal stejný; ověřte také kopírování v průvodci novým rokem.
- [ ] Zavřete a znovu spusťte aplikaci se stejnou testovací databází. Ověřte lekce, osnovu, vazby materiálů, exporty a stav schválení.

Ke každé chybě zaznamenejte kroky, očekávaný a skutečný výsledek a verzi Windows. Živá integrace STAG je mimo rozsah iterace 2.
