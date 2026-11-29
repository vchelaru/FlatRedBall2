namespace FlatRedBall2;

public partial class FlatRedBallService
{
    /// <summary>
    /// The <c>--frb-content-override</c> redirects for this run, read by
    /// <see cref="IO.TitleContent.OpenStream(string)"/> and by content watchers. Empty unless
    /// <see cref="EnableAutomationMode(int?)"/> found the flag; settable for tests.
    /// </summary>
    internal IO.ContentOverrides ContentOverrides { get; set; } = IO.ContentOverrides.Empty;
}
