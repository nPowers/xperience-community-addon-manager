namespace XperienceCommunity.AddonManager.Tests;

/// <summary>A fact that runs only on Windows: the agent launch actions start Windows console windows.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Windows-only: the launcher starts a Windows console window.";
        }
    }
}

/// <summary>A fact that runs only off Windows, where the launcher must refuse to start anything.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class NonWindowsFactAttribute : FactAttribute
{
    public NonWindowsFactAttribute()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = "Runs only off Windows.";
        }
    }
}
