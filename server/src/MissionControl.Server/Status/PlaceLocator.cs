using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MissionControl.Server.Status;

/// <summary>
/// Resolves Application Insights' city and country names to coordinates using Natural Earth's
/// populated places list, falling back to the country's capital or largest city when a smaller
/// town isn't listed.
/// </summary>
internal static class PlaceLocator
{
    private static readonly Lazy<Index> Lookup = new(LoadIndex);

    /// <summary>Maps common App Insights country names to Natural Earth's names.</summary>
    private static readonly Dictionary<string, string> CountryAliases = new(StringComparer.Ordinal)
    {
        ["united states"] = "united states of america",
        ["usa"] = "united states of america",
        ["us"] = "united states of america",
        ["uk"] = "united kingdom",
        ["czech republic"] = "czechia",
        ["republic of korea"] = "south korea",
        ["korea, republic of"] = "south korea",
        ["tanzania"] = "united republic of tanzania",
        ["serbia"] = "republic of serbia",
        ["north macedonia"] = "macedonia",
        ["ivory coast"] = "cote d'ivoire",
        ["eswatini"] = "swaziland",
        ["bahamas"] = "the bahamas",
        ["dr congo"] = "democratic republic of the congo",
        ["congo (drc)"] = "democratic republic of the congo",
        ["congo"] = "republic of the congo",
        ["hong kong"] = "hong kong s.a.r.",
        ["macao"] = "macao s.a.r",
        ["macau"] = "macao s.a.r",
        ["turkiye"] = "turkey",
        ["viet nam"] = "vietnam",
        ["russian federation"] = "russia",
    };

    public static (double Longitude, double Latitude)? Locate(string city, string country)
    {
        var index = Lookup.Value;
        var normalizedCountry = NormalizeCountry(country);
        var normalizedCity = Normalize(city);

        if (normalizedCity.Length > 0 && normalizedCountry.Length > 0 &&
            index.CitiesByCountry.TryGetValue((normalizedCity, normalizedCountry), out var coords))
            return coords;

        if (normalizedCountry.Length > 0 && index.CountryFallbacks.TryGetValue(normalizedCountry, out var countryCoords))
            return countryCoords;

        if (normalizedCity.Length > 0 && index.CitiesByName.TryGetValue(normalizedCity, out var cityCoords))
            return cityCoords;

        return null;
    }

    private static Index LoadIndex()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "MissionControl.Server.Status.places.json";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource {resourceName}");

        var places = JsonSerializer.Deserialize<List<PlaceEntry>>(stream, SerializerOptions) ?? [];

        var citiesByCountry = new Dictionary<(string City, string Country), (double Longitude, double Latitude)>();
        var citiesByName = new Dictionary<string, (double Longitude, double Latitude)>(StringComparer.Ordinal);
        var countryFallbacks = new Dictionary<string, (double Longitude, double Latitude)>(StringComparer.Ordinal);
        var countryHasCapital = new HashSet<string>(StringComparer.Ordinal);

        // places.json is sorted by population descending, so the first match for a key is the largest city.
        foreach (var place in places)
        {
            var cityKey = Normalize(place.Name);
            var countryKey = NormalizeCountry(place.Country);
            var coords = (place.Longitude, place.Latitude);

            if (cityKey.Length > 0 && countryKey.Length > 0)
                citiesByCountry.TryAdd((cityKey, countryKey), coords);

            if (cityKey.Length > 0)
                citiesByName.TryAdd(cityKey, coords);

            if (countryKey.Length > 0)
            {
                if (place.Capital && countryHasCapital.Add(countryKey))
                    countryFallbacks[countryKey] = coords;
                else
                    countryFallbacks.TryAdd(countryKey, coords);
            }
        }

        return new Index(citiesByCountry, citiesByName, countryFallbacks);
    }

    private static string NormalizeCountry(string value)
    {
        var normalized = Normalize(value);
        return CountryAliases.TryGetValue(normalized, out var alias) ? alias : normalized;
    }

    private static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(ch));
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private sealed record PlaceEntry(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("country")] string Country,
        [property: JsonPropertyName("longitude")] double Longitude,
        [property: JsonPropertyName("latitude")] double Latitude,
        [property: JsonPropertyName("capital")] bool Capital = false);

    private sealed record Index(
        Dictionary<(string City, string Country), (double Longitude, double Latitude)> CitiesByCountry,
        Dictionary<string, (double Longitude, double Latitude)> CitiesByName,
        Dictionary<string, (double Longitude, double Latitude)> CountryFallbacks);
}
