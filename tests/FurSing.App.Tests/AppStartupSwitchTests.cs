namespace FurSing.App.Tests;

public sealed class AppStartupSwitchTests
{
    [Fact]
    public void The_real_app_opens_its_main_window_by_default()
    {
        // Solo se lee la propiedad estática: crear App abriría la ventana principal.
        Assert.True(App.StartsMainWindow);
    }
}
