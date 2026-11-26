# TaskHub 2.0 – práce s GitHubem na dvou počítačích

> Praktický návod pro Windows 11, Visual Studio Code a soukromý repozitář `JiriZacpal/TeachingApp`.
>
> **Kam uložit:** `C:\dev\TeachingApp\docs\GITHUB_PRACE_NA_DVOU_POCITACICH.md`.

## 1. Co je Git a co GitHub

- **Git** sleduje historii změn ve zdrojových souborech na tvém počítači.
- **Commit** je uložený bod v historii projektu. Samotný commit ještě nic neposílá na internet.
- **GitHub** uchovává vzdálenou kopii projektu; pro TaskHub doporučuji soukromý (**Private**) repozitář.
- **Push** odešle lokální commity na GitHub; **Pull** stáhne vzdálené změny a začlení je do místní větve.
- **Clone** jednorázově vytvoří na druhém počítači místní kopii repozitáře.
- **main** je naše hlavní vývojová větev.

**Důležité:** Git není průběžná synchronizace jako OneDrive. Změny se na druhý počítač dostanou až po `commit` + `push` na jednom a `pull` na druhém.

## 2. Jednorázové nastavení – první počítač

Tuto část proveď jen tehdy, pokud projekt ještě nebyl na GitHub úspěšně odeslán. Pokud už je repozitář na GitHubu naplněný a `git status` hlásí `up to date with 'origin/main'`, přeskoč rovnou na kapitolu 4.

1. Otevři `C:\dev\TeachingApp` ve VS Code.
2. Zkontroluj, že je nainstalovaný Git: `git --version`.
3. Zkontroluj nastavení:

```powershell
git status
git remote -v
git branch -avv
```

Pro náš projekt má vzdálený repozitář adresu:

`https://github.com/JiriZacpal/TeachingApp.git`

Pokud `git remote -v` neukáže žádný `origin`, přidej ho:

```powershell
git remote add origin https://github.com/JiriZacpal/TeachingApp.git
```

Pokud už `origin` existuje, **nepřidávej ho znovu**.

### Co musí být v `.gitignore`

Soubor `.gitignore` v kořeni projektu musí pokrývat nejméně následující položky (zachovej i ostatní pravidla, která v něm již jsou):

```gitignore
# .NET / MAUI
**/bin/
**/obj/
.vs/

# Node.js / web
**/node_modules/
**/dist/

# Secrets / soukromá konfigurace
.env
.env.*
!.env.example
**/appsettings.*.local.json
**/secrets.json

# Databáze / lokální data
*.sqlite
*.sqlite3
*.db
*.db-wal
*.db-shm
.wrangler/

# Výstupní balíčky a archiv původní kostry
*.apk
*.aab
TaskHub-2.0-MAUI-kostra.zip

# Osobní nastavení VS Code
.vscode/*.local.json
```

**Pozor:** `.gitignore` neodstraní soubory, které již Git sleduje. Před prvním odesláním proto vždy zkontroluj `git status` a `git diff --cached --name-only`. Neposílej API tokeny, hesla, privátní klíče, osobní údaje ani lokální databáze. Soukromý repozitář není náhrada bezpečného uložení hesel.

### První commit a první odeslání

Pokud `git status` uvádí `No commits yet`, postupuj takto:

```powershell
git add .
git diff --cached --name-only
git commit -m "Initial commit - TeachingApp"
git push -u origin main
```

Pokud by `push` hlásil, že vzdálená větev už obsahuje jiné commity, **nepoužívej `--force`**; viz kapitola 7.

## 3. Jednorázové nastavení – druhý počítač

1. Nainstaluj Git a VS Code a přihlas se ke stejnému GitHub účtu.
2. Otevři VS Code → `Ctrl+Shift+P` → **Git: Clone**.
3. Vlož adresu `https://github.com/JiriZacpal/TeachingApp.git`.
4. Vyber nadřazenou složku (např. `C:\dev`) – vznikne `C:\dev\TeachingApp`.
5. Otevři staženou složku ve VS Code.
6. V terminálu ověř:

```powershell
cd C:\dev\TeachingApp
git status
git remote -v
```

Na druhém PC **nezakládej nový Git repozitář** přes Initialize Repository – projekt už obsahuje `.git` díky klonování.

GitHub přenáší zdrojové soubory, dokumentaci a skripty, ale **neinstaluje** za tebe .NET, MAUI workload, Android SDK, JDK, Node.js ani další nástroje. Každý počítač potřebuje vlastní vývojové prostředí podle instalačního návodu projektu.

## 4. Každodenní pracovní postup (nejdůležitější část)

### Ráno / před zahájením práce

1. Otevři projekt ve VS Code.
2. Ve Správě zdrojového kódu (`Ctrl+Shift+G`) použij **Pull**, případně v terminálu:

```powershell
git pull --ff-only
```

`--ff-only` neprovádí automatické slučování rozvětvených historií; raději oznámí, že je třeba situaci vyřešit.

### Během programování

- Normálně upravuj soubory (i pomocí Codexu).
- Průběžně kontroluj změny ve Správě zdrojového kódu.
- Před commitem zkontroluj, že aplikace alespoň projde základním sestavením nebo požadovaným testem.
- Při větších úpravách dělej více menších commitů s výstižným názvem.

### Před odchodem od počítače / přechodem na druhý PC

1. Ulož všechny soubory (`Ctrl+K`, potom `S` ve VS Code, nebo běžné Uložit vše).
2. Podívej se na změny: `git status`.
3. Přidej požadované soubory do commitu. V terminálu můžeš použít:

```powershell
git add .
git diff --cached --name-only
git commit -m "Popis provedené změny"
git push
```

4. Na druhém PC **nejdříve** spusť `git pull --ff-only` a až potom pokračuj v práci.

**Ve VS Code bez příkazů:** panel **Správa zdrojového kódu** → zkontrolovat změny → **Stage Changes (+)** → zadat zprávu → **Commit** → **Push**. Na druhém PC pak **Pull**. Volba **Sync Changes** může provést Pull i Push; pro začátek doporučuji mít kroky oddělené, ať je jasné, co se děje.

### Mini-tahák

| Co chci | Příkaz |
|---|---|
| Stáhnout změny před prací | `git pull --ff-only` |
| Zjistit stav | `git status` |
| Zobrazit změněné soubory | `git diff --stat` |
| Připravit změny | `git add .` |
| Zkontrolovat, co odešlu | `git diff --cached --name-only` |
| Uložit verzi projektu | `git commit -m "Popis změny"` |
| Odeslat commity na GitHub | `git push` |
| Zobrazit stručnou historii | `git log --oneline -10` |

## 5. Když pracuji skutečně současně na obou PC

Nejjednodušší a nejbezpečnější režim je **střídání počítačů**:

1. PC A: upravit → commit → push.
2. PC B: pull → upravit → commit → push.
3. PC A: pull → pokračovat.

Pokud budeš na obou počítačích upravovat stejné soubory současně, mohou vzniknout konflikty. Git je umí řešit, ale nesynchronizuje je sám v reálném čase. Pro dlouhodobou paralelní práci na oddělených funkcích se později mohou hodit samostatné větve (*branches*).

### Ověření I01-03: cesta tam a zpět

Pro test použij oba skutečné počítače a stejnou větev. Před každým přepnutím ověř `git status`; pokud jsou přítomné jiné změny, nejprve je bezpečně vyřeš. Nepřidávej do testovacího commitu nesouvisející soubory ani lokální data.

1. Na PC A ověř `git remote -v` a `git branch -vv`, stáhni aktuální větev pomocí `git pull --ff-only`. Proveď malou změnu v dokumentaci, zkontroluj ji pomocí `git diff`, vytvoř commit a odešli jej pomocí `git push`. Zaznamenej jeho hash z `git rev-parse HEAD`.
2. Na PC B otevři nebo naklonuj tentýž repozitář, ověř `origin` a větev, spusť `git pull --ff-only` a zkontroluj `git log -1 --oneline` i obsah změny. Hash musí odpovídat commitu z PC A.
3. Na PC B proveď další malou změnu dokumentace, zkontroluj `git diff`, vytvoř commit a spusť `git push`. Zaznamenej nový hash.
4. Na PC A spusť `git pull --ff-only` a ověř nový hash i obsah změny. Porovnej `git rev-parse HEAD` na obou počítačích; po dokončení mají být stejné a `git status` má ukázat čistý pracovní strom.

Do záznamu v roadmapě uveď datum, výsledek obou směrů a hashe commitů až po skutečném provedení. Pokud některý krok selže nebo druhý počítač není dostupný, test zůstává nedokončený. Při odmítnutí `pull --ff-only` nejprve prozkoumej stav podle kapitoly 7, nevynucuj push ani nemaž změny.

## 6. Co se mezi počítači nepřenáší

| Přenáší se přes Git | Nepřenáší se přes Git |
|---|---|
| C#, TypeScript, React a ostatní zdrojáky | Nainstalované SDK, JDK, Node.js, workloady |
| `README.md`, `AGENTS.md`, dokumentace | `bin`, `obj`, `node_modules` |
| `taskhub.ps1` a další společné skripty | Hesla, tokeny, skutečné `.env` |
| Sdílené šablony konfigurace, např. `.env.example` | Lokální SQLite a emulovaná D1 data |

**TaskHub data:** Produkční data Cloudflare D1 a integrace Notion nejsou obsah Gitu. Lokální vývojová databáze může být na každém PC jiná. Nikdy nedávej přístupové údaje do commitů.

**Android nastavení:** Cesty jako `C:\Program Files\Eclipse Adoptium\jdk-17.0.21.10002-hotspot` nebo `C:\Android\Sdk` mohou být na každém PC jiné. Ideálně je nastavuj přes proměnné prostředí, případně používej lokální ignorovaný konfigurační soubor. Pokud `Directory.Build.props` obsahuje konkrétní místní cesty, nepřenášej jej bez úprav na druhý počítač.

## 7. Časté chyby a bezpečné řešení

### „Can't push refs to remote. Try running Pull first“

Na GitHubu jsou commity, které nejsou ve tvém počítači. Pokud nemáš neuložené změny, spusť:

```powershell
git status
git pull --ff-only
git push
```

Pokud `pull --ff-only` selže, protože se historie rozešly, **nic nemaž ani nevynucuj**. Nejprve si prohlédni stav (`git status`, `git log --oneline --graph --decorate --all -15`).

### „There is no tracking information for the current branch“

Aktuální lokální větev nemá nastavenou vzdálenou sledovanou větev. Ověř:

```powershell
git branch -avv
git remote -v
git ls-remote --heads origin
```

Pokud jde o novou lokální `main` a na GitHubu dosud neexistuje `main`, použij `git push -u origin main`. Pokud už vzdálená `main` existuje, je potřeba nejprve ověřit, zda mají větve společnou historii – pouhé nastavení upstreamu konflikty nevyřeší.

### „No commits yet“

Git sice sleduje složku, ale ještě nebyl vytvořen první commit. Po kontrole `.gitignore` a seznamu souborů proveď první `git add`, `git commit` a `git push -u origin main` (kapitola 2).

### „Local changes would be overwritten by merge“

Máš neuložené místní změny. Nejdříve je zkontroluj, případně ulož do commitu; teprve poté stahuj další změny. Pokud si nejsi jistý, žádné soubory nemaž.

### „Merge conflict“

Oba počítače změnily stejnou část souboru. Ve VS Code použij **Merge Editor**, rozhodni, které změny ponechat, poté konflikt označ jako vyřešený a dokonči příslušný merge/rebase. Pokud si nejsi jistý, nejprve zálohuj pracovní složku a požádej o pomoc s konkrétním výpisem `git status`.

### Pro jistotu: tyto příkazy nepoužívej bez rozmyslu

```text
git push --force
git reset --hard
git clean -fd
```

Mohou přepsat vzdálenou historii nebo odstranit místní práci.

## 8. Kontrola, že je vše synchronizované

```powershell
git status
```

Ideální stav je podobný následujícímu:

```text
On branch main
Your branch is up to date with 'origin/main'.

nothing to commit, working tree clean
```

Pak můžeš práci bez obav přesunout na druhý počítač. Nezapomeň ale, že **před prací na druhém PC musíš udělat Pull**.

---

## Doporučený zvyk

**Začínám práci → Pull. Končím práci → Commit a Push.**

To je prakticky všechno, co budeš v běžném provozu potřebovat.
