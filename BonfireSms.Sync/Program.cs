
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using BonfireSms.Core.Models;
using BonfireSms.Sync;
using HtmlAgilityPack;

// --------------------------------------------------
// Arguments
// --------------------------------------------------

if (args.Length is < 6 or > 7)
{
    Console.Error.WriteLine(
        "Usage: BonfireSms.Sync <loginUrl> <cadetsUrl> " +
        "<roleUsername> <rolePassword> " +
        "<personalUsername> <personalPassword> [apiBaseUrl]");

    return 1;
}

var loginUrl = args[0];
var cadetsUrl = args[1];

var roleUsername = args[2];
var rolePassword = args[3];
var personalUsername = args[4];
var personalPassword = args[5];
var apiBaseUrl = (args.Length == 7
    ? args[6]
    : Environment.GetEnvironmentVariable("BONFIRE_API_URL") ?? "http://localhost:5007")
    .TrimEnd('/');
var syncDbPath = Environment.GetEnvironmentVariable("BONFIRE_SYNC_DB") ?? "bonfiresms-sync.db";

try
{
    var syncState = new SyncStateStore(syncDbPath);
    syncState.EnsureCreated();
    var cookieContainer = new CookieContainer();

    using var handler = new HttpClientHandler
    {
        CookieContainer = cookieContainer,
        AllowAutoRedirect = true
    };

    using var http = new HttpClient(handler)
    {
        Timeout = TimeSpan.FromSeconds(60)
    };

    using var apiHttp = new HttpClient
    {
        BaseAddress = new Uri(apiBaseUrl + "/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    http.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (compatible; BonfireSms/1.0)");

    // --------------------------------------------------
    // 1. Login
    // --------------------------------------------------

    Console.WriteLine("Downloading login page...");

    var loginResponse = await http.GetAsync(loginUrl);
    loginResponse.EnsureSuccessStatusCode();

    var loginHtml = await loginResponse.Content.ReadAsStringAsync();

    var loginDocument = LoadHtml(loginHtml);

    var loginForm = loginDocument.DocumentNode
        .SelectSingleNode("//form[@id='ctl15']")
        ?? throw new Exception("Login form not found.");

    var loginAction = loginForm.GetAttributeValue(
        "action", loginUrl);

    var loginPostUrl = new Uri(
        new Uri(loginUrl), loginAction);

    var loginValues = GetHiddenFields(loginForm);

    loginValues["txtUsername"] = roleUsername;
    loginValues["txtPassword"] = rolePassword;
    loginValues["txtSecondaryUsername"] = personalUsername;
    loginValues["txtSecondaryPassword"] = personalPassword;

    var submitButton = loginForm.SelectSingleNode(
        ".//input[@type='submit' and @name='btnSubmit']");

    if (submitButton != null)
    {
        loginValues["btnSubmit"] =
            submitButton.GetAttributeValue("value", "Sign In");
    }

    Console.Error.WriteLine("Submitting login...");

    var loginPostResponse = await http.PostAsync(
        loginPostUrl,
        new FormUrlEncodedContent(loginValues));

    loginPostResponse.EnsureSuccessStatusCode();

    var authenticatedHtml =
        await loginPostResponse.Content.ReadAsStringAsync();

    if (LoadHtml(authenticatedHtml).DocumentNode
        .SelectSingleNode("//form[@id='ctl15']") != null)
    {
        throw new Exception(
            "Login appears to have failed: login form still present.");
    }

    Console.Error.WriteLine("Login appears successful.");

    // --------------------------------------------------
    // 2. Get the initial cadet list
    // --------------------------------------------------

    Console.Error.WriteLine("Downloading cadet list...");

    var listResponse = await http.GetAsync(cadetsUrl);
    listResponse.EnsureSuccessStatusCode();

    var listHtml = await listResponse.Content.ReadAsStringAsync();

    var listDocument = LoadHtml(listHtml);

    var listTable = listDocument.DocumentNode
        .SelectSingleNode("//table[@id='Cadets']")
        ?? throw new Exception("Cadets table not found.");

    var listRows = listTable.SelectNodes(".//tr[td]")
        ?? throw new Exception("No cadet rows found.");

    var cadets = new List<Cadet>();

    foreach (var row in listRows)
    {
        var cells = row.SelectNodes("./td");

        if (cells == null || cells.Count < 9)
            continue;

        cadets.Add(new Cadet
        {
            Firstname = Clean(cells[1].InnerText),
            Surname = Clean(cells[2].InnerText),
            Rank = Clean(cells[3].InnerText),
            Birthday = ParseDate(cells[4].InnerText),
            Classification = Clean(cells[6].InnerText),
            Flight = Clean(cells[7].InnerText),
            CIN = Clean(cells[8].InnerText)
        });
    }

    Console.Error.WriteLine(
        $"Found {cadets.Count} cadets.");

    var lastSyncedMap = syncState.GetLastSyncedMap();

    cadets = cadets
        .OrderBy(c => lastSyncedMap.TryGetValue(SyncStateStore.GetCadetKey(c), out var ts)
            ? ts
            : DateTimeOffset.MinValue)
        .ThenBy(c => c.Surname, StringComparer.OrdinalIgnoreCase)
        .ThenBy(c => c.Firstname, StringComparer.OrdinalIgnoreCase)
        .ToList();

    // --------------------------------------------------
    // 3. Visit each cadet and retrieve qualifications
    // --------------------------------------------------

    for (var i = 0; i < cadets.Count; i++)
    {
        var cadet = cadets[i];
        var lastSyncedLabel = lastSyncedMap.TryGetValue(SyncStateStore.GetCadetKey(cadet), out var lastTs)
            ? lastTs.ToString("u")
            : "never";

        Console.WriteLine(
            $"[{i + 1}/{cadets.Count}] " +
            $"{cadet.Firstname} {cadet.Surname} (last synced: {lastSyncedLabel})");

        // Get a fresh copy of the list page for this
        // cadet, including its current ASP.NET ViewState.
        var freshListResponse = await http.GetAsync(cadetsUrl);
        freshListResponse.EnsureSuccessStatusCode();

        var freshListHtml =
            await freshListResponse.Content.ReadAsStringAsync();

        var freshListDocument = LoadHtml(freshListHtml);

        var freshTable = freshListDocument.DocumentNode
            .SelectSingleNode("//table[@id='Cadets']")
            ?? throw new Exception("Cadets table not found.");

        var freshRows = freshTable.SelectNodes(".//tr[td]")
            ?? throw new Exception("No cadet rows found.");

        // Find this cadet again using their CIN.
        var cadetRow = freshRows.FirstOrDefault(row =>
        {
            var cells = row.SelectNodes("./td");

            return cells != null
                && cells.Count >= 9
                && Clean(cells[8].InnerText) == cadet.CIN;
        });

        if (cadetRow == null)
        {
            throw new Exception(
                $"Could not find {cadet.Firstname} {cadet.Surname} " +
                "in the refreshed cadet list.");
        }

        // The first name link is an ASP.NET postback,
        // not a normal URL.
        var firstNameLink = cadetRow.SelectSingleNode("./td[2]/a")
            ?? throw new Exception("Cadet first-name link not found.");

        var profileEventTarget = GetPostBackTarget(
            firstNameLink.GetAttributeValue("href", ""));

        // Follow the first-name link to the cadet profile.
        var (profileHtml, profileUrl) = await PostBackAsync(
            http,
            new Uri(cadetsUrl),
            freshListHtml,
            profileEventTarget);

        var profileDocument = LoadHtml(profileHtml);

        // --------------------------------------------------
        // 4. Follow General Qualifications
        // --------------------------------------------------

        var generalQualificationsLink =
            profileDocument.DocumentNode.SelectSingleNode(
                "//a[contains(@id, 'GeneralQualifications')]");

        if (generalQualificationsLink == null)
        {
            throw new Exception(
                $"General Qualifications link not found for " +
                $"{cadet.Firstname} {cadet.Surname}.");
        }

        var qualificationsEventTarget = GetPostBackTarget(
            generalQualificationsLink.GetAttributeValue("href", ""));

        // Click General Qualifications using another
        // ASP.NET postback.
        var (qualificationsHtml, qualificationsUrl) =
            await PostBackAsync(
                http,
                profileUrl,
                profileHtml,
                qualificationsEventTarget);

        // --------------------------------------------------
        // 5. Parse qualifications
        // --------------------------------------------------

        var qualificationsDocument = LoadHtml(qualificationsHtml);

        var qualificationTable =
            qualificationsDocument.DocumentNode
                .SelectSingleNode("//table[@id='Qualification']");

        if (qualificationTable == null)
        {
            throw new Exception(
                $"Qualification table not found for " +
                $"{cadet.Firstname} {cadet.Surname}. " +
                $"Page returned: {qualificationsUrl}");
        }

        var qualificationRows = qualificationTable.SelectNodes(
            "./tbody/tr[not(contains(" +
            "concat(' ', normalize-space(@class), ' '), " +
            "' sibling '))]");

        if (qualificationRows != null)
        {
            foreach (var qualificationRow in qualificationRows)
            {
                var cells = qualificationRow.SelectNodes("./td");

                if (cells == null || cells.Count < 4)
                    continue;

                var currentCheckbox =
                    cells[3].SelectSingleNode(".//input[@type='checkbox']");

                cadet.Qualifications.Add(new CadetQualification
                {
                    Name = Clean(cells[0].InnerText),
                    DateAwarded = ParseDate(cells[1].InnerText),
                    DateExpires = ParseDate(cells[2].InnerText),
                });
            }
        }

        Console.WriteLine(
            $"  Found {cadet.Qualifications.Count} qualifications.");

        cadet.WeaponsHandlingTests = await GetWeaponsHandlingTestsAsync(
            http,
            profileHtml,
            profileUrl);

        Console.WriteLine(
            $"  Found {cadet.WeaponsHandlingTests.Count} weapons handling tests.");

        // --------------------------------------------------
        // 6. Upsert cadet to API
        // --------------------------------------------------

        Console.WriteLine($"  Posting {cadet.Firstname} {cadet.Surname} to {apiBaseUrl}/api/cadets/upsert...");

        using var upsertResponse = await apiHttp.PostAsJsonAsync(
            "api/cadets/upsert",
            cadet);

        if (!upsertResponse.IsSuccessStatusCode)
        {
            var errorBody = await upsertResponse.Content.ReadAsStringAsync();
            throw new Exception(
                $"API upsert failed for {cadet.Firstname} {cadet.Surname} " +
                $"({(int)upsertResponse.StatusCode} {upsertResponse.ReasonPhrase}): {errorBody}");
        }

        var syncedAt = DateTimeOffset.UtcNow;
        syncState.RecordSyncSuccess(cadet, syncedAt);

        Console.WriteLine(
            $"  Synced ({(int)upsertResponse.StatusCode} {upsertResponse.StatusCode}) at {syncedAt:u}.");

        cadet.Qualifications.Clear();
        cadet.WeaponsHandlingTests.Clear();
    }

    Console.WriteLine(
        $"Successfully synced {cadets.Count} cadets to {apiBaseUrl}.");

    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"ERROR: {ex.Message}");
    return 1;
}

// ==================================================
// Helpers
// ==================================================

static HtmlDocument LoadHtml(string html)
{
    var document = new HtmlDocument();
    document.LoadHtml(html);
    return document;
}

static string Clean(string value)
{
    var decoded = HtmlEntity.DeEntitize(value);

    return string.Join(
        " ",
        decoded.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries));
}

static DateOnly? ParseDate(string value)
{
    var text = Clean(value);

    if (string.IsNullOrWhiteSpace(text)
        || text.Equals("N/A", StringComparison.OrdinalIgnoreCase))
    {
        return null;
    }

    if (DateOnly.TryParseExact(
        text,
        "dd/MM/yyyy",
        CultureInfo.InvariantCulture,
        DateTimeStyles.None,
        out var date))
    {
        return date;
    }

    return null;
}

static Dictionary<string, string> GetHiddenFields(
    HtmlNode form)
{
    var values = new Dictionary<string, string>();

    var inputs = form.SelectNodes(".//input[@type='hidden']");

    if (inputs == null)
        return values;

    foreach (var input in inputs)
    {
        var name = input.GetAttributeValue("name", "");

        if (!string.IsNullOrWhiteSpace(name))
        {
            values[name] = input.GetAttributeValue("value", "");
        }
    }

    return values;
}

static string GetPostBackTarget(string href)
{
    var match = Regex.Match(
        HtmlEntity.DeEntitize(href),
        @"__doPostBack\('(?<target>[^']*)'");

    if (!match.Success)
    {
        throw new Exception(
            $"Could not extract ASP.NET postback target from: {href}");
    }

    return match.Groups["target"].Value;
}

static async Task<(string Html, Uri Url)> PostBackAsync(
    HttpClient http,
    Uri pageUrl,
    string pageHtml,
    string eventTarget)
{
    var document = LoadHtml(pageHtml);

    var form = document.DocumentNode.SelectSingleNode("//form")
        ?? throw new Exception(
            $"Could not find ASP.NET form on {pageUrl}");

    var action = form.GetAttributeValue("action", "");

    var postUrl = string.IsNullOrWhiteSpace(action)
        ? pageUrl
        : new Uri(pageUrl, action);

    var values = GetHiddenFields(form);

    values["__EVENTTARGET"] = eventTarget;
    values["__EVENTARGUMENT"] = "";

    using var request = new HttpRequestMessage(
        HttpMethod.Post, postUrl);

    request.Headers.Referrer = pageUrl;
    request.Content = new FormUrlEncodedContent(values);

    using var response = await http.SendAsync(request);

    response.EnsureSuccessStatusCode();

    var html = await response.Content.ReadAsStringAsync();

    var finalUrl = response.RequestMessage?.RequestUri ?? postUrl;

    return (html, finalUrl);
}

static async Task<List<WeaponsHandlingTest>> GetWeaponsHandlingTestsAsync(
    HttpClient http,
    string profileHtml,
    Uri profileUrl)
{
    var doc = LoadHtml(profileHtml);

    var link = doc.DocumentNode.SelectSingleNode(
        "//a[contains(translate(normalize-space(string(.)), " +
        "'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz'), " +
        "'weapon handling')]");

    if (link == null)
        throw new InvalidOperationException(
            "Could not find the Weapon Handling Tests link on the cadet profile.");

    var href = link.GetAttributeValue("href", "");

    string whtHtml;
    Uri whtUrl;

    if (href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
    {
        var eventTarget = GetPostBackTarget(href);

        if (string.IsNullOrEmpty(eventTarget))
            throw new InvalidOperationException(
                $"Could not extract postback target from Weapons Handling Tests link: {href}");

        (whtHtml, whtUrl) = await PostBackAsync(
            http, profileUrl, profileHtml, eventTarget);
    }
    else
    {
        whtUrl = new Uri(profileUrl, href);
        whtHtml = await http.GetStringAsync(whtUrl);
    }

    var whtDoc = LoadHtml(whtHtml);

    var table = whtDoc.DocumentNode.SelectSingleNode(
        "//table[contains(@id, 'WHTGridView')]");

    if (table == null)
        throw new InvalidOperationException(
            $"Could not find the Weapons Handling Tests table at {whtUrl}");

    var results = new List<WeaponsHandlingTest>();

    var rows = table.SelectNodes("./tbody/tr[td]");

    if (rows == null)
        return results;

    foreach (var row in rows)
    {
        var cells = row.SelectNodes("./td");

        if (cells == null || cells.Count < 6)
            continue;

        results.Add(new WeaponsHandlingTest
        {
            Category = Clean(cells[0].InnerText),
            Date = ParseDate(Clean(cells[1].InnerText)),
            Expires = ParseDate(Clean(cells[2].InnerText)),
            AwardedBy = Clean(cells[3].InnerText),
            Revoked = Clean(cells[4].InnerText),
            RevokedBy = Clean(cells[5].InnerText)
        });
    }

    return results;
}
