namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>A theory of what only happens on Windows, skipped elsewhere.</summary>
internal sealed class WindowsTheoryAttribute : TheoryAttribute
{
    public WindowsTheoryAttribute()
    {
        if(!OperatingSystem.IsWindows())
            Skip = "It only happens on Windows.";
    }
}
