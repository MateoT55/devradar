using DevRadar.Core.Text;

namespace DevRadar.Tests;

public class UrlCanonicalizerTests
{
    [Theory]
    [InlineData("https://www.Example.com/Post/?utm_source=x&utm_medium=y#comments", "https://example.com/Post")]
    [InlineData("http://example.com/a?b=2&a=1&fbclid=zzz", "https://example.com/a?a=1&b=2")]
    [InlineData("https://example.com/", "https://example.com/")]
    [InlineData("https://example.com/blog/index.html", "https://example.com/blog")]
    [InlineData("https://m.example.com/x?ref=hn", "https://example.com/x")]
    public void Canonicalize_removes_tracking_and_noise(string input, string expected) =>
        Assert.Equal(expected, UrlCanonicalizer.Canonicalize(input));

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("not a url")]
    [InlineData("")]
    public void Canonicalize_rejects_non_http(string input) => Assert.Null(UrlCanonicalizer.Canonicalize(input));

    [Fact]
    public void StableId_is_the_same_for_equivalent_urls()
    {
        var a = UrlCanonicalizer.StableId(UrlCanonicalizer.Canonicalize("https://www.example.com/a/?utm_campaign=x")!);
        var b = UrlCanonicalizer.StableId(UrlCanonicalizer.Canonicalize("https://example.com/a")!);
        Assert.Equal(a, b);
        Assert.Matches("^[0-9a-f]{12}$", a);
    }
}

public class TextToolsTests
{
    [Fact]
    public void TitleSimilarity_detects_reworded_titles()
    {
        var a = TextTools.TitleKey("Microsoft releases .NET 10 with new JIT improvements");
        var b = TextTools.TitleKey(".NET 10 released by Microsoft: new JIT improvements");
        Assert.True(TextTools.TitleSimilarity(a, b) >= 0.6);
    }

    [Fact]
    public void TitleSimilarity_is_low_for_different_topics()
    {
        var a = TextTools.TitleKey("Microsoft releases .NET 10 with new JIT improvements");
        var b = TextTools.TitleKey("Rust 2.0 roadmap published by the core team");
        Assert.True(TextTools.TitleSimilarity(a, b) < 0.3);
    }

    [Theory]
    [InlineData("The new version of the framework is available for everyone and it works with the old code", "en")]
    [InlineData("La nueva versión del framework está disponible para todos y funciona con el código de antes", "es")]
    [InlineData("Die neue Version ist nicht mit der alten kompatibel und das ist ein Problem für die Nutzer", "other")]
    public void DetectLanguage(string text, string expected) => Assert.Equal(expected, TextTools.DetectLanguage(text, null));

    [Fact]
    public void ContainsAnyPhrase_ignores_case_and_accents() =>
        Assert.True(TextTools.ContainsAnyPhrase("Nuevo análisis de PRECIOS DE CRIPTOMONEDAS hoy", ["precios de criptomonedas"]));

    [Theory]
    [InlineData("Visitá https://evil.example para más")]
    [InlineData("Entrá a www.evil.com")]
    [InlineData("Más info en evil.com/promo")]
    public void ContainsUrl_detects_links(string text) => Assert.True(TextTools.ContainsUrl(text));

    [Theory]
    [InlineData("Migrá tu API de ASP.NET a la versión 10")]
    [InlineData("Usá ADO.NET o EF Core y escuchá en 0.0.0.0")]
    [InlineData("Probá Node.js y Next.js")]
    public void ContainsUrl_ignores_product_names(string text) => Assert.False(TextTools.ContainsUrl(text));
}

public class NumberCheckerTests
{
    [Fact]
    public void Numbers_present_in_source_pass()
    {
        var missing = NumberChecker.FindMissing("EF Core 10 reduce los viajes un 40% y cuesta 1.000 dólares", "EF Core 10 reduces round-trips by 40 percent. Price: 1,000 USD");
        Assert.Empty(missing);
    }

    [Fact]
    public void Invented_number_is_detected()
    {
        var missing = NumberChecker.FindMissing("La versión 11.2 sale en 2027", "The next version ships next year");
        Assert.Contains("11.2", missing);
        Assert.Contains("2027", missing);
    }

    [Fact]
    public void Version_with_trailing_zero_matches() => Assert.Empty(NumberChecker.FindMissing(".NET 10.0", "Announcing .NET 10"));
}

public class UrlCleanTests
{
    [Fact]
    public void Published_link_keeps_www_and_path_but_drops_tracking()
    {
        Assert.Equal("https://www.infoq.com/podcasts/x/?id=3",
            UrlCanonicalizer.Clean("https://www.infoq.com/podcasts/x/?utm_source=rss&id=3#comments"));
        Assert.Equal(UrlCanonicalizer.Canonicalize("https://www.infoq.com/podcasts/x/"), UrlCanonicalizer.Canonicalize("https://infoq.com/podcasts/x"));
    }
}
