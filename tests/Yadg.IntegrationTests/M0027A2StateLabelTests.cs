using Xunit;
using Yadg.Core;

namespace Yadg.IntegrationTests;

// M0027 A2 boundary check: the pinned DiagramForge state renderer must keep the milestone's long
// transition label inside the canvas, and YADG must accept the SVG through its passive validator.
public sealed class M0027A2StateLabelTests
{
    private const string StateSource = """
        stateDiagram-v2
          Geladen --> Wird_entladen: Kein aktiver Updatelauf und Konsistenzprüfung
          Wird_entladen --> Entladen: Erfolgreich entladen
          Entladen --> Wird_geladen: Laden
          Wird_geladen --> Geladen: Erfolgreich geladen
        """;

    [Fact]
    public void StateDiagram_ThroughAdapter_IsAcceptedWithoutDiagnostics_AndKeepsLongLabelInsideCanvas()
    {
        var result = DiagramForgeAdapter.Render(
            StateSource,
            themeJson: null,
            location: "m27-a2",
            figureId: "m27-a2-state"
        );

        Assert.Empty(result.Diagnostics);
        Assert.NotNull(result.Svg);
        Assert.NotNull(result.Dimensions);

        // Canvas expansion for labels shifts the body into a translated group; the long label must
        // remain inside the canvas, which the adapter reports through the validated dimensions.
        Assert.Contains("data-label-extent=\"shift\"", result.Svg, StringComparison.Ordinal);
        Assert.Contains("Kein aktiver Updatelauf und Konsistenzprüfung", result.Svg, StringComparison.Ordinal);
    }
}
