# Changelog

**Čeština** · [English](CHANGELOG.en.md)

Všechny podstatné změny v projektu Gluko Widget.
Formát vychází z [Keep a Changelog](https://keepachangelog.com/cs/1.1.0/), verze se číslují podle [Semantic Versioning](https://semver.org/lang/cs/).

## [1.4.0] – 2026-12-20

Opravy a upozornění podle auditu v [issue #1](https://github.com/markobohunsky/gluko-widget/issues/1). Díky!

### Přidáno
- **Upozornění na velmi nízkou hodnotu**, které se neschová ani v celoobrazovkové aplikaci: výrazné okno nahoře uprostřed obrazovky, oznámení Windows a zvuk. Ve výchozím stavu zapnuté.
- Volitelná upozornění na nízkou a velmi vysokou hodnotu a na výpadek dat ze senzoru (výchozí po 30 minutách).
- Upozornění se opakuje, dokud stav trvá (výchozí každých 15 minut), a končí až při návratu kousek za hranici, aby neblikalo kolem prahu. Nastavení je v nové sekci **Upozornění** včetně tlačítka pro vyzkoušení.
- Diagnostický log v `%LOCALAPPDATA%\GlukoWidget\log.txt` (jen druh operace a chyby, nikdy e-mail, heslo, token ani hodnoty glukózy).
- Druhé spuštění programu otevře Nastavení běžícího widgetu, místo aby potichu skončilo.
- Po probuzení z režimu spánku se hodnoty načtou hned.

### Opraveno
- Po krátkém výpadku serveru nebo vypršení přihlášení se obnovování už nezastaví. Trvale se zastaví jen při špatném hesle nebo nepotvrzených podmínkách. Ostatní chyby se opakují s rostoucím odstupem (nejvýš 15 minut).
- Zámek účtu: widget respektuje dobu zámku od serveru (jinak čeká 5, 10, 20 a 30 minut) a během ní na server vůbec nesahá, ani po dvojkliku.
- Region účtu se ověřuje podle seznamu povolených serverů. Funguje i ruský region (`api.libreview.ru`).
- Neúplná nebo nečekaná odpověď serveru už nevede k pádu, ale ke srozumitelné hlášce.
- Rozlišují se požadavky LibreLinkUp: nové podmínky, nové zásady ochrany soukromí a potvrzení e-mailu.
- Uložení Nastavení během načítání dat už nemůže skončit chybou a nové načtení se nezahodí.
- Verze API se bere z programu, takže ji aktualizace programu vždy obnoví.
- Nastavení se ukládá bezpečně (nejdřív do dočasného souboru, se zálohou), takže ho pád při zápisu nepoškodí. Nesmyslné hodnoty v `settings.json` se opraví.
- Graf přeruší čáru tam, kde chybí data (zahřívání senzoru, ztráta signálu).
- Opakující se neočekávaná chyba ukáže okno jen jednou a zapíše se do logu.
- Ostré vykreslení při různém měřítku na více monitorech (manifest s PerMonitorV2).
- Panel na liště méně zatěžuje počítač: reaguje na přepnutí okna a dotazuje se řidčeji.
- Drobnosti: síťová spojení se obnovují (změna DNS se projeví bez restartu), heslo se v paměti nedrží jako součást klíče, ikony u hodin uvolňují písma.

## [1.3.1] – 2026-12-19

### Opraveno
- Panel na hlavním panelu už nepřekrývají tlačítka otevřených programů, když se lišta zaplní.
  - Na klasické liště (Windows 10 a lišty ve stylu Windows 10) si panel vyhradí vlastní místo a tlačítka programů se mu vyhnou. Po ukončení widgetu dostanou celou šířku zpět.
  - Na liště Windows 11 se panel při zaplnění schová a hodnota se dočasně ukáže jako ikona u hodin. Jakmile se místo uvolní, panel se vrátí.
- Na klasické liště je výchozí poloha panelu vždy vpravo u hodin (dříve mohl skončit přes tlačítko Start).

## [1.3.0] – 2026-12-19

### Přidáno
- **Jazykové mutace:** čeština, slovenština, angličtina, polština, němčina, maďarština, španělština, francouzština, italština a ukrajinština.
- Výběr jazyka hned v instalátoru (výchozí čeština, popisek „Jazyk (Language)“). Okno instalátoru se přepne okamžitě.
- Změna jazyka v Nastavení (okno se přepne hned a rozepsané hodnoty zůstanou) nebo rychle v menu 🌐.
- Čísla se zobrazují podle zvyklostí jazyka (desetinná čárka nebo tečka).

### Změněno
- Odinstalace se ptá dvěma jednoduchými otázkami (odinstalovat? smazat i nastavení?), aby texty seděly k tlačítkům Windows v jakémkoli jazyce.

## [1.2.0] – 2026-12-19

### Přidáno
- **Sledování více dětí najednou.** V Nastavení nebo v menu *Sledované osoby* se vybírá, koho zobrazit, a každé osobě jde dát vlastní jméno.
- Widget při více osobách ukazuje řádek pro každé dítě se jménem, hodnotou, šipkou trendu, malým grafem a stářím měření.
- Na hlavním panelu jsou hodnoty vedle sebe s iniciálou (při shodě začátečních písmen se použije víc písmen).
- U hodin má každé dítě vlastní ikonu s číslem.
- Blikání při velmi nízké nebo velmi vysoké hodnotě funguje pro každé dítě zvlášť.
- Ověření přihlášení v Nastavení ukáže aktuální hodnoty všech nalezených osob.
- Ukázkový režim s více dětmi (`--demo-people N`).

### Změněno
- Aktuální hodnoty všech osob se načítají jedním dotazem, historie pro graf jen jednou za 5 minut, takže účet je méně zatížený.
- Při přechodu mezi jednou a více osobami se widget sám zvětší nebo zmenší (pokud uživatel neměnil jeho velikost).
- Volba „Sledovaná osoba“ a „Zobrazované jméno“ se nahradily seznamem osob. Nastavení ze starší verze se převede automaticky.

## 1.1.0 – 2026-12-18

### Přidáno
- **Hodnota přímo na hlavním panelu Windows** v místě, kde Windows 11 ukazuje počasí. Panel se přizpůsobí zarovnání lišty, dá se myší posunout a v celoobrazovkové aplikaci se schová.
- **Ikona s číslem glukózy u hodin** v barvě podle pásma, s podrobnostmi po najetí myší.
- Volba *Kde zobrazovat*: plovoucí widget, panel na liště, ikona u hodin (aspoň jedno zůstane vždy zapnuté).
- Kliknutím na panel nebo ikonu se skryje nebo zobrazí plovoucí widget.
- Menu je stejné na widgetu, panelu i ikoně.

## 1.0.0 – 2026-12-18

### Přidáno
- První vydání.
- Přihlášení k LibreLinkUp (automatický výběr regionu, srozumitelné chybové hlášky).
- Plovoucí widget s velkou hodnotou, šipkou trendu, stářím měření a grafem historie.
- Barva textu podle pěti nastavitelných pásem, volba jednotek mmol/L a mg/dL.
- Blikání při velmi nízké nebo velmi vysoké hodnotě, upozornění na stará data.
- Nastavení průhlednosti a barvy pozadí, vždy navrchu, zamknutí polohy, spouštění s Windows.
- Heslo uložené šifrovaně ve Správci pověření Windows.
- Ochrana účtu: po chybném hesle se přihlášení automaticky neopakuje.
- Instalátor v jednom souboru včetně .NET 10 (bez práv správce), položka v *Nainstalovaných aplikacích* a odinstalace.
- Vlastní ikona aplikace.

### Opraveno
- Pád při otevření Nastavení při prvním spuštění (neuložená poloha okna).

[1.4.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.4.0
[1.3.1]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.3.1
[1.3.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.3.0
[1.2.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.2.0
