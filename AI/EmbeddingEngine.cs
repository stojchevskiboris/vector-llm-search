using System.Collections.Concurrent;
using System.Diagnostics;
using ElBruno.LocalEmbeddings;

namespace VectorLLM.AI;

/// <summary>
/// Manages a single long-lived LocalEmbeddingGenerator instance with an in-memory
/// query vector cache so searches avoid reloading the ONNX model on every call.
/// Also supports a lightweight deterministic local hash embedder for --verify / offline demo mode.
/// </summary>
public sealed class EmbeddingEngine : IAsyncDisposable
{
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private readonly ConcurrentDictionary<string, float[]> _queryCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, float[]>? _customEmbedder;
    private LocalEmbeddingGenerator? _generator;

    public bool IsCustomEmbedder => _customEmbedder is not null;
    public bool IsInitialized => _generator is not null || _customEmbedder is not null;
    public int CacheCount => _queryCache.Count;
    public long CacheHits { get; private set; }
    public long TotalQueries { get; private set; }
    public TimeSpan LastInitDuration { get; private set; }

    public EmbeddingEngine(Func<string, float[]>? customEmbedder = null)
    {
        _customEmbedder = customEmbedder;
    }

    public async Task EnsureInitializedAsync()
    {
        if (IsInitialized) return;

        await _initLock.WaitAsync();
        try
        {
            if (IsInitialized) return;
            var sw = Stopwatch.StartNew();
            _generator = await LocalEmbeddingGenerator.CreateAsync();
            sw.Stop();
            LastInitDuration = sw.Elapsed;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<float[]> EmbedNormalizedAsync(string text)
    {
        TotalQueries++;
        string normalizedKey = text.Trim();

        if (_queryCache.TryGetValue(normalizedKey, out var cached))
        {
            CacheHits++;
            return cached;
        }

        float[] vector;
        if (_customEmbedder is not null)
        {
            vector = VectorMath.Normalize(_customEmbedder(normalizedKey));
        }
        else
        {
            await EnsureInitializedAsync();
            var embedding = await _generator!.GenerateEmbeddingAsync(normalizedKey);
            vector = VectorMath.Normalize(embedding.Vector.Span);
        }

        // Bound cache size cleanly
        if (_queryCache.Count > 512)
        {
            _queryCache.Clear();
        }
        _queryCache[normalizedKey] = vector;
        return vector;
    }

    public async Task<int> GenerateMissingFilmEmbeddingsAsync(
        AppDbContext db,
        bool includeRichMetadata = false,
        bool forceReembedAll = false,
        Action<int, int, string>? onProgress = null)
    {
        var films = forceReembedAll
            ? db.Films.ToList()
            : db.Films.Where(f => f.embeddings == null).ToList();

        if (films.Count == 0) return 0;

        if (includeRichMetadata)
        {
            await db.EnrichFilmMetadataAsync(films);
        }

        await EnsureInitializedAsync();

        const int saveBatchSize = 50;
        for (int i = 0; i < films.Count; i++)
        {
            var film = films[i];
            string payload = film.BuildEmbeddingText(includeRichMetadata);

            float[] vec;
            if (_customEmbedder is not null)
            {
                vec = VectorMath.Normalize(_customEmbedder(payload));
            }
            else
            {
                var embedding = await _generator!.GenerateEmbeddingAsync(payload);
                vec = VectorMath.Normalize(embedding.Vector.Span);
            }

            film.embeddings = VectorMath.Encode(vec);
            onProgress?.Invoke(i + 1, films.Count, film.title);

            if ((i + 1) % saveBatchSize == 0)
            {
                await db.SaveChangesAsync();
            }
        }

        await db.SaveChangesAsync();
        return films.Count;
    }

    public async ValueTask DisposeAsync()
    {
        if (_generator is not null)
        {
            await _generator.DisposeAsync();
            _generator = null;
        }
        _initLock.Dispose();
    }

    /// <summary>
    /// Deterministic semantic-ish feature hashing embedder (384D) with curated concept clusters,
    /// used strictly for --verify tests and offline fallback when ONNX models cannot be fetched.
    /// </summary>
    public static float[] DeterministicLocalEmbed(string text, int dimensions = 384)
    {
        var vec = new float[dimensions];
        var tokens = TextTokenizer.Tokenize(text);

        // Curated latent concept axes so semantic analogies, clustering, and bridging work cleanly even offline
        var conceptGroups = new (int Axis, string[] Terms)[]
        {
            (0,  ["space", "galaxy", "starship", "alien", "astronaut", "planet", "cosmos", "orbit", "sci", "scifi", "futuristic", "cyberpunk", "mars", "nebula"]),
            (1,  ["love", "romance", "romantic", "heart", "wedding", "kiss", "couple", "passion", "date", "paris", "soulmate"]),
            (2,  ["comedy", "funny", "hilarious", "laugh", "humor", "quirky", "satire", "joke", "absurd", "slapstick", "witty"]),
            (3,  ["horror", "ghost", "haunted", "vampire", "zombie", "terror", "nightmare", "curse", "monster", "dark", "scary", "creepy", "demon"]),
            (4,  ["action", "explosion", "chase", "fight", "combat", "hero", "rescue", "assassin", "soldier", "mission", "battle", "martial", "spy"]),
            (5,  ["crime", "heist", "detective", "murder", "mystery", "mafia", "noir", "police", "investigation", "conspiracy", "thief", "robbery"]),
            (6,  ["family", "kids", "children", "dog", "animal", "animated", "friendship", "heartwarming", "school", "magic", "adventure"]),
            (7,  ["history", "historical", "ancient", "empire", "war", "king", "queen", "medieval", "rome", "century", "dynasty", "knight"]),
            (8,  ["music", "jazz", "band", "singer", "song", "concert", "rock", "opera", "dance", "piano", "musical"]),
            (9,  ["documentary", "nature", "ocean", "wildlife", "mountain", "science", "biography", "real", "journey", "explorer"]),
            (10, ["drama", "emotional", "tragedy", "grief", "redemption", "life", "struggle", "father", "mother", "dream", "memory"]),
            (11, ["fantasy", "dragon", "wizard", "sword", "kingdom", "spell", "quest", "elf", "prophecy", "myth"]),
            (12, ["thriller", "suspense", "tension", "twist", "escape", "trap", "secret", "survival", "psychological", "mind"])
        };

        foreach (var token in tokens)
        {
            // Activate curated concept axes (spread across 8 adjacent dims each for smooth cosine geometry)
            foreach (var (axis, terms) in conceptGroups)
            {
                foreach (var term in terms)
                {
                    if (token == term || (token.Length >= 4 && (token.StartsWith(term) || term.StartsWith(token))))
                    {
                        int baseIdx = axis * 12;
                        for (int k = 0; k < 12; k++)
                        {
                            vec[baseIdx + k] += 1.6f;
                        }
                    }
                }
            }

            // Character n-gram & token feature hashing across remaining dimensions
            uint h1 = Fnv1a(token);
            uint h2 = Fnv1a(token + "_2");
            int idx1 = 160 + (int)(h1 % (uint)(dimensions - 160));
            int idx2 = 160 + (int)(h2 % (uint)(dimensions - 160));
            vec[idx1] += 1.0f;
            vec[idx2] += ((h2 & 1) == 0 ? 0.6f : -0.6f);
        }

        VectorMath.NormalizeInPlace(vec);
        return vec;
    }

    private static uint Fnv1a(string s)
    {
        uint hash = 2166136261;
        foreach (char c in s)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return hash;
    }
}

public static class TextTokenizer
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "and", "are", "as", "at", "be", "but", "by", "for", "from", "has", "have",
        "he", "her", "his", "in", "into", "is", "it", "its", "must", "of", "on", "or", "she",
        "that", "the", "their", "them", "they", "this", "to", "was", "were", "who", "will", "with",
        "about", "after", "all", "can", "movie", "movies", "film", "films", "want", "watch", "something"
    };

    public static List<string> Tokenize(string? text, bool removeStopWords = true)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return result;

        int start = -1;
        for (int i = 0; i <= text.Length; i++)
        {
            bool isWordChar = i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '-');
            if (isWordChar)
            {
                if (start < 0) start = i;
            }
            else if (start >= 0)
            {
                int len = i - start;
                if (len >= 2)
                {
                    string token = text.Substring(start, len).Trim('-').ToLowerInvariant();
                    if (token.Length >= 2 && (!removeStopWords || !StopWords.Contains(token)))
                    {
                        result.Add(token);
                    }
                }
                start = -1;
            }
        }

        return result;
    }
}
