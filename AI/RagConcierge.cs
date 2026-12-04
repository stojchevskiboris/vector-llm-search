using System.Text;
using System.Text.RegularExpressions;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using VectorLLM.Models;
using VectorLLM.Services;

namespace VectorLLM.AI;

public sealed class ConciergeTurnResponse
{
    public required string AssistantReply { get; init; }
    public required List<SearchResult> GroundedFilms { get; init; }
    public bool UsedExternalLlm { get; init; }
    public string ModeLabel { get; init; } = string.Empty;
    public List<string> ActiveSteeringNotes { get; init; } = [];
}

/// <summary>
/// Multi-turn AI Movie Concierge powered by Microsoft Semantic Kernel (RAG).
/// Supports OpenAI, Azure OpenAI, and local OpenAI-compatible LLMs (Ollama / LM Studio),
/// with an intelligent offline multi-turn vector-steering fallback so it always works out of the box.
/// </summary>
public sealed partial class RagConcierge
{
    private readonly FilmVectorIndex _index;
    private readonly EmbeddingEngine _embedder;
    private readonly UserProfile _profile;
    private readonly AiSettings _settings;

    private IChatCompletionService? _chatService;
    private ChatHistory _chatHistory = new();
    private float[]? _sessionVector;
    private SearchFilter _sessionFilter = new() { TopK = 5, Mode = SearchMode.Hybrid, UseMmrDiversity = true };
    private List<SearchResult> _lastResults = [];
    private readonly List<string> _steeringLog = [];

    public string ActiveProviderDescription { get; private set; } = "Offline Vector-Steering Concierge";
    public bool HasExternalLlm => _chatService is not null;
    public IReadOnlyList<SearchResult> LastResults => _lastResults;

    public RagConcierge(
        FilmVectorIndex index,
        EmbeddingEngine embedder,
        UserProfile profile,
        AiSettings settings)
    {
        _index = index;
        _embedder = embedder;
        _profile = profile;
        _settings = settings;

        TryConfigureSemanticKernel();
        ResetConversation();
    }

    public void ResetConversation()
    {
        _sessionVector = null;
        _sessionFilter = new SearchFilter { TopK = 5, Mode = SearchMode.Hybrid, UseMmrDiversity = true };
        _lastResults = [];
        _steeringLog.Clear();
        _chatHistory = new ChatHistory(
            "You are CineMind, an enthusiastic, concise, expert AI movie concierge. " +
            "You MUST ONLY recommend movies from the [RETRIEVED CATALOG] context provided in each turn. " +
            "Never invent movie titles. Cite exact titles, ratings, and runtimes from the context, " +
            "and explain briefly why each recommendation fits the user's request and taste profile.");
    }

    private void TryConfigureSemanticKernel()
    {
        string provider = (_settings.Provider ?? "Auto").Trim();
        if (provider.Equals("Offline", StringComparison.OrdinalIgnoreCase))
        {
            ActiveProviderDescription = "Offline Vector-Steering Concierge";
            return;
        }

        string apiKey = !string.IsNullOrWhiteSpace(_settings.ApiKey)
            ? _settings.ApiKey
            : Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";

        string azureKey = !string.IsNullOrWhiteSpace(_settings.ApiKey)
            ? _settings.ApiKey
            : Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY") ?? "";

        string azureEndpoint = !string.IsNullOrWhiteSpace(_settings.Endpoint)
            ? _settings.Endpoint
            : Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? "";

        string azureDeployment = !string.IsNullOrWhiteSpace(_settings.AzureDeployment)
            ? _settings.AzureDeployment
            : Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT") ?? _settings.ModelId;

        try
        {
            if (provider.Equals("AzureOpenAI", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(azureKey) &&
                !string.IsNullOrWhiteSpace(azureEndpoint))
            {
                var builder = Kernel.CreateBuilder();
                builder.AddAzureOpenAIChatCompletion(azureDeployment, azureEndpoint, azureKey);
                var kernel = builder.Build();
                _chatService = kernel.GetRequiredService<IChatCompletionService>();
                ActiveProviderDescription = $"Semantic Kernel · Azure OpenAI ({azureDeployment})";
                return;
            }

            if ((provider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase) ||
                 (provider.Equals("Auto", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(apiKey))) &&
                !string.IsNullOrWhiteSpace(apiKey))
            {
                string model = string.IsNullOrWhiteSpace(_settings.ModelId) || _settings.ModelId == "llama3.2"
                    ? "gpt-4o-mini"
                    : _settings.ModelId;

                var builder = Kernel.CreateBuilder();
                if (!string.IsNullOrWhiteSpace(_settings.Endpoint) &&
                    !_settings.Endpoint.Contains("localhost:11434", StringComparison.OrdinalIgnoreCase) &&
                    Uri.TryCreate(_settings.Endpoint, UriKind.Absolute, out var customUri))
                {
                    builder.AddOpenAIChatCompletion(model, customUri, apiKey);
                    ActiveProviderDescription = $"Semantic Kernel · OpenAI-Compatible ({model})";
                }
                else
                {
                    builder.AddOpenAIChatCompletion(model, apiKey);
                    ActiveProviderDescription = $"Semantic Kernel · OpenAI ({model})";
                }

                var kernel = builder.Build();
                _chatService = kernel.GetRequiredService<IChatCompletionService>();
                return;
            }

            if (provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase) &&
                Uri.TryCreate(_settings.Endpoint, UriKind.Absolute, out var ollamaUri))
            {
                string model = string.IsNullOrWhiteSpace(_settings.ModelId) ? "llama3.2" : _settings.ModelId;
                var builder = Kernel.CreateBuilder();
                builder.AddOpenAIChatCompletion(model, ollamaUri, string.IsNullOrWhiteSpace(apiKey) ? "ollama" : apiKey);
                var kernel = builder.Build();
                _chatService = kernel.GetRequiredService<IChatCompletionService>();
                ActiveProviderDescription = $"Semantic Kernel · Ollama ({model} @ {ollamaUri.Host}:{ollamaUri.Port})";
                return;
            }
        }
        catch
        {
            _chatService = null;
        }

        ActiveProviderDescription = "Offline Multi-Turn Vector-Steering Concierge (Set AI config or OPENAI_API_KEY for LLM)";
    }

    public async Task<ConciergeTurnResponse> SendMessageAsync(string userMessage, Action<string>? onStreamToken = null)
    {
        var notes = new List<string>();
        string trimmed = userMessage.Trim();

        // 1. Parse explicit or natural-language filters from this turn
        var parsed = QueryFilterParser.Parse(trimmed, _sessionFilter);
        _sessionFilter = parsed.EffectiveFilter;
        notes.AddRange(parsed.ExtractedHints);

        // 2. Apply conversational relative refinements ("shorter", "longer", "cheaper")
        ApplyRelativeRefinements(trimmed, notes);

        // 3. Steer conversational vector (supports "like #2", "less <X>", "more <X>", or fresh/blended query)
        await UpdateSessionVectorAsync(trimmed, parsed.CleanSemanticQuery, notes);

        // 4. Retrieve top grounded candidates using steered vector + lexical signals + session filters
        var excluded = _sessionFilter.ExcludeDisliked ? _profile.DislikedFilmIds : null;
        var results = _index.Search(parsed.CleanSemanticQuery, _sessionVector, _sessionFilter, excluded);

        // If strict filters yielded nothing, relax gracefully so the conversation stays helpful
        if (results.Count == 0 && _sessionFilter.HasActiveConstraints)
        {
            var relaxed = _sessionFilter.Clone();
            relaxed.MaxLength = null;
            relaxed.MinLength = null;
            relaxed.MaxRentalRate = null;
            relaxed.Rating = null;
            relaxed.Genre = null;
            results = _index.Search(parsed.CleanSemanticQuery, _sessionVector, relaxed, excluded);
            notes.Add("Relaxed strict filters to avoid 0 matches");
        }

        _lastResults = results;
        _steeringLog.AddRange(notes);

        // 5. Try Semantic Kernel LLM RAG response if configured
        if (_chatService is not null && results.Count > 0)
        {
            try
            {
                string promptWithContext = BuildRagUserPrompt(trimmed, results);
                _chatHistory.AddUserMessage(promptWithContext);

                var sb = new StringBuilder();
                if (onStreamToken is not null)
                {
                    await foreach (var chunk in _chatService.GetStreamingChatMessageContentsAsync(_chatHistory))
                    {
                        if (!string.IsNullOrEmpty(chunk.Content))
                        {
                            sb.Append(chunk.Content);
                            onStreamToken(chunk.Content);
                        }
                    }
                }
                else
                {
                    var reply = await _chatService.GetChatMessageContentAsync(_chatHistory);
                    sb.Append(reply.Content ?? "");
                }

                string fullReply = sb.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(fullReply))
                {
                    _chatHistory.AddAssistantMessage(fullReply);
                    return new ConciergeTurnResponse
                    {
                        AssistantReply = fullReply,
                        GroundedFilms = results,
                        UsedExternalLlm = true,
                        ModeLabel = ActiveProviderDescription,
                        ActiveSteeringNotes = notes
                    };
                }
            }
            catch (Exception ex)
            {
                notes.Add($"LLM unavailable ({ex.Message.Split('\n')[0]}), seamlessly fell back to local vector concierge");
            }
        }

        // 6. Smart Offline Grounded Synthesizer
        string localReply = BuildLocalGroundedReply(trimmed, results, notes);
        onStreamToken?.Invoke(localReply);

        return new ConciergeTurnResponse
        {
            AssistantReply = localReply,
            GroundedFilms = results,
            UsedExternalLlm = false,
            ModeLabel = "Local Vector-Steering RAG",
            ActiveSteeringNotes = notes
        };
    }

    private void ApplyRelativeRefinements(string text, List<string> notes)
    {
        string lower = text.ToLowerInvariant();
        if (_lastResults.Count > 0)
        {
            if (lower.Contains("shorter") || lower.Contains("quick") || lower.Contains("brief"))
            {
                int avgLen = (int)_lastResults.Where(r => r.Film.length.HasValue).Select(r => (int)r.Film.length!.Value).DefaultIfEmpty(110).Average();
                int targetMax = Math.Max(60, avgLen - 15);
                _sessionFilter.MaxLength = _sessionFilter.MaxLength.HasValue
                    ? Math.Min(_sessionFilter.MaxLength.Value, targetMax)
                    : targetMax;
                notes.Add($"Tightened runtime <= {_sessionFilter.MaxLength}m");
            }
            else if (lower.Contains("longer") || lower.Contains("epic length"))
            {
                int avgLen = (int)_lastResults.Where(r => r.Film.length.HasValue).Select(r => (int)r.Film.length!.Value).DefaultIfEmpty(95).Average();
                _sessionFilter.MinLength = Math.Max(100, avgLen + 15);
                _sessionFilter.MaxLength = null;
                notes.Add($"Expanded runtime >= {_sessionFilter.MinLength}m");
            }

            if (lower.Contains("cheaper") || lower.Contains("budget") || lower.Contains("bargain"))
            {
                _sessionFilter.MaxRentalRate = 2.99m;
                notes.Add("Budget filter <= $2.99");
            }
        }
    }

    private async Task UpdateSessionVectorAsync(string rawText, string cleanQuery, List<string> notes)
    {
        // Check for "like #N" reference to previous turn's results
        var refMatch = ReferenceNumberRegex().Match(rawText);
        if (refMatch.Success && int.TryParse(refMatch.Groups["num"].Value, out int refIdx) &&
            refIdx >= 1 && refIdx <= _lastResults.Count)
        {
            var picked = _lastResults[refIdx - 1].Film;
            if (_index.TryGetById(picked.film_id, out var indexed))
            {
                _sessionVector = _sessionVector is null
                    ? indexed.NormalizedVector
                    : VectorMath.WeightedCombineNormalized([(_sessionVector, 0.25f), (indexed.NormalizedVector, 0.75f)]);
                notes.Add($"Pivoted vector toward #{refIdx} ({picked.title})");
            }
        }

        // Check for negative steering ("less <concept>", "no <concept>", "without <concept>", "not <concept>")
        var negMatch = NegativeSteerRegex().Match(rawText);
        if (negMatch.Success && _sessionVector is not null)
        {
            string negConcept = negMatch.Groups["concept"].Value.Trim();
            if (negConcept.Length >= 3)
            {
                var negVec = await _embedder.EmbedNormalizedAsync(negConcept);
                _sessionVector = VectorMath.WeightedCombineNormalized([(_sessionVector, 1.0f), (negVec, -0.55f)]);
                notes.Add($"Subtracted vibe: '{negConcept}'");
            }
        }

        // Check for positive refinement ("more <concept>", "with more <concept>", "add <concept>")
        var posMatch = PositiveSteerRegex().Match(rawText);
        if (posMatch.Success && _sessionVector is not null)
        {
            string posConcept = posMatch.Groups["concept"].Value.Trim();
            if (posConcept.Length >= 3)
            {
                var posVec = await _embedder.EmbedNormalizedAsync(posConcept);
                _sessionVector = VectorMath.WeightedCombineNormalized([(_sessionVector, 0.65f), (posVec, 0.55f)]);
                notes.Add($"Boosted vibe: '{posConcept}'");
                return;
            }
        }

        // Otherwise embed the turn query and blend with prior conversational context
        if (!string.IsNullOrWhiteSpace(cleanQuery))
        {
            var turnVec = await _embedder.EmbedNormalizedAsync(cleanQuery);
            if (_sessionVector is null)
            {
                _sessionVector = turnVec;
            }
            else if (IsFollowUpStyle(rawText))
            {
                _sessionVector = VectorMath.WeightedCombineNormalized([(_sessionVector, 0.45f), (turnVec, 0.55f)]);
                notes.Add("Blended follow-up into session context");
            }
            else
            {
                // Fresh topic — smoothly carry only a tiny trace of previous context or replace cleanly
                _sessionVector = turnVec;
            }
        }
    }

    private static bool IsFollowUpStyle(string text)
    {
        string lower = text.ToLowerInvariant();
        return lower.StartsWith("but ") ||
               lower.StartsWith("also ") ||
               lower.StartsWith("and ") ||
               lower.Contains("instead") ||
               lower.Contains("more ") ||
               lower.Contains("less ") ||
               lower.Contains("shorter") ||
               lower.Contains("longer") ||
               lower.Contains("cheaper") ||
               lower.Contains("like #");
    }

    private string BuildRagUserPrompt(string userMessage, List<SearchResult> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"User request: {userMessage}");
        sb.AppendLine();

        if (_profile.LikedFilmIds.Count > 0)
        {
            var likedTitles = _profile.LikedFilmIds
                .Select(id => _index.TryGetById(id, out var f) ? f.Film.title : null)
                .Where(t => t is not null)
                .Take(5);
            sb.AppendLine($"[USER LIKED MOVIES]: {string.Join(", ", likedTitles)}");
        }

        sb.AppendLine("[RETRIEVED CATALOG]:");
        for (int i = 0; i < results.Count; i++)
        {
            var f = results[i].Film;
            string genres = f.Categories.Count > 0 ? $" | Genres: {string.Join(", ", f.Categories)}" : "";
            sb.AppendLine($"{i + 1}. {f.title} ({f.release_year ?? "N/A"}) | Rating: {f.rating ?? "N/A"} | {f.length ?? 0}m | ${f.rental_rate ?? 0:F2}{genres} | Match: {results[i].FinalScore:P0}");
            sb.AppendLine($"   Plot: {f.description}");
        }

        sb.AppendLine();
        sb.AppendLine("Respond conversationally with your top 2-3 picks from [RETRIEVED CATALOG] and offer one smart follow-up direction.");
        return sb.ToString();
    }

    private static string BuildLocalGroundedReply(string userMessage, List<SearchResult> results, List<string> notes)
    {
        if (results.Count == 0)
        {
            return "I couldn't find any movies matching all those constraints in the catalog. Try typing 'reset' or relaxing one of your filters!";
        }

        var sb = new StringBuilder();
        if (notes.Count > 0)
        {
            sb.AppendLine($"Steered your session ({string.Join(" · ", notes)}).");
            sb.AppendLine();
        }

        var top = results[0];
        sb.AppendLine($"Top pick for \"{userMessage}\": **{top.Film.title}** ({top.Film.rating ?? "N/A"}, {top.Film.length ?? 0} min, ${top.Film.rental_rate ?? 0:F2}) — {top.FinalScore:P0} match.");
        sb.AppendLine($"  Why it fits: {top.Film.description}");

        if (results.Count > 1)
        {
            sb.AppendLine();
            sb.AppendLine("Strong alternatives to consider:");
            for (int i = 1; i < Math.Min(4, results.Count); i++)
            {
                var r = results[i];
                string genres = r.Film.Categories.Count > 0 ? $" [{string.Join("/", r.Film.Categories)}]" : "";
                sb.AppendLine($"  [{i + 1}] {r.Film.title}{genres} ({r.Film.rating ?? "N/A"}, {r.Film.length ?? 0}m) — {r.FinalScore:P0} ({r.Reason})");
            }
        }

        sb.AppendLine();
        sb.Append("Tip: Refine naturally (e.g., \"shorter\", \"more comedy\", \"less dark\", \"like #2\", \"under $3\") or type a number to inspect a film.");
        return sb.ToString();
    }

    [GeneratedRegex(@"\blike\s+#?(?<num>\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReferenceNumberRegex();

    [GeneratedRegex(@"\b(?:less|without|no|not)\s+(?<concept>[a-zA-Z\s-]{3,28})", RegexOptions.IgnoreCase)]
    private static partial Regex NegativeSteerRegex();

    [GeneratedRegex(@"\b(?:more|add|with more)\s+(?<concept>[a-zA-Z\s-]{3,28})", RegexOptions.IgnoreCase)]
    private static partial Regex PositiveSteerRegex();
}
