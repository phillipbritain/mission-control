using MissionControl.Server.Status;

namespace MissionControl.Server.Tests;

public sealed class PlaceLocatorTests
{
    [Fact]
    public void Locates_a_city_using_App_Insights_country_names()
    {
        var coords = PlaceLocator.Locate("New York", "United States");

        Assert.NotNull(coords);
        Assert.InRange(coords.Value.Longitude, -75, -73);
        Assert.InRange(coords.Value.Latitude, 40, 42);
    }

    [Fact]
    public void Matches_ASCII_city_names_against_diacritics()
    {
        var coords = PlaceLocator.Locate("Sao Paulo", "Brazil");

        Assert.NotNull(coords);
        Assert.InRange(coords.Value.Longitude, -47, -46);
        Assert.InRange(coords.Value.Latitude, -24, -23);
    }

    [Fact]
    public void Falls_back_to_the_country_when_the_city_is_unknown_or_blank()
    {
        var unknownCity = PlaceLocator.Locate("Nowheresville", "Japan");
        var blankCity = PlaceLocator.Locate("", "Japan");

        Assert.NotNull(unknownCity);
        Assert.Equal(unknownCity, blankCity);
        Assert.InRange(unknownCity.Value.Longitude, 130, 146);
        Assert.InRange(unknownCity.Value.Latitude, 30, 42);
    }

    [Fact]
    public void Returns_null_when_the_location_is_unknown()
    {
        Assert.Null(PlaceLocator.Locate("", ""));
        Assert.Null(PlaceLocator.Locate("Nowhere", "Atlantis"));
    }
}
