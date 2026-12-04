using System.Diagnostics;
using VectorLLM.AI;
using VectorLLM.Models;
using VectorLLM.Services;

namespace VectorLLM.UI;

/// <summary>
/// Interactive terminal studio orchestrating all AI Movie Search & Discovery features.
/// </summary>
public sealed class AppShell
{
    private readonly AppDbContext? _db;
    private readonly EmbeddingEngine _embedder;
    private readonly FilmVectorIndex _index;
    private readonly UserProfileStore _profileStore;
    private readonly RagConcierge _concierge;
    private readonly AiSettings _aiSettings;
    private readonly bool _isDemoMode;
    private readonly SearchFilter _defaultFilter;
    private List<MovieCluster>? _cachedClusters;

    public AppShell(
        AppDbContext? db,
        EmbeddingEngine embedder,
        FilmVectorIndex index,
        UserProfileStore profileStore,
        AiSettings aiSettings,
        bool isDemoMode)
    {
        _db = db;
        _embedder = embedder;
        _index = index;
        _profileStore = profileStore;
        _aiSettings = aiSettings;
        _isDemoMode = isDemoMode;
        _defaultFilter = new SearchFilter
        {
            TopK = Math.Clamp(aiSettings.DefaultTopK, 3, 20),
            Mode = SearchMode.Hybrid
        };
        _concierge = new RagConcierge(_index, _embedder, _profileStore.Profile, _aiSettings);
    }

    public async Task RunAsync()
    {
        bool exit = false;
        while (!exit)
        {
            ConsoleUi.SafeClear();
            string modeTag = _isDemoMode
                ? "Demo Mode · 24 Curated Films · Zero-Setup Offline AI"
                : $"SQL Server Sakila · {_index.Count:N0} Indexed Vectors ({_index.VectorDimensions}D)";
            ConsoleUi.PrintBanner(modeTag);

            PrintStatusStrip();

            Console.WriteLine();
            ConsoleUi.WriteColored("  🎥 DISCOVERY STUDIOS", ConsoleColor.Yellow);
            ConsoleUi.WriteColored("  ──────────────────────────────────────────────────────────────────────", ConsoleColor.DarkCyan);
            PrintMenuRow("1", "Hybrid AI Search", "Semantic + BM25 RRF + smart filters + MMR diversity");
            PrintMenuRow("2", "AI Movie Concierge (RAG)", "Multi-turn Semantic Kernel LLM / local vector steering");
            PrintMenuRow("3", "Vector Algebra Studio", "\"Movie A + romantic comedy - horror\" semantic math");
            PrintMenuRow("4", "Group Movie Night Blender", "Max-Min fair picks for 2-5 people with different tastes");
            PrintMenuRow("5", "Semantic Movie Bridge", "Step-by-step plot journey from Movie A → Movie B");
            PrintMenuRow("6", "For You & Serendipity", "Personal Rocchio taste engine + bubble-breaker picks");
            PrintMenuRow("7", "AI Clusters & 2D Galaxy", "K-Means++ auto-labeled themes + PCA ASCII Galaxy map");
            PrintMenuRow("8", "Watchlist, Likes & History", "Review saved movies, feedback & export Markdown/JSON");
            PrintMenuRow("9", "Catalog Insights & Engine", "Charts, plot-twin detector, SIMD benchmark & re-index");
            PrintMenuRow("Q", "Quit Application", "Save profile and exit cleanly");
            ConsoleUi.WriteColored("  ──────────────────────────────────────────────────────────────────────", ConsoleColor.DarkCyan);

            Console.Write("\n  ✨ Select studio [1-9, Q]: ");
            string? choice = Console.ReadLine()?.Trim().ToLowerInvariant();

            switch (choice)
            {
                case "1":
                    await RunHybridSearchStudioAsync();
                    break;
                case "2":
                    await RunConciergeStudioAsync();
                    break;
                case "3":
                    await RunVectorAlgebraStudioAsync();
                    break;
                case "4":
                    await RunGroupMovieNightStudioAsync();
                    break;
                case "5":
                    await RunSemanticBridgeStudioAsync();
                    break;
                case "6":
                    await RunForYouStudioAsync();
                    break;
                case "7":
                    await RunClusterGalaxyStudioAsync();
                    break;
                case "8":
                    await RunProfileStudioAsync();
                    break;
                case "9":
                    await RunAnalyticsAndEngineStudioAsync();
                    break;
                case "q":
                case "quit":
                case "exit":
                case null:
                    exit = true;
                    ConsoleUi.WriteColored("\n  👋 Goodbye! Enjoy your next movie night!\n", ConsoleColor.Green);
                    break;
                default:
                    ConsoleUi.WriteColored("  ⚠️ Invalid option. Please enter 1-9 or Q.", ConsoleColor.Red);
                    ConsoleUi.WaitForKey();
                    break;
            }
        }
    }

    private void PrintStatusStrip()
    {
        var p = _profileStore.Profile;
        Console.WriteLine();
        ConsoleUi.WriteColored(
            $"  📊 Indexed: {_index.Count:N0} films ({_index.VectorDimensions}D)  |  " +
            $"👍 {p.LikedFilmIds.Count}  👎 {p.DislikedFilmIds.Count}  🔖 {p.WatchlistFilmIds.Count}  |  " +
            $"⚡ Cache: {_embedder.CacheCount} queries",
            ConsoleColor.DarkGray);
        ConsoleUi.WriteColored($"  🤖 Concierge: {_concierge.ActiveProviderDescription}", ConsoleColor.DarkGray);
    }

    private static void PrintMenuRow(string key, string title, string desc)
    {
        Console.Write("   ");
        ConsoleUi.WriteColored($"[{key}]", ConsoleColor.Cyan, newline: false);
        Console.Write($" {title,-27}");
        ConsoleUi.WriteColored(desc, ConsoleColor.Gray);
    }

    // =========================================================================
    // [1] HYBRID AI SEARCH STUDIO
    // =========================================================================
    private async Task RunHybridSearchStudioAsync()
    {
        var filter = _defaultFilter.Clone();

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🔍 HYBRID AI MOVIE SEARCH",
                "Combines ONNX vector semantics + BM25 lexical matching + Reciprocal Rank Fusion");

            ConsoleUi.WriteColored($"  Active Filters: {filter.FormatSummary()}", ConsoleColor.Cyan);
            ConsoleUi.WriteColored("  Tips: Try natural queries or inline tokens like:", ConsoleColor.DarkGray);
            ConsoleUi.WriteColored("    • \"space adventure under 120 minutes rating:PG-13\"", ConsoleColor.Gray);
            ConsoleUi.WriteColored("    • \"funny heist movie price<=2.99 mmr:on\"", ConsoleColor.Gray);
            ConsoleUi.WriteColored("  Commands: [F] Edit Filters  |  [M] Cycle Mode  |  [D] Toggle MMR  |  [Enter] Back", ConsoleColor.DarkGray);

            Console.Write("\n  🔎 Search query or command: ");
            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (input.Equals("f", StringComparison.OrdinalIgnoreCase))
            {
                EditFilterInteractive(filter);
                continue;
            }
            if (input.Equals("m", StringComparison.OrdinalIgnoreCase))
            {
                filter.Mode = filter.Mode switch
                {
                    SearchMode.Hybrid => SearchMode.Semantic,
                    SearchMode.Semantic => SearchMode.Lexical,
                    _ => SearchMode.Hybrid
                };
                continue;
            }
            if (input.Equals("d", StringComparison.OrdinalIgnoreCase))
            {
                filter.UseMmrDiversity = !filter.UseMmrDiversity;
                continue;
            }

            var parsed = QueryFilterParser.Parse(input, filter);
            var sw = Stopwatch.StartNew();

            float[]? queryVec = parsed.EffectiveFilter.Mode == SearchMode.Lexical
                ? null
                : await _embedder.EmbedNormalizedAsync(parsed.CleanSemanticQuery);

            var excluded = parsed.EffectiveFilter.ExcludeDisliked ? _profileStore.Profile.DislikedFilmIds : null;
            var results = _index.Search(parsed.CleanSemanticQuery, queryVec, parsed.EffectiveFilter, excluded);
            sw.Stop();

            _profileStore.RecordSearch(
                input,
                parsed.EffectiveFilter.Mode,
                results.Count,
                results.FirstOrDefault()?.Film.title);

            string subtitle = $"Query: \"{parsed.CleanSemanticQuery}\" · {parsed.EffectiveFilter.Mode} · {sw.Elapsed.TotalMilliseconds:F1} ms";
            if (parsed.ExtractedHints.Count > 0)
                subtitle += $" · Auto-filters: {string.Join(", ", parsed.ExtractedHints)}";

            await BrowseResultsAsync($"SEARCH RESULTS ({results.Count})", subtitle, results);
        }
    }

    private static void EditFilterInteractive(SearchFilter filter)
    {
        ConsoleUi.PrintSectionHeader("⚙️ EDIT SEARCH FILTERS", "Press Enter to keep current value, or type '-' to clear");

        Console.Write($"  Rating (G, PG, PG-13, R, NC-17) [{filter.Rating ?? "Any"}]: ");
        string? r = Console.ReadLine()?.Trim();
        if (r == "-") filter.Rating = null;
        else if (!string.IsNullOrWhiteSpace(r)) filter.Rating = r.ToUpperInvariant();

        Console.Write($"  Genre / Category [{filter.Genre ?? "Any"}]: ");
        string? g = Console.ReadLine()?.Trim();
        if (g == "-") filter.Genre = null;
        else if (!string.IsNullOrWhiteSpace(g)) filter.Genre = g;

        Console.Write($"  Min Runtime (mins) [{filter.MinLength?.ToString() ?? "Any"}]: ");
        string? minL = Console.ReadLine()?.Trim();
        if (minL == "-") filter.MinLength = null;
        else if (int.TryParse(minL, out int minVal)) filter.MinLength = minVal;

        Console.Write($"  Max Runtime (mins) [{filter.MaxLength?.ToString() ?? "Any"}]: ");
        string? maxL = Console.ReadLine()?.Trim();
        if (maxL == "-") filter.MaxLength = null;
        else if (int.TryParse(maxL, out int maxVal)) filter.MaxLength = maxVal;

        Console.Write($"  Max Rental Rate ($) [{filter.MaxRentalRate?.ToString("F2") ?? "Any"}]: ");
        string? price = Console.ReadLine()?.Trim();
        if (price == "-") filter.MaxRentalRate = null;
        else if (decimal.TryParse(price, out decimal pVal)) filter.MaxRentalRate = pVal;

        Console.Write($"  Result Count Top-K [{filter.TopK}]: ");
        string? topK = Console.ReadLine()?.Trim();
        if (int.TryParse(topK, out int kVal)) filter.TopK = Math.Clamp(kVal, 1, 25);

        Console.Write($"  MMR Diversity (on/off) [{(filter.UseMmrDiversity ? "on" : "off")}]: ");
        string? mmr = Console.ReadLine()?.Trim().ToLowerInvariant();
        if (mmr is "on" or "true" or "y" or "yes") filter.UseMmrDiversity = true;
        else if (mmr is "off" or "false" or "n" or "no") filter.UseMmrDiversity = false;
    }

    // =========================================================================
    // [2] AI MOVIE CONCIERGE (SEMANTIC KERNEL RAG + VECTOR STEERING)
    // =========================================================================
    private async Task RunConciergeStudioAsync()
    {
        ConsoleUi.SafeClear();
        ConsoleUi.PrintSectionHeader(
            "🤖 AI MOVIE CONCIERGE (RAG CHAT)",
            _concierge.ActiveProviderDescription);

        ConsoleUi.WriteColored("  Chat naturally and refine across turns! Examples:", ConsoleColor.Gray);
        ConsoleUi.WriteColored("    You > \"I want a suspenseful sci-fi movie\"", ConsoleColor.DarkGray);
        ConsoleUi.WriteColored("    You > \"shorter and less dark, maybe more comedy\"", ConsoleColor.DarkGray);
        ConsoleUi.WriteColored("    You > \"like #2 but under $3\"", ConsoleColor.DarkGray);
        ConsoleUi.WriteColored("  Commands: type a film # to inspect it, 'reset' for new chat, or 'back' to exit.\n", ConsoleColor.DarkCyan);

        while (true)
        {
            ConsoleUi.WriteColored("  You > ", ConsoleColor.Green, newline: false);
            string? message = Console.ReadLine()?.Trim();

            if (string.IsNullOrWhiteSpace(message) ||
                message.Equals("back", StringComparison.OrdinalIgnoreCase) ||
                message.Equals("exit", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (message.Equals("reset", StringComparison.OrdinalIgnoreCase))
            {
                _concierge.ResetConversation();
                ConsoleUi.WriteColored("  🔄 Conversation memory and vector context reset.\n", ConsoleColor.Yellow);
                continue;
            }

            if (int.TryParse(message, out int pickIdx) && pickIdx >= 1 && pickIdx <= _concierge.LastResults.Count)
            {
                await ShowFilmDetailsAsync(_concierge.LastResults[pickIdx - 1].Film);
                continue;
            }

            ConsoleUi.WriteColored("\n  CineMind > ", ConsoleColor.Cyan, newline: false);
            bool streamed = false;
            var response = await _concierge.SendMessageAsync(message, token =>
            {
                if (!streamed)
                {
                    Console.WriteLine();
                    streamed = true;
                }
                if (_concierge.HasExternalLlm)
                {
                    Console.Write(token);
                }
            });

            if (!_concierge.HasExternalLlm || !response.UsedExternalLlm)
            {
                ConsoleUi.WriteWrapped(response.AssistantReply, indent: 4, color: ConsoleColor.White);
            }
            else
            {
                Console.WriteLine();
            }

            if (response.GroundedFilms.Count > 0)
            {
                ConsoleUi.WriteColored("\n  📚 Grounded Picks (enter # to inspect):", ConsoleColor.DarkCyan);
                for (int i = 0; i < response.GroundedFilms.Count; i++)
                {
                    var r = response.GroundedFilms[i];
                    Console.Write($"     [{i + 1}] ");
                    ConsoleUi.WriteColored(r.Film.title, ConsoleColor.Yellow, newline: false);
                    ConsoleUi.WriteColored($" ({r.Film.rating ?? "N/A"}, {r.Film.length ?? 0}m, ${r.Film.rental_rate ?? 0:F2}) · {r.FinalScore:P0}", ConsoleColor.Gray);
                }
            }
            Console.WriteLine();
        }
    }

    // =========================================================================
    // [3] VECTOR ALGEBRA STUDIO ("MOVIE MATH")
    // =========================================================================
    private async Task RunVectorAlgebraStudioAsync()
    {
        ConsoleUi.SafeClear();
        ConsoleUi.PrintSectionHeader(
            "🧮 VECTOR ALGEBRA STUDIO ('MOVIE MATH')",
            "Compose semantic equations combining films & concepts with + and -");

        ConsoleUi.WriteColored("  Syntax examples:", ConsoleColor.Gray);
        ConsoleUi.WriteColored("    • STARSHIP HORIZON + romantic comedy - horror", ConsoleColor.Cyan);
        ConsoleUi.WriteColored("    • ACADEMY DINOSAUR + time travel - comedy", ConsoleColor.Cyan);
        ConsoleUi.WriteColored("    • epic medieval battle + dragon - dark horror", ConsoleColor.Cyan);
        ConsoleUi.WriteColored("  (Any term matching a film title uses that film's vector; otherwise it embeds the concept!)\n", ConsoleColor.DarkGray);

        Console.Write("  📐 Enter equation (or Enter to go back): ");
        string? equation = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(equation)) return;

        var parsedTerms = ParseAlgebraEquation(equation);
        if (parsedTerms.Count == 0)
        {
            ConsoleUi.WriteColored("  ⚠️ Could not parse equation terms.", ConsoleColor.Red);
            ConsoleUi.WaitForKey();
            return;
        }

        var resolved = new List<VectorAlgebraTerm>();
        ConsoleUi.WriteColored("\n  🔬 Resolving vector operands:", ConsoleColor.Yellow);

        foreach (var (sign, rawTerm) in parsedTerms)
        {
            var titleMatches = _index.FindFilmsByTitle(rawTerm, limit: 3);
            IndexedFilm? exactOrStrong = titleMatches.FirstOrDefault(m =>
                m.Film.title.Equals(rawTerm, StringComparison.OrdinalIgnoreCase) ||
                (rawTerm.Length >= 5 && m.Film.title.Contains(rawTerm, StringComparison.OrdinalIgnoreCase)));

            string signStr = sign >= 0 ? "+" : "-";
            if (exactOrStrong is not null)
            {
                resolved.Add(new VectorAlgebraTerm
                {
                    Label = exactOrStrong.Film.title,
                    Weight = sign,
                    NormalizedVector = exactOrStrong.NormalizedVector,
                    SourceFilmId = exactOrStrong.Film.film_id
                });
                ConsoleUi.WriteColored($"    {signStr} [FILM]    {exactOrStrong.Film.title}", sign >= 0 ? ConsoleColor.Green : ConsoleColor.Red);
            }
            else
            {
                var vec = await _embedder.EmbedNormalizedAsync(rawTerm);
                resolved.Add(new VectorAlgebraTerm
                {
                    Label = $"\"{rawTerm}\"",
                    Weight = sign,
                    NormalizedVector = vec
                });
                ConsoleUi.WriteColored($"    {signStr} [CONCEPT] \"{rawTerm}\"", sign >= 0 ? ConsoleColor.Cyan : ConsoleColor.Magenta);
            }
        }

        var results = SemanticAnalytics.SolveVectorEquation(_index, resolved, topK: 8);
        string eqSummary = string.Join(" ", resolved.Select((t, i) =>
            $"{(i == 0 && t.Weight >= 0 ? "" : t.Weight >= 0 ? "+ " : "- ")}{t.Label}"));

        await BrowseResultsAsync("VECTOR EQUATION RESULTS", $"Equation: {eqSummary}", results);
    }

    private static List<(float Weight, string Term)> ParseAlgebraEquation(string input)
    {
        var result = new List<(float Weight, string Term)>();
        float currentSign = 1.0f;
        var buffer = new System.Text.StringBuilder();

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            bool isOperator = (c == '+' || c == '-') &&
                              (i == 0 || char.IsWhiteSpace(input[i - 1])) &&
                              (i + 1 < input.Length && (char.IsWhiteSpace(input[i + 1]) || input[i + 1] == '"'));

            if (isOperator)
            {
                Flush(buffer, currentSign, result);
                currentSign = c == '+' ? 1.0f : -0.85f;
            }
            else
            {
                buffer.Append(c);
            }
        }
        Flush(buffer, currentSign, result);
        return result;

        static void Flush(System.Text.StringBuilder sb, float weight, List<(float, string)> list)
        {
            string term = sb.ToString().Trim().Trim('"', '\'');
            sb.Clear();
            if (!string.IsNullOrWhiteSpace(term))
            {
                list.Add((weight, term));
            }
        }
    }

    // =========================================================================
    // [4] GROUP MOVIE NIGHT BLENDER (MAX-MIN FAIRNESS)
    // =========================================================================
    private async Task RunGroupMovieNightStudioAsync()
    {
        ConsoleUi.SafeClear();
        ConsoleUi.PrintSectionHeader(
            "🍿 GROUP MOVIE NIGHT BLENDER (MAX-MIN FAIRNESS)",
            "Enter 2 to 5 people's moods or favorite titles — we optimize so NOBODY hates the pick!");

        var participants = new List<(string Name, float[] Vector)>();

        for (int p = 1; p <= 5; p++)
        {
            Console.Write($"\n  👤 Person #{p} name (or Enter to finish{(p <= 2 ? ", need at least 2" : "")}): ");
            string? name = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                if (participants.Count < 2) return;
                break;
            }

            Console.Write($"     What is {name} in the mood for (movie title or vibe)? ");
            string? pref = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(pref))
            {
                p--;
                continue;
            }

            var match = _index.FindFilmsByTitle(pref, 1).FirstOrDefault(f =>
                f.Film.title.Equals(pref, StringComparison.OrdinalIgnoreCase));

            float[] vec = match is not null
                ? match.NormalizedVector
                : await _embedder.EmbedNormalizedAsync(pref);

            participants.Add((name, vec));
            ConsoleUi.WriteColored($"     ✓ Locked in {name}'s taste vector.", ConsoleColor.Green);
        }

        if (participants.Count < 2) return;

        var groupMatches = SemanticAnalytics.FindFairGroupMatches(_index, participants, topK: 6);

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🍿 FAIR GROUP MOVIE NIGHT PICKS",
                $"Balanced across: {string.Join(", ", participants.Select(p => p.Name))}");

            for (int i = 0; i < groupMatches.Count; i++)
            {
                var g = groupMatches[i];
                Console.Write($"  [{i + 1}] ");
                ConsoleUi.WriteColored(g.Film.title, i == 0 ? ConsoleColor.Green : ConsoleColor.Yellow, newline: false);
                ConsoleUi.WriteColored($" ({g.Film.rating ?? "N/A"}, {g.Film.length ?? 0}m)  Fairness: {g.FairnessScore:P1}  (Avg {g.AverageScore:P0} · Floor {g.MinParticipantScore:P0})", ConsoleColor.Cyan);

                string breakdown = string.Join("  |  ", g.ParticipantScores.Select(ps => $"{ps.Participant}: {ps.Score:P0}"));
                ConsoleUi.WriteColored($"      └─ {breakdown}", ConsoleColor.Gray);
            }

            Console.Write("\n  💡 Enter movie # for details, or press Enter to return: ");
            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= groupMatches.Count)
            {
                await ShowFilmDetailsAsync(groupMatches[idx - 1].Film);
            }
        }
    }

    // =========================================================================
    // [5] SEMANTIC MOVIE BRIDGE (SIX DEGREES OF SEMANTIC CINEMA)
    // =========================================================================
    private async Task RunSemanticBridgeStudioAsync(Film? preselectedStart = null)
    {
        ConsoleUi.SafeClear();
        ConsoleUi.PrintSectionHeader(
            "🌉 SEMANTIC MOVIE BRIDGE",
            "Discover a smooth stepping-stone chain connecting ANY two movies in vector space");

        var startFilm = preselectedStart ?? PickFilmInteractive("  🎬 Starting Movie (search title): ");
        if (startFilm is null) return;

        var endFilm = PickFilmInteractive("  🏁 Destination Movie (search title): ");
        if (endFilm is null) return;

        Console.Write("  🔢 Number of stepping stones between them [3]: ");
        string? stepsRaw = Console.ReadLine()?.Trim();
        int steps = int.TryParse(stepsRaw, out int parsedSteps) ? Math.Clamp(parsedSteps, 1, 7) : 3;

        var bridge = SemanticAnalytics.BuildSemanticBridge(_index, startFilm.film_id, endFilm.film_id, steps);

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                $"🌉 SEMANTIC BRIDGE: {startFilm.title} → {endFilm.title}",
                "Watch plot themes smoothly morph across embedding space");

            for (int i = 0; i < bridge.Count; i++)
            {
                var step = bridge[i];
                string badge = i == 0 ? "START" : i == bridge.Count - 1 ? "GOAL " : $"HOP {i}";
                var color = step.IsEndpoint ? ConsoleColor.Yellow : ConsoleColor.Cyan;

                if (i > 0)
                {
                    ConsoleUi.WriteColored($"        ↓  (hop similarity: {step.SimilarityToPrevious:P1})", ConsoleColor.DarkGray);
                }

                Console.Write($"  [{i + 1}] ");
                ConsoleUi.WriteColored($"[{badge}] {step.Film.title}", color, newline: false);
                string genres = step.Film.Categories.Count > 0 ? $" · {string.Join("/", step.Film.Categories)}" : "";
                ConsoleUi.WriteColored($" ({step.Film.rating ?? "N/A"}, {step.Film.length ?? 0}m{genres})", ConsoleColor.Gray);
                ConsoleUi.WriteColored($"      {ConsoleUi.Truncate(step.Film.description, 88)}", ConsoleColor.DarkGray);
            }

            Console.Write("\n  💡 Enter movie # for details, or press Enter to return: ");
            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= bridge.Count)
            {
                await ShowFilmDetailsAsync(bridge[idx - 1].Film);
            }
        }
    }

    // =========================================================================
    // [6] FOR YOU & SERENDIPITY RECOMMENDER (ROCCHIO TASTE VECTOR)
    // =========================================================================
    private async Task RunForYouStudioAsync()
    {
        bool serendipity = false;

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                serendipity ? "🎲 SERENDIPITY ('BREAK MY BUBBLE')" : "❤️ FOR YOU — PERSONAL AI RECOMMENDER",
                "Powered by Rocchio Relevance Feedback on your Likes (👍) & Dislikes (👎)");

            if (_profileStore.Profile.LikedFilmIds.Count == 0)
            {
                ConsoleUi.WriteColored("  You haven't liked any movies yet!", ConsoleColor.Yellow);
                ConsoleUi.WriteColored("  Like 1-3 movies (press [L] on any movie detail card) or pick one right now to seed your Taste Vector.\n", ConsoleColor.Gray);

                Console.Write("  ✨ Pick a movie you like now? (y/N): ");
                if (Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var picked = PickFilmInteractive("  🔎 Search a movie title to like: ");
                    if (picked is not null)
                    {
                        _profileStore.ToggleLike(picked.film_id);
                        continue;
                    }
                }
                return;
            }

            var recs = SemanticAnalytics.RecommendForUser(_index, _profileStore.Profile, topK: 8, serendipityMode: serendipity);

            for (int i = 0; i < recs.Count; i++)
            {
                var r = recs[i];
                Console.Write($"  [{i + 1}] ");
                ConsoleUi.WriteColored(r.Film.title, i == 0 ? ConsoleColor.Green : ConsoleColor.White, newline: false);
                ConsoleUi.WriteColored($"  {ConsoleUi.RenderScoreBar(r.TasteScore)}", ConsoleUi.GetScoreColor(r.TasteScore), newline: false);
                ConsoleUi.WriteColored($"  ({r.Film.rating ?? "N/A"}, {r.Film.length ?? 0}m)", ConsoleColor.Gray);

                if (r.InfluencedBy.Count > 0)
                {
                    string because = string.Join(", ", r.InfluencedBy.Select(inf => $"{inf.LikedTitle} ({inf.Similarity:P0})"));
                    string prefix = serendipity ? "Bridge from your taste" : "Because you liked";
                    ConsoleUi.WriteColored($"      └─ {prefix}: {because}", ConsoleColor.DarkGray);
                }
            }

            ConsoleUi.WriteColored("\n  Commands: [#] Inspect Movie  |  [T] Toggle For You / Serendipity  |  [Enter] Back", ConsoleColor.DarkCyan);
            Console.Write("  ✨ Choice: ");
            string? input = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (input == "t")
            {
                serendipity = !serendipity;
                continue;
            }

            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= recs.Count)
            {
                await ShowFilmDetailsAsync(recs[idx - 1].Film);
            }
        }
    }

    // =========================================================================
    // [7] AI TOPIC CLUSTERS & 2D PCA GALAXY MAP
    // =========================================================================
    private async Task RunClusterGalaxyStudioAsync()
    {
        int clusterCount = Math.Clamp(_index.Count / 120, 5, 8);
        if (_index.Count < 40) clusterCount = Math.Min(6, Math.Max(3, _index.Count / 4));

        while (true)
        {
            if (_cachedClusters is null || _cachedClusters.Count != clusterCount)
            {
                ConsoleUi.WriteColored($"\n  🧠 Running spherical K-Means++ ({clusterCount} clusters) + 2D PCA projection...", ConsoleColor.Cyan);
                _cachedClusters = SemanticAnalytics.DiscoverClusters(_index, clusterCount);
            }

            var galaxyPoints = SemanticAnalytics.ProjectGalaxy(_cachedClusters);

            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🌌 AI TOPIC CLUSTERS & SEMANTIC GALAXY",
                "Unsupervised K-Means++ clustering with automatic TF-IDF labeling + 2D PCA map");

            ConsoleUi.RenderAsciiGalaxyMap(galaxyPoints, _cachedClusters);

            ConsoleUi.WriteColored("\n  Commands: [1-N] Explore Cluster  |  [K] Change Cluster Count  |  [Enter] Back", ConsoleColor.DarkCyan);
            Console.Write("  ✨ Choice: ");
            string? input = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (input == "k")
            {
                Console.Write("  Enter number of clusters (3-10): ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int newK))
                {
                    clusterCount = Math.Clamp(newK, 3, Math.Min(10, _index.Count));
                    _cachedClusters = null;
                }
                continue;
            }

            if (int.TryParse(input, out int cIdx) && cIdx >= 1 && cIdx <= _cachedClusters.Count)
            {
                var cluster = _cachedClusters[cIdx - 1];
                var clusterResults = cluster.Members
                    .Select(m => new SearchResult
                    {
                        Film = m.Film,
                        FinalScore = VectorMath.Dot(m.NormalizedVector, cluster.Centroid),
                        SemanticScore = VectorMath.Dot(m.NormalizedVector, cluster.Centroid),
                        Reason = $"Cluster cohesion match · Keywords: {string.Join(", ", cluster.TopKeywords.Take(3))}"
                    })
                    .OrderByDescending(r => r.FinalScore)
                    .Take(15)
                    .ToList();

                await BrowseResultsAsync(
                    $"CLUSTER #{cIdx}: {cluster.Label}",
                    $"{cluster.Members.Count} movies · Cohesion {cluster.Cohesion:P1} · Top terms: {string.Join(", ", cluster.TopKeywords)}",
                    clusterResults);
            }
        }
    }

    // =========================================================================
    // [8] WATCHLIST, LIKES & SEARCH HISTORY
    // =========================================================================
    private async Task RunProfileStudioAsync()
    {
        while (true)
        {
            var p = _profileStore.Profile;
            var watchlist = ResolveFilms(p.WatchlistFilmIds);
            var liked = ResolveFilms(p.LikedFilmIds);
            var disliked = ResolveFilms(p.DislikedFilmIds);

            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🔖 WATCHLIST, TASTE PROFILE & HISTORY",
                $"Watchlist: {watchlist.Count}  |  Liked: {liked.Count}  |  Disliked: {disliked.Count}  |  Searches: {p.SearchHistory.Count}");

            ConsoleUi.WriteColored("  🔖 WATCHLIST:", ConsoleColor.Yellow);
            if (watchlist.Count == 0)
            {
                ConsoleUi.WriteColored("     (Empty — open any movie and press [W] to save it here)", ConsoleColor.DarkGray);
            }
            else
            {
                for (int i = 0; i < watchlist.Count; i++)
                {
                    var f = watchlist[i];
                    Console.WriteLine($"     [{i + 1}] {f.title} ({f.rating ?? "N/A"}, {f.length ?? 0}m, ${f.rental_rate ?? 0:F2})");
                }
            }

            ConsoleUi.WriteColored("\n  👍 LIKED MOVIES:", ConsoleColor.Green);
            ConsoleUi.WriteColored(
                liked.Count == 0 ? "     (None yet)" : "     " + string.Join(", ", liked.Select(f => f.title).Take(8)),
                ConsoleColor.Gray);

            if (p.SearchHistory.Count > 0)
            {
                ConsoleUi.WriteColored("\n  🕒 RECENT SEARCHES:", ConsoleColor.Cyan);
                foreach (var h in p.SearchHistory.Take(5))
                {
                    ConsoleUi.WriteColored($"     • \"{h.Query}\" [{h.Mode}] → {h.ResultCount} hits (Top: {h.TopMatchTitle ?? "none"})", ConsoleColor.DarkGray);
                }
            }

            ConsoleUi.WriteColored("\n  Commands: [#] Inspect Watchlist Film  |  [EM] Export Markdown  |  [EJ] Export JSON  |  [Enter] Back", ConsoleColor.DarkCyan);
            Console.Write("  ✨ Choice: ");
            string? input = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (input == "em" && watchlist.Count > 0)
            {
                string path = UserProfileStore.ExportFilmsToMarkdown("My AI Movie Watchlist", watchlist, "watchlist-export.md");
                ConsoleUi.WriteColored($"  ✅ Exported watchlist to {path}", ConsoleColor.Green);
                ConsoleUi.WaitForKey();
            }
            else if (input == "ej" && watchlist.Count > 0)
            {
                string path = UserProfileStore.ExportFilmsToJson(watchlist, "watchlist-export.json");
                ConsoleUi.WriteColored($"  ✅ Exported watchlist JSON to {path}", ConsoleColor.Green);
                ConsoleUi.WaitForKey();
            }
            else if (int.TryParse(input, out int idx) && idx >= 1 && idx <= watchlist.Count)
            {
                await ShowFilmDetailsAsync(watchlist[idx - 1]);
            }
        }
    }

    // =========================================================================
    // [9] CATALOG ANALYTICS, PLOT TWINS & SIMD BENCHMARK
    // =========================================================================
    private async Task RunAnalyticsAndEngineStudioAsync()
    {
        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "📊 CATALOG ANALYTICS, PLOT TWINS & ENGINE HEALTH",
                $"Vector Space: {_index.Count:N0} × {_index.VectorDimensions}D float32 ({(_index.Count * _index.VectorDimensions * 4) / 1024.0:F1} KB in RAM)");

            var films = _index.Items.Select(i => i.Film).ToList();

            // Rating distribution chart
            var byRating = films
                .GroupBy(f => string.IsNullOrWhiteSpace(f.rating) ? "Unrated" : f.rating!)
                .Select(g => (Label: g.Key, Count: g.Count()))
                .OrderByDescending(x => x.Count);
            ConsoleUi.PrintHorizontalChart("Rating Distribution", byRating, ConsoleColor.Cyan);

            // Genre distribution (if Sakila categories loaded)
            var byGenre = films
                .SelectMany(f => f.Categories)
                .GroupBy(c => c)
                .Select(g => (Label: g.Key, Count: g.Count()))
                .OrderByDescending(x => x.Count)
                .Take(8)
                .ToList();
            if (byGenre.Count > 0)
            {
                ConsoleUi.PrintHorizontalChart("Top Categories / Genres", byGenre, ConsoleColor.Magenta);
            }

            // Runtime stats
            var lengths = films.Where(f => f.length.HasValue).Select(f => (int)f.length!.Value).ToList();
            if (lengths.Count > 0)
            {
                ConsoleUi.WriteColored(
                    $"\n  🕒 Runtime: Avg {lengths.Average():F0} min · Shortest {lengths.Min()} min · Longest {lengths.Max()} min",
                    ConsoleColor.Gray);
            }

            ConsoleUi.WriteColored("\n  Actions:", ConsoleColor.Yellow);
            ConsoleUi.WriteColored("    [1] 👯 Detect Nearest Plot Twins (Highest Pairwise Cosine Similarity)", ConsoleColor.White);
            ConsoleUi.WriteColored("    [2] ⚡ Run SIMD TensorPrimitives Throughput Benchmark", ConsoleColor.White);
            if (!_isDemoMode && _db is not null)
            {
                ConsoleUi.WriteColored("    [3] 🔄 Re-Embed Entire Catalog with Rich Metadata (Title+Genres+Cast+Plot)", ConsoleColor.White);
            }
            ConsoleUi.WriteColored("    [Enter] Back to Main Menu", ConsoleColor.DarkGray);

            Console.Write("\n  ✨ Action: ");
            string? choice = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(choice)) return;

            if (choice == "1")
            {
                var sw = Stopwatch.StartNew();
                var pairs = SemanticAnalytics.FindClosestPairs(_index, topK: 8);
                sw.Stop();

                ConsoleUi.PrintSectionHeader("👯 NEAREST PLOT TWINS IN CATALOG", $"Scanned {_index.Count * (_index.Count - 1) / 2:N0} vector pairs in {sw.Elapsed.TotalMilliseconds:F1} ms");
                for (int i = 0; i < pairs.Count; i++)
                {
                    var pair = pairs[i];
                    Console.Write($"  [{i + 1}] ");
                    ConsoleUi.WriteColored($"{pair.Similarity:P1}", ConsoleColor.Green, newline: false);
                    Console.WriteLine($"  {pair.FilmA.title}  ⟷  {pair.FilmB.title}");
                }
                ConsoleUi.WaitForKey();
            }
            else if (choice == "2")
            {
                var (qps, avgMs, scanned) = SemanticAnalytics.RunSimdBenchmark(_index, iterations: 400);
                ConsoleUi.PrintSectionHeader("⚡ SIMD VECTOR SEARCH BENCHMARK", "System.Numerics.Tensors.TensorPrimitives.Dot (Hardware-Accelerated)");
                ConsoleUi.WriteColored($"  • Vectors scanned:  {scanned:N0}", ConsoleColor.Cyan);
                ConsoleUi.WriteColored($"  • Avg scan latency: {avgMs:F4} ms per full-catalog query", ConsoleColor.Green);
                ConsoleUi.WriteColored($"  • Throughput:       {qps:N0} full-catalog vector searches / sec", ConsoleColor.Yellow);
                ConsoleUi.WriteColored($"  • Query cache hits: {_embedder.CacheHits} / {_embedder.TotalQueries} queries", ConsoleColor.Gray);
                ConsoleUi.WaitForKey();
            }
            else if (choice == "3" && !_isDemoMode && _db is not null)
            {
                Console.Write("  ⚠️ Re-embed ALL films with enriched metadata? This may take a moment. (y/N): ");
                if (Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true)
                {
                    int updated = await _embedder.GenerateMissingFilmEmbeddingsAsync(
                        _db,
                        includeRichMetadata: true,
                        forceReembedAll: true,
                        onProgress: (done, total, title) =>
                        {
                            double pct = (double)done / total;
                            Console.Write($"\r  🧠 Re-embedding: [{new string('█', (int)(pct * 20)).PadRight(20, '░')}] {pct:P0} | {ConsoleUi.Truncate(title, 28),-28}");
                        });

                    Console.WriteLine();
                    var refreshed = _db.Films.Where(f => f.embeddings != null).ToList();
                    await _db.EnrichFilmMetadataAsync(refreshed);
                    _index.Build(refreshed);
                    _cachedClusters = null;
                    ConsoleUi.WriteColored($"  ✅ Re-embedded {updated:N0} films and rebuilt in-memory hybrid index!", ConsoleColor.Green);
                    ConsoleUi.WaitForKey();
                }
            }
        }
    }

    // =========================================================================
    // SHARED RESULT BROWSER & INTERACTIVE FILM DETAIL CARD
    // =========================================================================
    private async Task BrowseResultsAsync(string heading, string subtitle, List<SearchResult> results)
    {
        if (results.Count == 0)
        {
            ConsoleUi.WriteColored("\n  ❌ No matching movies found. Try broadening your query or relaxing filters.", ConsoleColor.Yellow);
            ConsoleUi.WaitForKey();
            return;
        }

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(heading, subtitle);

            for (int i = 0; i < results.Count; i++)
            {
                var r = results[i];
                var f = r.Film;
                string badges = BuildStatusBadges(f.film_id);

                Console.Write($"  [{i + 1,2}] ");
                ConsoleUi.WriteColored(ConsoleUi.RenderScoreBar(r.FinalScore, 10), ConsoleUi.GetScoreColor(r.FinalScore), newline: false);
                Console.Write("  ");
                ConsoleUi.WriteColored(f.title, i == 0 ? ConsoleColor.Green : ConsoleColor.Yellow, newline: false);
                ConsoleUi.WriteColored($" ({f.rating ?? "N/A"}, {f.length ?? 0}m, ${f.rental_rate ?? 0:F2}){badges}", ConsoleColor.Gray);

                string meta = f.Categories.Count > 0 ? $"[{string.Join("/", f.Categories)}] " : "";
                ConsoleUi.WriteColored($"       {meta}{r.Reason}", ConsoleColor.DarkGray);
            }

            ConsoleUi.WriteColored("\n  Commands: [#] Inspect Movie  |  [E] Export Results to Markdown  |  [Enter] Back", ConsoleColor.DarkCyan);
            Console.Write("  💡 Choice: ");
            string? input = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (input == "e")
            {
                string path = UserProfileStore.ExportFilmsToMarkdown(heading, results.Select(r => r.Film), "search-results.md");
                ConsoleUi.WriteColored($"  ✅ Exported to {path}", ConsoleColor.Green);
                ConsoleUi.WaitForKey();
                continue;
            }

            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= results.Count)
            {
                await ShowFilmDetailsAsync(results[idx - 1].Film);
            }
        }
    }

    private async Task ShowFilmDetailsAsync(Film film)
    {
        while (true)
        {
            ConsoleUi.SafeClear();
            string badges = BuildStatusBadges(film.film_id);

            ConsoleUi.WriteColored("\n" + new string('█', 72), ConsoleColor.Yellow);
            ConsoleUi.WriteColored($"  🎬 {film.title.ToUpperInvariant()} ({film.release_year ?? "N/A"}){badges}", ConsoleColor.Yellow);
            ConsoleUi.WriteColored(new string('█', 72), ConsoleColor.Yellow);

            Console.WriteLine();
            ConsoleUi.WriteColored(
                $"  ⭐ Rating: {film.rating ?? "N/A"}   |   🕒 Runtime: {film.length ?? 0} min   |   " +
                $"💰 Rental: ${film.rental_rate ?? 0:F2}   |   🔄 Replace: ${film.replacement_cost ?? 0:F2}",
                ConsoleColor.White);

            if (film.Categories.Count > 0 || !string.IsNullOrWhiteSpace(film.Language))
            {
                string genres = film.Categories.Count > 0 ? string.Join(", ", film.Categories) : "—";
                ConsoleUi.WriteColored($"  🏷️  Genres: {genres}   |   🗣️ Language: {film.Language ?? "N/A"}", ConsoleColor.Cyan);
            }

            if (film.Actors.Count > 0)
            {
                ConsoleUi.WriteColored($"  🎭 Cast:   {string.Join(", ", film.Actors.Take(8))}", ConsoleColor.Gray);
            }

            ConsoleUi.WriteColored("\n  📖 PLOT SUMMARY:", ConsoleColor.Cyan);
            ConsoleUi.WriteWrapped(film.description ?? "No description available.", indent: 4, color: ConsoleColor.White);

            if (!string.IsNullOrWhiteSpace(film.special_features))
            {
                ConsoleUi.WriteColored("\n  ✨ SPECIAL FEATURES:", ConsoleColor.Magenta);
                ConsoleUi.WriteColored($"    {film.special_features}", ConsoleColor.Gray);
            }

            bool isLiked = _profileStore.Profile.LikedFilmIds.Contains(film.film_id);
            bool isDisliked = _profileStore.Profile.DislikedFilmIds.Contains(film.film_id);
            bool isWatchlisted = _profileStore.Profile.WatchlistFilmIds.Contains(film.film_id);

            ConsoleUi.WriteColored("\n  ──────────────────────────────────────────────────────────────────────", ConsoleColor.DarkCyan);
            ConsoleUi.WriteColored(
                $"  [L] {(isLiked ? "Unlike" : "Like 👍")}   " +
                $"[D] {(isDisliked ? "Clear 👎" : "Dislike 👎")}   " +
                $"[W] {(isWatchlisted ? "Remove Watchlist" : "Save Watchlist 🔖")}",
                ConsoleColor.Yellow);
            ConsoleUi.WriteColored(
                "  [S] More Like This   [O] Semantic Opposite   [B] Bridge From Here   [Enter] Back",
                ConsoleColor.Cyan);

            Console.Write("\n  ✨ Action: ");
            string? action = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(action)) return;

            switch (action)
            {
                case "l":
                    _profileStore.ToggleLike(film.film_id);
                    break;
                case "d":
                    _profileStore.ToggleDislike(film.film_id);
                    break;
                case "w":
                    _profileStore.ToggleWatchlist(film.film_id);
                    break;
                case "s":
                    var similar = _index.FindSimilarToFilm(film.film_id, topK: 8, findOpposite: false);
                    await BrowseResultsAsync($"MORE LIKE \"{film.title}\"", "Instant 0ms cosine similarity in embedding space", similar);
                    break;
                case "o":
                    var opposite = _index.FindSimilarToFilm(film.film_id, topK: 6, findOpposite: true);
                    await BrowseResultsAsync($"SEMANTIC OPPOSITES OF \"{film.title}\"", "Lowest cosine similarity across the catalog", opposite);
                    break;
                case "b":
                    await RunSemanticBridgeStudioAsync(preselectedStart: film);
                    break;
            }
        }
    }

    private Film? PickFilmInteractive(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? query = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(query)) return null;

            var matches = _index.FindFilmsByTitle(query, limit: 8);
            if (matches.Count == 0)
            {
                ConsoleUi.WriteColored("  ⚠️ No movie titles matched. Try another keyword.", ConsoleColor.Yellow);
                continue;
            }

            if (matches.Count == 1)
            {
                ConsoleUi.WriteColored($"  ✓ Selected: {matches[0].Film.title}", ConsoleColor.Green);
                return matches[0].Film;
            }

            for (int i = 0; i < matches.Count; i++)
            {
                Console.WriteLine($"    [{i + 1}] {matches[i].Film.title} ({matches[i].Film.rating ?? "N/A"}, {matches[i].Film.length ?? 0}m)");
            }

            Console.Write("  Select # (or Enter to re-search): ");
            if (int.TryParse(Console.ReadLine()?.Trim(), out int idx) && idx >= 1 && idx <= matches.Count)
            {
                return matches[idx - 1].Film;
            }
        }
    }

    private string BuildStatusBadges(int filmId)
    {
        var badges = new List<string>();
        if (_profileStore.Profile.LikedFilmIds.Contains(filmId)) badges.Add("👍");
        if (_profileStore.Profile.DislikedFilmIds.Contains(filmId)) badges.Add("👎");
        if (_profileStore.Profile.WatchlistFilmIds.Contains(filmId)) badges.Add("🔖");
        return badges.Count > 0 ? " " + string.Join("", badges) : "";
    }

    private List<Film> ResolveFilms(IEnumerable<int> ids)
    {
        var list = new List<Film>();
        foreach (int id in ids)
        {
            if (_index.TryGetById(id, out var indexed))
                list.Add(indexed.Film);
        }
        return list;
    }
}
