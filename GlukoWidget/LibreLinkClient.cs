using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GlukoWidget;

public record GlucosePoint(DateTime TimeUtc, double MgDl);
public record GlucoseReading(DateTime TimeUtc, double MgDl, int Trend);
public record Patient(string Id, string FirstName, string LastName, GlucoseReading? Current = null)
{
    public override string ToString() => $"{FirstName} {LastName}".Trim();
}

public class LibreLinkException(string message, bool isAuth = false) : Exception(message)
{
    public bool IsAuth { get; } = isAuth;
}

/// <summary>Klient neoficiálního API LibreLinkUp (stejné, jaké používá mobilní aplikace LibreLinkUp).</summary>
public class LibreLinkClient
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All
    })
    { Timeout = TimeSpan.FromSeconds(30) };

    private readonly string _email;
    private readonly string _password;
    private readonly string _version;
    private string _baseUrl = "https://api.libreview.io";
    private string? _token;
    private string? _accountIdHash;
    private DateTime _tokenExpiresUtc;

    public LibreLinkClient(string email, string password, string version)
    {
        _email = email.Trim();
        _password = password;
        _version = string.IsNullOrWhiteSpace(version) ? "4.16.0" : version.Trim();
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var r = new HttpRequestMessage(method, _baseUrl + path);
        r.Headers.TryAddWithoutValidation("product", "llu.android");
        r.Headers.TryAddWithoutValidation("version", _version);
        r.Headers.TryAddWithoutValidation("Accept", "application/json");
        r.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");
        r.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        if (_token != null)
        {
            r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            if (_accountIdHash != null) r.Headers.TryAddWithoutValidation("Account-Id", _accountIdHash);
        }
        return r;
    }

    private static JsonElement ParseBody(string body, HttpStatusCode code)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.Clone();
        }
        catch
        {
            throw new LibreLinkException($"Neočekávaná odpověď serveru ({(int)code}).");
        }
    }

    private static string? ErrorText(JsonElement root)
    {
        if (root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object &&
            e.TryGetProperty("message", out var m)) return m.GetString();
        if (root.TryGetProperty("message", out var m2) && m2.ValueKind == JsonValueKind.String) return m2.GetString();
        return null;
    }

    private static int Status(JsonElement root) =>
        root.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt32() : -1;

    public async Task LoginAsync(CancellationToken ct = default)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            _token = null;
            _accountIdHash = null;
            using var req = Request(HttpMethod.Post, "/llu/auth/login");
            req.Content = new StringContent(JsonSerializer.Serialize(new { email = _email, password = _password }),
                Encoding.UTF8, "application/json");

            using var resp = await Http.SendAsync(req, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if ((int)resp.StatusCode == 429)
                throw new LibreLinkException("Příliš mnoho pokusů o přihlášení, zkuste to za chvíli.");

            var root = ParseBody(body, resp.StatusCode);
            int status = Status(root);
            root.TryGetProperty("data", out var data);

            if (data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("redirect", out var rd) && rd.ValueKind == JsonValueKind.True &&
                data.TryGetProperty("region", out var region))
            {
                _baseUrl = $"https://api-{region.GetString()}.libreview.io";
                continue;
            }

            if (status == 2)
                throw new LibreLinkException("Nesprávný e-mail nebo heslo k LibreLinkUp.", isAuth: true);
            if (status == 4)
                throw new LibreLinkException("Otevřete aplikaci LibreLinkUp v telefonu a potvrďte nové podmínky použití.", isAuth: true);
            if (status != 0 || data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("authTicket", out var ticket))
                throw new LibreLinkException("Přihlášení selhalo" + (ErrorText(root) is { } msg ? ": " + msg : $" (stav {status})."), isAuth: true);

            _token = ticket.GetProperty("token").GetString();
            long expires = ticket.TryGetProperty("expires", out var ex) && ex.ValueKind == JsonValueKind.Number ? ex.GetInt64() : 0;
            _tokenExpiresUtc = expires > 0 ? DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime : DateTime.UtcNow.AddMinutes(50);

            string userId = data.GetProperty("user").GetProperty("id").GetString() ?? "";
            _accountIdHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId))).ToLowerInvariant();
            return;
        }
        throw new LibreLinkException("Server opakovaně přesměrovává přihlášení.");
    }

    private async Task<JsonElement> GetDataAsync(string path, CancellationToken ct)
    {
        if (_token == null || DateTime.UtcNow > _tokenExpiresUtc.AddMinutes(-5))
            await LoginAsync(ct);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var req = Request(HttpMethod.Get, path);
            using var resp = await Http.SendAsync(req, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);

            if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                await LoginAsync(ct);
                continue;
            }
            if ((int)resp.StatusCode == 429)
                throw new LibreLinkException("Server omezil počet dotazů, zkuste delší interval obnovení.");

            var root = ParseBody(body, resp.StatusCode);
            if (Status(root) != 0 || !root.TryGetProperty("data", out var data))
                throw new LibreLinkException("Chyba serveru" + (ErrorText(root) is { } m ? ": " + m : $" ({(int)resp.StatusCode})."));
            return data;
        }
        throw new LibreLinkException("Přihlášení vypršelo a nepodařilo se obnovit.", isAuth: true);
    }

    public async Task<List<Patient>> GetPatientsAsync(CancellationToken ct = default)
    {
        var data = await GetDataAsync("/llu/connections", ct);
        var list = new List<Patient>();
        if (data.ValueKind != JsonValueKind.Array) return list;
        foreach (var c in data.EnumerateArray())
        {
            GlucoseReading? cur = c.TryGetProperty("glucoseMeasurement", out var gm) && gm.ValueKind == JsonValueKind.Object
                ? ParseReading(gm) : null;
            list.Add(new Patient(
                Str(c, "patientId") ?? "",
                Str(c, "firstName") ?? "",
                Str(c, "lastName") ?? "",
                cur));
        }
        return list;
    }

    /// <summary>Vrátí aktuální měření, historii (cca 12 h) a jméno sledované osoby.</summary>
    public async Task<(GlucoseReading? Current, List<GlucosePoint> History, string Name)> GetGraphAsync(string patientId, CancellationToken ct = default)
    {
        var data = await GetDataAsync($"/llu/connections/{Uri.EscapeDataString(patientId)}/graph", ct);
        GlucoseReading? current = null;
        string name = "";

        if (data.TryGetProperty("connection", out var conn) && conn.ValueKind == JsonValueKind.Object)
        {
            name = Str(conn, "firstName") ?? "";
            if (conn.TryGetProperty("glucoseMeasurement", out var gm) && gm.ValueKind == JsonValueKind.Object)
                current = ParseReading(gm);
        }

        var history = new List<GlucosePoint>();
        if (data.TryGetProperty("graphData", out var gd) && gd.ValueKind == JsonValueKind.Array)
            foreach (var item in gd.EnumerateArray())
                if (ParsePoint(item) is { } p) history.Add(p);

        return (current, history, name);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static GlucoseReading? ParseReading(JsonElement gm)
    {
        var p = ParsePoint(gm);
        if (p == null) return null;
        int trend = gm.TryGetProperty("TrendArrow", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt32() : 0;
        return new GlucoseReading(p.TimeUtc, p.MgDl, trend);
    }

    private static GlucosePoint? ParsePoint(JsonElement e)
    {
        double mg;
        if (e.TryGetProperty("ValueInMgPerDl", out var v) && v.ValueKind == JsonValueKind.Number) mg = v.GetDouble();
        else return null;

        DateTime time;
        string? factory = Str(e, "FactoryTimestamp");
        string? local = Str(e, "Timestamp");
        if (factory != null && DateTime.TryParse(factory, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var fu))
            time = fu;
        else if (local != null && DateTime.TryParse(local, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var lt))
            time = lt.ToUniversalTime();
        else
            return null;

        return new GlucosePoint(time, mg);
    }
}
