namespace HolyFpv.Core.Platform;

/// <summary>
/// Offline local implementation of <see cref="IPlatformServices"/> storing achievements
/// and ranked leaderboard times in-process and resolving local user save directories.
/// </summary>
public sealed class LocalPlatformServices : IPlatformServices
{
    private readonly HashSet<string> _unlockedAchievements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _bestLeaderboardTimes = new(StringComparer.Ordinal);

    public LocalPlatformServices(string? saveRootDirectory = null, string? playerDisplayName = null)
    {
        SaveRootDirectory = !string.IsNullOrWhiteSpace(saveRootDirectory)
            ? saveRootDirectory
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "HolyFpv");

        PlayerDisplayName = !string.IsNullOrWhiteSpace(playerDisplayName)
            ? playerDisplayName.Trim()
            : (!string.IsNullOrWhiteSpace(Environment.UserName) ? Environment.UserName : "Pilot");
    }

    public string PlatformName => "Local";

    public string PlayerDisplayName { get; }

    public string SaveRootDirectory { get; }

    public IReadOnlyCollection<string> UnlockedAchievements => _unlockedAchievements;

    public IReadOnlyDictionary<string, double> BestLeaderboardTimes => _bestLeaderboardTimes;

    public void UnlockAchievement(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
        {
            return;
        }

        _unlockedAchievements.Add(achievementId.Trim());
    }

    public void SubmitLeaderboardTime(string boardId, double timeSec, bool isRanked)
    {
        if (!isRanked || string.IsNullOrWhiteSpace(boardId) || !double.IsFinite(timeSec) || timeSec <= 0d)
        {
            return;
        }

        string key = boardId.Trim();
        if (!_bestLeaderboardTimes.TryGetValue(key, out double existing) || timeSec < existing)
        {
            _bestLeaderboardTimes[key] = timeSec;
        }
    }
}
