namespace TidePool.Core
{
    public static class GameEdition
    {
        // Player builds choose an edition at compile time. Only the batch editor can preview it.
#if UNITY_EDITOR
        public static bool IsOffline { get; } = UnityEngine.Application.isBatchMode &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tidePoolOffline") >= 0;
#elif TIDEPOOL_OFFLINE
        public static bool IsOffline => true;
#else
        public static bool IsOffline => false;
#endif
    }
}
