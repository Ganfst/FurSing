using System.Reflection;
using FurSing.App.Resources;

namespace FurSing.App.Tests;

public class StringsTests
{
    [Fact]
    public void Every_string_property_has_a_resource_entry()
    {
        var properties = typeof(Strings)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(string))
            .ToList();

        Assert.True(properties.Count > 100);
        foreach (var property in properties)
        {
            var value = (string)property.GetValue(null)!;
            Assert.False(string.IsNullOrWhiteSpace(value), property.Name);
            Assert.NotEqual($"[{property.Name}]", value);
        }
    }

    [Fact]
    public void Formatted_strings_keep_their_placeholders()
    {
        Assert.Equal("*Demo - FurSing", string.Format(Strings.WindowTitleFormat, "*", "Demo"));
        Assert.Contains("{0}", Strings.SaveChangesPrompt);
        Assert.Contains("{1}", Strings.AudioDurationMismatch);
        Assert.Contains("\n", Strings.ConfirmLyricsLoseTimings);
    }

    [Fact]
    public void The_recovery_prompt_does_not_end_the_date_with_a_period_of_its_own()
    {
        var text = string.Format(Strings.RecoverPrompt, "Tema", "10:30 a. m.");

        Assert.StartsWith("FurSing no se cerró bien la última vez y quedó una copia de seguridad de «Tema» (guardada el 10:30 a. m.).", text);
        Assert.DoesNotContain("..", text);
        Assert.EndsWith("¿Quieres recuperarla? Si eliges No, la copia se borra.", text);
    }
}
