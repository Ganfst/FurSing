using FurSing.App.Input;

namespace FurSing.App.Tests;

public sealed class DropRoutingTests
{
    [Theory]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, true, false)]
    public void Files_are_accepted_only_with_files_no_sync_and_no_guide_overlay(
        bool isSyncing, bool hasFiles, bool overlay, bool expected)
    {
        Assert.Equal(expected, DropRouting.CanAcceptFiles(isSyncing, hasFiles, overlay));
    }
}
