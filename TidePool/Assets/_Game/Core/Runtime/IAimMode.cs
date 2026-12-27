namespace TidePool.Core
{
    internal interface IAimMode
    {
        bool IsAiming { get; }
        void EndAim();
    }
}
