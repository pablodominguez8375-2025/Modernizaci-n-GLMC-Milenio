using PMGM.Api.Modules.Museum;
using Xunit;

namespace PMGM.Api.Tests.Museum;

public sealed class MuseumRulesTests
{
    private static MuseumEntryRequest News(string title = "Noticia del Museo") => new(MuseumCodes.Kind.News, title, null, null, null, null, null, null, null, 1);

    [Fact]
    public void Meeting_needs_start_end_and_place_and_only_in_order_news()
    {
        var start = new DateTimeOffset(2027, 1, 16, 22, 30, 0, TimeSpan.Zero);
        var meeting = News() with { Kind = MuseumCodes.Kind.OrderNews, MeetingStartsAtUtc = start, MeetingEndsAtUtc = start.AddHours(2), MeetingPlace = "Templo Principal" };
        Assert.Null(MuseumRules.Validate(meeting));
        Assert.Null(MuseumRules.Validate(News() with { Kind = MuseumCodes.Kind.OrderNews }));
        Assert.Contains("hora de término", MuseumRules.Validate(meeting with { MeetingEndsAtUtc = null }));
        Assert.Contains("posterior", MuseumRules.Validate(meeting with { MeetingEndsAtUtc = start }));
        Assert.Null(MuseumRules.Validate(meeting with { MeetingPlace = " " }));
        Assert.Contains("lugar", MuseumRules.Validate(meeting with { MeetingPlace = "ab" }));
        Assert.Null(MuseumRules.Validate(meeting with { MeetingStartsAtUtc = null, MeetingEndsAtUtc = null }));
        Assert.Contains("Comunicaciones", MuseumRules.Validate(meeting with { Kind = MuseumCodes.Kind.News }));
        Assert.Equal(string.Empty, MuseumAnnouncer.MeetingText(new MuseumEntry { Kind = MuseumCodes.Kind.OrderNews, Title = "Sin evento" }));
    }

    [Fact]
    public void A_plain_news_entry_is_valid_and_defaults_to_all_brothers()
    {
        Assert.Null(MuseumRules.Validate(News()));
        Assert.Null(MuseumRules.Validate(News() with { MinimumDegree = null }));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("")]
    [InlineData("  ")]
    public void Titles_need_at_least_three_characters(string title)
        => Assert.Contains("título", MuseumRules.Validate(News(title)));

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Minimum_degree_must_be_one_to_three(int degree)
        => Assert.Contains("grado mínimo", MuseumRules.Validate(News() with { MinimumDegree = degree }));

    [Fact]
    public void A_person_needs_a_known_category_and_coherent_years()
    {
        var person = new MuseumEntryRequest(MuseumCodes.Kind.Person, "Personaje Demo", null, null, null, "founder", 1850, 1920, null, 2);
        Assert.Null(MuseumRules.Validate(person));
        Assert.Contains("categoría", MuseumRules.Validate(person with { Category = "otra" }));
        Assert.Contains("fallecimiento", MuseumRules.Validate(person with { BirthYear = 1930 }));
        Assert.Contains("años", MuseumRules.Validate(person with { BirthYear = 1500 }));
    }

    [Fact]
    public void A_person_sits_on_the_timeline_by_the_year_of_their_intervention()
    {
        var person = new MuseumEntryRequest(MuseumCodes.Kind.Person, "Personaje Demo", null, null, null, "grand_master", 1930, null, 1980, 3, null, 1982, "Serenísimo Gran Maestro");
        Assert.Null(MuseumRules.Validate(person));
        Assert.Null(MuseumRules.Validate(person with { EventYearEnd = null }));
        Assert.Contains("término", MuseumRules.Validate(person with { EventYearEnd = 1979 }));
        Assert.Contains("comenzó", MuseumRules.Validate(person with { EventYear = null }));
        Assert.Contains("200", MuseumRules.Validate(person with { EventNote = new string('x', 201) }));
        var entry = new MuseumEntry { Kind = MuseumCodes.Kind.Person, Title = "x" };
        MuseumRules.Apply(entry, person);
        Assert.Equal(1980, entry.EventYear);
        Assert.Equal(1982, entry.EventYearEnd);
        Assert.Equal("Serenísimo Gran Maestro", entry.EventNote);
    }

    [Fact]
    public void A_milestone_needs_only_its_year()
    {
        var milestone = new MuseumEntryRequest(MuseumCodes.Kind.Milestone, "Fundación", null, null, null, null, null, null, 1926, 1);
        Assert.Null(MuseumRules.Validate(milestone));
        Assert.Contains("año del hito", MuseumRules.Validate(milestone with { EventYear = null }));
        Assert.Contains("solo lleva su año", MuseumRules.Validate(milestone with { Category = "founder" }));
    }

    [Fact]
    public void A_news_entry_carries_no_category_or_years()
        => Assert.Contains("noticia", MuseumRules.Validate(News() with { EventYear = 1990 }), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Apply_trims_and_drops_fields_that_do_not_belong_to_the_kind()
    {
        var entry = new MuseumEntry { Kind = MuseumCodes.Kind.Milestone, Title = "x" };
        MuseumRules.Apply(entry, new MuseumEntryRequest(MuseumCodes.Kind.Milestone, "  Fundación  ", "  ", "Texto", null, null, null, null, 1926, 3));
        Assert.Equal("Fundación", entry.Title);
        Assert.Null(entry.Summary);
        Assert.Equal(1926, entry.EventYear);
        Assert.Equal(3, entry.MinimumDegree);
        Assert.Null(entry.BirthYear);
        Assert.Equal(MuseumCodes.Status.Draft, entry.Status);
    }

    [Fact]
    public void Announcer_labels_each_kind_in_plain_spanish()
    {
        Assert.Equal("una noticia", MuseumAnnouncer.KindLabel(MuseumCodes.Kind.News));
        Assert.Contains("persona destacada", MuseumAnnouncer.KindLabel(MuseumCodes.Kind.Person));
        Assert.Contains("Museo", MuseumAnnouncer.KindLabel(MuseumCodes.Kind.MuseumHistory));
    }
}

public sealed class MuseumFileRulesTests
{
    [Theory]
    [InlineData("image/png", "image")]
    [InlineData("image/jpeg", "image")]
    [InlineData("application/pdf", "document")]
    [InlineData("image/gif", null)]
    [InlineData("video/mp4", null)]
    [InlineData(null, null)]
    public void Only_photos_and_pdf_documents_are_accepted(string? contentType, string? expected)
        => Assert.Equal(expected, MuseumFileRules.KindOf(contentType));

    [Fact]
    public void Size_limits_depend_on_the_kind()
    {
        Assert.Equal(5 * 1024 * 1024, MuseumFileRules.MaxBytes("image"));
        Assert.Equal(25 * 1024 * 1024, MuseumFileRules.MaxBytes("document"));
    }

    [Fact]
    public void Title_story_credit_and_order_are_validated()
    {
        Assert.Null(MuseumFileRules.Validate(new MuseumFileRequest("Fotografía", "Historia", "Archivo", 1)));
        Assert.Contains("título", MuseumFileRules.Validate(new MuseumFileRequest("ab", null, null, null)));
        Assert.Contains("historia", MuseumFileRules.Validate(new MuseumFileRequest("Fotografía", new string('a', 4001), null, null)));
        Assert.Contains("crédito", MuseumFileRules.Validate(new MuseumFileRequest("Fotografía", null, new string('a', 301), null)));
        Assert.Contains("orden", MuseumFileRules.Validate(new MuseumFileRequest("Fotografía", null, null, -1)));
    }

    [Fact]
    public void The_museum_history_is_a_valid_kind_without_category_or_years()
    {
        var history = new MuseumEntryRequest(MuseumCodes.Kind.MuseumHistory, "Historia del Museo", null, "Texto", null, null, null, null, null, 1);
        Assert.Null(MuseumRules.Validate(history));
        Assert.Contains(MuseumCodes.Kind.MuseumHistory, MuseumCodes.Kind.All);
        Assert.Contains("ya existe", MuseumRules.HistoryExists);
    }

    [Fact]
    public void A_gallery_is_a_valid_kind_without_category_or_years()
    {
        var gallery = new MuseumEntryRequest(MuseumCodes.Kind.Album, "Galería de los primeros años", null, null, null, null, null, null, null, 1);
        Assert.Null(MuseumRules.Validate(gallery));
        Assert.Contains("galería", MuseumRules.Validate(gallery with { EventYear = 1950 }), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void La_ubicacion_de_la_foto_es_arriba_izquierda_o_derecha_y_por_defecto_arriba()
    {
        static MuseumEntryRequest News() => new(MuseumCodes.Kind.News, "Noticia del Museo", null, null, null, null, null, null, null, 1);
        Assert.Null(MuseumRules.Validate(News() with { ImagePlacement = "left" }));
        Assert.Null(MuseumRules.Validate(News() with { ImagePlacement = "right" }));
        Assert.Contains("izquierda", MuseumRules.Validate(News() with { ImagePlacement = "centro" }));
        var entry = new MuseumEntry { Kind = MuseumCodes.Kind.News, Title = "x" };
        MuseumRules.Apply(entry, News());
        Assert.Equal("top", entry.ImagePlacement);
        MuseumRules.Apply(entry, News() with { ImagePlacement = "right" });
        Assert.Equal("right", entry.ImagePlacement);
    }
}
