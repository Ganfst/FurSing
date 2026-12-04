using System.Xml.Linq;

namespace FurSing.App.Tests;

public sealed partial class XamlRulesTests
{
    private static XDocument Load(string relative) => XDocument.Load(Path.Combine(AppFolder(), relative));

    private static string? Automation(XElement element) =>
        (string?)element.Attribute("{http://schemas.microsoft.com/winfx/2006/xaml/presentation}AutomationProperties.AutomationId")
        ?? element.Attributes().FirstOrDefault(a => a.Name.LocalName == "AutomationProperties.AutomationId")?.Value;

    private static XElement ById(XDocument document, string id) =>
        document.Descendants().Single(element => Automation(element) == id);

    [Fact]
    public void The_rail_tab_order_is_the_modules_and_then_Settings()
    {
        var window = Load("MainWindow.xaml");
        var dock = ById(window, "SettingsButton").Parent!;
        var children = dock.Elements().ToList();

        var modules = children.IndexOf(ById(window, "NavSong").Parent!);
        var settings = children.IndexOf(ById(window, "SettingsButton"));
        Assert.True(modules >= 0 && settings > modules, "Ajustes debe venir después del grupo de módulos.");
    }

    [Fact]
    public void The_selected_word_strip_is_disabled_while_syncing()
    {
        var strip = ById(Load("MainWindow.xaml"), "SelectedWordStrip");

        Assert.Equal("{Binding IsNotSyncing}", (string?)strip.Attribute("IsEnabled"));
    }

    [Fact]
    public void The_export_title_uses_the_placeholder_property()
    {
        var title = ById(Load("MainWindow.xaml"), "ExportTitle");

        Assert.Equal("{Binding TitleDisplay}", (string?)title.Attribute("Text"));
    }

    [Fact]
    public void The_text_style_switches_are_as_tall_as_the_page_pills()
    {
        var window = Load("MainWindow.xaml");
        foreach (var id in new[] { "StyleBoldToggle", "StyleItalicToggle", "StyleUpperToggle" })
            Assert.Equal("{DynamicResource TogglePill}", (string?)ById(window, id).Attribute("Style"));

        var style = Load("Themes/Brand.Shared.xaml").Descendants()
            .Single(element => element.Name.LocalName == "Style" && (string?)element.Attribute("{http://schemas.microsoft.com/winfx/2006/xaml}Key") == "TogglePill");
        var height = style.Elements().Single(setter => (string?)setter.Attribute("Property") == "Height");
        Assert.True(double.Parse((string)height.Attribute("Value")!, System.Globalization.CultureInfo.InvariantCulture) >= 28);
    }

    [Fact]
    public void A_dimmed_rail_item_shows_neither_selection_nor_current_step()
    {
        var style = Load("Themes/Brand.Shared.xaml").Descendants()
            .Single(element => element.Name.LocalName == "Style" && (string?)element.Attribute("{http://schemas.microsoft.com/winfx/2006/xaml}Key") == "NavItem");
        var disabled = style.Descendants().Single(element =>
            element.Name.LocalName == "Trigger" && (string?)element.Attribute("Property") == "IsEnabled");
        var hidden = disabled.Elements().Where(setter => (string?)setter.Attribute("Property") == "Visibility")
            .Select(setter => (string?)setter.Attribute("TargetName")).ToList();

        Assert.Contains("Edge", hidden);
        Assert.Contains("Dot", hidden);
    }
}
