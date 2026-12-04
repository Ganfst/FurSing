using System.Windows.Input;
using FurSing.App.Input;

namespace FurSing.App.Tests;

public sealed class KeyRoutingTests
{
    private static KeyDecision Decide(
        bool isSyncing, Key key, ModifierKeys modifiers = ModifierKeys.None, bool isRepeat = false,
        KeyFocus focus = KeyFocus.Other) =>
        KeyRouting.Decide(isSyncing, key, modifiers, isRepeat, focus);

    [Theory]
    [InlineData(false, ModifierKeys.Control)]
    [InlineData(false, ModifierKeys.Alt)]
    [InlineData(false, ModifierKeys.Windows)]
    [InlineData(true, ModifierKeys.Control)]
    [InlineData(true, ModifierKeys.Alt | ModifierKeys.Shift)]
    public void Ctrl_Alt_and_Windows_are_never_handled(bool isSyncing, ModifierKeys modifiers)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(isSyncing, Key.Space, modifiers));
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(isSyncing, Key.Escape, modifiers));
    }

    [Fact]
    public void Space_marks_a_word_while_syncing_and_is_consumed()
    {
        Assert.Equal(new KeyDecision(KeyCommand.MarkWord, true), Decide(true, Key.Space));
    }

    [Fact]
    public void Space_marks_a_word_with_Shift()
    {
        Assert.Equal(new KeyDecision(KeyCommand.MarkWord, true), Decide(true, Key.Space, ModifierKeys.Shift));
    }

    [Theory]
    [InlineData(KeyFocus.Other)]
    [InlineData(KeyFocus.TextInput)]
    [InlineData(KeyFocus.NumericInput)]
    [InlineData(KeyFocus.MenuOrList)]
    public void Sync_keys_win_over_any_focused_control(KeyFocus focus)
    {
        Assert.Equal(KeyCommand.MarkWord, Decide(true, Key.Space, focus: focus).Command);
        Assert.Equal(KeyCommand.StopSync, Decide(true, Key.Escape, focus: focus).Command);
        Assert.Equal(KeyCommand.UndoMark, Decide(true, Key.Back, focus: focus).Command);
    }

    [Fact]
    public void A_repeated_Space_or_Backspace_is_consumed_but_does_nothing_while_syncing()
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, true), Decide(true, Key.Space, isRepeat: true));
        Assert.Equal(new KeyDecision(KeyCommand.None, true), Decide(true, Key.Back, isRepeat: true));
    }

    [Fact]
    public void Escape_stops_the_sync_even_when_repeated()
    {
        Assert.Equal(new KeyDecision(KeyCommand.StopSync, true), Decide(true, Key.Escape));
        Assert.Equal(new KeyDecision(KeyCommand.StopSync, true), Decide(true, Key.Escape, isRepeat: true));
    }

    [Fact]
    public void Backspace_undoes_a_mark_while_syncing()
    {
        Assert.Equal(new KeyDecision(KeyCommand.UndoMark, true), Decide(true, Key.Back));
    }

    [Fact]
    public void Other_keys_are_left_alone_while_syncing()
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(true, Key.A));
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(true, Key.Enter));
    }

    [Theory]
    [InlineData(KeyFocus.Other)]
    [InlineData(KeyFocus.NumericInput)]
    public void Space_toggles_playback_outside_sync_unless_the_focus_wants_it(KeyFocus focus)
    {
        Assert.Equal(new KeyDecision(KeyCommand.TogglePlayback, true), Decide(false, Key.Space, focus: focus));
    }

    [Theory]
    [InlineData(KeyFocus.TextInput)]
    [InlineData(KeyFocus.MenuOrList)]
    public void Space_in_a_text_box_or_menu_is_left_alone(KeyFocus focus)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(false, Key.Space, focus: focus));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Space_on_a_toggle_control_is_left_to_it_outside_sync(bool isRepeat)
    {
        Assert.Equal(
            new KeyDecision(KeyCommand.None, false),
            Decide(false, Key.Space, isRepeat: isRepeat, focus: KeyFocus.Toggle));
    }

    [Fact]
    public void Space_on_a_toggle_control_still_marks_a_word_while_syncing()
    {
        Assert.Equal(new KeyDecision(KeyCommand.MarkWord, true), Decide(true, Key.Space, focus: KeyFocus.Toggle));
        Assert.Equal(KeyCommand.StopSync, Decide(true, Key.Escape, focus: KeyFocus.Toggle).Command);
        Assert.Equal(KeyCommand.UndoMark, Decide(true, Key.Back, focus: KeyFocus.Toggle).Command);
    }

    [Fact]
    public void A_repeated_Space_outside_sync_is_consumed_but_does_nothing()
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, true), Decide(false, Key.Space, isRepeat: true));
    }

    [Theory]
    [InlineData(Key.Escape)]
    [InlineData(Key.Back)]
    [InlineData(Key.Enter)]
    public void Other_keys_outside_sync_are_left_alone(Key key)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(false, key));
    }

    // ---- Guía superpuesta ----

    private static KeyDecision DecideOverlay(
        Key key, ModifierKeys modifiers = ModifierKeys.None, bool isSyncing = false, bool isRepeat = false,
        KeyFocus focus = KeyFocus.Other) =>
        KeyRouting.Decide(isSyncing, key, modifiers, isRepeat, focus, isGuideOverlayVisible: true);

    [Fact]
    public void With_the_overlay_Escape_closes_the_guide()
    {
        Assert.Equal(new KeyDecision(KeyCommand.CloseGuide, true), DecideOverlay(Key.Escape));
        Assert.Equal(new KeyDecision(KeyCommand.CloseGuide, true), DecideOverlay(Key.Escape, focus: KeyFocus.TextInput));
    }

    [Theory]
    [InlineData(ModifierKeys.Shift)]
    [InlineData(ModifierKeys.Control)]
    [InlineData(ModifierKeys.Alt)]
    [InlineData(ModifierKeys.Control | ModifierKeys.Shift)]
    public void With_the_overlay_Escape_plus_a_modifier_does_not_close_it_and_is_swallowed(ModifierKeys modifiers)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, true), DecideOverlay(Key.Escape, modifiers));
    }

    [Theory]
    [InlineData(Key.Tab)]
    [InlineData(Key.Space)]
    [InlineData(Key.Enter)]
    public void With_the_overlay_Tab_Space_and_Enter_reach_the_focused_control(Key key)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, false), DecideOverlay(key));
        Assert.Equal(new KeyDecision(KeyCommand.None, false), DecideOverlay(key, isRepeat: true));
        Assert.Equal(new KeyDecision(KeyCommand.None, false), DecideOverlay(key, ModifierKeys.Shift));
    }

    [Fact]
    public void With_the_overlay_Space_does_not_toggle_playback()
    {
        Assert.Equal(KeyCommand.None, DecideOverlay(Key.Space, focus: KeyFocus.Other).Command);
    }

    [Theory]
    [InlineData(Key.F5)]
    [InlineData(Key.Back)]
    [InlineData(Key.Left)]
    [InlineData(Key.A)]
    [InlineData(Key.Delete)]
    public void With_the_overlay_every_other_key_is_swallowed(Key key)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, true), DecideOverlay(key));
    }

    [Theory]
    [InlineData(Key.E, ModifierKeys.Control)]
    [InlineData(Key.S, ModifierKeys.Control)]
    [InlineData(Key.O, ModifierKeys.Control | ModifierKeys.Shift)]
    [InlineData(Key.F, ModifierKeys.Alt)]
    public void With_the_overlay_shortcuts_with_modifiers_are_swallowed_too(Key key, ModifierKeys modifiers)
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, true), DecideOverlay(key, modifiers));
    }

    [Fact]
    public void Without_the_overlay_nothing_changes()
    {
        Assert.Equal(new KeyDecision(KeyCommand.None, false), Decide(false, Key.Escape));
        Assert.Equal(KeyCommand.StopSync, Decide(true, Key.Escape).Command);
    }
}
