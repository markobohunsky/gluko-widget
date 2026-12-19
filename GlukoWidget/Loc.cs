using System.Globalization;

namespace GlukoWidget;

/// <summary>
/// Jazykové mutace. Každý text má překlad do všech jazyků v pořadí <see cref="Languages"/>.
/// Použití: L.T("Klic") nebo L.F("Klic", hodnota).
/// </summary>
public static class L
{
    public record Lang(string Code, string Native, string Culture);

    public static readonly Lang[] Languages =
    {
        new("cs", "Čeština", "cs-CZ"),
        new("sk", "Slovenčina", "sk-SK"),
        new("en", "English", "en-GB"),
        new("pl", "Polski", "pl-PL"),
        new("de", "Deutsch", "de-DE"),
        new("hu", "Magyar", "hu-HU"),
        new("es", "Español", "es-ES"),
        new("fr", "Français", "fr-FR"),
        new("it", "Italiano", "it-IT"),
        new("uk", "Українська", "uk-UA"),
    };

    public const string Default = "cs";
    public static string Current { get; private set; } = Default;

    public static void Set(string? code)
    {
        int i = Array.FindIndex(Languages, l => l.Code == code);
        if (i < 0) i = Array.FindIndex(Languages, l => l.Code == Default);
        Current = Languages[i].Code;
        try
        {
            var ci = CultureInfo.GetCultureInfo(Languages[i].Culture);
            CultureInfo.CurrentCulture = ci;
            CultureInfo.CurrentUICulture = ci;
            CultureInfo.DefaultThreadCurrentCulture = ci;
            CultureInfo.DefaultThreadCurrentUICulture = ci;
        }
        catch { /* jazyková data nejsou k dispozici – ponechat systémová */ }
    }

    public static string T(string key)
    {
        if (!Texts.TryGetValue(key, out var arr)) return key;
        int i = Array.FindIndex(Languages, l => l.Code == Current);
        return i >= 0 && i < arr.Length && !string.IsNullOrEmpty(arr[i]) ? arr[i] : arr[0];
    }

    public static string F(string key, params object?[] args) => string.Format(T(key), args);

    /// <summary>Popisek výběru jazyka, např. „Jazyk (Language)“.</summary>
    public static string LanguageLabel => Current == "en" ? T("Language") : T("Language") + " (Language)";

    private static readonly Dictionary<string, string[]> Texts = new();

    // pořadí: cs, sk, en, pl, de, hu, es, fr, it, uk
    private static void A(string key, string cs, string sk, string en, string pl, string de, string hu, string es, string fr, string it, string uk)
        => Texts[key] = new[] { cs, sk, en, pl, de, hu, es, fr, it, uk };

    static L()
    {
        // ---------- obecné
        A("Language", "Jazyk", "Jazyk", "Language", "Język", "Sprache", "Nyelv", "Idioma", "Langue", "Lingua", "Мова");
        A("Cancel", "Zrušit", "Zrušiť", "Cancel", "Anuluj", "Abbrechen", "Mégse", "Cancelar", "Annuler", "Annulla", "Скасувати");
        A("Save", "Uložit", "Uložiť", "Save", "Zapisz", "Speichern", "Mentés", "Guardar", "Enregistrer", "Salva", "Зберегти");
        A("UnexpectedError", "Neočekávaná chyba:", "Neočakávaná chyba:", "Unexpected error:", "Nieoczekiwany błąd:", "Unerwarteter Fehler:", "Váratlan hiba:", "Error inesperado:", "Erreur inattendue :", "Errore imprevisto:", "Неочікувана помилка:");
        A("ErrSavePassword", "Heslo se nepodařilo uložit (chyba {0}).", "Heslo sa nepodarilo uložiť (chyba {0}).", "Could not save the password (error {0}).", "Nie udało się zapisać hasła (błąd {0}).", "Das Passwort konnte nicht gespeichert werden (Fehler {0}).", "A jelszót nem sikerült menteni (hiba: {0}).", "No se pudo guardar la contraseña (error {0}).", "Impossible d’enregistrer le mot de passe (erreur {0}).", "Impossibile salvare la password (errore {0}).", "Не вдалося зберегти пароль (помилка {0}).");
        A("Disclaimer",
            "Upozornění: Widget slouží jen pro informaci a není zdravotnickým prostředkem. Léčebná rozhodnutí dělejte podle čtečky nebo aplikace Libre.",
            "Upozornenie: Widget slúži len na informáciu a nie je zdravotníckou pomôckou. Liečebné rozhodnutia robte podľa čítačky alebo aplikácie Libre.",
            "Note: The widget is for information only and is not a medical device. Make treatment decisions based on your reader or the Libre app.",
            "Uwaga: Widżet służy wyłącznie do celów informacyjnych i nie jest wyrobem medycznym. Decyzje dotyczące leczenia podejmuj na podstawie czytnika lub aplikacji Libre.",
            "Hinweis: Das Widget dient nur zur Information und ist kein Medizinprodukt. Treffen Sie Therapieentscheidungen anhand des Lesegeräts oder der Libre-App.",
            "Figyelem: A widget csak tájékoztató jellegű, nem orvostechnikai eszköz. A kezelési döntéseket a leolvasó vagy a Libre alkalmazás alapján hozza meg.",
            "Aviso: El widget es solo informativo y no es un producto sanitario. Tome las decisiones de tratamiento según el lector o la app Libre.",
            "Avertissement : le widget est fourni à titre indicatif et n’est pas un dispositif médical. Prenez vos décisions de traitement d’après le lecteur ou l’application Libre.",
            "Avviso: il widget ha solo scopo informativo e non è un dispositivo medico. Prendi le decisioni terapeutiche in base al lettore o all’app Libre.",
            "Увага: віджет має лише інформаційний характер і не є медичним виробом. Рішення щодо лікування приймайте за даними зчитувача або застосунку Libre.");

        // ---------- instalátor
        A("InstTitle", "Gluko Widget – instalace", "Gluko Widget – inštalácia", "Gluko Widget – setup", "Gluko Widget – instalacja", "Gluko Widget – Installation", "Gluko Widget – telepítés", "Gluko Widget – instalación", "Gluko Widget – installation", "Gluko Widget – installazione", "Gluko Widget – встановлення");
        A("Version", "verze {0}", "verzia {0}", "version {0}", "wersja {0}", "Version {0}", "{0}. verzió", "versión {0}", "version {0}", "versione {0}", "версія {0}");
        A("InstIntro",
            "Widget na plochu zobrazující aktuální glukózu ze senzoru FreeStyle Libre přes účet LibreLinkUp.\n\nProgram se nainstaluje jen pro aktuálního uživatele (nejsou potřeba práva správce). Vše potřebné včetně .NET je součástí instalace.",
            "Widget na plochu, ktorý zobrazuje aktuálnu glukózu zo senzora FreeStyle Libre cez účet LibreLinkUp.\n\nProgram sa nainštaluje len pre aktuálneho používateľa (nie sú potrebné práva správcu). Všetko potrebné vrátane .NET je súčasťou inštalácie.",
            "A desktop widget showing your current glucose from a FreeStyle Libre sensor via a LibreLinkUp account.\n\nIt is installed for the current user only (no administrator rights needed). Everything it needs, including .NET, is included.",
            "Widżet na pulpit pokazujący aktualną glukozę z sensora FreeStyle Libre przez konto LibreLinkUp.\n\nProgram zostanie zainstalowany tylko dla bieżącego użytkownika (bez uprawnień administratora). Wszystko, co potrzebne, łącznie z .NET, jest w zestawie.",
            "Ein Desktop-Widget, das den aktuellen Glukosewert eines FreeStyle-Libre-Sensors über ein LibreLinkUp-Konto anzeigt.\n\nEs wird nur für den aktuellen Benutzer installiert (keine Administratorrechte nötig). Alles Nötige einschließlich .NET ist enthalten.",
            "Asztali widget, amely a FreeStyle Libre szenzor aktuális glükózértékét mutatja egy LibreLinkUp-fiókon keresztül.\n\nCsak az aktuális felhasználónak települ (nem kell rendszergazdai jog). Minden szükséges, a .NET-et is beleértve, benne van.",
            "Widget de escritorio que muestra la glucosa actual de un sensor FreeStyle Libre mediante una cuenta de LibreLinkUp.\n\nSe instala solo para el usuario actual (no requiere permisos de administrador). Incluye todo lo necesario, también .NET.",
            "Widget de bureau qui affiche la glycémie actuelle d’un capteur FreeStyle Libre via un compte LibreLinkUp.\n\nIl est installé pour l’utilisateur actuel uniquement (aucun droit administrateur requis). Tout le nécessaire, y compris .NET, est inclus.",
            "Widget per il desktop che mostra la glicemia attuale di un sensore FreeStyle Libre tramite un account LibreLinkUp.\n\nViene installato solo per l’utente corrente (non servono diritti di amministratore). Tutto il necessario, compreso .NET, è incluso.",
            "Віджет для робочого столу, що показує поточну глюкозу із сенсора FreeStyle Libre через обліковий запис LibreLinkUp.\n\nВстановлюється лише для поточного користувача (права адміністратора не потрібні). Усе необхідне, зокрема .NET, уже включено.");
        A("InstFolder", "Složka: {0}", "Priečinok: {0}", "Folder: {0}", "Folder: {0}", "Ordner: {0}", "Mappa: {0}", "Carpeta: {0}", "Dossier : {0}", "Cartella: {0}", "Папка: {0}");
        A("InstAlready",
            "Gluko Widget už je nainstalovaný – instalace ho aktualizuje. Nastavení zůstane zachované.",
            "Gluko Widget je už nainštalovaný – inštalácia ho aktualizuje. Nastavenia zostanú zachované.",
            "Gluko Widget is already installed – setup will update it. Your settings will be kept.",
            "Gluko Widget jest już zainstalowany – instalacja go zaktualizuje. Ustawienia zostaną zachowane.",
            "Gluko Widget ist bereits installiert – die Installation aktualisiert ihn. Die Einstellungen bleiben erhalten.",
            "A Gluko Widget már telepítve van – a telepítő frissíti. A beállítások megmaradnak.",
            "Gluko Widget ya está instalado: la instalación lo actualizará. Se conservará la configuración.",
            "Gluko Widget est déjà installé : l’installation va le mettre à jour. Vos réglages sont conservés.",
            "Gluko Widget è già installato: l’installazione lo aggiornerà. Le impostazioni verranno mantenute.",
            "Gluko Widget уже встановлено – інсталятор його оновить. Налаштування збережуться.");
        A("InstDesktop", "Vytvořit zástupce na ploše", "Vytvoriť odkaz na pracovnej ploche", "Create a desktop shortcut", "Utwórz skrót na pulpicie", "Verknüpfung auf dem Desktop erstellen", "Parancsikon létrehozása az asztalon", "Crear un acceso directo en el escritorio", "Créer un raccourci sur le bureau", "Crea un collegamento sul desktop", "Створити ярлик на робочому столі");
        A("InstAutostart", "Spouštět automaticky po startu Windows", "Spúšťať automaticky po štarte Windows", "Start automatically with Windows", "Uruchamiaj automatycznie z systemem Windows", "Automatisch mit Windows starten", "Automatikus indítás a Windows-zal", "Iniciar automáticamente con Windows", "Démarrer automatiquement avec Windows", "Avvia automaticamente con Windows", "Запускати автоматично з Windows");
        A("InstLaunch", "Po dokončení widget spustit", "Po dokončení widget spustiť", "Launch the widget when finished", "Uruchom widżet po zakończeniu", "Widget nach Abschluss starten", "A widget indítása a befejezés után", "Iniciar el widget al terminar", "Lancer le widget à la fin", "Avvia il widget al termine", "Запустити віджет після завершення");
        A("Install", "Nainstalovat", "Nainštalovať", "Install", "Zainstaluj", "Installieren", "Telepítés", "Instalar", "Installer", "Installa", "Встановити");
        A("Update", "Aktualizovat", "Aktualizovať", "Update", "Aktualizuj", "Aktualisieren", "Frissítés", "Actualizar", "Mettre à jour", "Aggiorna", "Оновити");
        A("RunPortable", "Spustit bez instalace", "Spustiť bez inštalácie", "Run without installing", "Uruchom bez instalacji", "Ohne Installation starten", "Futtatás telepítés nélkül", "Ejecutar sin instalar", "Lancer sans installer", "Avvia senza installare", "Запустити без встановлення");
        A("InstDone",
            "Instalace dokončena. Widget najdete v nabídce Start jako „Gluko Widget“.",
            "Inštalácia je dokončená. Widget nájdete v ponuke Štart ako „Gluko Widget“.",
            "Setup complete. You will find the widget in the Start menu as “Gluko Widget”.",
            "Instalacja zakończona. Widżet znajdziesz w menu Start jako „Gluko Widget”.",
            "Installation abgeschlossen. Sie finden das Widget im Startmenü als „Gluko Widget“.",
            "A telepítés kész. A widgetet a Start menüben találja „Gluko Widget” néven.",
            "Instalación completada. Encontrará el widget en el menú Inicio como «Gluko Widget».",
            "Installation terminée. Le widget se trouve dans le menu Démarrer sous « Gluko Widget ».",
            "Installazione completata. Trovi il widget nel menu Start come «Gluko Widget».",
            "Встановлення завершено. Віджет знайдете в меню «Пуск» як «Gluko Widget».");
        A("InstFailed", "Instalace se nezdařila:\n{0}", "Inštalácia sa nepodarila:\n{0}", "Setup failed:\n{0}", "Instalacja nie powiodła się:\n{0}", "Installation fehlgeschlagen:\n{0}", "A telepítés nem sikerült:\n{0}", "La instalación ha fallado:\n{0}", "L’installation a échoué :\n{0}", "Installazione non riuscita:\n{0}", "Не вдалося встановити:\n{0}");
        A("UninstallAsk", "Opravdu odinstalovat Gluko Widget?", "Naozaj odinštalovať Gluko Widget?", "Do you really want to uninstall Gluko Widget?", "Czy na pewno odinstalować Gluko Widget?", "Gluko Widget wirklich deinstallieren?", "Biztosan eltávolítja a Gluko Widgetet?", "¿Seguro que desea desinstalar Gluko Widget?", "Voulez-vous vraiment désinstaller Gluko Widget ?", "Vuoi davvero disinstallare Gluko Widget?", "Справді видалити Gluko Widget?");
        A("UninstallDeleteData", "Smazat i uložené nastavení a heslo?", "Vymazať aj uložené nastavenia a heslo?", "Also delete the saved settings and password?", "Usunąć także zapisane ustawienia i hasło?", "Auch gespeicherte Einstellungen und Passwort löschen?", "A mentett beállításokat és a jelszót is törli?", "¿Eliminar también la configuración y la contraseña guardadas?", "Supprimer aussi les réglages et le mot de passe enregistrés ?", "Eliminare anche le impostazioni e la password salvate?", "Також видалити збережені налаштування і пароль?");
        A("Uninstalled", "Gluko Widget byl odinstalován.", "Gluko Widget bol odinštalovaný.", "Gluko Widget has been uninstalled.", "Gluko Widget został odinstalowany.", "Gluko Widget wurde deinstalliert.", "A Gluko Widget eltávolítása megtörtént.", "Gluko Widget se ha desinstalado.", "Gluko Widget a été désinstallé.", "Gluko Widget è stato disinstallato.", "Gluko Widget видалено.");
        A("ShortcutDesc", "Widget glukózy pro FreeStyle Libre (LibreLinkUp)", "Widget glukózy pre FreeStyle Libre (LibreLinkUp)", "Glucose widget for FreeStyle Libre (LibreLinkUp)", "Widżet glukozy dla FreeStyle Libre (LibreLinkUp)", "Glukose-Widget für FreeStyle Libre (LibreLinkUp)", "Glükóz widget FreeStyle Libre-hez (LibreLinkUp)", "Widget de glucosa para FreeStyle Libre (LibreLinkUp)", "Widget de glycémie pour FreeStyle Libre (LibreLinkUp)", "Widget glicemia per FreeStyle Libre (LibreLinkUp)", "Віджет глюкози для FreeStyle Libre (LibreLinkUp)");

        // ---------- chyby připojení
        A("ErrUnexpectedResponse", "Neočekávaná odpověď serveru ({0}).", "Neočakávaná odpoveď servera ({0}).", "Unexpected server response ({0}).", "Nieoczekiwana odpowiedź serwera ({0}).", "Unerwartete Serverantwort ({0}).", "Váratlan szerverválasz ({0}).", "Respuesta inesperada del servidor ({0}).", "Réponse inattendue du serveur ({0}).", "Risposta inattesa del server ({0}).", "Неочікувана відповідь сервера ({0}).");
        A("ErrTooManyLogins", "Příliš mnoho pokusů o přihlášení, zkuste to za chvíli.", "Príliš veľa pokusov o prihlásenie, skúste to o chvíľu.", "Too many sign-in attempts, please try again later.", "Zbyt wiele prób logowania, spróbuj ponownie za chwilę.", "Zu viele Anmeldeversuche, bitte später erneut versuchen.", "Túl sok bejelentkezési kísérlet, próbálja újra később.", "Demasiados intentos de inicio de sesión, inténtelo más tarde.", "Trop de tentatives de connexion, réessayez plus tard.", "Troppi tentativi di accesso, riprova più tardi.", "Забагато спроб входу, спробуйте пізніше.");
        A("ErrBadCredentials", "Nesprávný e-mail nebo heslo k LibreLinkUp.", "Nesprávny e-mail alebo heslo k LibreLinkUp.", "Wrong LibreLinkUp e-mail or password.", "Nieprawidłowy e-mail lub hasło LibreLinkUp.", "Falsche E-Mail oder falsches Passwort für LibreLinkUp.", "Hibás LibreLinkUp e-mail-cím vagy jelszó.", "Correo o contraseña de LibreLinkUp incorrectos.", "E-mail ou mot de passe LibreLinkUp incorrect.", "E-mail o password di LibreLinkUp errati.", "Неправильна електронна пошта або пароль LibreLinkUp.");
        A("ErrAcceptTerms", "Otevřete aplikaci LibreLinkUp v telefonu a potvrďte nové podmínky použití.", "Otvorte aplikáciu LibreLinkUp v telefóne a potvrďte nové podmienky používania.", "Open the LibreLinkUp app on your phone and accept the new terms of use.", "Otwórz aplikację LibreLinkUp w telefonie i zaakceptuj nowe warunki korzystania.", "Öffnen Sie die LibreLinkUp-App auf dem Handy und akzeptieren Sie die neuen Nutzungsbedingungen.", "Nyissa meg a telefonon a LibreLinkUp alkalmazást, és fogadja el az új felhasználási feltételeket.", "Abra la app LibreLinkUp en el teléfono y acepte las nuevas condiciones de uso.", "Ouvrez l’application LibreLinkUp sur votre téléphone et acceptez les nouvelles conditions d’utilisation.", "Apri l’app LibreLinkUp sul telefono e accetta i nuovi termini d’uso.", "Відкрийте застосунок LibreLinkUp на телефоні та прийміть нові умови використання.");
        A("ErrLoginFailedMsg", "Přihlášení selhalo: {0}", "Prihlásenie zlyhalo: {0}", "Sign-in failed: {0}", "Logowanie nie powiodło się: {0}", "Anmeldung fehlgeschlagen: {0}", "Sikertelen bejelentkezés: {0}", "Error al iniciar sesión: {0}", "Échec de la connexion : {0}", "Accesso non riuscito: {0}", "Не вдалося увійти: {0}");
        A("ErrLoginFailedStatus", "Přihlášení selhalo (stav {0}).", "Prihlásenie zlyhalo (stav {0}).", "Sign-in failed (status {0}).", "Logowanie nie powiodło się (status {0}).", "Anmeldung fehlgeschlagen (Status {0}).", "Sikertelen bejelentkezés (állapot: {0}).", "Error al iniciar sesión (estado {0}).", "Échec de la connexion (état {0}).", "Accesso non riuscito (stato {0}).", "Не вдалося увійти (статус {0}).");
        A("ErrRedirectLoop", "Server opakovaně přesměrovává přihlášení.", "Server opakovane presmerováva prihlásenie.", "The server keeps redirecting the sign-in.", "Serwer wielokrotnie przekierowuje logowanie.", "Der Server leitet die Anmeldung wiederholt um.", "A szerver ismételten átirányítja a bejelentkezést.", "El servidor redirige el inicio de sesión una y otra vez.", "Le serveur redirige la connexion en boucle.", "Il server reindirizza ripetutamente l’accesso.", "Сервер постійно перенаправляє вхід.");
        A("ErrRateLimited", "Server omezil počet dotazů, zkuste delší interval obnovení.", "Server obmedzil počet dopytov, skúste dlhší interval obnovenia.", "The server is limiting requests, try a longer refresh interval.", "Serwer ogranicza liczbę zapytań, ustaw dłuższy interwał odświeżania.", "Der Server begrenzt die Anfragen, wählen Sie ein längeres Aktualisierungsintervall.", "A szerver korlátozza a lekéréseket, válasszon hosszabb frissítési időközt.", "El servidor limita las consultas, pruebe un intervalo de actualización mayor.", "Le serveur limite les requêtes, essayez un intervalle d’actualisation plus long.", "Il server limita le richieste, prova un intervallo di aggiornamento più lungo.", "Сервер обмежує запити, спробуйте довший інтервал оновлення.");
        A("ErrServerMsg", "Chyba serveru: {0}", "Chyba servera: {0}", "Server error: {0}", "Błąd serwera: {0}", "Serverfehler: {0}", "Szerverhiba: {0}", "Error del servidor: {0}", "Erreur du serveur : {0}", "Errore del server: {0}", "Помилка сервера: {0}");
        A("ErrServerCode", "Chyba serveru ({0}).", "Chyba servera ({0}).", "Server error ({0}).", "Błąd serwera ({0}).", "Serverfehler ({0}).", "Szerverhiba ({0}).", "Error del servidor ({0}).", "Erreur du serveur ({0}).", "Errore del server ({0}).", "Помилка сервера ({0}).");
        A("ErrSessionExpired", "Přihlášení vypršelo a nepodařilo se obnovit.", "Prihlásenie vypršalo a nepodarilo sa obnoviť.", "The session expired and could not be renewed.", "Sesja wygasła i nie udało się jej odnowić.", "Die Sitzung ist abgelaufen und konnte nicht erneuert werden.", "A munkamenet lejárt, és nem sikerült megújítani.", "La sesión ha caducado y no se pudo renovar.", "La session a expiré et n’a pas pu être renouvelée.", "La sessione è scaduta e non è stato possibile rinnovarla.", "Сеанс завершився, і його не вдалося поновити.");
        A("ErrSetAccount", "Nastavte účet LibreLinkUp", "Nastavte účet LibreLinkUp", "Set up your LibreLinkUp account", "Skonfiguruj konto LibreLinkUp", "LibreLinkUp-Konto einrichten", "Állítsa be a LibreLinkUp-fiókot", "Configure la cuenta de LibreLinkUp", "Configurez le compte LibreLinkUp", "Configura l’account LibreLinkUp", "Налаштуйте обліковий запис LibreLinkUp");
        A("ErrNobodyFollowed", "Účet nikoho nesleduje – přijměte pozvánku ke sdílení v LibreLinkUp.", "Účet nikoho nesleduje – prijmite pozvánku na zdieľanie v LibreLinkUp.", "This account follows no one – accept a sharing invitation in LibreLinkUp.", "Konto nikogo nie obserwuje – zaakceptuj zaproszenie do udostępniania w LibreLinkUp.", "Das Konto folgt niemandem – nehmen Sie eine Freigabe-Einladung in LibreLinkUp an.", "A fiók senkit sem követ – fogadjon el egy megosztási meghívást a LibreLinkUpban.", "La cuenta no sigue a nadie: acepte una invitación para compartir en LibreLinkUp.", "Ce compte ne suit personne : acceptez une invitation de partage dans LibreLinkUp.", "L’account non segue nessuno: accetta un invito di condivisione in LibreLinkUp.", "Обліковий запис нікого не відстежує – прийміть запрошення до спільного доступу в LibreLinkUp.");
        A("ErrNoneSelected", "Žádná vybraná osoba – zvolte ji v menu „Sledované osoby“", "Žiadna vybraná osoba – zvoľte ju v ponuke „Sledované osoby“", "No person selected – choose one in the “People” menu", "Nie wybrano osoby – wybierz ją w menu „Obserwowane osoby”", "Keine Person ausgewählt – wählen Sie sie im Menü „Personen“", "Nincs kiválasztott személy – válassza ki a „Követett személyek” menüben", "Ninguna persona seleccionada: elija una en el menú «Personas»", "Aucune personne sélectionnée : choisissez-en une dans le menu « Personnes suivies »", "Nessuna persona selezionata: scegline una nel menu «Persone seguite»", "Не вибрано жодної особи – виберіть у меню «Відстежувані особи»");
        A("ErrNoReadings", "Senzor zatím neposlal žádné měření", "Senzor zatiaľ neposlal žiadne meranie", "The sensor has not sent any readings yet", "Sensor nie przesłał jeszcze pomiarów", "Der Sensor hat noch keine Messwerte gesendet", "A szenzor még nem küldött mérést", "El sensor aún no ha enviado lecturas", "Le capteur n’a encore envoyé aucune mesure", "Il sensore non ha ancora inviato misurazioni", "Сенсор ще не надіслав жодного вимірювання");
        A("ErrTimeout", "Server neodpověděl včas", "Server neodpovedal včas", "The server did not respond in time", "Serwer nie odpowiedział na czas", "Der Server hat nicht rechtzeitig geantwortet", "A szerver nem válaszolt időben", "El servidor no respondió a tiempo", "Le serveur n’a pas répondu à temps", "Il server non ha risposto in tempo", "Сервер не відповів вчасно");
        A("ErrNoConnection", "Nelze se připojit (internet?)", "Nedá sa pripojiť (internet?)", "Cannot connect (internet?)", "Brak połączenia (internet?)", "Keine Verbindung (Internet?)", "Nem lehet csatlakozni (internet?)", "No se puede conectar (¿internet?)", "Connexion impossible (Internet ?)", "Impossibile connettersi (internet?)", "Немає з’єднання (інтернет?)");
        A("ErrGeneric", "Chyba: {0}", "Chyba: {0}", "Error: {0}", "Błąd: {0}", "Fehler: {0}", "Hiba: {0}", "Error: {0}", "Erreur : {0}", "Errore: {0}", "Помилка: {0}");

        // ---------- widget
        A("AgoNow", "právě teď", "práve teraz", "just now", "przed chwilą", "gerade eben", "épp most", "ahora mismo", "à l’instant", "proprio ora", "щойно");
        A("AgoMin", "před {0} min", "pred {0} min", "{0} min ago", "{0} min temu", "vor {0} Min.", "{0} perce", "hace {0} min", "il y a {0} min", "{0} min fa", "{0} хв тому");
        A("AgoHours", "před {0} h", "pred {0} h", "{0} h ago", "{0} godz. temu", "vor {0} Std.", "{0} órája", "hace {0} h", "il y a {0} h", "{0} h fa", "{0} год тому");
        A("ShortNow", "teď", "teraz", "now", "teraz", "jetzt", "most", "ahora", "maint.", "ora", "зараз");
        A("ShortMin", "{0} min", "{0} min", "{0} min", "{0} min", "{0} Min.", "{0} perc", "{0} min", "{0} min", "{0} min", "{0} хв");
        A("ShortHours", "{0} h", "{0} h", "{0} h", "{0} godz.", "{0} Std.", "{0} óra", "{0} h", "{0} h", "{0} h", "{0} год");
        A("Loading", "Načítám…", "Načítavam…", "Loading…", "Wczytywanie…", "Wird geladen…", "Betöltés…", "Cargando…", "Chargement…", "Caricamento…", "Завантаження…");
        A("UpdatedAt", "aktualizováno {0}", "aktualizované {0}", "updated {0}", "zaktualizowano {0}", "aktualisiert {0}", "frissítve: {0}", "actualizado {0}", "mis à jour {0}", "aggiornato {0}", "оновлено {0}");
        A("PanelError", "chyba", "chyba", "error", "błąd", "Fehler", "hiba", "error", "erreur", "errore", "помилка");
        A("PanelDragHint", "Tažením myší lze panel posunout.", "Ťahaním myšou môžete panel posunúť.", "Drag with the mouse to move the panel.", "Przeciągnij myszą, aby przesunąć panel.", "Zum Verschieben mit der Maus ziehen.", "Az egérrel húzva áthelyezheti a panelt.", "Arrastre con el ratón para mover el panel.", "Faites glisser avec la souris pour déplacer le panneau.", "Trascina con il mouse per spostare il pannello.", "Перетягніть мишею, щоб перемістити панель.");

        // ---------- menu
        A("MenuRefresh", "Obnovit nyní", "Obnoviť teraz", "Refresh now", "Odśwież teraz", "Jetzt aktualisieren", "Frissítés most", "Actualizar ahora", "Actualiser maintenant", "Aggiorna ora", "Оновити зараз");
        A("MenuLastReading", "Poslední měření: {0}", "Posledné meranie: {0}", "Last reading: {0}", "Ostatni pomiar: {0}", "Letzte Messung: {0}", "Utolsó mérés: {0}", "Última lectura: {0}", "Dernière mesure : {0}", "Ultima misurazione: {0}", "Останнє вимірювання: {0}");
        A("MenuPeople", "Sledované osoby", "Sledované osoby", "People", "Obserwowane osoby", "Personen", "Követett személyek", "Personas", "Personnes suivies", "Persone seguite", "Відстежувані особи");
        A("MenuWhere", "Kde zobrazovat", "Kde zobrazovať", "Show on", "Gdzie wyświetlać", "Anzeigen auf", "Megjelenítés helye", "Mostrar en", "Afficher sur", "Mostra su", "Де показувати");
        A("MenuWidget", "Plovoucí widget na ploše", "Plávajúci widget na ploche", "Floating desktop widget", "Pływający widżet na pulpicie", "Schwebendes Desktop-Widget", "Lebegő asztali widget", "Widget flotante en el escritorio", "Widget flottant sur le bureau", "Widget mobile sul desktop", "Плаваючий віджет на робочому столі");
        A("MenuTaskbar", "Na hlavním panelu (místo počasí)", "Na paneli úloh (miesto počasia)", "On the taskbar (where the weather is)", "Na pasku zadań (w miejscu pogody)", "In der Taskleiste (statt Wetter)", "A tálcán (az időjárás helyén)", "En la barra de tareas (donde el tiempo)", "Dans la barre des tâches (à la place de la météo)", "Sulla barra delle applicazioni (al posto del meteo)", "На панелі завдань (на місці погоди)");
        A("MenuTray", "Ikony s číslem u hodin", "Ikony s číslom pri hodinách", "Number icons next to the clock", "Ikony z liczbą przy zegarze", "Zahlen-Symbole neben der Uhr", "Számos ikonok az óra mellett", "Iconos con número junto al reloj", "Icônes chiffrées près de l’horloge", "Icone con numero accanto all’orologio", "Значки з числом біля годинника");
        A("MenuUnits", "Jednotky", "Jednotky", "Units", "Jednostki", "Einheiten", "Mértékegység", "Unidades", "Unités", "Unità", "Одиниці");
        A("MenuGraph", "Zobrazit graf", "Zobraziť graf", "Show graph", "Pokaż wykres", "Diagramm anzeigen", "Grafikon megjelenítése", "Mostrar gráfico", "Afficher le graphique", "Mostra grafico", "Показувати графік");
        A("MenuTopmost", "Widget vždy navrchu", "Widget vždy navrchu", "Widget always on top", "Widżet zawsze na wierzchu", "Widget immer im Vordergrund", "Widget mindig felül", "Widget siempre visible", "Widget toujours au premier plan", "Widget sempre in primo piano", "Віджет завжди зверху");
        A("MenuLock", "Zamknout velikost a pozici", "Zamknúť veľkosť a pozíciu", "Lock size and position", "Zablokuj rozmiar i położenie", "Größe und Position sperren", "Méret és pozíció zárolása", "Bloquear tamaño y posición", "Verrouiller la taille et la position", "Blocca dimensione e posizione", "Заблокувати розмір і положення");
        A("MenuStartup", "Spouštět s Windows", "Spúšťať s Windows", "Start with Windows", "Uruchamiaj z systemem Windows", "Mit Windows starten", "Indítás a Windows-zal", "Iniciar con Windows", "Démarrer avec Windows", "Avvia con Windows", "Запускати з Windows");
        A("MenuReset", "Výchozí velikost a pozice", "Predvolená veľkosť a pozícia", "Reset size and position", "Domyślny rozmiar i położenie", "Größe und Position zurücksetzen", "Alapértelmezett méret és pozíció", "Restablecer tamaño y posición", "Taille et position par défaut", "Dimensione e posizione predefinite", "Типовий розмір і положення");
        A("MenuSettings", "Nastavení…", "Nastavenia…", "Settings…", "Ustawienia…", "Einstellungen…", "Beállítások…", "Configuración…", "Paramètres…", "Impostazioni…", "Налаштування…");
        A("MenuExit", "Ukončit", "Ukončiť", "Exit", "Zakończ", "Beenden", "Kilépés", "Salir", "Quitter", "Esci", "Вийти");

        // ---------- nastavení
        A("SetTitle", "Gluko Widget – Nastavení", "Gluko Widget – Nastavenia", "Gluko Widget – Settings", "Gluko Widget – Ustawienia", "Gluko Widget – Einstellungen", "Gluko Widget – Beállítások", "Gluko Widget – Configuración", "Gluko Widget – Paramètres", "Gluko Widget – Impostazioni", "Gluko Widget – Налаштування");
        A("SetAccount", "Účet LibreLinkUp", "Účet LibreLinkUp", "LibreLinkUp account", "Konto LibreLinkUp", "LibreLinkUp-Konto", "LibreLinkUp-fiók", "Cuenta de LibreLinkUp", "Compte LibreLinkUp", "Account LibreLinkUp", "Обліковий запис LibreLinkUp");
        A("SetAccountHint",
            "Použijte přihlášení do aplikace LibreLinkUp (sledovací aplikace), ne do LibreView/FreeStyle Libre. Ve FreeStyle Libre aplikaci musí být sdílení s tímto účtem LibreLinkUp zapnuté.",
            "Použite prihlásenie do aplikácie LibreLinkUp (sledovacia aplikácia), nie do LibreView/FreeStyle Libre. V aplikácii FreeStyle Libre musí byť zdieľanie s týmto účtom LibreLinkUp zapnuté.",
            "Use your LibreLinkUp (follower app) sign-in, not LibreView/FreeStyle Libre. Sharing with this LibreLinkUp account must be turned on in the FreeStyle Libre app.",
            "Użyj danych logowania do aplikacji LibreLinkUp (aplikacja dla obserwujących), a nie LibreView/FreeStyle Libre. W aplikacji FreeStyle Libre musi być włączone udostępnianie temu kontu LibreLinkUp.",
            "Verwenden Sie die Anmeldung der LibreLinkUp-App (Follower-App), nicht LibreView/FreeStyle Libre. In der FreeStyle-Libre-App muss die Freigabe für dieses LibreLinkUp-Konto aktiviert sein.",
            "A LibreLinkUp (követő alkalmazás) bejelentkezési adatait használja, ne a LibreView/FreeStyle Libre adatait. A FreeStyle Libre alkalmazásban be kell kapcsolni a megosztást ezzel a LibreLinkUp-fiókkal.",
            "Use el inicio de sesión de la app LibreLinkUp (app de seguidores), no el de LibreView/FreeStyle Libre. En la app FreeStyle Libre debe estar activado el uso compartido con esta cuenta de LibreLinkUp.",
            "Utilisez les identifiants de l’application LibreLinkUp (application de suivi), pas ceux de LibreView/FreeStyle Libre. Le partage avec ce compte LibreLinkUp doit être activé dans l’application FreeStyle Libre.",
            "Usa le credenziali dell’app LibreLinkUp (app per chi segue), non quelle di LibreView/FreeStyle Libre. Nell’app FreeStyle Libre deve essere attiva la condivisione con questo account LibreLinkUp.",
            "Використовуйте дані для входу в застосунок LibreLinkUp (для тих, хто стежить), а не LibreView/FreeStyle Libre. У застосунку FreeStyle Libre має бути ввімкнено спільний доступ для цього облікового запису LibreLinkUp.");
        A("Email", "E-mail", "E-mail", "E-mail", "E-mail", "E-Mail", "E-mail-cím", "Correo electrónico", "E-mail", "E-mail", "Електронна пошта");
        A("Password", "Heslo", "Heslo", "Password", "Hasło", "Passwort", "Jelszó", "Contraseña", "Mot de passe", "Password", "Пароль");
        A("SetPasswordHint", "Heslo se ukládá šifrovaně do Správce pověření Windows.", "Heslo sa ukladá šifrovane do Správcu poverení Windows.", "The password is stored encrypted in Windows Credential Manager.", "Hasło jest przechowywane w postaci zaszyfrowanej w Menedżerze poświadczeń Windows.", "Das Passwort wird verschlüsselt in der Windows-Anmeldeinformationsverwaltung gespeichert.", "A jelszót titkosítva tárolja a Windows Hitelesítőadat-kezelő.", "La contraseña se guarda cifrada en el Administrador de credenciales de Windows.", "Le mot de passe est enregistré chiffré dans le Gestionnaire d’identification Windows.", "La password viene salvata crittografata in Gestione credenziali di Windows.", "Пароль зберігається зашифрованим у Диспетчері облікових даних Windows.");
        A("SetVerify", "Ověřit přihlášení a načíst sledované osoby", "Overiť prihlásenie a načítať sledované osoby", "Check sign-in and load people", "Sprawdź logowanie i wczytaj osoby", "Anmeldung prüfen und Personen laden", "Bejelentkezés ellenőrzése és személyek betöltése", "Comprobar inicio de sesión y cargar personas", "Vérifier la connexion et charger les personnes", "Verifica l’accesso e carica le persone", "Перевірити вхід і завантажити осіб");
        A("SetPeople", "Sledované osoby (děti)", "Sledované osoby (deti)", "People you follow (children)", "Obserwowane osoby (dzieci)", "Verfolgte Personen (Kinder)", "Követett személyek (gyerekek)", "Personas que sigue (niños)", "Personnes suivies (enfants)", "Persone seguite (bambini)", "Відстежувані особи (діти)");
        A("SetPeopleHint",
            "Zaškrtněte, koho chcete vidět. Při více osobách má každá ve widgetu vlastní řádek, na hlavním panelu se zobrazí vedle sebe a u hodin má každá svou ikonu.",
            "Zaškrtnite, koho chcete vidieť. Pri viacerých osobách má každá vo widgete vlastný riadok, na paneli úloh sa zobrazia vedľa seba a pri hodinách má každá svoju ikonu.",
            "Tick who you want to see. With several people, each gets its own row in the widget, they appear side by side on the taskbar and each has its own icon by the clock.",
            "Zaznacz, kogo chcesz widzieć. Przy kilku osobach każda ma w widżecie własny wiersz, na pasku zadań są obok siebie, a przy zegarze każda ma własną ikonę.",
            "Haken Sie an, wen Sie sehen möchten. Bei mehreren Personen hat jede eine eigene Zeile im Widget, in der Taskleiste stehen sie nebeneinander und an der Uhr hat jede ein eigenes Symbol.",
            "Jelölje be, kit szeretne látni. Több személy esetén mindenki saját sort kap a widgetben, a tálcán egymás mellett jelennek meg, és az óra mellett mindenkinek saját ikonja van.",
            "Marque a quién quiere ver. Con varias personas, cada una tiene su propia fila en el widget, aparecen juntas en la barra de tareas y cada una tiene su icono junto al reloj.",
            "Cochez les personnes à afficher. Avec plusieurs personnes, chacune a sa ligne dans le widget, elles s’affichent côte à côte dans la barre des tâches et chacune a son icône près de l’horloge.",
            "Seleziona chi vuoi vedere. Con più persone, ognuna ha la sua riga nel widget, compaiono affiancate sulla barra delle applicazioni e ognuna ha la sua icona accanto all’orologio.",
            "Позначте, кого хочете бачити. Якщо осіб кілька, кожна має власний рядок у віджеті, на панелі завдань вони показуються поруч, а біля годинника кожна має свій значок.");
        A("PeopleEmptyHint",
            "Seznam se načte po kliknutí na „Ověřit přihlášení a načíst sledované osoby“. Do té doby se zobrazují všechny sledované osoby.",
            "Zoznam sa načíta po kliknutí na „Overiť prihlásenie a načítať sledované osoby“. Dovtedy sa zobrazujú všetky sledované osoby.",
            "The list loads after you click “Check sign-in and load people”. Until then, everyone you follow is shown.",
            "Lista wczyta się po kliknięciu „Sprawdź logowanie i wczytaj osoby”. Do tego czasu wyświetlane są wszystkie obserwowane osoby.",
            "Die Liste wird nach Klick auf „Anmeldung prüfen und Personen laden“ geladen. Bis dahin werden alle verfolgten Personen angezeigt.",
            "A lista a „Bejelentkezés ellenőrzése és személyek betöltése” gombra kattintva töltődik be. Addig minden követett személy megjelenik.",
            "La lista se carga al pulsar «Comprobar inicio de sesión y cargar personas». Hasta entonces se muestran todas las personas que sigue.",
            "La liste se charge après un clic sur « Vérifier la connexion et charger les personnes ». En attendant, toutes les personnes suivies sont affichées.",
            "L’elenco si carica dopo aver fatto clic su «Verifica l’accesso e carica le persone». Fino ad allora vengono mostrate tutte le persone seguite.",
            "Список завантажиться після натискання «Перевірити вхід і завантажити осіб». До того показуються всі відстежувані особи.");
        A("ColShow", "Zobrazit", "Zobraziť", "Show", "Pokaż", "Anzeigen", "Mutat", "Mostrar", "Afficher", "Mostra", "Показати");
        A("ColServerName", "Jméno v LibreLinkUp", "Meno v LibreLinkUp", "Name in LibreLinkUp", "Imię w LibreLinkUp", "Name in LibreLinkUp", "Név a LibreLinkUpban", "Nombre en LibreLinkUp", "Nom dans LibreLinkUp", "Nome in LibreLinkUp", "Ім’я в LibreLinkUp");
        A("ColCustomName", "Vlastní jméno (nepovinné)", "Vlastné meno (nepovinné)", "Custom name (optional)", "Własna nazwa (opcjonalnie)", "Eigener Name (optional)", "Saját név (nem kötelező)", "Nombre propio (opcional)", "Nom personnalisé (facultatif)", "Nome personalizzato (facoltativo)", "Власне ім’я (необов’язково)");
        A("SetDisplay", "Zobrazení", "Zobrazenie", "Display", "Wyświetlanie", "Anzeige", "Megjelenítés", "Visualización", "Affichage", "Visualizzazione", "Відображення");
        A("SetInterval", "Interval obnovení", "Interval obnovenia", "Refresh interval", "Interwał odświeżania", "Aktualisierungsintervall", "Frissítési időköz", "Intervalo de actualización", "Intervalle d’actualisation", "Intervallo di aggiornamento", "Інтервал оновлення");
        A("SetIntervalHint", "Senzory FreeStyle Libre posílají přes telefon novou hodnotu zhruba každou minutu.", "Senzory FreeStyle Libre posielajú cez telefón novú hodnotu približne každú minútu.", "FreeStyle Libre sensors send a new value through the phone about every minute.", "Sensory FreeStyle Libre przesyłają przez telefon nową wartość mniej więcej co minutę.", "FreeStyle-Libre-Sensoren senden über das Handy etwa jede Minute einen neuen Wert.", "A FreeStyle Libre szenzorok a telefonon keresztül nagyjából percenként küldenek új értéket.", "Los sensores FreeStyle Libre envían un valor nuevo a través del teléfono aproximadamente cada minuto.", "Les capteurs FreeStyle Libre envoient une nouvelle valeur via le téléphone environ chaque minute.", "I sensori FreeStyle Libre inviano un nuovo valore tramite il telefono circa ogni minuto.", "Сенсори FreeStyle Libre надсилають нове значення через телефон приблизно щохвилини.");
        A("SetGraphLength", "Délka grafu", "Dĺžka grafu", "Graph length", "Zakres wykresu", "Diagrammdauer", "Grafikon hossza", "Duración del gráfico", "Durée du graphique", "Durata del grafico", "Тривалість графіка");
        A("SetOpacity", "Průhlednost pozadí", "Priehľadnosť pozadia", "Background opacity", "Przezroczystość tła", "Hintergrund-Deckkraft", "Háttér átlátszatlansága", "Opacidad del fondo", "Opacité de l’arrière-plan", "Opacità dello sfondo", "Непрозорість фону");
        A("SetWhere", "Kde zobrazovat glukózu", "Kde zobrazovať glukózu", "Where to show glucose", "Gdzie wyświetlać glukozę", "Wo der Glukosewert angezeigt wird", "Hol jelenjen meg a glükóz", "Dónde mostrar la glucosa", "Où afficher la glycémie", "Dove mostrare la glicemia", "Де показувати глюкозу");
        A("SetShowPanel", "Hodnota na hlavním panelu (v místě počasí)", "Hodnota na paneli úloh (v mieste počasia)", "Value on the taskbar (where the weather is)", "Wartość na pasku zadań (w miejscu pogody)", "Wert in der Taskleiste (statt Wetter)", "Érték a tálcán (az időjárás helyén)", "Valor en la barra de tareas (donde el tiempo)", "Valeur dans la barre des tâches (à la place de la météo)", "Valore sulla barra delle applicazioni (al posto del meteo)", "Значення на панелі завдань (на місці погоди)");
        A("SetShowTray", "Ikony s číslem v oznamovací oblasti (u hodin)", "Ikony s číslom v oblasti oznámení (pri hodinách)", "Number icons in the notification area (by the clock)", "Ikony z liczbą w obszarze powiadomień (przy zegarze)", "Zahlen-Symbole im Infobereich (neben der Uhr)", "Számos ikonok az értesítési területen (az óra mellett)", "Iconos con número en el área de notificación (junto al reloj)", "Icônes chiffrées dans la zone de notification (près de l’horloge)", "Icone con numero nell’area di notifica (accanto all’orologio)", "Значки з числом в області сповіщень (біля годинника)");
        A("SetWhereHint",
            "Panel na hlavním panelu lze myší posunout doleva/doprava. Pokud překrývá počasí, vypněte ho v Nastavení Windows → Přizpůsobení → Hlavní panel → Widgety. Kliknutí na panel nebo ikonu skryje/zobrazí plovoucí widget.",
            "Panel na paneli úloh môžete myšou posunúť doľava/doprava. Ak prekrýva počasie, vypnite ho v Nastaveniach Windows → Prispôsobenie → Panel úloh → Miniaplikácie. Kliknutím na panel alebo ikonu skryjete/zobrazíte plávajúci widget.",
            "The taskbar panel can be dragged left or right. If it covers the weather, turn the weather off in Windows Settings → Personalisation → Taskbar → Widgets. Clicking the panel or an icon hides/shows the floating widget.",
            "Panel na pasku zadań można przesuwać myszą w lewo/prawo. Jeśli zasłania pogodę, wyłącz ją w Ustawieniach Windows → Personalizacja → Pasek zadań → Widżety. Kliknięcie panelu lub ikony ukrywa/pokazuje pływający widżet.",
            "Das Taskleisten-Panel lässt sich mit der Maus nach links/rechts ziehen. Verdeckt es das Wetter, schalten Sie dieses unter Windows-Einstellungen → Personalisierung → Taskleiste → Widgets aus. Ein Klick auf Panel oder Symbol blendet das schwebende Widget aus/ein.",
            "A tálcapanel az egérrel balra/jobbra húzható. Ha eltakarja az időjárást, kapcsolja ki a Windows Gépház → Személyre szabás → Tálca → Widgetek pontban. A panelre vagy ikonra kattintva elrejtheti/megjelenítheti a lebegő widgetet.",
            "El panel de la barra de tareas se puede arrastrar a izquierda o derecha. Si tapa el tiempo, desactívelo en Configuración de Windows → Personalización → Barra de tareas → Widgets. Al hacer clic en el panel o en un icono se oculta/muestra el widget flotante.",
            "Le panneau de la barre des tâches peut être déplacé à gauche ou à droite. S’il masque la météo, désactivez-la dans Paramètres Windows → Personnalisation → Barre des tâches → Widgets. Un clic sur le panneau ou une icône masque/affiche le widget flottant.",
            "Il pannello sulla barra delle applicazioni si può trascinare a sinistra o a destra. Se copre il meteo, disattivalo in Impostazioni di Windows → Personalizzazione → Barra delle applicazioni → Widget. Un clic sul pannello o su un’icona nasconde/mostra il widget mobile.",
            "Панель на панелі завдань можна перетягувати мишею ліворуч/праворуч. Якщо вона закриває погоду, вимкніть її в Параметрах Windows → Персоналізація → Панель завдань → Віджети. Клацання панелі або значка ховає/показує плаваючий віджет.");
        A("SetGraph", "Zobrazit graf historie", "Zobraziť graf histórie", "Show history graph", "Pokaż wykres historii", "Verlaufsdiagramm anzeigen", "Előzménygrafikon megjelenítése", "Mostrar gráfico del historial", "Afficher le graphique de l’historique", "Mostra grafico della cronologia", "Показувати графік історії");
        A("SetTopmost", "Vždy navrchu", "Vždy navrchu", "Always on top", "Zawsze na wierzchu", "Immer im Vordergrund", "Mindig felül", "Siempre visible", "Toujours au premier plan", "Sempre in primo piano", "Завжди зверху");
        A("SetThresholds", "Prahy glukózy a barvy textu", "Prahy glukózy a farby textu", "Glucose thresholds and text colours", "Progi glukozy i kolory tekstu", "Glukose-Grenzwerte und Textfarben", "Glükózküszöbök és szövegszínek", "Umbrales de glucosa y colores del texto", "Seuils de glycémie et couleurs du texte", "Soglie glicemiche e colori del testo", "Пороги глюкози та кольори тексту");
        A("SetThresholdsHint",
            "Barva hodnoty se mění podle toho, do kterého pásma aktuální glukóza spadá. Klikněte na barevný čtverec pro výběr barvy, nebo zadejte kód barvy (#RRGGBB).",
            "Farba hodnoty sa mení podľa toho, do ktorého pásma aktuálna glukóza spadá. Kliknite na farebný štvorec a vyberte farbu, alebo zadajte kód farby (#RRGGBB).",
            "The value colour changes with the range the current glucose falls into. Click a colour square to pick a colour, or type a colour code (#RRGGBB).",
            "Kolor wartości zmienia się w zależności od zakresu, w którym jest aktualna glukoza. Kliknij kolorowy kwadrat, aby wybrać kolor, lub wpisz kod koloru (#RRGGBB).",
            "Die Farbe des Werts richtet sich nach dem Bereich, in dem der aktuelle Glukosewert liegt. Klicken Sie auf ein Farbfeld oder geben Sie einen Farbcode (#RRGGBB) ein.",
            "Az érték színe attól függ, melyik tartományba esik az aktuális glükóz. Kattintson egy színes négyzetre a választáshoz, vagy írjon be színkódot (#RRGGBB).",
            "El color del valor cambia según el rango en el que esté la glucosa actual. Haga clic en un cuadrado de color para elegirlo o escriba un código de color (#RRGGBB).",
            "La couleur de la valeur dépend de la plage où se trouve la glycémie actuelle. Cliquez sur un carré de couleur pour choisir, ou saisissez un code couleur (#RRGGBB).",
            "Il colore del valore cambia in base all’intervallo in cui rientra la glicemia attuale. Fai clic su un quadrato colorato per sceglierlo oppure inserisci un codice colore (#RRGGBB).",
            "Колір значення залежить від діапазону, у який потрапляє поточна глюкоза. Клацніть кольоровий квадрат, щоб вибрати колір, або введіть код кольору (#RRGGBB).");
        A("SetPulse", "Blikat při velmi nízké / velmi vysoké hodnotě", "Blikať pri veľmi nízkej / veľmi vysokej hodnote", "Blink on very low / very high values", "Migaj przy bardzo niskiej / bardzo wysokiej wartości", "Bei sehr niedrigen / sehr hohen Werten blinken", "Villogás nagyon alacsony / nagyon magas értéknél", "Parpadear con valores muy bajos / muy altos", "Clignoter en cas de valeur très basse / très haute", "Lampeggia con valori molto bassi / molto alti", "Блимати за дуже низького / дуже високого значення");
        A("ColValue", "Hodnota", "Hodnota", "Value", "Wartość", "Wert", "Érték", "Valor", "Valeur", "Valore", "Значення");
        A("ColColor", "Barva", "Farba", "Colour", "Kolor", "Farbe", "Szín", "Color", "Couleur", "Colore", "Колір");
        A("PickColor", "Vybrat barvu", "Vybrať farbu", "Pick a colour", "Wybierz kolor", "Farbe wählen", "Szín választása", "Elegir color", "Choisir une couleur", "Scegli un colore", "Вибрати колір");
        A("RowUrgentLow", "Velmi nízká (pod)", "Veľmi nízka (pod)", "Very low (below)", "Bardzo niska (poniżej)", "Sehr niedrig (unter)", "Nagyon alacsony (alatt)", "Muy baja (por debajo)", "Très basse (sous)", "Molto bassa (sotto)", "Дуже низька (нижче)");
        A("RowLow", "Nízká (pod)", "Nízka (pod)", "Low (below)", "Niska (poniżej)", "Niedrig (unter)", "Alacsony (alatt)", "Baja (por debajo)", "Basse (sous)", "Bassa (sotto)", "Низька (нижче)");
        A("RowInRange", "V cílovém rozmezí", "V cieľovom rozmedzí", "In target range", "W zakresie docelowym", "Im Zielbereich", "Céltartományban", "En rango objetivo", "Dans la plage cible", "Nell’intervallo target", "У цільовому діапазоні");
        A("RowHigh", "Vysoká (nad)", "Vysoká (nad)", "High (above)", "Wysoka (powyżej)", "Hoch (über)", "Magas (felett)", "Alta (por encima)", "Haute (au-dessus)", "Alta (sopra)", "Висока (вище)");
        A("RowUrgentHigh", "Velmi vysoká (nad)", "Veľmi vysoká (nad)", "Very high (above)", "Bardzo wysoka (powyżej)", "Sehr hoch (über)", "Nagyon magas (felett)", "Muy alta (por encima)", "Très haute (au-dessus)", "Molto alta (sopra)", "Дуже висока (вище)");
        A("RowStale", "Stará data / bez spojení", "Staré dáta / bez spojenia", "Old data / no connection", "Stare dane / brak połączenia", "Alte Daten / keine Verbindung", "Régi adat / nincs kapcsolat", "Datos antiguos / sin conexión", "Données anciennes / pas de connexion", "Dati vecchi / nessuna connessione", "Застарілі дані / немає з’єднання");
        A("RowBackground", "Pozadí widgetu", "Pozadie widgetu", "Widget background", "Tło widżetu", "Widget-Hintergrund", "Widget háttere", "Fondo del widget", "Arrière-plan du widget", "Sfondo del widget", "Фон віджета");
        A("TestFill", "Vyplňte e-mail a heslo.", "Vyplňte e-mail a heslo.", "Enter your e-mail and password.", "Wpisz e-mail i hasło.", "Bitte E-Mail und Passwort eingeben.", "Adja meg az e-mail-címet és a jelszót.", "Introduzca el correo y la contraseña.", "Saisissez l’e-mail et le mot de passe.", "Inserisci e-mail e password.", "Введіть електронну пошту та пароль.");
        A("TestLogging", "Přihlašuji…", "Prihlasujem…", "Signing in…", "Logowanie…", "Anmeldung läuft…", "Bejelentkezés…", "Iniciando sesión…", "Connexion…", "Accesso in corso…", "Вхід…");
        A("TestNoOne", "Přihlášení OK, ale účet zatím nikoho nesleduje. V aplikaci LibreLinkUp přijměte pozvánku ke sdílení.", "Prihlásenie OK, ale účet zatiaľ nikoho nesleduje. V aplikácii LibreLinkUp prijmite pozvánku na zdieľanie.", "Signed in, but the account follows no one yet. Accept a sharing invitation in the LibreLinkUp app.", "Zalogowano, ale konto nikogo jeszcze nie obserwuje. Zaakceptuj zaproszenie w aplikacji LibreLinkUp.", "Anmeldung OK, aber das Konto folgt noch niemandem. Nehmen Sie in der LibreLinkUp-App eine Einladung an.", "Sikeres bejelentkezés, de a fiók még senkit sem követ. Fogadjon el egy meghívást a LibreLinkUp alkalmazásban.", "Sesión iniciada, pero la cuenta aún no sigue a nadie. Acepte una invitación en la app LibreLinkUp.", "Connexion réussie, mais le compte ne suit encore personne. Acceptez une invitation dans l’application LibreLinkUp.", "Accesso riuscito, ma l’account non segue ancora nessuno. Accetta un invito nell’app LibreLinkUp.", "Вхід виконано, але обліковий запис ще нікого не відстежує. Прийміть запрошення в застосунку LibreLinkUp.");
        A("TestOk", "Přihlášení OK. Nalezeno osob: {0} ({1}).", "Prihlásenie OK. Nájdené osoby: {0} ({1}).", "Signed in. People found: {0} ({1}).", "Zalogowano. Znaleziono osób: {0} ({1}).", "Anmeldung OK. Gefundene Personen: {0} ({1}).", "Sikeres bejelentkezés. Talált személyek: {0} ({1}).", "Sesión iniciada. Personas encontradas: {0} ({1}).", "Connexion réussie. Personnes trouvées : {0} ({1}).", "Accesso riuscito. Persone trovate: {0} ({1}).", "Вхід виконано. Знайдено осіб: {0} ({1}).");
        A("NoValue", "bez hodnoty", "bez hodnoty", "no value", "brak wartości", "kein Wert", "nincs érték", "sin valor", "aucune valeur", "nessun valore", "немає значення");
        A("TestNoServer", "Nelze se připojit k serveru. Zkontrolujte internet.", "Nedá sa pripojiť k serveru. Skontrolujte internet.", "Cannot reach the server. Check your internet connection.", "Nie można połączyć się z serwerem. Sprawdź internet.", "Server nicht erreichbar. Prüfen Sie die Internetverbindung.", "A szerver nem érhető el. Ellenőrizze az internetkapcsolatot.", "No se puede conectar con el servidor. Compruebe internet.", "Impossible de joindre le serveur. Vérifiez la connexion Internet.", "Impossibile raggiungere il server. Controlla la connessione.", "Не вдається підключитися до сервера. Перевірте інтернет.");
        A("SaveFillAccount", "Vyplňte e-mail a heslo k LibreLinkUp.", "Vyplňte e-mail a heslo k LibreLinkUp.", "Enter your LibreLinkUp e-mail and password.", "Wpisz e-mail i hasło LibreLinkUp.", "Bitte LibreLinkUp-E-Mail und -Passwort eingeben.", "Adja meg a LibreLinkUp e-mail-címét és jelszavát.", "Introduzca el correo y la contraseña de LibreLinkUp.", "Saisissez l’e-mail et le mot de passe LibreLinkUp.", "Inserisci e-mail e password di LibreLinkUp.", "Введіть електронну пошту та пароль LibreLinkUp.");
        A("SaveBadThreshold", "Neplatná hodnota prahu: „{0}“.", "Neplatná hodnota prahu: „{0}“.", "Invalid threshold value: “{0}”.", "Nieprawidłowa wartość progu: „{0}”.", "Ungültiger Grenzwert: „{0}“.", "Érvénytelen küszöbérték: „{0}”.", "Valor de umbral no válido: «{0}».", "Valeur de seuil non valide : « {0} ».", "Valore di soglia non valido: «{0}».", "Неприпустиме значення порога: «{0}».");
        A("SaveThresholdOrder", "Prahy musí jít vzestupně: velmi nízká < nízká < vysoká < velmi vysoká.", "Prahy musia ísť vzostupne: veľmi nízka < nízka < vysoká < veľmi vysoká.", "Thresholds must be in ascending order: very low < low < high < very high.", "Progi muszą rosnąć: bardzo niska < niska < wysoka < bardzo wysoka.", "Die Grenzwerte müssen aufsteigend sein: sehr niedrig < niedrig < hoch < sehr hoch.", "A küszöböknek növekvő sorrendben kell lenniük: nagyon alacsony < alacsony < magas < nagyon magas.", "Los umbrales deben ir en orden ascendente: muy baja < baja < alta < muy alta.", "Les seuils doivent être croissants : très basse < basse < haute < très haute.", "Le soglie devono essere in ordine crescente: molto bassa < bassa < alta < molto alta.", "Пороги мають зростати: дуже низька < низька < висока < дуже висока.");
        A("SaveBadColor", "Neplatná barva: „{0}“. Použijte tvar #RRGGBB.", "Neplatná farba: „{0}“. Použite tvar #RRGGBB.", "Invalid colour: “{0}”. Use the #RRGGBB format.", "Nieprawidłowy kolor: „{0}”. Użyj formatu #RRGGBB.", "Ungültige Farbe: „{0}“. Verwenden Sie das Format #RRGGBB.", "Érvénytelen szín: „{0}”. Használja a #RRGGBB formátumot.", "Color no válido: «{0}». Use el formato #RRGGBB.", "Couleur non valide : « {0} ». Utilisez le format #RRGGBB.", "Colore non valido: «{0}». Usa il formato #RRGGBB.", "Неприпустимий колір: «{0}». Використовуйте формат #RRGGBB.");
        A("SaveSelectPerson", "Vyberte aspoň jednu sledovanou osobu.", "Vyberte aspoň jednu sledovanú osobu.", "Select at least one person.", "Wybierz co najmniej jedną osobę.", "Wählen Sie mindestens eine Person aus.", "Válasszon ki legalább egy személyt.", "Seleccione al menos una persona.", "Sélectionnez au moins une personne.", "Seleziona almeno una persona.", "Виберіть принаймні одну особу.");
    }
}
