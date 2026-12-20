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

public enum LibreErrorKind
{
    /// <summary>Přechodná chyba (výpadek, neznámá odpověď) – opakovat později.</summary>
    Transient,
    /// <summary>Trvalá chyba přihlášení (špatné heslo, nepotvrzené podmínky) – neopakovat bez zásahu uživatele.</summary>
    Auth,
    /// <summary>Účet dočasně zamčený / server omezil dotazy – do <see cref="LibreLinkException.RetryAfter"/> na server nesahat.</summary>
    Locked,
}

public class LibreLinkException(string message, LibreErrorKind kind = LibreErrorKind.Transient, TimeSpan? retryAfter = null)
    : Exception(message)
{
    public LibreErrorKind Kind { get; } = kind;
    public bool IsAuth => Kind == LibreErrorKind.Auth;
    /// <summary>Doba, po kterou se na server nemá sahat (jen u <see cref="LibreErrorKind.Locked"/>, pokud ji server sdělil).</summary>
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>Klient neoficiálního API LibreLinkUp (stejné, jaké používá mobilní aplikace LibreLinkUp).</summary>
public class LibreLinkClient
{
    /// <summary>Verze aplikace LibreLinkUp, za kterou se klient vydává. Mění se s novou verzí programu.</summary>
    public const string DefaultVersion = "4.16.0";

    // PooledConnectionLifetime: program běží dny, změna DNS se tak projeví bez restartu
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(15),
    })
    { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>Povolené regiony a jejich servery. Cokoli jiného z odpovědi serveru se odmítne.</summary>
    private static readonly Dictionary<string, string> Regions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["eu"] = "https://api-eu.libreview.io",
        ["eu2"] = "https://api-eu2.libreview.io",
        ["us"] = "https://api-us.libreview.io",
        ["ae"] = "https://api-ae.libreview.io",
        ["ap"] = "https://api-ap.libreview.io",
        ["au"] = "https://api-au.libreview.io",
        ["ca"] = "https://api-ca.libreview.io",
        ["de"] = "https://api-de.libreview.io",
        ["fr"] = "https://api-fr.libreview.io",
        ["jp"] = "https://api-jp.libreview.io",
        ["la"] = "https://api-la.libreview.io",
        ["ru"] = "https://api.libreview.ru",
    };

    private readonly HttpClient _http;
    private readonly string _email;
    private readonly string _password;
    private readonly string _version;
    private string _baseUrl = "https://api.libreview.io";
    private string? _token;
    private string? _accountIdHash;
    private DateTime _tokenExpiresUtc;

    /// <param name="http">Jen pro testy (podvržený server); jinak sdílený klient.</param>
    public LibreLinkClient(string email, string password, string version, HttpClient? http = null)
    {
        _http = http ?? Http;
        _email = email.Trim();
        _password = password;
        _version = string.IsNullOrWhiteSpace(version) ? DefaultVersion : version.Trim();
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
            throw new LibreLinkException(L.F("ErrUnexpectedResponse", (int)code));
        }
    }

    private static string? ErrorText(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object &&
            e.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String) return m.GetString();
        if (root.TryGetProperty("message", out var m2) && m2.ValueKind == JsonValueKind.String) return m2.GetString();
        return null;
    }

    private static int Status(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("status", out var s) &&
        s.ValueKind == JsonValueKind.Number && s.TryGetInt32(out int v) ? v : -1;

    /// <summary>Vnořená vlastnost, jen pokud po cestě jsou samé objekty.</summary>
    private static JsonElement? Path(JsonElement e, params string[] names)
    {
        foreach (var n in names)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(n, out var next)) return null;
            e = next;
        }
        return e;
    }

    private static TimeSpan? RetryAfterHeader(HttpResponseMessage resp)
    {
        var ra = resp.Headers.RetryAfter;
        if (ra?.Delta is { } d && d > TimeSpan.Zero) return d;
        if (ra?.Date is { } date && date > DateTimeOffset.UtcNow) return date - DateTimeOffset.UtcNow;
        return null;
    }

    /// <summary>Doba zámku účtu z těla odpovědi (status 429: data.data.lockout v sekundách).</summary>
    private static TimeSpan? LockoutFromBody(JsonElement root)
    {
        if (Path(root, "data", "data", "lockout") is { ValueKind: JsonValueKind.Number } l && l.TryGetInt32(out int sec) && sec > 0)
            return TimeSpan.FromSeconds(Math.Min(sec, 24 * 3600));
        return null;
    }

    /// <summary>Hláška ke stavu 4 podle toho, co server po uživateli chce.</summary>
    private static string StepMessage(JsonElement data) =>
        (Path(data, "step", "type") is { ValueKind: JsonValueKind.String } t ? t.GetString() : null) switch
        {
            "pp" => L.T("ErrAcceptPrivacy"),
            "verifyEmail" => L.T("ErrVerifyEmail"),
            _ => L.T("ErrAcceptTerms"),
        };

    public async Task LoginAsync(CancellationToken ct = default)
    {
        bool redirected = false;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            _token = null;
            _accountIdHash = null;
            using var req = Request(HttpMethod.Post, "/llu/auth/login");
            req.Content = new StringContent(JsonSerializer.Serialize(new { email = _email, password = _password }),
                Encoding.UTF8, "application/json");

            using var resp = await _http.SendAsync(req, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if ((int)resp.StatusCode == 429)
                throw new LibreLinkException(L.T("ErrTooManyLogins"), LibreErrorKind.Locked, RetryAfterHeader(resp));

            var root = ParseBody(body, resp.StatusCode);
            int status = Status(root);
            var data = Path(root, "data") ?? default;

            if (status == 429)
                throw new LibreLinkException(L.T("ErrAccountLocked"), LibreErrorKind.Locked, LockoutFromBody(root) ?? RetryAfterHeader(resp));

            if (Path(data, "redirect") is { ValueKind: JsonValueKind.True })
            {
                string? region = Path(data, "region") is { ValueKind: JsonValueKind.String } r ? r.GetString() : null;
                if (redirected || region == null || !Regions.TryGetValue(region.Trim(), out var url))
                    throw new LibreLinkException(redirected ? L.T("ErrRedirectLoop") : L.F("ErrUnknownRegion", Safe(region)));
                _baseUrl = url;
                redirected = true;
                continue;
            }

            if (status == 2)
                throw new LibreLinkException(L.T("ErrBadCredentials"), LibreErrorKind.Auth);
            if (status == 4)
                throw new LibreLinkException(StepMessage(data), LibreErrorKind.Auth);

            string? token = Path(data, "authTicket", "token") is { ValueKind: JsonValueKind.String } tk ? tk.GetString() : null;
            string? userId = Path(data, "user", "id") is { ValueKind: JsonValueKind.String } u ? u.GetString() : null;
            if (status != 0 || string.IsNullOrEmpty(token) || string.IsNullOrEmpty(userId))
                throw new LibreLinkException(ErrorText(root) is { } msg ? L.F("ErrLoginFailedMsg", msg) : L.F("ErrLoginFailedStatus", status));

            _token = token;
            long expires = Path(data, "authTicket", "expires") is { ValueKind: JsonValueKind.Number } ex && ex.TryGetInt64(out long e) ? e : 0;
            _tokenExpiresUtc = expires > 0 ? DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime : DateTime.UtcNow.AddMinutes(50);
            _accountIdHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId))).ToLowerInvariant();
            return;
        }
        throw new LibreLinkException(L.T("ErrRedirectLoop"));
    }

    /// <summary>Text ze serveru do hlášky jen zkrácený a bez řídicích znaků.</summary>
    private static string Safe(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "?";
        var clean = new string(s.Where(c => !char.IsControl(c)).Take(20).ToArray());
        return clean.Length == 0 ? "?" : clean;
    }

    private async Task<JsonElement> GetDataAsync(string path, CancellationToken ct)
    {
        if (_token == null || DateTime.UtcNow > _tokenExpiresUtc.AddMinutes(-5))
            await LoginAsync(ct);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var req = Request(HttpMethod.Get, path);
            using var resp = await _http.SendAsync(req, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);

            if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                await LoginAsync(ct);
                continue;
            }
            if ((int)resp.StatusCode == 429)
                throw new LibreLinkException(L.T("ErrRateLimited"), LibreErrorKind.Locked, RetryAfterHeader(resp));

            if (resp.StatusCode == HttpStatusCode.Unauthorized) break;
            var root = ParseBody(body, resp.StatusCode);
            if (Status(root) != 0 || Path(root, "data") is not { } data)
                throw new LibreLinkException(ErrorText(root) is { } m ? L.F("ErrServerMsg", m) : L.F("ErrServerCode", (int)resp.StatusCode));
            return data;
        }
        _token = null;
        throw new LibreLinkException(L.T("ErrSessionExpired"));
    }

    public async Task<List<Patient>> GetPatientsAsync(CancellationToken ct = default)
    {
        var data = await GetDataAsync("/llu/connections", ct);
        var list = new List<Patient>();
        if (data.ValueKind != JsonValueKind.Array) return list;
        foreach (var c in data.EnumerateArray())
        {
            if (c.ValueKind != JsonValueKind.Object) continue;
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

        if (Path(data, "connection") is { ValueKind: JsonValueKind.Object } conn)
        {
            name = Str(conn, "firstName") ?? "";
            if (conn.TryGetProperty("glucoseMeasurement", out var gm) && gm.ValueKind == JsonValueKind.Object)
                current = ParseReading(gm);
        }

        var history = new List<GlucosePoint>();
        if (Path(data, "graphData") is { ValueKind: JsonValueKind.Array } gd)
            foreach (var item in gd.EnumerateArray())
                if (ParsePoint(item) is { } p) history.Add(p);

        return (current, history, name);
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static GlucoseReading? ParseReading(JsonElement gm)
    {
        var p = ParsePoint(gm);
        if (p == null) return null;
        int trend = gm.TryGetProperty("TrendArrow", out var t) && t.ValueKind == JsonValueKind.Number && t.TryGetInt32(out int tv) ? tv : 0;
        return new GlucoseReading(p.TimeUtc, p.MgDl, trend);
    }

    private static GlucosePoint? ParsePoint(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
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
