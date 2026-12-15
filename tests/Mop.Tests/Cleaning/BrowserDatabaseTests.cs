using Microsoft.Data.Sqlite;
using Mop.Core.Cleaning;

namespace Mop.Tests.Cleaning;

public sealed class BrowserDatabaseTests
{
    private static void Exec(string path, string sql)
    {
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static List<string> Column(string path, string sql)
    {
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
            values.Add(Convert.ToString(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture)!);
        return values;
    }

    private static string ChromeProfile(Sandbox box)
    {
        var profile = Path.Combine(box.Root, "Default");
        Directory.CreateDirectory(profile);
        var history = Path.Combine(profile, "History");
        Exec(history, """
            create table urls(id integer primary key, url text, visit_count int, typed_count int, last_visit_time int);
            create table visits(id integer primary key, url int);
            create table keyword_search_terms(term text);
            create table downloads(id integer primary key);
            insert into urls values (1, 'https://kept.example/', 5, 1, 99), (2, 'https://gone.example/', 3, 0, 98);
            insert into visits(url) values (1), (2), (2);
            insert into keyword_search_terms values ('secret search');
            insert into downloads default values;
            """);
        File.WriteAllText(Path.Combine(profile, "Bookmarks"), """
            {"roots": {"bookmark_bar": {"type": "folder", "children": [
              {"type": "url", "url": "https://kept.example/"},
              {"type": "folder", "children": []}]},
             "other": {"type": "folder", "children": []}}}
            """);
        return history;
    }

    [Fact]
    public void ChromeHistoryKeepsBookmarkedUrls()
    {
        using var box = new Sandbox();
        var history = ChromeProfile(box);

        Assert.Equal(5, BrowserDatabases.Preview("chrome.history", history, []).Rows);
        Assert.True(BrowserDatabases.Clean("chrome.history", history, []));

        Assert.Equal(["https://kept.example/"], Column(history, "select url from urls"));
        Assert.Equal(["0"], Column(history, "select visit_count from urls"));
        Assert.Empty(Column(history, "select * from visits"));
        Assert.Empty(Column(history, "select * from keyword_search_terms"));
        Assert.Empty(Column(history, "select * from downloads"));
    }

    [Fact]
    public void CookiesOfKeptSitesSurvive()
    {
        using var box = new Sandbox();
        var cookies = Path.Combine(box.Root, "Cookies");
        Exec(cookies, """
            create table cookies(host_key text, name text);
            insert into cookies values ('.github.com', 'a'), ('gist.github.com', 'b'), ('.tracker.net', 'c'), ('notgithub.com', 'd');
            """);
        string[] keep = ["github.com"];

        Assert.Equal(2, BrowserDatabases.Preview("cookie", cookies, keep).Rows);
        Assert.True(BrowserDatabases.Clean("cookie", cookies, keep));
        Assert.Equal([".github.com", "gist.github.com"], Column(cookies, "select host_key from cookies order by host_key"));
    }

    [Fact]
    public void FirefoxHistoryKeepsBookmarksAndCookieListAppliesToMozCookies()
    {
        using var box = new Sandbox();
        var places = Path.Combine(box.Root, "places.sqlite");
        Exec(places, """
            create table moz_places(id integer primary key, url text, visit_count int, frecency int, last_visit_date int, origin_id int);
            create table moz_bookmarks(id integer primary key, fk int);
            create table moz_historyvisits(id integer primary key, place_id int);
            create table moz_origins(id integer primary key, frecency int);
            insert into moz_origins values (1, 10), (2, 10);
            insert into moz_places values (1, 'https://kept.example/', 4, 100, 5, 1), (2, 'https://gone.example/', 2, 50, 6, 2);
            insert into moz_bookmarks values (1, 1);
            insert into moz_historyvisits(place_id) values (1), (2);
            """);
        Assert.True(BrowserDatabases.Clean("mozilla.url.history", places, []));
        Assert.Equal(["https://kept.example/"], Column(places, "select url from moz_places"));
        Assert.Empty(Column(places, "select * from moz_historyvisits"));
        Assert.Equal(["1"], Column(places, "select id from moz_origins"));

        var cookies = Path.Combine(box.Root, "cookies.sqlite");
        Exec(cookies, "create table moz_cookies(host text); insert into moz_cookies values ('.ads.example'), ('mail.google.com');");
        Assert.True(BrowserDatabases.Clean("cookie", cookies, ["google.com"]));
        Assert.Equal(["mail.google.com"], Column(cookies, "select host from moz_cookies"));
    }

    [Fact]
    public void VacuumReportsFreePagesAndShrinksFile()
    {
        using var box = new Sandbox();
        var db = Path.Combine(box.Root, "Data.db");
        Exec(db, "create table t(x blob); with recursive n(i) as (select 1 union all select i+1 from n where i < 200) insert into t select randomblob(4000) from n;");
        Exec(db, "delete from t");

        var (_, bytes) = BrowserDatabases.Preview("sqlite.vacuum", db, []);
        Assert.True(bytes > 500_000);
        var before = new FileInfo(db).Length;
        Assert.True(BrowserDatabases.Clean("sqlite.vacuum", db, []));
        Assert.True(new FileInfo(db).Length < before - 500_000);
    }

    [Fact]
    public void NotADatabaseIsLeftAlone()
    {
        using var box = new Sandbox();
        var file = box.File("History", 2000);
        Assert.Equal((0L, 0L), BrowserDatabases.Preview("chrome.history", file, []));
        Assert.False(BrowserDatabases.Clean("chrome.history", file, []));
    }

    [Fact]
    public void ScannerAndExecutorCleanThroughCleanerMl()
    {
        using var box = new Sandbox();
        var history = ChromeProfile(box);
        var xml = $"""
            <cleaner id="t" os="windows"><label>T</label>
              <option id="history"><label>H</label>
                <action command="chrome.history" search="file" path="{history}"/>
                <action command="sqlite.vacuum" search="file" path="{history}"/>
              </option>
            </cleaner>
            """;
        var cleaner = CleanerMlReader.Parse(xml, "windows")!;
        var platform = new TestPlatform();
        var scan = new CleanupScanner(platform).Scan(cleaner, cleaner.Options[0], TestContext.Current.CancellationToken);

        Assert.Equal("chrome.history", Assert.Single(scan.Databases).Command); // Boş sayfa yok; vacuum listelenmez.
        Assert.Equal(5, scan.ItemCount);
        var report = new CleanupExecutor(platform).Execute([scan], TestContext.Current.CancellationToken);
        Assert.Equal(5, report.ItemsDeleted);
        Assert.Empty(Column(history, "select * from visits"));
    }

    [Theory]
    [InlineData("https://www.GitHub.com/login", "github.com")]
    [InlineData("mail.google.com", "mail.google.com")]
    [InlineData("localhost", null)]
    [InlineData("  ", null)]
    public void DomainsAreNormalized(string input, string? expected) =>
        Assert.Equal(expected, BrowserDatabases.NormalizeDomain(input));
}
