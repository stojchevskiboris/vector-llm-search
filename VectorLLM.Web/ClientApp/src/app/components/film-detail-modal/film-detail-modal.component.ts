import { CommonModule } from '@angular/common';
import { Component, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FilmDto, SearchResultDto } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-film-detail-modal',
  imports: [CommonModule],
  template: `
    @if (api.selectedFilmId() !== null) {
      <div class="modal-backdrop" (click)="api.closeFilmDetail()">
        <div class="modal-panel" (click)="$event.stopPropagation()">
          @if (loading()) {
            <div class="empty-state">Loading film details...</div>
          } @else if (film(); as f) {
            <div class="film-card-header" style="margin-bottom: 0.75rem;">
              <div>
                <h2 style="margin: 0; font-size: 1.45rem;">{{ f.title }}</h2>
                <div class="film-meta" style="margin-top: 0.25rem;">
                  {{ f.releaseYear || 'N/A' }} · Rating {{ f.rating || 'N/A' }} · {{ f.length || 0 }} min ·
                  Rental \${{ (f.rentalRate ?? 0) | number:'1.2-2' }} · Replace \${{ (f.replacementCost ?? 0) | number:'1.2-2' }}
                  @if (f.language) { · {{ f.language }} }
                </div>
              </div>
              <button class="btn btn-sm" (click)="api.closeFilmDetail()">Close</button>
            </div>

            <div class="chip-row" style="margin-bottom: 0.9rem;">
              @for (cat of f.categories; track cat) {
                <span class="chip chip-cyan">{{ cat }}</span>
              }
              @if (f.specialFeatures) {
                <span class="chip">{{ f.specialFeatures }}</span>
              }
            </div>

            <p style="margin: 0 0 1rem; color: var(--text-primary); font-size: 0.96rem;">
              {{ f.description || 'No plot description available.' }}
            </p>

            @if (f.actors.length > 0) {
              <div style="margin-bottom: 1rem;">
                <div class="stat-label" style="margin-bottom: 0.35rem;">Cast</div>
                <div class="chip-row">
                  @for (actor of f.actors.slice(0, 10); track actor) {
                    <span class="chip">{{ actor }}</span>
                  }
                </div>
              </div>
            }

            <div class="chip-row" style="margin-bottom: 1.15rem;">
              <button
                class="btn btn-sm"
                [class.btn-icon-active-like]="f.isLiked"
                (click)="toggle('like')">
                {{ f.isLiked ? 'Liked' : 'Like' }}
              </button>
              <button
                class="btn btn-sm"
                [class.btn-icon-active-dislike]="f.isDisliked"
                (click)="toggle('dislike')">
                {{ f.isDisliked ? 'Disliked' : 'Dislike' }}
              </button>
              <button
                class="btn btn-sm"
                [class.btn-icon-active-watch]="f.isWatchlisted"
                (click)="toggle('watchlist')">
                {{ f.isWatchlisted ? 'In Watchlist' : 'Save Watchlist' }}
              </button>
              <button class="btn btn-sm" (click)="loadRelated('similar')">More Like This</button>
              <button class="btn btn-sm" (click)="loadRelated('opposites')">Semantic Opposites</button>
              <button class="btn btn-sm btn-primary" (click)="bridgeFromHere(f.filmId)">Bridge From Here</button>
            </div>

            @if (relatedMode()) {
              <div style="border-top: 1px solid var(--border); padding-top: 1rem;">
                <div class="stat-label" style="margin-bottom: 0.65rem;">
                  {{ relatedMode() === 'similar' ? 'More Like This (Instant Cosine Similarity)' : 'Semantic Opposites (Lowest Similarity)' }}
                </div>
                <div style="display: grid; gap: 0.55rem;">
                  @for (item of related(); track item.film.filmId) {
                    <div
                      class="card"
                      style="padding: 0.7rem 0.9rem; cursor: pointer; display: flex; justify-content: space-between; align-items: center; gap: 0.75rem;"
                      (click)="api.openFilmDetail(item.film.filmId)">
                      <div>
                        <div style="font-weight: 600;">{{ item.film.title }}</div>
                        <div class="film-meta">{{ item.film.categories.join(', ') }} · {{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m</div>
                      </div>
                      <span class="chip" [class.chip-emerald]="relatedMode() === 'similar'" [class.chip-amber]="relatedMode() === 'opposites'">
                        {{ (item.semanticScore * 100) | number:'1.0-1' }}%
                      </span>
                    </div>
                  }
                </div>
              </div>
            }
          }
        </div>
      </div>
    }
  `
})
export class FilmDetailModalComponent {
  readonly api = inject(MovieStudioApiService);
  private readonly router = inject(Router);

  readonly loading = signal(false);
  readonly film = signal<FilmDto | null>(null);
  readonly relatedMode = signal<'similar' | 'opposites' | null>(null);
  readonly related = signal<SearchResultDto[]>([]);

  constructor() {
    effect(() => {
      const id = this.api.selectedFilmId();
      if (id === null) {
        this.film.set(null);
        this.relatedMode.set(null);
        this.related.set([]);
        return;
      }
      this.loading.set(true);
      this.relatedMode.set(null);
      this.related.set([]);
      this.api.getFilm(id).subscribe({
        next: data => {
          this.film.set(data);
          this.loading.set(false);
        },
        error: () => this.loading.set(false)
      });
    });
  }

  toggle(kind: 'like' | 'dislike' | 'watchlist'): void {
    const f = this.film();
    if (!f) return;
    const obs =
      kind === 'like'
        ? this.api.toggleLike(f.filmId)
        : kind === 'dislike'
          ? this.api.toggleDislike(f.filmId)
          : this.api.toggleWatchlist(f.filmId);

    obs.subscribe(res => {
      this.film.set({
        ...f,
        isLiked: res.isLiked,
        isDisliked: res.isDisliked,
        isWatchlisted: res.isWatchlisted
      });
    });
  }

  loadRelated(mode: 'similar' | 'opposites'): void {
    const f = this.film();
    if (!f) return;
    this.relatedMode.set(mode);
    const obs = mode === 'similar' ? this.api.getSimilarFilms(f.filmId, 6) : this.api.getOppositeFilms(f.filmId, 6);
    obs.subscribe(items => this.related.set(items));
  }

  bridgeFromHere(filmId: number): void {
    this.api.closeFilmDetail();
    this.router.navigate(['/discovery'], { queryParams: { tab: 'bridge', startFilmId: filmId } });
  }
}
