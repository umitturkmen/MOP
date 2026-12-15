using Mop.Core.Cleaning;

namespace Mop.Tests.Cleaning;

public class CleanerMlReaderTests
{
    private const string Sample = """
        <cleaner id="app">
          <label>App</label>
          <running type="exe" os="windows">app.exe</running>
          <running type="exe" os="linux">app</running>
          <var name="profile">
            <value os="windows">C:\A</value>
            <value os="windows">C:\B</value>
            <value os="linux">~/a</value>
          </var>
          <option id="cache">
            <label>Cache</label>
            <action command="delete" search="walk.all" path="$$profile$$\Cache"/>
            <action command="win.shell.change.notify" search="file" path="$$profile$$\db"/>
          </option>
          <option id="history">
            <label>History</label>
            <action command="office_registrymodifications" search="file" path="$$profile$$\History"/>
            <action command="delete" search="file" path="$$profile$$\History-journal"/>
          </option>
          <option id="linux_only">
            <label>Linux</label>
            <action command="delete" search="file" path="~/x" os="linux"/>
          </option>
        </cleaner>
        """;

    [Fact]
    public void Multi_value_variables_expand_to_every_combination()
    {
        var cleaner = CleanerMlReader.Parse(Sample, "windows")!;
        var cache = cleaner.Options.Single(o => o.Id == "cache");
        Assert.Equal([@"C:\A\Cache", @"C:\B\Cache"], cache.Actions.Single().Paths);
    }

    [Fact]
    public void Ignorable_commands_are_skipped_but_the_option_stays() =>
        Assert.Single(CleanerMlReader.Parse(Sample, "windows")!.Options.Single(o => o.Id == "cache").Actions);

    [Fact]
    public void Options_with_unsupported_commands_are_dropped_entirely()
    {
        // Geçmişin yarısını silmek yanıltıcı olurdu: seçenek hiç gösterilmez.
        var ids = CleanerMlReader.Parse(Sample, "windows")!.Options.Select(o => o.Id);
        Assert.DoesNotContain("history", ids);
    }

    [Fact]
    public void Actions_and_processes_for_other_systems_are_ignored()
    {
        var cleaner = CleanerMlReader.Parse(Sample, "windows")!;
        Assert.DoesNotContain("linux_only", cleaner.Options.Select(o => o.Id));
        Assert.Equal(["app.exe"], cleaner.RunningProcesses);
    }

    [Fact]
    public void Mop_attributes_are_read()
    {
        var cleaner = CleanerMlReader.Parse("""
            <cleaner id="x" category="developer">
              <label>X</label>
              <option id="a" risk="caution" admin="true">
                <label>A</label>
                <action command="delete" search="walk.all" path="C:\x" olderthan="3"/>
              </option>
            </cleaner>
            """, "windows")!;
        var option = cleaner.Options.Single();
        Assert.Equal(CleanerCategory.Developer, cleaner.Category);
        Assert.Equal(CleanerRisk.Caution, option.Risk);
        Assert.True(option.RequiresAdmin);
        Assert.Equal(3, option.Actions.Single().OlderThanDays);
    }

    [Fact]
    public void User_data_options_are_not_selected_by_default()
    {
        var cleaner = CleanerMlReader.Parse("""
            <cleaner id="b"><label>B</label>
              <option id="cookies"><label>C</label><action command="delete" search="file" path="C:\c"/></option>
              <option id="cache"><label>K</label><action command="delete" search="file" path="C:\k"/></option>
            </cleaner>
            """, "windows")!;
        Assert.Equal(CleanerRisk.Caution, cleaner.Options.Single(o => o.Id == "cookies").Risk);
        Assert.Equal(CleanerRisk.Safe, cleaner.Options.Single(o => o.Id == "cache").Risk);
    }
}
