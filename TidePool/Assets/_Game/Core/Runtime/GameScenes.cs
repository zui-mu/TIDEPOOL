namespace TidePool.Core
{
    public static class GameScenes
    {
        private const string Folder = "Assets/_Game/Scenes/";
        private const string LoginName = "MainMenu";
        private const string PoolName = "PoolHall_ArmLab_01";
        private const string BathhouseName = "Bathhouse_Spiral_03";

        public const string Login = Folder + LoginName + ".unity";
        public const string Pool = Folder + PoolName + ".unity";
        public const string Bathhouse = Folder + BathhouseName + ".unity";

        internal static bool IsKnownName(string name) =>
            name == LoginName || name == PoolName || name == BathhouseName;
    }
}
