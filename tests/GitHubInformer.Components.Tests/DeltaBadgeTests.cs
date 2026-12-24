namespace GitHubInformer.Components.Tests;

public class DeltaBadgeTests
{
    [Theory]
    [InlineData(2, DeltaTone.Alert, "kpi-delta--worse", "+2 since yesterday", "▲ 2")]
    [InlineData(-3, DeltaTone.Alert, "kpi-delta--better", "-3 since yesterday", "▼ 3")]
    [InlineData(2, DeltaTone.Neutral, "kpi-delta--neutral", "+2 since yesterday", "▲ 2")]
    [InlineData(0, DeltaTone.Alert, "kpi-delta--unchanged", "Unchanged since yesterday", "● 0")]
    public async Task ShowsTheChangeWithItsArrow_ColouredByItsTone(int delta, DeltaTone tone, string cssClass, string title, string text)
    {
        var html = await RenderAsync(delta, tone);

        Assert.Equal($"<span class=\"kpi-delta {cssClass}\" title=\"{title}\">{text}</span>", html.Trim());
    }

    [Fact]
    public async Task ShowsNothingWhenTheChangeIsUnknown()
    {
        var html = await RenderAsync(null, DeltaTone.Alert);

        Assert.Equal(string.Empty, html.Trim());
    }

    private static Task<string> RenderAsync(int? delta, DeltaTone tone) =>
        Html.RenderAsync<DeltaBadge>(new()
        {
            [nameof(DeltaBadge.Delta)] = delta,
            [nameof(DeltaBadge.Tone)] = tone,
        });
}
