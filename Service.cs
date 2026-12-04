using VectorLLM.AI;
using VectorLLM.Models;

namespace VectorLLM;

/// <summary>
/// Backward-compatible high-level facade wrapping EmbeddingEngine and FilmVectorIndex.
/// </summary>
public class Service
{
    public static async Task GenerateAndSaveEmbeddings(AppDbContext db, EmbeddingEngine? sharedEngine = null)
    {
        bool ownsEngine = sharedEngine is null;
        var engine = sharedEngine ?? new EmbeddingEngine();

        try
        {
            int missingCount = db.Films.Count(f => f.embeddings == null);
            if (missingCount == 0) return;

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"\n📦 FOUND {missingCount} MOVIES WITHOUT EMBEDDINGS.");
            Console.WriteLine("⚙️  Initializing Local ONNX AI Engine...");
            Console.ResetColor();

            await engine.GenerateMissingFilmEmbeddingsAsync(
                db,
                includeRichMetadata: true,
                forceReembedAll: false,
                onProgress: (done, total, title) =>
                {
                    double progress = (double)done / total;
                    string safeTitle = title.Length > 30 ? title[..29] + "…" : title.PadRight(30);
                    Console.Write($"\r🧠 Processing: [{new string('█', (int)(progress * 20)).PadRight(20, '░')}] {progress:P0} | {safeTitle}");
                });

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n✅ SUCCESS: All embeddings generated and synchronized with database.\n");
            Console.ResetColor();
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
