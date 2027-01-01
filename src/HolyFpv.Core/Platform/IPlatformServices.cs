namespace HolyFpv.Core.Platform;

/// <summary>
/// Platform abstraction boundary allowing future Steamworks / Epic / console integrations
/// without coupling gameplay or UI code to a specific storefront SDK.
/// </summary>
public interface IPlatformServices
{
    string PlatformName { get; }

    string PlayerDisplayName { get; }

    string SaveRootDirectory { get; }

    void UnlockAchievement(string achievementId);

    void SubmitLeaderboardTime(string boardId, double timeSec, bool isRanked);
}
