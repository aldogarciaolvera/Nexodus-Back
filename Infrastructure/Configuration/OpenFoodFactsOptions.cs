using System.ComponentModel.DataAnnotations;

namespace Nexodus_Back.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed configuration options for Open Food Facts lookups.
/// </summary>
public class OpenFoodFactsOptions
{
    [Required(ErrorMessage = "OpenFoodFacts BaseUrl is required.")]
    [Url(ErrorMessage = "OpenFoodFacts BaseUrl must be a valid URL.")]
    public string BaseUrl { get; set; } = "https://world.openfoodfacts.org/api/v2/product";

    [Required(ErrorMessage = "OpenFoodFacts UserAgent is required.")]
    public string UserAgent { get; set; } = "Nexodus-Nutrition/1.0 (contact@nexodus.app)";
}

