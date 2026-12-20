<p align="center">
  <b>Čeština</b> · <a href="README.en.md">English</a>
</p>

<p align="center">
  <img src="docs/ikona.png" width="96" alt="Ikona Gluko Widget">
</p>

<h1 align="center">Gluko Widget</h1>

<p align="center">
  Widget pro Windows 10 a 11, který zobrazuje aktuální glukózu ze senzoru <b>FreeStyle Libre</b> přes účet <b>LibreLinkUp</b>:
  na ploše, přímo na hlavním panelu i jako ikonu u hodin. Umí sledovat i více dětí najednou.
</p>

<p align="center">
  <a href="https://github.com/markobohunsky/gluko-widget/releases/latest"><b>⬇ Stáhnout instalátor</b></a> ·
  <a href="CHANGELOG.md">Changelog</a> ·
  <a href="#sestaven%C3%AD-ze-zdrojov%C3%A9ho-k%C3%B3du">Sestavení</a>
</p>

---

<p align="center">
  <img src="docs/widget.png" width="300" alt="Widget s jednou osobou">
  &nbsp;&nbsp;
  <img src="docs/widget-vice-deti.png" width="390" alt="Widget se třemi dětmi">
</p>

<p align="center">
  <img src="docs/hlavni-panel.png" height="40" alt="Hodnoty na hlavním panelu">
  &nbsp;&nbsp;
  <img src="docs/ikony-u-hodin.png" height="40" alt="Ikony s číslem u hodin">
</p>

<sub>Snímky jsou z ukázkového režimu s vymyšlenými daty.</sub>

## Funkce

### Zobrazení glukózy
- **Velká hodnota s šipkou trendu** (↓ ↘ → ↗ ↑) a stářím měření („před 2 min“).
- **Barva textu podle hodnoty.** Pro pět pásem (velmi nízká, nízká, cílové rozmezí, vysoká, velmi vysoká) si nastavíte hranici i barvu. Barva se vybírá z palety nebo zadává kódem `#RRGGBB`.
- **Jednotky mmol/L nebo mg/dL.** Přepnout jde i jedním kliknutím z menu, hranice se samy přepočítají.
- **Graf historie** za posledních 3, 6 nebo 12 hodin s vyznačeným cílovým rozmezím a body obarvenými podle pásma.
- **Blikání** při velmi nízké nebo velmi vysoké hodnotě (dá se vypnout).
- **Upozornění na stará data:** měření starší než 15 minut je šedé a přeškrtnuté, aby se nedalo splést s aktuálním.

### Upozornění
- **Velmi nízká hodnota** (ve výchozím stavu zapnuto): výrazné okno nahoře uprostřed obrazovky, oznámení Windows a zvuk. Okno se ukáže i přes video nebo hru v okně na celou obrazovku. Hru v exkluzivním režimu celé obrazovky nepřekryje, zvuk ale zazní.
- Volitelně i **nízká** a **velmi vysoká** hodnota a **výpadek dat** ze senzoru (výchozí po 30 minutách).
- Upozornění se opakuje, dokud stav trvá, a skončí až po návratu kousek za hranici. Vše se nastavuje v sekci **Upozornění** v Nastavení, kde je i tlačítko pro vyzkoušení.

### Kde všude glukózu vidíte
- **Plovoucí widget na ploše.** Přesouvá se myší, velikost se mění tažením rohu a text se přizpůsobí. Může být vždy navrchu a dá se zamknout. Průhlednost i barvu pozadí si nastavíte.
- **Přímo na hlavním panelu Windows**, tam, kde Windows 11 ukazuje počasí. Panel se sám přizpůsobí zarovnání lišty (na střed: vlevo, doleva: vpravo u hodin), dá se myší posunout a v celoobrazovkové hře nebo videu se schová. Tlačítka otevřených programů ho nepřekryjí: na klasické liště si vyhradí místo, na plné liště Windows 11 se hodnota přesune do ikony u hodin.
- **Ikona s číslem u hodin**, v barvě podle pásma. Po najetí myší ukáže jméno, hodnotu, trend a čas měření.
- Kliknutím na panel nebo ikonu skryjete nebo zobrazíte plovoucí widget. Mít glukózu jen na liště tedy jde.

### Více dětí najednou
- Pro rodiče, kteří v LibreLinkUp sledují víc osob. V Nastavení nebo v menu **Sledované osoby** zaškrtnete, koho chcete vidět, a můžete jim dát vlastní jména.
- Widget ukáže **řádek pro každé dítě**: jméno, hodnotu, šipku, malý graf a stáří měření.
- Na hlavním panelu jsou hodnoty vedle sebe s iniciálou (`A 7,3 →  T 11,3 ↗  E 3,4 ↘`) a **u hodin má každé dítě vlastní ikonu**.
- Hodnoty všech dětí se načtou jedním dotazem na server.

### Ostatní
- **Heslo je uložené šifrovaně** ve Správci pověření Windows, nikdy ne v souboru.
- **Ochrana účtu:** po chybném hesle se widget nepokouší přihlašovat znovu dokola. Když LibreLinkUp účet dočasně zamkne, widget počká, než zámek vyprší. Při výpadku serveru to zkouší dál s rostoucím odstupem.
- **Diagnostický log** v `%LOCALAPPDATA%\GlukoWidget\log.txt` pomůže najít příčinu problému. Neobsahuje e-mail, heslo ani hodnoty glukózy.
- **Spouštění s Windows** jedním zaškrtnutím.
- **Instalátor** v jednom souboru s celým .NET 10. Nainstaluje se jen pro aktuálního uživatele bez práv správce a odinstaluje se běžně přes Nastavení Windows.
- **10 jazyků:** čeština, slovenština, angličtina, polština, němčina, maďarština, španělština, francouzština, italština a ukrajinština. Jazyk se vybírá už v instalátoru a změnit ho jde v Nastavení nebo v menu 🌐.

## Instalace

1. Stáhněte `GlukoWidget-Setup.exe` z [posledního vydání](https://github.com/markobohunsky/gluko-widget/releases/latest).
2. Spusťte ho. Windows může zobrazit „Systém Windows ochránil váš počítač“, protože program není digitálně podepsaný. Klikněte na **Další informace → Přesto spustit**.
3. Nahoře vyberte jazyk (výchozí je čeština) a klikněte na **Nainstalovat**.
4. V Nastavení zadejte **e-mail a heslo do aplikace LibreLinkUp** (sledovací aplikace, ne LibreView), klikněte na **Ověřit přihlášení a načíst sledované osoby** a potom na **Uložit**.

**Požadavky:** Windows 10 nebo 11 (64bit) a účet LibreLinkUp, se kterým se v aplikaci FreeStyle Libre sdílí glukóza. Senzory, které se párují jen se čtečkou nebo s inzulinovou pumpou, do LibreLinkUp data neposílají.

**Aktualizace:** spusťte novější `GlukoWidget-Setup.exe` a klikněte na **Aktualizovat**. Nastavení zůstane zachované.

**Odinstalace:** Nastavení Windows → Aplikace → Nainstalované aplikace → Gluko Widget → Odinstalovat.

## Ovládání

| Akce | Jak |
|---|---|
| Přesunout widget | táhnout myší |
| Změnit velikost | táhnout pravý dolní roh |
| Obnovit hned | dvojklik na widget |
| Menu (osoby, jednotky, kde zobrazovat, nastavení…) | pravé tlačítko na widgetu, panelu na liště nebo ikoně |
| Posunout panel na liště | táhnout ho myší doleva/doprava |
| Skrýt nebo zobrazit widget | kliknout na panel na liště nebo na ikonu u hodin |

**Tip:** nové ikony u hodin Windows schovává pod šipku **^**. Přetáhněte je odtud na lištu. Pokud panel překrývá počasí, vypněte počasí v Nastavení Windows → Přizpůsobení → Hlavní panel → **Widgety**.

## Sestavení ze zdrojového kódu

Potřebujete [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
# vývojové sestavení a spuštění
dotnet run --project GlukoWidget -- --portable

# ukázkový režim s vymyšlenými daty (1 až 6 dětí)
dotnet run --project GlukoWidget -- --demo --demo-people 3

# instalátor (jeden exe soubor s .NET 10) do složky Instalator
.\build-installer.ps1
```

| Parametr | Význam |
|---|---|
| `--portable` | spustí widget bez nabídky instalace |
| `--demo` | ukázková data, bez přihlášení |
| `--demo-people N` | počet vymyšlených dětí v ukázkovém režimu |
| `--lang kód` | jazyk ukázkového režimu (`cs`, `sk`, `en`, `pl`, `de`, `hu`, `es`, `fr`, `it`, `uk`) |
| `--demo-mg N` | hodnota prvního dítěte v mg/dL (pro test barev) |
| `--demo-alerts` | v ukázkovém režimu zapne upozornění a vytvoří mezeru v grafu |
| `--snapshot soubor.png` | v ukázkovém režimu uloží obrázek widgetu, panelu a ikon a skončí |
| `--uninstall` | odinstalace (používá ji Windows) |

Struktura projektu:

| Soubor | Obsah |
|---|---|
| `LibreLinkClient.cs` | komunikace s LibreLinkUp (přihlášení, regiony, osoby, historie) |
| `Loc.cs` | jazykové mutace (všechny texty a překlady) |
| `MainWindow.xaml(.cs)` | plovoucí widget, obnovování dat, menu |
| `TaskbarPanel.cs` | hodnoty na hlavním panelu |
| `TrayIcon.cs` | ikony s číslem u hodin |
| `Alerts.cs` | upozornění na nízkou/vysokou hodnotu a výpadek dat |
| `Log.cs` | diagnostický log |
| `SettingsWindow.cs` | okno nastavení |
| `AppSettings.cs` | nastavení (`%APPDATA%\GlukoWidget\settings.json`) |
| `CredentialStore.cs` | uložení hesla do Správce pověření Windows |
| `Installer.cs` | vestavěný instalátor a odinstalace |

## Jak to funguje

Widget se přihlašuje stejným způsobem jako mobilní aplikace LibreLinkUp, tedy přes její **neoficiální** rozhraní (`api.libreview.io`). Účet se automaticky přesměruje na správný region (jen na servery ze seznamu povolených). Aktuální hodnoty všech sledovaných osob přijdou jedním dotazem v nastaveném intervalu (výchozí 1 minuta). Historie pro graf se načítá jednou za 5 minut.

## Upozornění

> [!WARNING]
> Gluko Widget **není zdravotnický prostředek** a slouží jen pro informaci. Léčebná rozhodnutí dělejte podle čtečky, aplikace FreeStyle Libre nebo podle pokynů lékaře. Data mohou být zpožděná nebo nedostupná.

Projekt používá neoficiální rozhraní, které může výrobce kdykoli změnit. Není nijak spojený se společností Abbott. FreeStyle Libre a LibreLinkUp jsou ochranné známky společnosti Abbott.

## Licence

[MIT](LICENSE)
