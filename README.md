# 🎬 AI Movie Discovery Studio (`vector-llm-search`)

A local-first **.NET 8 Vector + LLM Movie Search & Discovery Studio** built on SQL Server (Sakila), `ElBruno.LocalEmbeddings` (ONNX), hardware-accelerated `System.Numerics.Tensors` SIMD math, and `Microsoft.SemanticKernel` RAG.

## ✨ What's Inside

1. **⚡ High-Performance In-Memory Hybrid Search Engine**
   - Single warm ONNX `EmbeddingEngine` with an in-memory query cache (eliminates reloading the model on every query).
   - **Hybrid Semantic + BM25 Lexical Search** fused with **Reciprocal Rank Fusion (RRF)** and optional **MMR (Maximal Marginal Relevance)** diversity re-ranking.
   - **Smart Natural-Language & Inline Filter Parser**: search with natural phrases or tokens like:
     - `space adventure under 120 minutes rating:PG-13`
     - `funny heist movie price<=2.99 mmr:on`
   - Automatic enrichment from Sakila relational tables (`category`, `actor`, `language`) with graceful fallback when only `film` exists.

2. **🤖 AI Movie Concierge (Multi-Turn RAG Chat)**
   - Powered by **Microsoft Semantic Kernel** supporting **OpenAI**, **Azure OpenAI**, or local **Ollama / LM Studio**.
   - **Zero-API-Key Offline Vector Steering**: even without an LLM configured, refines recommendations conversationally across turns (`"shorter"`, `"cheaper"`, `"more comedy"`, `"less dark"`, `"like #2"`).

3. **🧮 Vector Algebra Studio ("Movie Math")**
   - Compose semantic equations mixing catalog titles and free-text concepts:
     - `ACADEMY DINOSAUR + romantic comedy - horror`

4. **🍿 Group Movie Night Blender (Max-Min Fairness)**
   - Enter 2–5 people's favorite movies or moods and find the fairest crowd-pleasing compromise (`0.60 * min_similarity + 0.40 * avg_similarity`).

5. **🌉 Semantic Movie Bridge ("Six Degrees of Semantic Cinema")**
   - Pick any two movies and watch plot themes morph step-by-step across interpolated waypoints in embedding space.

6. **❤️ Personal Taste Engine & Serendipity ("For You")**
   - Like (`👍`), Dislike (`👎`), and Watchlist (`🔖`) any film — persisted to `user-profile.json`.
   - Computes a **Rocchio Taste Vector** with per-pick explanations (*"Because you liked..."*) plus a **Serendipity / Break My Bubble** mode.

7. **🌌 Unsupervised AI Topic Clusters & 2D PCA Galaxy Map**
   - Runs spherical **K-Means++** directly on your movie embeddings, auto-labels each cluster with TF-IDF keywords + genres, and projects the catalog onto an interactive **2D ASCII Semantic Galaxy Map** via power-iteration PCA.

8. **📊 Catalog Insights, Plot Twins & SIMD Benchmark**
   - Rating & genre distribution bar charts, catalog-wide **Nearest Plot Twin Detector**, live **SIMD throughput benchmark (QPS)**, and one-click **Rich Metadata Re-Embedding** (`Title + Genres + Cast + Rating + Plot`).

9. **📤 Watchlist & Results Export**
   - Export your watchlist or search results cleanly to **Markdown** or **JSON**.

---

## 🚀 Getting Started

### Database Setup
Get the Sakila sample database from: https://dev.mysql.com/doc/sakila/en/ (or SQL Server Sakila port) and update `ConnectionStrings:DefaultConnection` in `appsettings.json`.

### Run Modes
```bash
# Standard mode (connects to SQL Server Sakila; offers Demo Mode fallback if DB is unreachable)
dotnet run

# Instant Demo Mode (24 curated films, zero database setup required)
dotnet run -- --demo

# Automated Self-Verification Suite (tests SIMD math, hybrid search, clustering, PCA, algebra, RAG)
dotnet run -- --verify
```

### Optional LLM Configuration (`appsettings.json` or Environment Variables)
In `appsettings.json`, configure the `"AI"` section:
- **Auto (default)**: Uses `OPENAI_API_KEY` if set, otherwise runs the **Offline Multi-Turn Vector-Steering Concierge**.
- **Ollama (local LLM)**: Set `"Provider": "Ollama"`, `"ModelId": "llama3.2"`, `"Endpoint": "http://localhost:11434/v1"`.
- **OpenAI**: Set `"Provider": "OpenAI"`, `"ModelId": "gpt-4o-mini"`, and `"ApiKey"` (or `OPENAI_API_KEY`).
- **Azure OpenAI**: Set `"Provider": "AzureOpenAI"`, `"AzureDeployment"`, `"Endpoint"`, and `"ApiKey"`.
