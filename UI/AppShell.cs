using VectorLLM.Models;
using VectorLLM.Services;

namespace VectorLLM.UI;

/// <summary>
/// Interactive terminal studio delegating all search, AI, discovery, profile,
/// analytics, and export logic to the shared <see cref="IMovieStudioEngine"/>.
/// </summary>
public sealed class AppShell
{
    private const string ConsoleSessionId = "console";
    private readonly IMovieStudioEngine _engine;
    private readonly SearchFilter _defaultFilter;

    public AppShell(IMovieStudioEngine engine)
    {
        _engine = engine;
        _defaultFilter = new SearchFilter
        {
            TopK = Math.Clamp(engine.AiSettings.DefaultTopK, 3, 20),
            Mode = SearchMode.Hybrid
        };
    }

    public async Task RunAsync()
    {
        bool exit = false;
        while (!exit)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintBanner(_engine.ModeDescription);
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
                case "1": await RunHybridSearchStudioAsync(); break;
                case "2": await RunConciergeStudioAsync(); break;
                case "3": await RunVectorAlgebraStudioAsync(); break;
                case "4": await RunGroupMovieNightStudioAsync(); break;
                case "5": await RunSemanticBridgeStudioAsync(); break;
                case "6": await RunForYouStudioAsync(); break;
                case "7": await RunClusterGalaxyStudioAsync(); break;
                case "8": await RunProfileStudioAsync(); break;
                case "9": await RunAnalyticsAndEngineStudioAsync(); break;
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
        var stats = _engine.GetEngineStats();
        Console.WriteLine();
        ConsoleUi.WriteColored(
            $"  📊 Indexed: {stats.FilmCount:N0} films ({stats.VectorDimensions}D)  |  " +
            $"👍 {stats.LikedCount}  👎 {stats.DislikedCount}  🔖 {stats.WatchlistCount}  |  " +
            $"⚡ Cache: {stats.QueryCacheCount} queries",
            ConsoleColor.DarkGray);
        ConsoleUi.WriteColored($"  🤖 Concierge: {stats.ConciergeProvider}", ConsoleColor.DarkGray);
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

            var execution = await _engine.SearchAsync(input, filter, recordHistory: true);
            var parsed = execution.ParsedQuery;

            string subtitle = $"Query: \"{parsed.CleanSemanticQuery}\" · {parsed.EffectiveFilter.Mode} · {execution.ElapsedMs:F1} ms";
            if (parsed.ExtractedHints.Count > 0)
                subtitle += $" · Auto-filters: {string.Join(", ", parsed.ExtractedHints)}";

            await BrowseResultsAsync($"SEARCH RESULTS ({execution.Results.Count})", subtitle, execution.Results);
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
        var conciergeStatus = _engine.GetConciergeStatus();

        ConsoleUi.SafeClear();
        ConsoleUi.PrintSectionHeader(
            "🤖 AI MOVIE CONCIERGE (RAG CHAT)",
            conciergeStatus.ActiveProviderDescription);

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
                await _engine.ResetConciergeSessionAsync(ConsoleSessionId);
                ConsoleUi.WriteColored("  🔄 Conversation memory and vector context reset.\n", ConsoleColor.Yellow);
                continue;
            }

            var lastResults = _engine.GetConciergeLastResults(ConsoleSessionId);
            if (int.TryParse(message, out int pickIdx) && pickIdx >= 1 && pickIdx <= lastResults.Count)
            {
                await ShowFilmDetailsAsync(lastResults[pickIdx - 1].Film);
                continue;
            }

            ConsoleUi.WriteColored("\n  CineMind > ", ConsoleColor.Cyan, newline: false);
            bool streamed = false;
            var response = await _engine.SendConciergeMessageAsync(ConsoleSessionId, message, token =>
            {
                if (!streamed)
                {
                    Console.WriteLine();
                    streamed = true;
                }
                if (conciergeStatus.HasExternalLlm)
                {
                    Console.Write(token);
                }
            });

            if (!conciergeStatus.HasExternalLlm || !response.UsedExternalLlm)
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

        var execution = await _engine.SolveVectorAlgebraEquationAsync(equation, topK: 8);
        if (execution.Operands.Count == 0)
        {
            ConsoleUi.WriteColored("  ⚠️ Could not parse equation terms.", ConsoleColor.Red);
            ConsoleUi.WaitForKey();
            return;
        }

        ConsoleUi.WriteColored("\n  🔬 Resolving vector operands:", ConsoleColor.Yellow);
        foreach (var op in execution.Operands)
        {
            string signStr = op.Weight >= 0 ? "+" : "-";
            string kind = op.IsFilm ? "[FILM]   " : "[CONCEPT]";
            var color = op.IsFilm
                ? (op.Weight >= 0 ? ConsoleColor.Green : ConsoleColor.Red)
                : (op.Weight >= 0 ? ConsoleColor.Cyan : ConsoleColor.Magenta);
            ConsoleUi.WriteColored($"    {signStr} {kind} {op.Label}", color);
        }

        await BrowseResultsAsync("VECTOR EQUATION RESULTS", $"Equation: {execution.EquationSummary}", execution.Results);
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

        var participants = new List<GroupParticipantSpec>();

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

            participants.Add(new GroupParticipantSpec { Name = name, Preference = pref });
            ConsoleUi.WriteColored($"     ✓ Added {name}'s preference.", ConsoleColor.Green);
        }

        var blended = await _engine.BlendGroupAsync(participants, topK: 6);
        if (blended.Picks.Count == 0) return;

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🍿 FAIR GROUP MOVIE NIGHT PICKS",
                $"Balanced across: {string.Join(", ", blended.Participants)}");

            for (int i = 0; i < blended.Picks.Count; i++)
            {
                var g = blended.Picks[i];
                Console.Write($"  [{i + 1}] ");
                ConsoleUi.WriteColored(g.Film.title, i == 0 ? ConsoleColor.Green : ConsoleColor.Yellow, newline: false);
                ConsoleUi.WriteColored($" ({g.Film.rating ?? "N/A"}, {g.Film.length ?? 0}m)  Fairness: {g.FairnessScore:P1}  (Avg {g.AverageScore:P0} · Floor {g.MinParticipantScore:P0})", ConsoleColor.Cyan);

                string breakdown = string.Join("  |  ", g.ParticipantScores.Select(ps => $"{ps.Participant}: {ps.Score:P0}"));
                ConsoleUi.WriteColored($"      └─ {breakdown}", ConsoleColor.Gray);
            }

            Console.Write("\n  💡 Enter movie # for details, or press Enter to return: ");
            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= blended.Picks.Count)
            {
                await ShowFilmDetailsAsync(blended.Picks[idx - 1].Film);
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

        var result = _engine.BuildSemanticBridge(startFilm.film_id, endFilm.film_id, steps);
        if (result is null) return;

        while (true)
        {
            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                $"🌉 SEMANTIC BRIDGE: {result.StartFilm.title} → {result.EndFilm.title}",
                "Watch plot themes smoothly morph across embedding space");

            for (int i = 0; i < result.Steps.Count; i++)
            {
                var step = result.Steps[i];
                string badge = i == 0 ? "START" : i == result.Steps.Count - 1 ? "GOAL " : $"HOP {i}";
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

            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= result.Steps.Count)
            {
                await ShowFilmDetailsAsync(result.Steps[idx - 1].Film);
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

            var profile = _engine.GetProfileSnapshot();
            if (profile.LikedFilmIds.Count == 0)
            {
                ConsoleUi.WriteColored("  You haven't liked any movies yet!", ConsoleColor.Yellow);
                ConsoleUi.WriteColored("  Like 1-3 movies (press [L] on any movie detail card) or pick one right now to seed your Taste Vector.\n", ConsoleColor.Gray);

                Console.Write("  ✨ Pick a movie you like now? (y/N): ");
                if (Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var picked = PickFilmInteractive("  🔎 Search a movie title to like: ");
                    if (picked is not null)
                    {
                        _engine.ToggleLike(picked.film_id);
                        continue;
                    }
                }
                return;
            }

            var recs = _engine.GetRecommendations(topK: 8, serendipityMode: serendipity);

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
        int clusterCount = _engine.GetRecommendedClusterCount();

        while (true)
        {
            var snapshot = _engine.GetClustersAndGalaxy(clusterCount);

            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🌌 AI TOPIC CLUSTERS & SEMANTIC GALAXY",
                "Unsupervised K-Means++ clustering with automatic TF-IDF labeling + 2D PCA map");

            ConsoleUi.RenderAsciiGalaxyMap(snapshot.GalaxyPoints, snapshot.Clusters);

            ConsoleUi.WriteColored("\n  Commands: [1-N] Explore Cluster  |  [K] Change Cluster Count  |  [Enter] Back", ConsoleColor.DarkCyan);
            Console.Write("  ✨ Choice: ");
            string? input = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (input == "k")
            {
                Console.Write("  Enter number of clusters (3-10): ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int newK))
                {
                    clusterCount = Math.Clamp(newK, 3, Math.Min(10, _engine.Index.Count));
                }
                continue;
            }

            if (int.TryParse(input, out int cIdx) && cIdx >= 1 && cIdx <= snapshot.Clusters.Count)
            {
                var detail = _engine.GetClusterMembers(cIdx - 1, clusterCount, limit: 15);
                if (detail is not null)
                {
                    await BrowseResultsAsync(
                        $"CLUSTER #{cIdx}: {detail.Cluster.Label}",
                        $"{detail.Cluster.Members.Count} movies · Cohesion {detail.Cluster.Cohesion:P1} · Top terms: {string.Join(", ", detail.Cluster.TopKeywords)}",
                        detail.Members);
                }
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
            var resolved = _engine.GetResolvedProfile();
            var watchlist = resolved.WatchlistFilms;
            var liked = resolved.LikedFilms;
            var disliked = resolved.DislikedFilms;

            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "🔖 WATCHLIST, TASTE PROFILE & HISTORY",
                $"Watchlist: {watchlist.Count}  |  Liked: {liked.Count}  |  Disliked: {disliked.Count}  |  Searches: {resolved.SearchHistory.Count}");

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

            if (resolved.SearchHistory.Count > 0)
            {
                ConsoleUi.WriteColored("\n  🕒 RECENT SEARCHES:", ConsoleColor.Cyan);
                foreach (var h in resolved.SearchHistory.Take(5))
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
                string path = _engine.ExportFilmsToFile("My AI Movie Watchlist", watchlist, "markdown", "watchlist-export.md");
                ConsoleUi.WriteColored($"  ✅ Exported watchlist to {path}", ConsoleColor.Green);
                ConsoleUi.WaitForKey();
            }
            else if (input == "ej" && watchlist.Count > 0)
            {
                string path = _engine.ExportFilmsToFile("My AI Movie Watchlist", watchlist, "json", "watchlist-export.json");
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
            var stats = _engine.GetEngineStats();

            ConsoleUi.SafeClear();
            ConsoleUi.PrintSectionHeader(
                "📊 CATALOG ANALYTICS, PLOT TWINS & ENGINE HEALTH",
                $"Vector Space: {stats.FilmCount:N0} × {stats.VectorDimensions}D float32 ({stats.VectorMemoryKb:F1} KB in RAM)");

            ConsoleUi.PrintHorizontalChart(
                "Rating Distribution",
                stats.RatingDistribution.Select(b => (b.Label, b.Count)),
                ConsoleColor.Cyan);

            if (stats.GenreDistribution.Count > 0)
            {
                ConsoleUi.PrintHorizontalChart(
                    "Top Categories / Genres",
                    stats.GenreDistribution.Take(8).Select(b => (b.Label, b.Count)),
                    ConsoleColor.Magenta);
            }

            if (stats.RuntimeStats is not null)
            {
                ConsoleUi.WriteColored(
                    $"\n  🕒 Runtime: Avg {stats.RuntimeStats.AverageMinutes:F0} min · " +
                    $"Shortest {stats.RuntimeStats.ShortestMinutes} min · Longest {stats.RuntimeStats.LongestMinutes} min",
                    ConsoleColor.Gray);
            }

            ConsoleUi.WriteColored("\n  Actions:", ConsoleColor.Yellow);
            ConsoleUi.WriteColored("    [1] 👯 Detect Nearest Plot Twins (Highest Pairwise Cosine Similarity)", ConsoleColor.White);
            ConsoleUi.WriteColored("    [2] ⚡ Run SIMD TensorPrimitives Throughput Benchmark", ConsoleColor.White);
            if (!stats.IsDemoMode)
            {
                ConsoleUi.WriteColored("    [3] 🔄 Re-Embed Entire Catalog with Rich Metadata (Title+Genres+Cast+Plot)", ConsoleColor.White);
            }
            ConsoleUi.WriteColored("    [Enter] Back to Main Menu", ConsoleColor.DarkGray);

            Console.Write("\n  ✨ Action: ");
            string? choice = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(choice)) return;

            if (choice == "1")
            {
                var twins = _engine.FindPlotTwins(topK: 8);
                ConsoleUi.PrintSectionHeader("👯 NEAREST PLOT TWINS IN CATALOG", $"Scanned {twins.PairsScanned:N0} vector pairs in {twins.ElapsedMs:F1} ms");
                for (int i = 0; i < twins.Pairs.Count; i++)
                {
                    var pair = twins.Pairs[i];
                    Console.Write($"  [{i + 1}] ");
                    ConsoleUi.WriteColored($"{pair.Similarity:P1}", ConsoleColor.Green, newline: false);
                    Console.WriteLine($"  {pair.FilmA.title}  ⟷  {pair.FilmB.title}");
                }
                ConsoleUi.WaitForKey();
            }
            else if (choice == "2")
            {
                var bench = _engine.RunSimdBenchmark(iterations: 400);
                ConsoleUi.PrintSectionHeader("⚡ SIMD VECTOR SEARCH BENCHMARK", "System.Numerics.Tensors.TensorPrimitives.Dot (Hardware-Accelerated)");
                ConsoleUi.WriteColored($"  • Vectors scanned:  {bench.VectorsScanned:N0}", ConsoleColor.Cyan);
                ConsoleUi.WriteColored($"  • Avg scan latency: {bench.AvgLatencyMs:F4} ms per full-catalog query", ConsoleColor.Green);
                ConsoleUi.WriteColored($"  • Throughput:       {bench.QueriesPerSecond:N0} full-catalog vector searches / sec", ConsoleColor.Yellow);
                ConsoleUi.WriteColored($"  • Query cache hits: {bench.QueryCacheHits} / {bench.TotalQueries} queries", ConsoleColor.Gray);
                ConsoleUi.WaitForKey();
            }
            else if (choice == "3" && !stats.IsDemoMode)
            {
                Console.Write("  ⚠️ Re-embed ALL films with enriched metadata? This may take a moment. (y/N): ");
                if (Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var res = await _engine.ReembedCatalogAsync(onProgress: (done, total, title) =>
                    {
                        double pct = (double)done / total;
                        Console.Write($"\r  🧠 Re-embedding: [{new string('█', (int)(pct * 20)).PadRight(20, '░')}] {pct:P0} | {ConsoleUi.Truncate(title, 28),-28}");
                    });
                    Console.WriteLine();
                    ConsoleUi.WriteColored($"  ✅ {res.Message}", ConsoleColor.Green);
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
                string path = _engine.ExportFilmsToFile(heading, results.Select(r => r.Film), "markdown", "search-results.md");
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
            var status = _engine.GetFilmStatus(film.film_id);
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

            ConsoleUi.WriteColored("\n  ──────────────────────────────────────────────────────────────────────", ConsoleColor.DarkCyan);
            ConsoleUi.WriteColored(
                $"  [L] {(status.IsLiked ? "Unlike" : "Like 👍")}   " +
                $"[D] {(status.IsDisliked ? "Clear 👎" : "Dislike 👎")}   " +
                $"[W] {(status.IsWatchlisted ? "Remove Watchlist" : "Save Watchlist 🔖")}",
                ConsoleColor.Yellow);
            ConsoleUi.WriteColored(
                "  [S] More Like This   [O] Semantic Opposite   [B] Bridge From Here   [Enter] Back",
                ConsoleColor.Cyan);

            Console.Write("\n  ✨ Action: ");
            string? action = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(action)) return;

            switch (action)
            {
                case "l": _engine.ToggleLike(film.film_id); break;
                case "d": _engine.ToggleDislike(film.film_id); break;
                case "w": _engine.ToggleWatchlist(film.film_id); break;
                case "s":
                    var similar = _engine.FindSimilarFilms(film.film_id, topK: 8);
                    await BrowseResultsAsync($"MORE LIKE \"{film.title}\"", "Instant 0ms cosine similarity in embedding space", similar);
                    break;
                case "o":
                    var opposite = _engine.FindOppositeFilms(film.film_id, topK: 6);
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

            var matches = _engine.FindFilmsByTitle(query, limit: 8);
            if (matches.Count == 0)
            {
                ConsoleUi.WriteColored("  ⚠️ No movie titles matched. Try another keyword.", ConsoleColor.Yellow);
                continue;
            }

            if (matches.Count == 1)
            {
                ConsoleUi.WriteColored($"  ✓ Selected: {matches[0].title}", ConsoleColor.Green);
                return matches[0];
            }

            for (int i = 0; i < matches.Count; i++)
            {
                Console.WriteLine($"    [{i + 1}] {matches[i].title} ({matches[i].rating ?? "N/A"}, {matches[i].length ?? 0}m)");
            }

            Console.Write("  Select # (or Enter to re-search): ");
            if (int.TryParse(Console.ReadLine()?.Trim(), out int idx) && idx >= 1 && idx <= matches.Count)
            {
                return matches[idx - 1];
            }
        }
    }

    private string BuildStatusBadges(int filmId)
    {
        var s = _engine.GetFilmStatus(filmId);
        var badges = new List<string>();
        if (s.IsLiked) badges.Add("👍");
        if (s.IsDisliked) badges.Add("👎");
        if (s.IsWatchlisted) badges.Add("🔖");
        return badges.Count > 0 ? " " + string.Join("", badges) : "";
    }
}
