using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

[Table("film")]
public class Film
{
    [Key]
    public int film_id { get; set; }

    [Required]
    public string title { get; set; } = string.Empty;

    public string? description { get; set; }

    public string? release_year { get; set; }

    public byte? language_id { get; set; }

    public byte? original_language_id { get; set; }

    public byte? rental_duration { get; set; }

    [Column(TypeName = "decimal(4,2)")]
    public decimal? rental_rate { get; set; }

    public short? length { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? replacement_cost { get; set; }

    public string? rating { get; set; }

    public string? special_features { get; set; }

    public DateTime? last_update { get; set; }

    public byte[]? embeddings { get; set; }

    [NotMapped]
    public List<string> Categories { get; set; } = [];

    [NotMapped]
    public List<string> Actors { get; set; } = [];

    [NotMapped]
    public string? Language { get; set; }

    public string BuildEmbeddingText(bool includeRichMetadata = false)
    {
        if (!includeRichMetadata)
        {
            return $"{title}: {description}";
        }

        var parts = new List<string> { title };

        if (Categories.Count > 0)
            parts.Add($"Genres: {string.Join(", ", Categories)}");

        if (!string.IsNullOrWhiteSpace(rating))
            parts.Add($"Rating: {rating}");

        if (!string.IsNullOrWhiteSpace(description))
            parts.Add(description);

        if (Actors.Count > 0)
            parts.Add($"Cast: {string.Join(", ", Actors.Take(6))}");

        if (!string.IsNullOrWhiteSpace(special_features))
            parts.Add($"Features: {special_features}");

        return string.Join(". ", parts);
    }
}
