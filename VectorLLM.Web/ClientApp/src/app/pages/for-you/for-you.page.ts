import { CommonModule } from '@angular/common';
import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { FilmDto, RecommendationsResponse } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-for-you-page',
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">
          {{ serendipity() ? 'Serendipity — Break My Bubble' : 'For You — Personal AI Recommender' }}
        </h1>
        <p class="page-subtitle">
          Powered by Rocchio Relevance Feedback on your Liked &amp; Disliked films
        </p>
      </div>
      <div class="chip-row">
        <button class="btn" [class.btn-primary]="!serendipity()" (click)="setMode(false)">For You</button>
        <button class="btn" [class.btn-primary]="serendipity()" (click)="setMode(true)">Serendipity Mode</button>
      </div>
    </div>

    @if (data(); as res) {
      @if (res.likedCount === 0) {
        <div class="card">
          <h3 style="margin-top: 0;">Seed Your Taste Vector</h3>
          <p class="page-subtitle" style="margin-bottom: 1rem;">
            You haven't liked any movies yet. Click <strong>Like</strong> on 1–3 movies below to generate personalized Rocchio recommendations immediately!
          </p>
          <div class="results-grid">
            @for (film of seedCatalog(); track film.filmId) {
              <article class="film-card">
                <div class="film-card-header">
                  <div>
                    <h3 class="film-title" (click)="api.openFilmDetail(film.filmId)">{{ film.title }}</h3>
                    <div class="film-meta">{{ film.categories.join(', ') }} · {{ film.rating || 'N/A' }} · {{ film.length || 0 }}m</div>
                  </div>
                </div>
                <p class="film-desc">{{ film.description }}</p>
                <div class="film-actions">
                  <button class="btn btn-sm btn-primary" (click)="likeSeed(film.filmId)">Like to Seed</button>
                  <button class="btn btn-sm" (click)="api.openFilmDetail(film.filmId)">Details</button>
                </div>
              </article>
            }
          </div>
        </div>
      } @else {
        <div class="chip-row" style="margin-bottom: 0.75rem;">
          <span class="chip chip-emerald">Liked: {{ res.likedCount }}</span>
          <span class="chip chip-rose">Disliked: {{ res.dislikedCount }}</span>
          <span class="chip chip-cyan">Mode: {{ res.serendipityMode ? 'Serendipity Bridge' : 'Rocchio Taste Vector' }}</span>
        </div>

        <div class="results-grid">
          @for (item of res.items; track item.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(item.film.filmId)">{{ item.film.title }}</h3>
                  <div class="film-meta">{{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m · \${{ (item.film.rentalRate ?? 0) | number:'1.2-2' }}</div>
                </div>
                <span class="chip" [class.chip-emerald]="!item.isSerendipityPick" [class.chip-amber]="item.isSerendipityPick">
                  {{ (item.tasteScore * 100) | number:'1.0-0' }}%
                </span>
              </div>

              <div class="chip-row">
                @for (cat of item.film.categories; track cat) {
                  <span class="chip chip-cyan">{{ cat }}</span>
                }
              </div>

              <p class="film-desc">{{ item.film.description }}</p>

              @if (item.influencedBy.length > 0) {
                <div class="film-meta">
                  <strong>{{ item.isSerendipityPick ? 'Bridge from:' : 'Because you liked:' }}</strong>
                  @for (inf of item.influencedBy; track inf.likedTitle; let last = $last) {
                    {{ inf.likedTitle }} ({{ (inf.similarity * 100) | number:'1.0-0' }}%)@if (!last) {, }
                  }
                </div>
              }

              <div class="film-actions">
                <div class="chip-row">
                  <button class="btn btn-sm" (click)="api.toggleLike(item.film.filmId).subscribe()">Like</button>
                  <button class="btn btn-sm" (click)="api.toggleWatchlist(item.film.filmId).subscribe()">Watchlist</button>
                </div>
                <button class="btn btn-sm" (click)="api.openFilmDetail(item.film.filmId)">Details</button>
              </div>
            </article>
          }
        </div>
      }
    }
  `
})
export class ForYouPageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);

  readonly serendipity = signal(false);
  readonly data = signal<RecommendationsResponse | null>(null);
  readonly seedCatalog = signal<FilmDto[]>([]);

  constructor() {
    effect(() => {
      this.api.profileVersion();
      this.load();
    });
  }

  ngOnInit(): void {
    this.api.getFilms({ pageSize: 8 }).subscribe(res => this.seedCatalog.set(res.items));
  }

  setMode(serendipity: boolean): void {
    this.serendipity.set(serendipity);
    this.load();
  }

  load(): void {
    this.api.getRecommendations(8, this.serendipity()).subscribe(res => this.data.set(res));
  }

  likeSeed(filmId: number): void {
    this.api.toggleLike(filmId).subscribe();
  }
}
