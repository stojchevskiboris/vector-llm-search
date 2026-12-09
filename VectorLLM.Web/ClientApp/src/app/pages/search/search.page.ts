import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LoaderComponent } from '../../components/loader/loader.component';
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
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Search &amp; Catalog</h1>
        <p class="page-subtitle">
          Search by plot, mood, or inline tokens like <code>rating:PG-13</code>, <code>under 120 minutes</code>, or click any filter below.
        </p>
      </div>

      @if (searchResponse(); as res) {
        @if (res.results.length > 0) {
          <div class="btn-group" role="group" aria-label="Export search results">
            <button class="btn btn-sm" (click)="exportResults('markdown')">Export .md</button>
            <button class="btn btn-sm" (click)="exportResults('json')">Export .json</button>
          </div>
        }
      }
    </div>

    <div class="card">
      <!-- Primary search bar -->
      <form (ngSubmit)="runSearch()" style="display: flex; gap: 0.5rem; flex-wrap: wrap;">
        <input
          class="input"
          style="flex: 1; min-width: 240px;"
          name="query"
          [ngModel]="query()"
          (ngModelChange)="onQueryChange($event)"
          placeholder="Search movies by theme, plot, or filter (e.g. space adventure under 120 minutes)"
        />
        <div class="action-group-inline">
          <button class="btn btn-primary" type="submit" [disabled]="loading() || (!query().trim() && !hasActiveFilters())">
            @if (loading()) {
              <app-loader variant="inline" label="Searching" />
            } @else {
              Search
            }
          </button>
          @if (query().trim() || searchResponse()) {
            <button class="btn btn-ghost" type="button" (click)="clearSearch()">Clear</button>
          }
        </div>
      </form>

      @if (parsedPreview()?.extractedHints?.length) {
        <div class="pill-row" style="margin-top: 0.65rem;">
          <span class="film-meta" style="align-self: center;">Detected tokens:</span>
          @for (hint of parsedPreview()!.extractedHints; track hint) {
            <span class="pill pill-accent">{{ hint }}</span>
          }
        </div>
      }

      <!-- Single-click filter groups -->
      <div class="filter-groups">
        <div class="filter-row" style="justify-content: space-between;">
          <div class="action-group-inline" style="gap: 0.6rem;">
            <span class="filter-label">Mode</span>
            <div class="btn-group" role="group" aria-label="Search mode">
              @for (m of modes; track m.value) {
                <button
                  type="button"
                  class="btn btn-sm"
                  [class.btn-active]="mode() === m.value"
                  (click)="selectMode(m.value)">
                  {{ m.label }}
                </button>
              }
            </div>

            <span class="toolbar-divider" aria-hidden="true"></span>

            <div class="btn-group" role="group" aria-label="Quick search options">
              <button
                type="button"
                class="btn btn-sm"
                [class.btn-active]="maxLength() === 90"
                (click)="toggleMaxLength(90)">
                Under 90m
              </button>
              <button
                type="button"
                class="btn btn-sm"
                [class.btn-active]="maxLength() === 120"
                (click)="toggleMaxLength(120)">
                Under 120m
              </button>
              <button
                type="button"
                class="btn btn-sm"
                [class.btn-active]="maxRentalRate() === 2.99"
                (click)="toggleMaxPrice(2.99)">
                Under \$3
              </button>
              <button
                type="button"
                class="btn btn-sm"
                [class.btn-active]="useMmr()"
                (click)="toggleMmr()">
                Diverse (MMR)
              </button>
            </div>
          </div>

          <div class="action-group-inline">
            <label class="film-meta" style="display: inline-flex; align-items: center; gap: 0.35rem;">
              Top
              <select
                class="select"
                style="padding: 0.25rem 0.45rem; font-size: 0.8rem;"
                [ngModel]="topK()"
                (ngModelChange)="selectTopK(+$event)"
                name="topK">
                <option [value]="5">5</option>
                <option [value]="8">8</option>
                <option [value]="12">12</option>
                <option [value]="20">20</option>
              </select>
            </label>
            @if (hasActiveFilters()) {
              <button type="button" class="btn btn-sm btn-ghost" (click)="resetFilters()">Reset filters</button>
            }
          </div>
        </div>

        @if (ratings().length > 0) {
          <div class="filter-row">
            <span class="filter-label">Rating</span>
            <div class="pill-row" role="group" aria-label="Filter by rating">
              <button
                type="button"
                class="pill pill-btn"
                [class.active]="rating() === ''"
                (click)="selectRating('')">
                All
              </button>
              @for (r of ratings(); track r) {
                <button
                  type="button"
                  class="pill pill-btn"
                  [class.active]="rating() === r"
                  (click)="selectRating(r)">
                  {{ r }}
                </button>
              }
            </div>
          </div>
        }

        @if (genres().length > 0) {
          <div class="filter-row">
            <span class="filter-label">Genre</span>
            <div class="pill-row" role="group" aria-label="Filter by genre">
              <button
                type="button"
                class="pill pill-btn"
                [class.active]="genre() === ''"
                (click)="selectGenre('')">
                All
              </button>
              @for (g of genres(); track g) {
                <button
                  type="button"
                  class="pill pill-btn"
                  [class.active]="genre() === g"
                  (click)="selectGenre(g)">
                  {{ g }}
                </button>
              }
            </div>
          </div>
        }

        <div class="filter-row">
          <span class="filter-label">Examples</span>
          <div class="pill-row">
            @for (ex of examples; track ex) {
              <button type="button" class="pill pill-btn" (click)="useExample(ex)">{{ ex }}</button>
            }
          </div>
        </div>
      </div>

      @if (loading()) {
        <app-loader variant="bar" label="Searching catalog" />
      }
    </div>

    @if (error()) {
      <div class="error-banner">{{ error() }}</div>
    }

    @if (loading() && !searchResponse() && catalog().length === 0) {
      <div class="card" style="margin-top: 1rem;">
        <app-loader label="Searching catalog..." />
      </div>
    } @else if (searchResponse(); as res) {
      <div class="action-toolbar" style="margin-top: 1.1rem;">
        <div class="film-meta">
          <strong>{{ res.results.length }}</strong> results for <strong>"{{ res.cleanSemanticQuery }}"</strong>
          · {{ res.effectiveFilter.mode }} · {{ res.elapsedMs }} ms
        </div>
        @if (res.extractedHints.length > 0) {
          <div class="pill-row">
            @for (h of res.extractedHints; track h) {
              <span class="pill pill-accent">{{ h }}</span>
            }
          </div>
        }
      </div>

      @if (res.results.length === 0 && !loading()) {
        <div class="card empty-state" style="margin-top: 0.9rem;">
          <p style="margin: 0 0 0.75rem;">No films matched your query and active filters.</p>
          <button class="btn btn-sm" (click)="resetFilters()">Reset filters</button>
        </div>
      } @else {
        <div class="results-grid" [class.is-loading]="loading()">
          @for (item of res.results; track item.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(item.film.filmId)">{{ item.film.title }}</h3>
                  <div class="film-meta">
                    {{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m · \${{ (item.film.rentalRate ?? 0) | number:'1.2-2' }}
                  </div>
                </div>
                <span class="pill pill-positive">{{ (item.finalScore * 100) | number:'1.0-0' }}%</span>
              </div>

              <div class="score-track">
                <div class="score-fill" [style.width.%]="clampPercent(item.finalScore)"></div>
              </div>

              <div class="pill-row">
                @for (cat of item.film.categories; track cat) {
                  <button
                    type="button"
                    class="pill pill-btn"
                    [class.active]="genre() === cat"
                    (click)="selectGenre(cat)">
                    {{ cat }}
                  </button>
                }
                @if (item.reason) {
                  <span class="pill">{{ item.reason }}</span>
                }
              </div>

              <p class="film-desc">{{ item.film.description }}</p>

              <div class="film-actions">
                <div class="btn-group" role="group" aria-label="Film feedback">
                  <button class="btn btn-sm" [class.btn-state-like]="item.film.isLiked" (click)="toggleResult(item, 'like')">
                    Like
                  </button>
                  <button class="btn btn-sm" [class.btn-state-dislike]="item.film.isDisliked" (click)="toggleResult(item, 'dislike')">
                    Dislike
                  </button>
                  <button class="btn btn-sm" [class.btn-state-watch]="item.film.isWatchlisted" (click)="toggleResult(item, 'watchlist')">
                    {{ item.film.isWatchlisted ? 'Saved' : 'Save' }}
                  </button>
                </div>
                <button class="btn btn-sm" (click)="api.openFilmDetail(item.film.filmId)">Details</button>
              </div>
            </article>
          }
        </div>
      }
    } @else {
      <div style="margin-top: 1.25rem;">
        <div class="action-toolbar">
          <span class="section-label">
            Catalog ({{ filteredCatalog().length }} films{{ hasActiveFilters() ? ' matching filters' : '' }})
          </span>
        </div>

        @if (filteredCatalog().length === 0 && !loading()) {
          <div class="card empty-state" style="margin-top: 0.75rem;">
            <p style="margin: 0 0 0.75rem;">No catalog films match the selected filters.</p>
            <button class="btn btn-sm" (click)="resetFilters()">Reset filters</button>
          </div>
        } @else {
          <div class="results-grid" [class.is-loading]="loading()">
            @for (film of filteredCatalog(); track film.filmId) {
              <article class="film-card">
                <div class="film-card-header">
                  <div>
                    <h3 class="film-title" (click)="api.openFilmDetail(film.filmId)">{{ film.title }}</h3>
                    <div class="film-meta">{{ film.rating || 'N/A' }} · {{ film.length || 0 }}m · \${{ (film.rentalRate ?? 0) | number:'1.2-2' }}</div>
                  </div>
                  <span class="pill">{{ film.releaseYear || 'N/A' }}</span>
                </div>
                <div class="pill-row">
                  @for (cat of film.categories; track cat) {
                    <button
                      type="button"
                      class="pill pill-btn"
                      [class.active]="genre() === cat"
                      (click)="selectGenre(cat)">
                      {{ cat }}
                    </button>
                  }
                </div>
                <p class="film-desc">{{ film.description }}</p>
                <div class="film-actions">
                  <div class="btn-group" role="group" aria-label="Film feedback">
                    <button class="btn btn-sm" [class.btn-state-like]="film.isLiked" (click)="toggleCatalog(film, 'like')">Like</button>
                    <button class="btn btn-sm" [class.btn-state-dislike]="film.isDisliked" (click)="toggleCatalog(film, 'dislike')">Dislike</button>
                    <button class="btn btn-sm" [class.btn-state-watch]="film.isWatchlisted" (click)="toggleCatalog(film, 'watchlist')">
                      {{ film.isWatchlisted ? 'Saved' : 'Save' }}
                    </button>
                  </div>
                  <button class="btn btn-sm" (click)="api.openFilmDetail(film.filmId)">Details</button>
                </div>
              </article>
            }
          </div>
        }
      </div>
    }
  `
})
export class SearchPageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);

  readonly modes: { value: SearchMode; label: string }[] = [
    { value: 'Hybrid', label: 'Hybrid' },
    { value: 'Semantic', label: 'Semantic' },
    { value: 'Lexical', label: 'Lexical' }
  ];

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

  readonly hasActiveFilters = computed(
    () =>
      this.rating() !== '' ||
      this.genre() !== '' ||
      this.maxLength() !== null ||
      this.maxRentalRate() !== null ||
      this.useMmr()
  );

  readonly filteredCatalog = computed(() => {
    const maxLen = this.maxLength();
    const maxPrice = this.maxRentalRate();
    return this.catalog().filter(f => {
      if (maxLen !== null && (!f.length || f.length > maxLen)) return false;
      if (maxPrice !== null && (f.rentalRate === null || f.rentalRate === undefined || f.rentalRate > maxPrice)) {
        return false;
      }
      return true;
    });
  });

  private parseTimer: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    this.loadCatalog();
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

  // ---- Single-click filter triggers ----
  selectMode(value: SearchMode): void {
    this.mode.set(value);
    this.triggerSearchOrCatalog();
  }

  selectRating(value: string): void {
    this.rating.set(this.rating() === value ? '' : value);
    this.triggerSearchOrCatalog();
  }

  selectGenre(value: string): void {
    this.genre.set(this.genre() === value ? '' : value);
    this.triggerSearchOrCatalog();
  }

  toggleMaxLength(minutes: number): void {
    this.maxLength.set(this.maxLength() === minutes ? null : minutes);
    this.triggerSearchOrCatalog();
  }

  toggleMaxPrice(price: number): void {
    this.maxRentalRate.set(this.maxRentalRate() === price ? null : price);
    this.triggerSearchOrCatalog();
  }

  toggleMmr(): void {
    this.useMmr.update(v => !v);
    this.triggerSearchOrCatalog();
  }

  selectTopK(k: number): void {
    this.topK.set(k);
    if (this.query().trim()) {
      this.runSearch();
    }
  }

  useExample(example: string): void {
    this.query.set(example);
    this.runSearch();
  }

  resetFilters(): void {
    this.rating.set('');
    this.genre.set('');
    this.maxLength.set(null);
    this.maxRentalRate.set(null);
    this.useMmr.set(false);
    this.mode.set('Hybrid');
    this.triggerSearchOrCatalog();
  }

  clearSearch(): void {
    this.query.set('');
    this.parsedPreview.set(null);
    this.searchResponse.set(null);
    this.error.set(null);
    this.loadCatalog();
  }

  private triggerSearchOrCatalog(): void {
    if (this.query().trim()) {
      this.runSearch();
    } else {
      this.loadCatalog();
    }
  }

  private loadCatalog(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api
      .getFilms({
        rating: this.rating() || undefined,
        genre: this.genre() || undefined,
        pageSize: 24
      })
      .subscribe({
        next: res => {
          this.catalog.set(res.items);
          this.ratings.set(res.availableRatings);
          this.genres.set(res.availableGenres);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Could not load catalog.');
          this.loading.set(false);
        }
      });
  }

  runSearch(): void {
    const q = this.query().trim();
    if (!q) {
      this.loadCatalog();
      return;
    }

    this.loading.set(true);
    this.error.set(null);
    this.api
      .search({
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
      })
      .subscribe({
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

  toggleCatalog(film: FilmDto, kind: 'like' | 'dislike' | 'watchlist'): void {
    const obs =
      kind === 'like'
        ? this.api.toggleLike(film.filmId)
        : kind === 'dislike'
          ? this.api.toggleDislike(film.filmId)
          : this.api.toggleWatchlist(film.filmId);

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
