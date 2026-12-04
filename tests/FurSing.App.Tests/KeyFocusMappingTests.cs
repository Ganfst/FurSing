using FurSing.App.Input;

namespace FurSing.App.Tests;

public sealed class KeyFocusMappingTests
{
    private static KeyFocus Classify(
        bool welcome = false, bool numeric = false, bool text = false, bool menu = false, bool radio = false, bool toggle = false) =>
        KeyFocusMapping.Classify(welcome, numeric, text, menu, radio, toggle);

    [Fact]
    public void A_radio_button_leaves_the_space_to_the_player()
    {
        // Un RadioButton también es un ToggleButton: el riel y las páginas no deben quedarse el espacio.
        var focus = Classify(radio: true, toggle: true);

        Assert.Equal(KeyFocus.Other, focus);
        Assert.Equal(KeyCommand.TogglePlayback,
            KeyRouting.Decide(false, System.Windows.Input.Key.Space, System.Windows.Input.ModifierKeys.None, false, focus).Command);
    }

    [Fact]
    public void Check_boxes_and_toggle_buttons_keep_the_space()
    {
        Assert.Equal(KeyFocus.Toggle, Classify(toggle: true));
    }

    [Fact]
    public void Text_numeric_and_menu_controls_keep_their_kinds()
    {
        Assert.Equal(KeyFocus.NumericInput, Classify(numeric: true, text: true));
        Assert.Equal(KeyFocus.TextInput, Classify(text: true));
        Assert.Equal(KeyFocus.MenuOrList, Classify(menu: true));
        Assert.Equal(KeyFocus.Other, Classify());
    }

    [Fact]
    public void Behind_the_welcome_every_control_keeps_the_space()
    {
        Assert.Equal(KeyFocus.Toggle, Classify(welcome: true, radio: true, toggle: true));
        Assert.Equal(KeyFocus.Toggle, Classify(welcome: true));
    }
}
