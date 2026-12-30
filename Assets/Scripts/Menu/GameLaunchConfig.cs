namespace Carrom
{
    public enum LaunchMode
    {
        None,
        SoloAi,
        Local2P,
        OnlineHost,
        OnlineJoin
    }

    /// <summary>
    /// Passes the user's Main Menu selection (game + mode + room code) into the target game scene.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class GameLaunchConfig
    {
        public static LaunchMode PendingMode { get; private set; } = LaunchMode.None;
        public static string PendingJoinCode { get; private set; } = string.Empty;
        public static string PendingGameId { get; private set; } = string.Empty;

        public static void SetPending(string gameId, LaunchMode mode, string joinCode = "")
        {
            PendingGameId = gameId ?? string.Empty;
            PendingMode = mode;
            PendingJoinCode = joinCode ?? string.Empty;
            GameHub.LaunchHandoff.SetPending(gameId, (GameHub.HubLaunchMode)(int)mode, joinCode);
        }

        public static LaunchMode Consume(out string joinCode)
        {
            var mode = PendingMode;
            joinCode = PendingJoinCode;
            PendingMode = LaunchMode.None;
            PendingJoinCode = string.Empty;
            GameHub.LaunchHandoff.Consume(out _);
            return mode;
        }
    }
}
