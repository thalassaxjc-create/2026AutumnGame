public sealed partial class WorkshopOrder
{
    internal bool UseOriginalWorkshopMusic => Funds < XiaoPiFunds || Funds < XiaoBaiFunds;

    // 保留旧的每日播放标记及 API，供既有存档兼容使用。
    int workshopOriginalMusicDay;

    internal bool DailyOrderAccepted => !DayEnded &&
        CurrentPhase is not (Phase.Opening or Phase.Village or Phase.Home);

    internal bool HasPlayedWorkshopOriginalToday => workshopOriginalMusicDay == Days;

    internal void MarkWorkshopOriginalPlayed()
    {
        if (DailyOrderAccepted) workshopOriginalMusicDay = Days;
    }
}
