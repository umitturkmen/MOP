using System.Text.Json;
using Microsoft.Data.Sqlite;
using Mop.Core.Logging;

namespace Mop.Core.Cleaning;

/// <summary>
/// Tarayıcı veritabanlarının içinden kayıt silme (BleachBit'in chrome.*, mozilla.*, cookie ve sqlite.vacuum komutları).
/// Dosyayı silmek yerine satır silinir: yer imleri, ayarlar ve "korunan siteler"in çerezleri kalır.
/// Tarayıcı açıkken veritabanı kilitlidir; o zaman işlem başarısız sayılır ve hiçbir şey değişmez.
/// </summary>
public static class BrowserDatabases
{
    public static readonly IReadOnlySet<string> Commands = new HashSet<string>(StringComparer.Ordinal)
    {
        "chrome.history", "chrome.autofill", "chrome.keywords", "chrome.databases_db", "chrome.favicons",
        "mozilla.url.history", "mozilla.favicons", "cookie", "sqlite.vacuum",
    };

    /// <summary>Ne kadar şey gideceği: silinecek satır ve (vacuum için) geri kazanılacak bayt.</summary>
    public static (long Rows, long Bytes) Preview(string command, string path, IReadOnlyList<string> keepCookies)
    {
        try
        {
            using var db = Open(path, readOnly: true);
            return command switch
            {
                "sqlite.vacuum" => (1, Scalar(db, "PRAGMA freelist_count") * Scalar(db, "PRAGMA page_size")),
                "chrome.history" => (Count(db, "visits") + Count(db, "keyword_search_terms") + Count(db, "downloads"), 0),
                "chrome.autofill" => (Count(db, "autofill") + Count(db, "local_addresses") + Count(db, "autofill_profiles"), 0),
                "chrome.keywords" => (Table(db, "keywords") ? Scalar(db, "select count(*) from keywords where not date_created = 0") : 0, 0),
                "chrome.databases_db" => (Table(db, "Databases") ? Scalar(db, "select count(*) from Databases where origin not like 'chrome-%'") : 0, 0),
                "chrome.favicons" => (Count(db, "icon_mapping"), 0),
                "mozilla.url.history" => (Count(db, "moz_historyvisits"), 0),
                "mozilla.favicons" => (Count(db, "moz_pages_w_icons"), 0),
                "cookie" => (CookiesToDelete(db, keepCookies).Count, 0),
                _ => (0, 0),
            };
        }
        catch (SqliteException)
        {
            return (0, 0); // Veritabanı değil ya da tarayıcı tarafından kilitli.
        }
    }

    public static bool Clean(string command, string path, IReadOnlyList<string> keepCookies)
    {
        try
        {
            using var db = Open(path, readOnly: false);
            using var transaction = command == "sqlite.vacuum" ? null : db.BeginTransaction();
            switch (command)
            {
                case "sqlite.vacuum":
                    Execute(db, "VACUUM");
                    break;
                case "chrome.history":
                    ChromeHistory(db, path);
                    break;
                case "chrome.autofill":
                    foreach (var table in new[] { "autofill", "autofill_profile_names", "autofill_profile_emails", "autofill_profile_phones",
                                 "autofill_profiles", "local_addresses", "local_addresses_type_tokens", "server_addresses" })
                        DeleteAll(db, table);
                    break;
                case "chrome.keywords":
                    if (Table(db, "keywords"))
                    {
                        Execute(db, "delete from keywords where not date_created = 0");
                        Execute(db, "update keywords set usage_count = 0");
                    }
                    break;
                case "chrome.databases_db":
                    if (Table(db, "Databases"))
                        Execute(db, "delete from Databases where origin not like 'chrome-%'");
                    break;
                case "chrome.favicons":
                    ChromeFavicons(db, path);
                    break;
                case "mozilla.url.history":
                    MozillaHistory(db);
                    break;
                case "mozilla.favicons":
                    MozillaFavicons(db, path);
                    break;
                case "cookie":
                    DeleteCookies(db, CookiesToDelete(db, keepCookies));
                    break;
                default:
                    return false;
            }
            transaction?.Commit();
            return true;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or JsonException)
        {
            Log.Warn($"{command} on {path} failed: {ex.Message}");
            return false;
        }
    }

    /// <summary>Yer imli adresler kalır, ziyaret sayıları sıfırlanır (BleachBit gibi).</summary>
    private static void ChromeHistory(SqliteConnection db, string path)
    {
        if (Table(db, "urls"))
        {
            var keep = BookmarkedUrlIds(db, path);
            Execute(db, keep.Count == 0 ? "delete from urls" : $"delete from urls where id not in ({string.Join(',', keep)})");
            Execute(db, "update urls set visit_count=0, typed_count=0, last_visit_time=0");
        }
        foreach (var table in new[] { "visits", "keyword_search_terms", "downloads", "downloads_url_chains", "segments", "segment_usage" })
            DeleteAll(db, table);
    }

    private static List<long> BookmarkedUrlIds(SqliteConnection db, string historyPath)
    {
        var bookmarks = Path.Combine(Path.GetDirectoryName(historyPath)!, "Bookmarks");
        if (!File.Exists(bookmarks))
            return [];
        var urls = new List<string>();
        using (var json = JsonDocument.Parse(File.ReadAllText(bookmarks)))
        {
            if (json.RootElement.TryGetProperty("roots", out var roots) && roots.ValueKind == JsonValueKind.Object)
            {
                foreach (var root in roots.EnumerateObject())
                    CollectUrls(root.Value, urls);
            }
        }
        var ids = new List<long>();
        foreach (var chunk in urls.Chunk(500))
        {
            using var command = db.CreateCommand();
            command.CommandText = $"select id from urls where url in ({string.Join(',', chunk.Select((_, i) => "$u" + i))})";
            for (var i = 0; i < chunk.Length; i++)
                command.Parameters.AddWithValue("$u" + i, chunk[i]);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                ids.Add(reader.GetInt64(0));
        }
        return ids;
    }

    private static void CollectUrls(JsonElement node, List<string> urls)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("type", out var type))
            return;
        if (type.GetString() == "url" && node.TryGetProperty("url", out var url) && url.GetString() is { } u)
            urls.Add(u);
        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
                CollectUrls(child, urls);
        }
    }

    /// <summary>Geçmişte artık olmayan sayfaların simgeleri silinir.</summary>
    private static void ChromeFavicons(SqliteConnection db, string path)
    {
        if (!Table(db, "icon_mapping"))
            return;
        var history = Path.Combine(Path.GetDirectoryName(path)!, "History");
        if (File.Exists(history))
        {
            using var attach = db.CreateCommand();
            attach.CommandText = "attach database $p as History";
            attach.Parameters.AddWithValue("$p", history);
            attach.ExecuteNonQuery();
            Execute(db, "delete from icon_mapping where page_url not in (select distinct url from History.urls)");
        }
        else
        {
            Execute(db, "delete from icon_mapping");
        }
        if (Table(db, "favicon_bitmaps"))
            Execute(db, "delete from favicon_bitmaps where icon_id not in (select distinct icon_id from icon_mapping)");
        if (Table(db, "favicons"))
            Execute(db, "delete from favicons where id not in (select distinct icon_id from icon_mapping)");
    }

    /// <summary>Yer imi olmayan adresler ve tüm ziyaretler silinir (Firefox places.sqlite).</summary>
    private static void MozillaHistory(SqliteConnection db)
    {
        var places = Table(db, "moz_places");
        if (places)
        {
            Execute(db, "delete from moz_places where id in (select moz_places.id from moz_places " +
                        "left join moz_bookmarks on moz_bookmarks.fk = moz_places.id where moz_bookmarks.id is null)");
            Execute(db, "update moz_places set visit_count=0, frecency=-1, last_visit_date=null");
            if (Table(db, "moz_annos"))
                Execute(db, "delete from moz_annos where place_id not in (select id from moz_places)");
            if (Table(db, "moz_origins"))
            {
                Execute(db, "delete from moz_origins where id not in (select distinct origin_id from moz_places)");
                Execute(db, "update moz_origins set frecency=-1");
            }
            if (Table(db, "moz_inputhistory"))
                Execute(db, "delete from moz_inputhistory where place_id not in (select distinct id from moz_places)");
        }
        if (Table(db, "moz_meta"))
            Execute(db, "delete from moz_meta where key like 'origin_frecency_%'");
        DeleteAll(db, "moz_historyvisits");
        DeleteAll(db, "moz_hosts");
    }

    /// <summary>favicons.sqlite: yer imli sayfalar ve alan adları dışındaki simgeler silinir.</summary>
    private static void MozillaFavicons(SqliteConnection db, string path)
    {
        if (!Table(db, "moz_pages_w_icons"))
            return;
        var placesPath = Path.Combine(Path.GetDirectoryName(path)!, "places.sqlite");
        var bookmarked = new HashSet<string>(StringComparer.Ordinal);
        if (File.Exists(placesPath))
        {
            using var places = Open(placesPath, readOnly: true);
            if (Table(places, "moz_bookmarks"))
            {
                using var command = places.CreateCommand();
                command.CommandText = "select url from moz_places where id in (select distinct fk from moz_bookmarks where fk is not null)";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    bookmarked.Add(reader.GetString(0));
            }
        }
        var domains = bookmarked.Select(Origin).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var pages = new List<long>();
        using (var command = db.CreateCommand())
        {
            command.CommandText = "select id, page_url from moz_pages_w_icons";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!bookmarked.Contains(reader.GetString(1)))
                    pages.Add(reader.GetInt64(0));
            }
        }
        foreach (var chunk in pages.Chunk(500))
            Execute(db, $"delete from moz_pages_w_icons where id in ({string.Join(',', chunk)})");
        if (Table(db, "moz_icons_to_pages"))
            Execute(db, "delete from moz_icons_to_pages where page_id not in (select id from moz_pages_w_icons)");

        // Yer imli alan adlarının simgeleri derin yolda olsa da kalır (BleachBit #1537).
        var icons = new List<long>();
        using (var command = db.CreateCommand())
        {
            command.CommandText = "select id, icon_url from moz_icons where id not in (select icon_id from moz_icons_to_pages)";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!domains.Contains(Origin(reader.GetString(1))))
                    icons.Add(reader.GetInt64(0));
            }
        }
        foreach (var chunk in icons.Chunk(500))
            Execute(db, $"delete from moz_icons where id in ({string.Join(',', chunk)})");
    }

    private static string Origin(string url)
    {
        const string fake = "fake-favicon-uri:";
        if (url.StartsWith(fake, StringComparison.Ordinal))
            url = url[fake.Length..];
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? $"{uri.Scheme}://{uri.Authority}" : url;
    }

    /// <summary>Korunan sitelerin (ve alt alan adlarının) çerezleri kalır.</summary>
    internal static List<(string Table, string Column, string Host)> CookiesToDelete(SqliteConnection db, IReadOnlyList<string> keep)
    {
        var (table, column) = Table(db, "cookies") ? ("cookies", "host_key") : Table(db, "moz_cookies") ? ("moz_cookies", "host") : (null, null);
        if (table is null)
            return [];
        var result = new List<(string, string, string)>();
        using var command = db.CreateCommand();
        command.CommandText = $"select {column} from {table}";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var host = reader.GetString(0);
            if (!IsKept(host, keep))
                result.Add((table, column!, host));
        }
        return result;
    }

    /// <summary>"https://www.Site.com/yol" gibi girdiyi "site.com" yapar; alan adı değilse null.</summary>
    public static string? NormalizeDomain(string input)
    {
        var text = input.Trim();
        if (text.Length == 0)
            return null;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.HostNameType != UriHostNameType.Dns || !uri.Host.Contains('.'))
            return null;
        var host = uri.Host.ToLowerInvariant();
        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }

    internal static bool IsKept(string host, IReadOnlyList<string> keep)
    {
        var h = host.TrimStart('.').ToLowerInvariant();
        return keep.Any(k =>
        {
            var domain = k.Trim().TrimStart('.').ToLowerInvariant();
            return domain.Length > 0 && (h == domain || h.EndsWith("." + domain, StringComparison.Ordinal));
        });
    }

    private static void DeleteCookies(SqliteConnection db, List<(string Table, string Column, string Host)> rows)
    {
        foreach (var group in rows.GroupBy(r => (r.Table, r.Column)))
        {
            foreach (var chunk in group.Select(r => r.Host).Distinct().Chunk(500))
            {
                using var command = db.CreateCommand();
                command.CommandText = $"delete from {group.Key.Table} where {group.Key.Column} in ({string.Join(',', chunk.Select((_, i) => "$h" + i))})";
                for (var i = 0; i < chunk.Length; i++)
                    command.Parameters.AddWithValue("$h" + i, chunk[i]);
                command.ExecuteNonQuery();
            }
        }
    }

    private static SqliteConnection Open(string path, bool readOnly)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite,
            Pooling = false,
            DefaultTimeout = 2,
        }.ToString());
        connection.Open();
        return connection;
    }

    private static bool Table(SqliteConnection db, string name)
    {
        using var command = db.CreateCommand();
        command.CommandText = "select count(*) from sqlite_master where type='table' and name=$n";
        command.Parameters.AddWithValue("$n", name);
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    private static long Count(SqliteConnection db, string table) => Table(db, table) ? Scalar(db, $"select count(*) from {table}") : 0;

    private static void DeleteAll(SqliteConnection db, string table)
    {
        if (Table(db, table))
            Execute(db, $"delete from {table}");
    }

    private static long Scalar(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void Execute(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
