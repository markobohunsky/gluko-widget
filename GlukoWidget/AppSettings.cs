using System.Text.Json;
using System.Windows.Media;

namespace GlukoWidget;

public enum GlucoseRange { UrgentLow, Low, InRange, High, UrgentHigh }

/// <summary>Jedna sledovaná osoba (dítě) a zda ji zobrazovat.</summary>
public class PersonSetting
{
    public string Id { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string CustomName { get; set; } = "";
    public bool Show { get; set; } = true;

    public string Label => !string.IsNullOrWhiteSpace(CustomName) ? CustomName.Trim()
        : !string.IsNullOrWhiteSpace(FirstName) ? FirstName : FullName;
}

/// <summary>Nastavení widgetu. Prahy jsou interně vždy v mg/dL.</summary>
public class AppSettings
{
    public const double MgPerMmol = 18.0182;

    // Účet (heslo je ve Správci pověření Windows, ne v tomto souboru)
    public string Email { get; set; } = "";
    public List<PersonSetting> People { get; set; } = new();
    public string? PatientId { get; set; }      // starší verze (jedna osoba) – převádí se do People
    public string DisplayName { get; set; } = "";
    /// <summary>Ruční přepis verze API; prázdné = verze z programu (<see cref="LibreLinkClient.DefaultVersion"/>).</summary>
    public string ApiVersion { get; set; } = "";

    // Zobrazení
    public string Language { get; set; } = L.Default;
    public bool UseMmol { get; set; } = true;
    public int RefreshMinutes { get; set; } = 1;
    public double BackgroundOpacity { get; set; } = 0.85;
    public bool ShowGraph { get; set; } = true;
    public int GraphHours { get; set; } = 6;
    public int StaleMinutes { get; set; } = 15;
    public bool PulseUrgent { get; set; } = true;

    // Prahy (mg/dL)
    public double UrgentLow { get; set; } = 54;   // 3,0 mmol/L
    public double Low { get; set; } = 70;         // 3,9 mmol/L
    public double High { get; set; } = 180;       // 10,0 mmol/L
    public double UrgentHigh { get; set; } = 250; // 13,9 mmol/L

    // Upozornění
    public bool AlertUrgentLow { get; set; } = true;    // velmi nízká – i přes celoobrazovkovou aplikaci
    public bool AlertLow { get; set; }                  // nízká
    public bool AlertUrgentHigh { get; set; }           // velmi vysoká
    public bool AlertNoData { get; set; } = true;       // senzor neposílá data
    public int AlertNoDataMinutes { get; set; } = 30;
    public bool AlertSound { get; set; } = true;
    public int AlertRepeatMinutes { get; set; } = 15;   // opakování, dokud stav trvá

    // Barvy
    public string ColorUrgentLow { get; set; } = "#FF3B30";
    public string ColorLow { get; set; } = "#FF9F0A";
    public string ColorInRange { get; set; } = "#30D158";
    public string ColorHigh { get; set; } = "#FFD60A";
    public string ColorUrgentHigh { get; set; } = "#FF453A";
    public string ColorStale { get; set; } = "#8E8E93";
    public string ColorBackground { get; set; } = "#2E2F45";

    // Kde se glukóza zobrazuje
    public bool ShowWidget { get; set; } = true;        // plovoucí widget na ploše
    public bool ShowTaskbarPanel { get; set; } = true;  // hodnota přímo na hlavním panelu (vlevo, místo počasí)
    public bool ShowTrayIcon { get; set; } = true;      // ikona s číslem u hodin
    public double TaskbarOffset { get; set; } = -1;     // posun panelu od levého okraje hlavního panelu (DIP); -1 = automaticky

    /// <summary>Aby widget nikdy úplně nezmizel: vždy zůstane aspoň ikona u hodin.</summary>
    public void EnsureSomethingVisible()
    {
        if (!ShowWidget && !ShowTaskbarPanel && !ShowTrayIcon) ShowTrayIcon = true;
    }

    // Okno
    public bool Topmost { get; set; } = true;
    public bool Locked { get; set; }
    public bool StartWithWindows { get; set; }
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public double Width { get; set; } = 230;
    public double Height { get; set; } = 150;

    /// <summary>
    /// Doplní/aktualizuje seznam osob podle serveru. Nově nalezené osoby se zobrazují.
    /// Převede i nastavení ze starší verze (jedna vybraná osoba a „zobrazované jméno“).
    /// </summary>
    public bool MergePeople(IList<Patient> patients)
    {
        bool changed = false;
        bool firstTime = People.Count == 0;
        for (int i = 0; i < patients.Count; i++)
        {
            var p = patients[i];
            if (string.IsNullOrEmpty(p.Id)) continue;
            var ps = People.Find(x => x.Id == p.Id);
            if (ps == null)
            {
                ps = new PersonSetting
                {
                    Id = p.Id,
                    Show = !(firstTime && !string.IsNullOrEmpty(PatientId)) || p.Id == PatientId,
                };
                if (firstTime && !string.IsNullOrWhiteSpace(DisplayName) &&
                    (string.IsNullOrEmpty(PatientId) ? i == 0 : p.Id == PatientId))
                    ps.CustomName = DisplayName;
                People.Add(ps);
                changed = true;
            }
            string full = p.ToString();
            if (ps.FirstName != p.FirstName || ps.FullName != full)
            {
                ps.FirstName = p.FirstName;
                ps.FullName = full;
                changed = true;
            }
        }
        if (firstTime && changed)
        {
            PatientId = null;
            DisplayName = "";
        }
        return changed;
    }

    // ---- pomocné ----
    public GlucoseRange RangeOf(double mg) =>
        mg < UrgentLow ? GlucoseRange.UrgentLow :
        mg < Low ? GlucoseRange.Low :
        mg > UrgentHigh ? GlucoseRange.UrgentHigh :
        mg > High ? GlucoseRange.High : GlucoseRange.InRange;

    public string ColorHexFor(GlucoseRange r) => r switch
    {
        GlucoseRange.UrgentLow => ColorUrgentLow,
        GlucoseRange.Low => ColorLow,
        GlucoseRange.High => ColorHigh,
        GlucoseRange.UrgentHigh => ColorUrgentHigh,
        _ => ColorInRange,
    };

    public string UnitLabel => UseMmol ? "mmol/L" : "mg/dL";

    public string Format(double mg) => UseMmol
        ? (mg / MgPerMmol).ToString("0.0")
        : Math.Round(mg).ToString("0");

    public static Color ParseColor(string hex, Color fallback)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return fallback; }
    }

    // ---- uložení ----
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };
    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlukoWidget");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    private static string BackupPath => FilePath + ".bak";

    public static AppSettings Load()
    {
        foreach (var path in new[] { FilePath, BackupPath })
        {
            try
            {
                if (!File.Exists(path)) continue;
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOpts);
                if (s == null) continue;
                if (path == BackupPath) Log.Warn("settings.json poškozený, načtena záloha");
                s.Normalize();
                return s;
            }
            catch (Exception ex) { Log.Error("Načtení nastavení (" + System.IO.Path.GetFileName(path) + ")", ex); }
        }
        return new AppSettings();
    }

    /// <summary>Uloží atomicky: nejdřív do dočasného souboru, pak výměna se zálohou předchozí verze.</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOpts));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, BackupPath, ignoreMetadataErrors: true);
            else File.Move(tmp, FilePath);
        }
        catch (Exception ex) { Log.Error("Uložení nastavení", ex); }
    }

    /// <summary>Omezí hodnoty (třeba ručně upravené v settings.json) na rozumný rozsah.</summary>
    public void Normalize()
    {
        var d = new AppSettings();
        static double Fin(double v, double fallback) => double.IsFinite(v) ? v : fallback;

        if (ApiVersion is "4.16.0" || ApiVersion is null) ApiVersion = ""; // dřív se ukládala výchozí hodnota
        Email ??= "";
        People ??= new();
        People.RemoveAll(p => p == null);
        DisplayName ??= "";
        Language ??= L.Default;

        RefreshMinutes = Math.Clamp(RefreshMinutes, 1, 60);
        GraphHours = Math.Clamp(GraphHours, 1, 24);
        StaleMinutes = Math.Clamp(StaleMinutes, 5, 120);
        AlertNoDataMinutes = Math.Clamp(AlertNoDataMinutes, 15, 240);
        AlertRepeatMinutes = Math.Clamp(AlertRepeatMinutes, 5, 120);
        BackgroundOpacity = Math.Clamp(Fin(BackgroundOpacity, d.BackgroundOpacity), 0, 1);

        UrgentLow = Fin(UrgentLow, d.UrgentLow);
        Low = Fin(Low, d.Low);
        High = Fin(High, d.High);
        UrgentHigh = Fin(UrgentHigh, d.UrgentHigh);
        bool sane = UrgentLow >= 30 && UrgentLow < Low && Low < High && High < UrgentHigh && UrgentHigh <= 500;
        if (!sane) (UrgentLow, Low, High, UrgentHigh) = (d.UrgentLow, d.Low, d.High, d.UrgentHigh);

        Width = Fin(Width, d.Width);
        Height = Fin(Height, d.Height);
        TaskbarOffset = Fin(TaskbarOffset, d.TaskbarOffset);
        EnsureSomethingVisible();
    }

    public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, JsonOpts), JsonOpts)!;
}
