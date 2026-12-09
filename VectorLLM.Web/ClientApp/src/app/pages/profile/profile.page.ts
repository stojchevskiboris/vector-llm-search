import { CommonModule } from '@angular/common';
import { Component, effect, inject, signal } from '@angular/core';
import { ProfileResponse } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-profile-page',
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Watchlist, Taste Profile &amp; History</h1>
        <p class="page-subtitle">Review your saved movies, likes/dislikes, and export your watchlist</p>
      </div>
      @if (profile()?.watchlistFilms?.length) {
        <div class="chip-row">
          <button class="btn btn-sm" (click)="exportWatchlist('markdown')">Export Watchlist (.md)</button>
          <button class="btn btn-sm" (click)="exportWatchlist('json')">Export Watchlist (.json)</button>
        </div>
      }
    </div>

    @if (profile(); as p) {
      <div class="tab-bar">
        <button class="tab-btn" [class.active]="tab() === 'watchlist'" (click)="tab.set('watchlist')">
          Watchlist ({{ p.watchlistFilms.length }})
        </button>
        <button class="tab-btn" [class.active]="tab() === 'liked'" (click)="tab.set('liked')">
          Liked ({{ p.likedFilms.length }})
        </button>
        <button class="tab-btn" [class.active]="tab() === 'disliked'" (click)="tab.set('disliked')">
          Disliked ({{ p.dislikedFilms.length }})
        </button>
        <button class="tab-btn" [class.active]="tab() === 'history'" (click)="tab.set('history')">
          Search History ({{ p.searchHistory.length }})
        </button>
      </div>

      @if (tab() === 'history') {
        @if (p.searchHistory.length === 0) {
          <div class="card empty-state">No searches recorded yet.</div>
        } @else {
          <div style="display: grid; gap: 0.6rem;">
            @for (h of p.searchHistory; track $index) {
              <div class="card" style="padding: 0.85rem 1rem; display: flex; justify-content: space-between; align-items: center; gap: 1rem; flex-wrap: wrap;">
                <div>
                  <strong>"{{ h.query }}"</strong>
                  <div class="film-meta">
                    Top match: {{ h.topMatchTitle || 'None' }} · {{ h.resultCount }} results
                  </div>
                </div>
                <div class="chip-row">
                  <span class="chip chip-cyan">{{ h.mode }}</span>
                  <span class="chip">{{ h.timestampUtc | date:'short' }}</span>
                </div>
              </div>
            }
          </div>
        }
      } @else {
        @let list = tab() === 'watchlist' ? p.watchlistFilms : tab() === 'liked' ? p.likedFilms : p.dislikedFilms;
        @if (list.length === 0) {
          <div class="card empty-state">No movies in this list yet. Explore the catalog and click Like, Dislike, or Watchlist on any film.</div>
        } @else {
          <div class="results-grid">
            @for (film of list; track film.filmId) {
              <article class="film-card">
                <div class="film-card-header">
                  <div>
                    <h3 class="film-title" (click)="api.openFilmDetail(film.filmId)">{{ film.title }}</h3>
                    <div class="film-meta">{{ film.rating || 'N/A' }} · {{ film.length || 0 }}m · \${{ (film.rentalRate ?? 0) | number:'1.2-2' }}</div>
                  </div>
                </div>
                <div class="chip-row">
                  @for (cat of film.categories; track cat) {
                    <span class="chip chip-cyan">{{ cat }}</span>
                  }
                </div>
                <p class="film-desc">{{ film.description }}</p>
                <div class="film-actions">
                  @if (tab() === 'watchlist') {
                    <button class="btn btn-sm" (click)="api.toggleWatchlist(film.filmId).subscribe()">Remove</button>
                  } @else if (tab() === 'liked') {
                    <button class="btn btn-sm" (click)="api.toggleLike(film.filmId).subscribe()">Unlike</button>
                  } @else {
                    <button class="btn btn-sm" (click)="api.toggleDislike(film.filmId).subscribe()">Clear Dislike</button>
                  }
                  <button class="btn btn-sm" (click)="api.openFilmDetail(film.filmId)">Details</button>
                </div>
              </article>
            }
          </div>
        }
      }
    }
  `
})
export class ProfilePageComponent {
  readonly api = inject(MovieStudioApiService);

  readonly tab = signal<'watchlist' | 'liked' | 'disliked' | 'history'>('watchlist');
  readonly profile = signal<ProfileResponse | null>(null);

  constructor() {
    effect(() => {
      this.api.profileVersion();
      this.load();
    });
  }

  load(): void {
    this.api.getProfile().subscribe(res => this.profile.set(res));
  }

  exportWatchlist(format: 'markdown' | 'json'): void {
    this.api.exportWatchlist(format).subscribe(blob => {
      this.api.triggerDownload(blob, format === 'json' ? 'watchlist-export.json' : 'watchlist-export.md');
    });
  }
}
