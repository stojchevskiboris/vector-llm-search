import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  FilmDto,
  ParsedQueryResponse,
  SearchMode,
  SearchResponse,
  SearchResultDto
} from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-search-page',
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Hybrid AI Movie Search</h1>
        <p class="page-subtitle">
          SIMD dense vectors + BM25 lexical matching + Reciprocal Rank Fusion (RRF) + smart natural-language filter parsing
        </p>
      </div>
      @if (searchResponse(); as res) {
        @if (res.results.length > 0) {
          <div class="chip-row">
            <button class="btn btn-sm" (click)="exportResults('markdown')">Export Markdown</button>
            <button class="btn btn-sm" (click)="exportResults('json')">Export JSON</button>
          </div>
        }
      }
    </div>

    <div class="card">
      <form (ngSubmit)="runSearch()" style="display: flex; gap: 0.65rem; flex-wrap: wrap;">
        <input
          class="input"
          style="flex: 1; min-width: 260px;"
          name="query"
          [ngModel]="query()"
          (ngModelChange)="onQueryChange($event)"
          placeholder="Try: space adventure under 120 minutes rating:PG-13 mmr:on"
        />
        <button class="btn btn-primary" type="submit" [disabled]="loading() || !query().trim()">
          {{ loading() ? 'Searching...' : 'Search' }}
        </button>
      </form>

      @if (parsedPreview()?.extractedHints?.length) {
        <div class="chip-row" style="margin-top: 0.7rem;">
          <span class="film-meta">Auto-detected filters:</span>
          @for (hint of parsedPreview()!.extractedHints; track hint) {
            <span class="chip chip-cyan">{{ hint }}</span>
          }
        </div>
      }

      <div class="chip-row" style="margin-top: 0.8rem;">
        <span class="film-meta" style="align-self: center;">Examples:</span>
        @for (ex of examples; track ex) {
          <button type="button" class="chip chip-clickable" (click)="useExample(ex)">{{ ex }}</button>
        }
      </div>

      <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 0.7rem; margin-top: 1rem; padding-top: 1rem; border-top: 1px solid var(--border);">
        <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
          Mode
          <select class="select" [ngModel]="mode()" (ngModelChange)="mode.set($event)" name="mode">
            <option value="Hybrid">Hybrid (RRF)</option>
            <option value="Semantic">Semantic Only</option>
            <option value="Lexical">Lexical (BM25)</option>
          </select>
        </label>

        <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
          Rating
          <select class="select" [ngModel]="rating()" (ngModelChange)="rating.set($event)" name="rating">
            <option value="">Any Rating</option>
            @for (r of ratings(); track r) {
              <option [value]="r">{{ r }}</option>
            }
          </select>
        </label>

        <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
          Genre
          <select class="select" [ngModel]="genre()" (ngModelChange)="genre.set($event)" name="genre">
            <option value="">Any Genre</option>
            @for (g of genres(); track g) {
              <option [value]="g">{{ g }}</option>
            }
          </select>
        </label>

        <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
          Max Minutes
          <input class="input" type="number" min="30" max="300" [ngModel]="maxLength()" (ngModelChange)="maxLength.set($event)" name="maxLength" placeholder="e.g. 120" />
        </label>

        <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
          Max Rental ($)
          <input class="input" type="number" step="0.5" min="0.99" max="10" [ngModel]="maxRentalRate()" (ngModelChange)="maxRentalRate.set($event)" name="maxRentalRate" placeholder="e.g. 2.99" />
        </label>

        <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
          Top-K
          <input class="input" type="number" min="1" max="25" [ngModel]="topK()" (ngModelChange)="topK.set(+$event || 8)" name="topK" />
        </label>

        <label style="display: flex; align-items: center; gap: 0.5rem; font-size: 0.85rem; color: var(--text-primary); padding-top: 1.2rem;">
          <input type="checkbox" [ngModel]="useMmr()" (ngModelChange)="useMmr.set($event)" name="useMmr" />
          MMR Diversity
        </label>
      </div>
    </div>

    @if (error()) {
      <div class="error-banner">{{ error() }}</div>
    }

    @if (searchResponse(); as res) {
      <div style="display: flex; justify-content: space-between; align-items: center; margin-top: 1.25rem; flex-wrap: wrap; gap: 0.5rem;">
        <div class="film-meta">
          Found <strong>{{ res.results.length }}</strong> results for <strong>"{{ res.cleanSemanticQuery }}"</strong>
          in <strong>{{ res.elapsedMs }} ms</strong> ({{ res.effectiveFilter.mode }})
        </div>
        @if (res.extractedHints.length > 0) {
          <div class="chip-row">
            @for (h of res.extractedHints; track h) {
              <span class="chip chip-amber">{{ h }}</span>
            }
          </div>
        }
      </div>

      @if (res.results.length === 0) {
        <div class="card empty-state" style="margin-top: 1rem;">
          No films matched your query and filters. Try broadening your terms or clearing a filter.
        </div>
      } @else {
        <div class="results-grid">
          @for (item of res.results; track item.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(item.film.filmId)">{{ item.film.title }}</h3>
                  <div class="film-meta">
                    {{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m · \${{ (item.film.rentalRate ?? 0) | number:'1.2-2' }}
                  </div>
                </div>
                <span class="chip chip-emerald">{{ (item.finalScore * 100) | number:'1.0-0' }}%</span>
              </div>

              <div class="score-bar-track">
                <div class="score-bar-fill" [style.width.%]="clampPercent(item.finalScore)"></div>
              </div>

              <div class="chip-row">
                @for (cat of item.film.categories; track cat) {
                  <span class="chip chip-cyan">{{ cat }}</span>
                }
                @if (item.reason) {
                  <span class="chip">{{ item.reason }}</span>
                }
              </div>

              <p class="film-desc">{{ item.film.description }}</p>

              <div class="film-actions">
                <div class="chip-row">
                  <button class="btn btn-sm" [class.btn-icon-active-like]="item.film.isLiked" (click)="toggleResult(item, 'like')">
                    Like
                  </button>
                  <button class="btn btn-sm" [class.btn-icon-active-dislike]="item.film.isDisliked" (click)="toggleResult(item, 'dislike')">
                    Dislike
                  </button>
                  <button class="btn btn-sm" [class.btn-icon-active-watch]="item.film.isWatchlisted" (click)="toggleResult(item, 'watchlist')">
                    Watchlist
                  </button>
                </div>
                <button class="btn btn-sm" (click)="api.openFilmDetail(item.film.filmId)">Details</button>
              </div>
            </article>
          }
        </div>
      }
    } @else {
      <div style="margin-top: 1.5rem;">
        <div class="stat-label" style="margin-bottom: 0.65rem;">Catalog Quick Browse ({{ catalog().length }} shown)</div>
        <div class="results-grid">
          @for (film of catalog(); track film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(film.filmId)">{{ film.title }}</h3>
                  <div class="film-meta">{{ film.rating || 'N/A' }} · {{ film.length || 0 }}m · \${{ (film.rentalRate ?? 0) | number:'1.2-2' }}</div>
                </div>
                <span class="chip">{{ film.releaseYear || 'N/A' }}</span>
              </div>
              <div class="chip-row">
                @for (cat of film.categories; track cat) {
                  <span class="chip chip-cyan">{{ cat }}</span>
                }
              </div>
              <p class="film-desc">{{ film.description }}</p>
              <div class="film-actions">
                <div class="chip-row">
                  <button class="btn btn-sm" [class.btn-icon-active-like]="film.isLiked" (click)="toggleCatalog(film, 'like')">Like</button>
                  <button class="btn btn-sm" [class.btn-icon-active-watch]="film.isWatchlisted" (click)="toggleCatalog(film, 'watchlist')">Watchlist</button>
                </div>
                <button class="btn btn-sm" (click)="api.openFilmDetail(film.filmId)">Details</button>
              </div>
            </article>
          }
        </div>
      </div>
    }
  `
})
export class SearchPageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);

  readonly examples = [
    'space adventure under 120 minutes rating:PG-13',
    'funny heist movie price<=2.99 mmr:on',
    'romantic love story in Paris',
    'haunted ghost comedy under 95 minutes'
  ];

  readonly query = signal('');
  readonly mode = signal<SearchMode>('Hybrid');
  readonly rating = signal('');
  readonly genre = signal('');
  readonly maxLength = signal<number | null>(null);
  readonly maxRentalRate = signal<number | null>(null);
  readonly topK = signal(8);
  readonly useMmr = signal(false);

  readonly ratings = signal<string[]>([]);
  readonly genres = signal<string[]>([]);
  readonly catalog = signal<FilmDto[]>([]);
  readonly parsedPreview = signal<ParsedQueryResponse | null>(null);
  readonly searchResponse = signal<SearchResponse | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  private parseTimer: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    this.api.getFilms({ pageSize: 12 }).subscribe({
      next: res => {
        this.catalog.set(res.items);
        this.ratings.set(res.availableRatings);
        this.genres.set(res.availableGenres);
      }
    });
  }

  onQueryChange(value: string): void {
    this.query.set(value);
    if (this.parseTimer) clearTimeout(this.parseTimer);
    if (!value.trim()) {
      this.parsedPreview.set(null);
      return;
    }
    this.parseTimer = setTimeout(() => {
      this.api.parseQuery(value).subscribe({
        next: parsed => this.parsedPreview.set(parsed),
        error: () => {}
      });
    }, 220);
  }

  useExample(example: string): void {
    this.query.set(example);
    this.runSearch();
  }

  runSearch(): void {
    const q = this.query().trim();
    if (!q) return;

    this.loading.set(true);
    this.error.set(null);
    this.api.search({
      query: q,
      filter: {
        mode: this.mode(),
        rating: this.rating() || null,
        genre: this.genre() || null,
        maxLength: this.maxLength() || null,
        maxRentalRate: this.maxRentalRate() || null,
        topK: this.topK(),
        useMmrDiversity: this.useMmr(),
        excludeDisliked: true,
        mmrLambda: 0.72
      }
    }).subscribe({
      next: res => {
        this.searchResponse.set(res);
        this.loading.set(false);
      },
      error: err => {
        this.error.set(err?.error?.message || 'Search failed.');
        this.loading.set(false);
      }
    });
  }

  toggleResult(item: SearchResultDto, kind: 'like' | 'dislike' | 'watchlist'): void {
    const obs =
      kind === 'like'
        ? this.api.toggleLike(item.film.filmId)
        : kind === 'dislike'
          ? this.api.toggleDislike(item.film.filmId)
          : this.api.toggleWatchlist(item.film.filmId);

    obs.subscribe(res => {
      const current = this.searchResponse();
      if (!current) return;
      this.searchResponse.set({
        ...current,
        results: current.results.map(r =>
          r.film.filmId === item.film.filmId
            ? { ...r, film: { ...r.film, isLiked: res.isLiked, isDisliked: res.isDisliked, isWatchlisted: res.isWatchlisted } }
            : r
        )
      });
    });
  }

  toggleCatalog(film: FilmDto, kind: 'like' | 'watchlist'): void {
    const obs = kind === 'like' ? this.api.toggleLike(film.filmId) : this.api.toggleWatchlist(film.filmId);
    obs.subscribe(res => {
      this.catalog.update(items =>
        items.map(f =>
          f.filmId === film.filmId
            ? { ...f, isLiked: res.isLiked, isDisliked: res.isDisliked, isWatchlisted: res.isWatchlisted }
            : f
        )
      );
    });
  }

  exportResults(format: 'markdown' | 'json'): void {
    const res = this.searchResponse();
    if (!res || res.results.length === 0) return;
    const ids = res.results.map(r => r.film.filmId);
    this.api.exportSearchResults(`Search Results: ${res.originalQuery}`, ids, format).subscribe(blob => {
      this.api.triggerDownload(blob, format === 'json' ? 'search-results.json' : 'search-results.md');
    });
  }

  clampPercent(score: number): number {
    return Math.max(4, Math.min(100, Math.round(score * 100)));
  }
}
