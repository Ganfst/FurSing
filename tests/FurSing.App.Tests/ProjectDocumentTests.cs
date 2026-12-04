using FurSing.App.Services;
using FurSing.Core.Model;

namespace FurSing.App.Tests;

public class ProjectDocumentTests
{
    [Fact]
    public void New_document_is_clean_untitled_and_empty()
    {
        var document = new ProjectDocument();

        Assert.NotNull(document.Project);
        Assert.Null(document.FilePath);
        Assert.False(document.IsDirty);
        Assert.Equal(0, document.Version);
    }

    [Fact]
    public void MarkDirty_sets_the_flag_and_raises_Changed_once()
    {
        var document = new ProjectDocument();
        var raised = 0;
        document.Changed += (_, _) => raised++;

        document.MarkDirty();
        document.MarkDirty();

        Assert.True(document.IsDirty);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Replace_swaps_project_and_path_increments_Version_and_raises_Changed()
    {
        var document = new ProjectDocument();
        document.MarkDirty();
        var project = new KaraokeProject();
        var raised = 0;
        document.Changed += (_, _) => raised++;

        document.Replace(project, @"C:\a\demo.fursing", dirty: false);

        Assert.Same(project, document.Project);
        Assert.Equal(@"C:\a\demo.fursing", document.FilePath);
        Assert.False(document.IsDirty);
        Assert.Equal(1, document.Version);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Replace_can_leave_the_document_dirty()
    {
        var document = new ProjectDocument();

        document.Replace(new KaraokeProject(), null, dirty: true);

        Assert.True(document.IsDirty);
        Assert.Null(document.FilePath);
    }

    [Fact]
    public void Replace_rejects_a_null_project()
    {
        Assert.Throws<ArgumentNullException>(() => new ProjectDocument().Replace(null!, null, false));
    }

    [Fact]
    public void MarkSaved_clears_the_flag_sets_the_path_and_keeps_Version()
    {
        var document = new ProjectDocument();
        document.MarkDirty();
        var raised = 0;
        document.Changed += (_, _) => raised++;

        document.MarkSaved(@"C:\a\demo.fursing");

        Assert.False(document.IsDirty);
        Assert.Equal(@"C:\a\demo.fursing", document.FilePath);
        Assert.Equal(0, document.Version);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void MarkSaved_rejects_an_empty_path()
    {
        Assert.Throws<ArgumentException>(() => new ProjectDocument().MarkSaved(""));
    }
}
