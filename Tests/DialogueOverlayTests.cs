using Coraline.Core;
using Coraline.Rendering;
using Xunit;

namespace Coraline.Tests;

public sealed class DialogueOverlayTests
{
    [Fact]
    public void ComputeLayout_ReturnsHidden_WhenActiveDialogueIsNullOrInactive()
    {
        var nullLayout = DialogueOverlayRenderer.ComputeLayout(new RenderSnapshot { ActiveDialogue = null });
        var inactiveLayout = DialogueOverlayRenderer.ComputeLayout(new RenderSnapshot
        {
            ActiveDialogue = new DialogueSnapshot(false, "Coraline", "Hello?", Array.Empty<string>())
        });

        Assert.False(nullLayout.IsVisible);
        Assert.False(inactiveLayout.IsVisible);
    }

    [Theory]
    [InlineData("Mom", DialoguePortraitKind.RealMom)]
    [InlineData("Dad", DialoguePortraitKind.RealDad)]
    [InlineData("Coraline", DialoguePortraitKind.Coraline)]
    [InlineData("Other Mother", DialoguePortraitKind.OtherMom)]
    [InlineData("Other Father", DialoguePortraitKind.OtherDad)]
    [InlineData("Beldam", DialoguePortraitKind.Beldam)]
    [InlineData("Black Cat", DialoguePortraitKind.Mysterious)]
    public void ComputeLayout_MapsSpeakerPortraitAndContinueHint(string speaker, DialoguePortraitKind expectedPortrait)
    {
        var snapshot = new RenderSnapshot
        {
            ActiveDialogue = new DialogueSnapshot(true, speaker, "Watch the little door.", Array.Empty<string>())
        };

        var layout = DialogueOverlayRenderer.ComputeLayout(snapshot);

        Assert.True(layout.IsVisible);
        Assert.Equal(expectedPortrait, layout.PortraitKind);
        Assert.Equal("[E] Continue", layout.ContinueHint);
    }

    [Fact]
    public void ComputeLayout_MapsButtonOfferChoices_WhenTwoChoicesProvided()
    {
        var choices = new[] { "Accept Buttons", "Refuse" };
        var snapshot = new RenderSnapshot
        {
            ActiveDialogue = new DialogueSnapshot(true, "Beldam", "Stay forever with shiny new eyes.", choices)
        };

        var layout = DialogueOverlayRenderer.ComputeLayout(snapshot);

        Assert.True(layout.IsVisible);
        Assert.Equal(DialoguePortraitKind.Beldam, layout.PortraitKind);
        Assert.Equal("[1] / [2] Choose", layout.ContinueHint);
        Assert.Equal(choices, layout.Choices);
    }

    [Fact]
    public void BitmapTextRasterizer_ProducesRgbaInkPixelsForHeaderBodyAndChoices()
    {
        var layout = DialogueOverlayRenderer.ComputeLayout(new RenderSnapshot
        {
            ActiveDialogue = new DialogueSnapshot(
                true,
                "Other Mother",
                "Black is traditional. Accept the buttons now!",
                new[] { "Accept", "Refuse" })
        });

        var tex = BitmapTextRasterizer.RenderDialoguePanelTexture(layout);

        Assert.Equal(BitmapTextRasterizer.PanelWidth, tex.Width);
        Assert.Equal(BitmapTextRasterizer.PanelHeight, tex.Height);
        Assert.Equal(BitmapTextRasterizer.PanelWidth * BitmapTextRasterizer.PanelHeight * 4, tex.RgbaBytes.Length);

        var opaquePixels = 0;
        for (var i = 3; i < tex.RgbaBytes.Length; i += 4)
        {
            if (tex.RgbaBytes[i] == 255) opaquePixels++;
        }

        Assert.True(opaquePixels > 500, $"Expected > 500 rasterized text ink pixels, found {opaquePixels}.");
    }

    [Fact]
    public void HudShaderAssets_ExistInBuildOutput()
    {
        var shaderDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders");
        Assert.True(File.Exists(Path.Combine(shaderDir, "hud_vertex.glsl")));
        Assert.True(File.Exists(Path.Combine(shaderDir, "hud_fragment.glsl")));
    }
}
