namespace GameHub
{
    public enum HubLaunchMode
    {
        None,
        SoloAi,
        Local2P,
        OnlineHost,
        OnlineJoin
    }

    /// <summary>
    /// Game-agnostic launch handoff passed from the Main Menu hub into any game scene.
    /// Keeps individual games completely decoupled from each other.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class LaunchHandoff
    {
        public static HubLaunchMode PendingMode { get; private set; } = HubLaunchMode.None;
        public static string PendingJoinCode { get; private set; } = string.Empty;
        public static string PendingGameId { get; private set; } = string.Empty;

        public static void SetPending(string gameId, HubLaunchMode mode, string joinCode = "")
        {
            PendingGameId = gameId ?? string.Empty;
            PendingMode = mode;
            PendingJoinCode = joinCode ?? string.Empty;
        }

        public static HubLaunchMode Consume(out string joinCode)
        {
            var mode = PendingMode;
            joinCode = PendingJoinCode;
            PendingMode = HubLaunchMode.None;
            PendingJoinCode = string.Empty;
            return mode;
        }
    }
}
