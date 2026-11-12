namespace NeonRecall.Shell
{
    /// <summary>
    /// Contract for battles hosted by the Adventure shell.
    /// Implementations report win/loss only through ShellBattleHost / GameFlowManager.
    /// </summary>
    public interface IBattleSession
    {
        void Begin();
        void Tick();
        void OnPadPressed(int buttonNumber);
        void End();
    }
}
