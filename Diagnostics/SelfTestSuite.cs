using VectorLLM.AI;
using VectorLLM.Models;
using VectorLLM.Services;
using VectorLLM.UI;

namespace VectorLLM.Diagnostics;

/// <summary>
/// Deterministic self-verification suite (--verify) exercising all vector math,
/// hybrid retrieval, clustering, PCA, vector algebra, taste profiling, and RAG steering.
/// </summary>
public static class SelfTestSuite
{
    public static async Task<int> RunAllAsync()
    {
        ConsoleUi.PrintSectionHeader("🧪 AI MOVIE DISCOVERY STUDIO — SELF-VERIFICATION SUITE");

        int passed = 0;
        int failed = 0;

        async Task RunTest(string name, Func<Task> test)
        {
            try
            {
                await test();
                ConsoleUi.WriteColored($"  ✅ PASS  {name}", ConsoleColor.Green);
                passed++;
            }
            catch (Exception ex)
            {
                ConsoleUi.WriteColored($"  ❌ FAIL  {name}: {ex.Message}", ConsoleColor.Red);
                failed++;
            }
        }

        await using var embedder = new EmbeddingEngine(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var catalog = DemoCatalogProvider.CreateCatalog(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var index = new FilmVectorIndex();
        index.Build(catalog);

        await RunTest("VectorMath SIMD normalization, encode/decode, cosine & 2D PCA", () =>
        {
            var raw = new float[] { 3f, 4f, 0f, 0f };
            var norm = VectorMath.Normalize(raw);
            Assert(MathF.Abs(VectorMath.Dot(norm, norm) - 1f) < 1e-4f, "Vector should be unit length.");

            var encoded = VectorMath.Encode(norm);
            var decoded = VectorMath.DecodeAndNormalize(encoded);
            Assert(MathF.Abs(VectorMath.CosineSimilarity(norm, decoded) - 1f) < 1e-4f, "Encode/decode round-trip mismatch.");

            var pts = VectorMath.ProjectTo2DPca(index.Items.Select(i => i.NormalizedVector).ToList());
            Assert(pts.Length == index.Count, "PCA should output one 2D point per film.");
            Assert(pts.All(p => p.X >= -1.01f && p.X <= 1.01f && p.Y >= -1.01f && p.Y <= 1.01f), "PCA coords out of bounds.");
            Assert(pts.Select(p => p.X).Distinct().Count() > 5, "PCA X spread collapsed.");
            return Task.CompletedTask;
        });

        await RunTest("QueryFilterParser inline tokens & natural-language filters", () =>
        {
            var parsed = QueryFilterParser.Parse(
                "space adventure under 115 minutes rating:PG-13 price<=3.50 mmr:on",
                new SearchFilter());

            Assert(parsed.EffectiveFilter.Rating == "PG-13", $"Expected PG-13, got {parsed.EffectiveFilter.Rating}");
            Assert(parsed.EffectiveFilter.MaxLength == 115, $"Expected MaxLength 115, got {parsed.EffectiveFilter.MaxLength}");
            Assert(parsed.EffectiveFilter.MaxRentalRate == 3.50m, $"Expected MaxRentalRate 3.50, got {parsed.EffectiveFilter.MaxRentalRate}");
            Assert(parsed.EffectiveFilter.UseMmrDiversity, "Expected MMR enabled.");
            Assert(parsed.CleanSemanticQuery.Contains("space adventure", StringComparison.OrdinalIgnoreCase), "Semantic query lost core terms.");
            return Task.CompletedTask;
        });

        await RunTest("Hybrid RRF Search + Structured Filtering + MMR Diversity", async () =>
        {
            var filter = new SearchFilter { Mode = SearchMode.Hybrid, MaxLength = 120, Rating = "PG-13", TopK = 5 };
            var qVec = await embedder.EmbedNormalizedAsync("astronaut starship mars love");
            var hits = index.Search("astronaut starship mars love", qVec, filter);

            Assert(hits.Count > 0, "Hybrid search returned 0 results.");
            Assert(hits.All(h => h.Film.rating == "PG-13" && h.Film.length <= 120), "Filter constraints violated.");
            Assert(hits[0].Film.title == "COSMIC ROMANCE", $"Expected COSMIC ROMANCE first, got {hits[0].Film.title}");

            // Query cache hit check
            long beforeHits = embedder.CacheHits;
            _ = await embedder.EmbedNormalizedAsync("astronaut starship mars love");
            Assert(embedder.CacheHits == beforeHits + 1, "Embedding query cache did not register a hit.");

            // MMR diversity test
            var mmrFilter = new SearchFilter { Mode = SearchMode.Hybrid, UseMmrDiversity = true, TopK = 5 };
            var mmrHits = index.Search("adventure", await embedder.EmbedNormalizedAsync("adventure"), mmrFilter);
            Assert(mmrHits.Count == 5, "MMR search should return TopK items.");
        });

        await RunTest("Vector Algebra Studio ('STARSHIP HORIZON + romance - horror')", async () =>
        {
            Assert(index.TryGetById(1, out var starship), "STARSHIP HORIZON not found.");
            var romanceVec = await embedder.EmbedNormalizedAsync("romantic love couple");
            var horrorVec = await embedder.EmbedNormalizedAsync("horror ghost vampire nightmare");

            var results = SemanticAnalytics.SolveVectorEquation(index, [
                new VectorAlgebraTerm { Label = starship.Film.title, Weight = 1.0f, NormalizedVector = starship.NormalizedVector, SourceFilmId = starship.Film.film_id },
                new VectorAlgebraTerm { Label = "romance", Weight = 1.0f, NormalizedVector = romanceVec },
                new VectorAlgebraTerm { Label = "horror", Weight = -0.8f, NormalizedVector = horrorVec }
            ], topK: 5);

            Assert(results.Count > 0, "Vector algebra returned no results.");
            Assert(results.All(r => r.Film.film_id != 1), "Source film should be excluded from algebra results.");
            Assert(results[0].Film.title == "COSMIC ROMANCE", $"Expected COSMIC ROMANCE, got {results[0].Film.title}");
        });

        await RunTest("Group Movie Night Max-Min Fairness Blender", async () =>
        {
            var p1 = await embedder.EmbedNormalizedAsync("space starship astronaut galaxy");
            var p2 = await embedder.EmbedNormalizedAsync("romantic love couple wedding");

            var picks = SemanticAnalytics.FindFairGroupMatches(index, [
                ("Alex", p1),
                ("Sam", p2)
            ], topK: 5);

            Assert(picks.Count > 0, "Group matcher returned 0 picks.");
            Assert(picks[0].Film.title == "COSMIC ROMANCE", $"Expected fair compromise COSMIC ROMANCE, got {picks[0].Film.title}");
            Assert(picks[0].MinParticipantScore > 0.25f, "Fairness floor score unexpectedly low.");
        });

        await RunTest("Semantic Movie Bridge (Multi-Hop Interpolation)", () =>
        {
            // Bridge from STARSHIP HORIZON (1) to PARIS IN AUTUMN (4)
            var bridge = SemanticAnalytics.BuildSemanticBridge(index, startFilmId: 1, endFilmId: 4, intermediateSteps: 3);
            Assert(bridge.Count == 5, $"Expected 5 total bridge nodes, got {bridge.Count}");
            Assert(bridge[0].Film.film_id == 1 && bridge[^1].Film.film_id == 4, "Bridge endpoints mismatch.");
            Assert(bridge.Select(b => b.Film.film_id).Distinct().Count() == 5, "Bridge nodes must be unique.");
            return Task.CompletedTask;
        });

        await RunTest("Rocchio Personal Taste Recommender & Serendipity Mode", () =>
        {
            var profile = new UserProfile
            {
                LikedFilmIds = [1, 2],      // Sci-Fi likes
                DislikedFilmIds = [9, 10]   // Horror dislikes
            };

            var recs = SemanticAnalytics.RecommendForUser(index, profile, topK: 5, serendipityMode: false);
            Assert(recs.Count == 5, "Expected 5 personalized recommendations.");
            Assert(recs.All(r => !profile.LikedFilmIds.Contains(r.Film.film_id) && !profile.DislikedFilmIds.Contains(r.Film.film_id)), "Excluded films appeared in recs.");
            Assert(recs.Take(2).Any(r => r.Film.Categories.Contains("Sci-Fi")), "Top personalized recs should reflect Sci-Fi taste.");

            var serendipity = SemanticAnalytics.RecommendForUser(index, profile, topK: 4, serendipityMode: true);
            Assert(serendipity.Count > 0 && serendipity.All(s => s.IsSerendipityPick), "Serendipity recommendations failed.");
            return Task.CompletedTask;
        });

        await RunTest("Spherical K-Means++ Clustering, TF-IDF Labeling & Galaxy Map", () =>
        {
            var clusters = SemanticAnalytics.DiscoverClusters(index, requestedK: 6);
            Assert(clusters.Count >= 4, $"Expected at least 4 non-empty clusters, got {clusters.Count}");
            Assert(clusters.Sum(c => c.Members.Count) == index.Count, "All films must belong to exactly one cluster.");
            Assert(clusters.All(c => !string.IsNullOrWhiteSpace(c.Label)), "Every cluster must have an auto-generated label.");

            var galaxy = SemanticAnalytics.ProjectGalaxy(clusters);
            Assert(galaxy.Count == index.Count, "Galaxy projection count mismatch.");
            return Task.CompletedTask;
        });

        await RunTest("Plot Twin Detector & SIMD Throughput Benchmark", () =>
        {
            var twins = SemanticAnalytics.FindClosestPairs(index, topK: 5);
            Assert(twins.Count == 5, "Expected 5 plot twin pairs.");
            Assert(twins[0].Similarity >= twins[^1].Similarity, "Twins must be sorted descending.");

            var (qps, avgMs, scanned) = SemanticAnalytics.RunSimdBenchmark(index, iterations: 100);
            Assert(qps > 100 && avgMs >= 0 && scanned == index.Count * 100, "Benchmark sanity check failed.");
            return Task.CompletedTask;
        });

        await RunTest("Multi-Turn RAG Concierge Vector Steering & Refinements", async () =>
        {
            var profile = new UserProfile();
            var offlineSettings = new AiSettings { Provider = "Offline" };
            var concierge = new RagConcierge(index, embedder, profile, offlineSettings);

            var turn1 = await concierge.SendMessageAsync("spooky haunted ghost movie");
            Assert(turn1.GroundedFilms.Count > 0, "Turn 1 should ground films.");
            Assert(turn1.GroundedFilms.Any(f => f.Film.title.Contains("HAUNTED") || f.Film.title.Contains("GHOST")), "Turn 1 should retrieve ghost/horror films.");

            var turn2 = await concierge.SendMessageAsync("more comedy and shorter");
            Assert(turn2.GroundedFilms.Count > 0, "Turn 2 should retrieve refined films.");
            Assert(turn2.ActiveSteeringNotes.Count > 0, "Turn 2 should record steering notes.");
            Assert(turn2.GroundedFilms.Take(2).Any(f => f.Film.title == "GHOSTLY GIGGLES"), "Expected GHOSTLY GIGGLES after steering ghost -> more comedy + shorter.");

            concierge.ResetConversation();
            Assert(concierge.LastResults.Count == 0, "Reset should clear last results.");
        });

        await RunTest("UserProfileStore Persistence & Markdown/JSON Exports", () =>
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"vectorllm_test_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                string profilePath = Path.Combine(tempDir, "profile.json");
                var store = new UserProfileStore(profilePath);
                store.ToggleLike(1);
                store.ToggleWatchlist(6);
                store.RecordSearch("space romance", SearchMode.Hybrid, 5, "COSMIC ROMANCE");

                var reloaded = new UserProfileStore(profilePath);
                Assert(reloaded.Profile.LikedFilmIds.Contains(1), "Liked film did not persist.");
                Assert(reloaded.Profile.WatchlistFilmIds.Contains(6), "Watchlist film did not persist.");
                Assert(reloaded.Profile.SearchHistory.Count == 1, "Search history did not persist.");

                string mdPath = UserProfileStore.ExportFilmsToMarkdown("Test Export", catalog.Take(2), Path.Combine(tempDir, "out.md"));
                string jsonPath = UserProfileStore.ExportFilmsToJson(catalog.Take(2), Path.Combine(tempDir, "out.json"));
                Assert(File.ReadAllText(mdPath).Contains("STARSHIP HORIZON"), "Markdown export missing title.");
                Assert(File.ReadAllText(jsonPath).Contains("NEBULA DRIFTER"), "JSON export missing title.");
            }
            finally
            {
                Directory.Delete(tempDir, recursive: true);
            }
            return Task.CompletedTask;
        });

        await RunTest("Unified MovieStudioEngine Service Layer (Search, Algebra, Group, Bridge, Exports)", async () =>
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"vectorllm_engine_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                await using var engine = new MovieStudioEngine();
                var init = engine.InitializeDemo(
                    profilePath: Path.Combine(tempDir, "profile.json"),
                    aiSettings: new AiSettings { Provider = "Offline" });

                Assert(init.IsDemoMode && init.IndexedCount == 24, "Engine demo init failed.");

                var searchRes = await engine.SearchAsync("space adventure under 120 minutes rating:PG-13");
                Assert(searchRes.Results.Count > 0 && searchRes.ParsedQuery.ExtractedHints.Count >= 2, "Engine search failed.");

                var algRes = await engine.SolveVectorAlgebraEquationAsync("STARSHIP HORIZON + romance - horror", topK: 4);
                Assert(algRes.Operands.Count == 3 && algRes.Results.Count > 0, "Engine vector algebra failed.");

                var groupRes = await engine.BlendGroupAsync([
                    new GroupParticipantSpec { Name = "Alex", Preference = "space starship astronaut" },
                    new GroupParticipantSpec { Name = "Sam", Preference = "romantic love wedding" }
                ], topK: 3);
                Assert(groupRes.Picks.Count == 3 && groupRes.Picks[0].Film.title == "COSMIC ROMANCE", "Engine group blend failed.");

                var bridgeRes = engine.BuildSemanticBridge(1, 4, 3);
                Assert(bridgeRes is not null && bridgeRes.Steps.Count == 5, "Engine bridge failed.");

                var toggle = engine.ToggleWatchlist(1);
                Assert(toggle.IsWatchlisted, "Engine watchlist toggle failed.");
                var export = engine.ExportWatchlist("markdown");
                Assert(export.Content.Length > 0 && export.FileName.EndsWith(".md"), "Engine export failed.");
            }
            finally
            {
                Directory.Delete(tempDir, recursive: true);
            }
        });

        Console.WriteLine();
        ConsoleUi.WriteColored($"  ══════════════════════════════════════════════════════════════════", ConsoleColor.DarkCyan);
        ConsoleUi.WriteColored(
            $"  SUMMARY: {passed} passed, {failed} failed",
            failed == 0 ? ConsoleColor.Green : ConsoleColor.Red);
        ConsoleUi.WriteColored($"  ══════════════════════════════════════════════════════════════════\n", ConsoleColor.DarkCyan);

        return failed == 0 ? 0 : 1;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
