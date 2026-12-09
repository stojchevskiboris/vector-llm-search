import { CommonModule } from '@angular/common';
import { Component, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FilmDto, SearchResultDto } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';
import { LoaderComponent } from '../loader/loader.component';

@Component({
  selector: 'app-film-detail-modal',
  imports: [CommonModule, LoaderComponent],
  template: `
    @if (api.selectedFilmId() !== null) {
      <div class="modal-backdrop" (click)="api.closeFilmDetail()">
        <div class="modal-panel" (click)="$event.stopPropagation()">
          @if (loading()) {
            <app-loader label="Loading film details..." />
          } @else if (film(); as f) {
            <div class="film-card-header">
              <div>
                <h2 style="margin: 0; font-size: 1.3rem; letter-spacing: -0.015em;">{{ f.title }}</h2>
                <div class="film-meta" style="margin-top: 0.25rem;">
                  {{ f.releaseYear || 'N/A' }} · Rated {{ f.rating || 'N/A' }} · {{ f.length || 0 }} min ·
                  Rental \${{ (f.rentalRate ?? 0) | number:'1.2-2' }} · Replace \${{ (f.replacementCost ?? 0) | number:'1.2-2' }}
                  @if (f.language) { · {{ f.language }} }
                </div>
              </div>
              <button class="btn btn-sm btn-ghost" (click)="api.closeFilmDetail()">Close</button>
            </div>

            <div class="pill-row" style="margin-top: 0.8rem;">
              @for (cat of f.categories; track cat) {
                <span class="pill pill-accent">{{ cat }}</span>
              }
              @if (f.specialFeatures) {
                <span class="pill">{{ f.specialFeatures }}</span>
              }
            </div>

            <p style="margin: 0.9rem 0 0; color: var(--text-primary); font-size: 0.92rem; line-height: 1.6;">
              {{ f.description || 'No plot description available.' }}
            </p>

            @if (f.actors.length > 0) {
              <div class="modal-section">
                <div class="section-label" style="margin-bottom: 0.45rem;">Cast</div>
                <div class="pill-row">
                  @for (actor of f.actors.slice(0, 10); track actor) {
                    <span class="pill">{{ actor }}</span>
                  }
                </div>
              </div>
            }

            <!-- Functionally grouped actions -->
            <div class="modal-section action-toolbar">
              <div class="action-group">
                <span class="section-label">Library &amp; Feedback</span>
                <div class="btn-group" role="group" aria-label="Library and feedback actions">
                  <button
                    class="btn btn-sm"
                    [class.btn-state-like]="f.isLiked"
                    (click)="toggle('like')">
                    {{ f.isLiked ? 'Liked' : 'Like' }}
                  </button>
                  <button
                    class="btn btn-sm"
                    [class.btn-state-dislike]="f.isDisliked"
                    (click)="toggle('dislike')">
                    {{ f.isDisliked ? 'Disliked' : 'Dislike' }}
                  </button>
                  <button
                    class="btn btn-sm"
                    [class.btn-state-watch]="f.isWatchlisted"
                    (click)="toggle('watchlist')">
                    {{ f.isWatchlisted ? 'Saved' : 'Watchlist' }}
                  </button>
                </div>
              </div>

              <div class="action-group">
                <span class="section-label">Explore Related</span>
                <div class="btn-group" role="group" aria-label="Explore related movies">
                  <button
                    class="btn btn-sm"
                    [class.btn-active]="relatedMode() === 'similar'"
                    (click)="loadRelated('similar')">
                    More Like This
                  </button>
                  <button
                    class="btn btn-sm"
                    [class.btn-active]="relatedMode() === 'opposites'"
                    (click)="loadRelated('opposites')">
                    Opposites
                  </button>
                  <button
                    class="btn btn-sm btn-primary"
                    (click)="bridgeFromHere(f.filmId)">
                    Bridge From Here
                  </button>
                </div>
              </div>
            </div>

            @if (relatedMode()) {
              <div class="modal-section">
                <div class="section-label" style="margin-bottom: 0.6rem;">
                  {{ relatedMode() === 'similar' ? 'Similar Films (Cosine Similarity)' : 'Semantic Opposites' }}
                </div>

                @if (relatedLoading()) {
                  <app-loader label="Finding related films..." />
                } @else {
                  <div style="display: grid; gap: 0.45rem;">
                    @for (item of related(); track item.film.filmId) {
                      <div
                        style="padding: 0.6rem 0.8rem; border: 1px solid var(--border); border-radius: var(--radius-sm); cursor: pointer; display: flex; justify-content: space-between; align-items: center; gap: 0.75rem; background: var(--bg-subtle);"
                        (click)="api.openFilmDetail(item.film.filmId)">
                        <div>
                          <div style="font-weight: 600; font-size: 0.88rem;">{{ item.film.title }}</div>
                          <div class="film-meta">{{ item.film.categories.join(', ') }} · {{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m</div>
                        </div>
                        <span class="pill" [class.pill-positive]="relatedMode() === 'similar'" [class.pill-saved]="relatedMode() === 'opposites'">
                          {{ (item.semanticScore * 100) | number:'1.0-1' }}%
                        </span>
                      </div>
                    }
                  </div>
                }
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
  readonly relatedLoading = signal(false);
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
    this.relatedLoading.set(true);
    const obs = mode === 'similar' ? this.api.getSimilarFilms(f.filmId, 6) : this.api.getOppositeFilms(f.filmId, 6);
    obs.subscribe({
      next: items => {
        this.related.set(items);
        this.relatedLoading.set(false);
      },
      error: () => this.relatedLoading.set(false)
    });
  }

  bridgeFromHere(filmId: number): void {
    this.api.closeFilmDetail();
    this.router.navigate(['/discovery'], { queryParams: { tab: 'bridge', startFilmId: filmId } });
  }
}
