using VectorLLM.AI;
using VectorLLM.Models;

namespace VectorLLM;

/// <summary>
/// Backward-compatible high-level static facade wrapping EmbeddingEngine and FilmVectorIndex.
/// </summary>
public class Service
{
    public static async Task<int> GenerateAndSaveEmbeddings(
        AppDbContext db,
        EmbeddingEngine? sharedEngine = null,
        bool includeRichMetadata = true,
        bool forceReembedAll = false,
        Action<int, int, string>? onProgress = null)
    {
        bool ownsEngine = sharedEngine is null;
        var engine = sharedEngine ?? new EmbeddingEngine();

        try
        {
            if (!forceReembedAll && !db.Films.Any(f => f.embeddings == null))
                return 0;

            return await engine.GenerateMissingFilmEmbeddingsAsync(
                db,
                includeRichMetadata: includeRichMetadata,
                forceReembedAll: forceReembedAll,
                onProgress: onProgress);
        }
        finally
        {
            if (ownsEngine) await engine.DisposeAsync();
        }
    }

    public static async Task<List<SearchResult>> SearchFilmsAsync(
        FilmVectorIndex index,
        EmbeddingEngine engine,
        string query,
        SearchFilter? filter = null)
    {
        var effectiveFilter = filter ?? new SearchFilter();
        float[]? vec = effectiveFilter.Mode == SearchMode.Lexical
            ? null
            : await engine.EmbedNormalizedAsync(query);
        return index.Search(query, vec, effectiveFilter);
    }
}
