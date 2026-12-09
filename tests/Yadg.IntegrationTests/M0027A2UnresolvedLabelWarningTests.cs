using Xunit;
using Yadg.Core;

namespace Yadg.IntegrationTests;

// M0027 A2 verification gap closed: a state diagram whose transition labels cannot all be placed must forward
// the DiagramForge unresolved-label warning through the adapter, and the figure must still be produced.
public sealed class M0027A2UnresolvedLabelWarningTests
{
    [Fact]
    public void Crowded_state_transitions_forward_the_unresolved_label_warning_through_the_adapter()
    {
        List<string> lines = ["stateDiagram-v2"];

        for (var i = 0; i < 40; i++)
        {
            lines.Add($"  A --> B: label number {i:D2} long text");
        }

        for (var i = 0; i < 40; i++)
        {
            lines.Add($"  B --> A: return {i:D2} long text here");
        }

        var result = DiagramForgeAdapter.Render(
            string.Join("\n", lines),
            themeJson: null,
            location: "m27-a2-unresolved",
            figureId: "m27-a2-unresolved"
        );

        var warnings = result.Diagnostics.Where(
            d => d.Message.Contains("no collision-free position", StringComparison.Ordinal)
        ).ToArray();

        Assert.NotEmpty(warnings);
        Assert.All(warnings, warning => Assert.False(warning.IsError));
        Assert.NotNull(result.Svg);
    }
}
