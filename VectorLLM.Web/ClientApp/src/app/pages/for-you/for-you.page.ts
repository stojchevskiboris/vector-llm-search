import { CommonModule } from '@angular/common';
import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { LoaderComponent } from '../../components/loader/loader.component';
import { FilmDto, RecommendationsResponse } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-for-you-page',
  imports: [CommonModule, LoaderComponent],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">
          {{ serendipity() ? 'Serendipity Picks' : 'For You' }}
        </h1>
        <p class="page-subtitle">
          Personalized recommendations based on your Liked and Disliked films
        </p>
      </div>
      <div class="btn-group" role="group" aria-label="Recommendation mode">
        <button class="btn btn-sm" [class.btn-active]="!serendipity()" (click)="setMode(false)">For You</button>
        <button class="btn btn-sm" [class.btn-active]="serendipity()" (click)="setMode(true)">Serendipity</button>
      </div>
    </div>

    @if (loading() && !data()) {
      <div class="card"><app-loader label="Computing personalized recommendations..." /></div>
    } @else if (data(); as res) {
      @if (loading()) {
        <app-loader variant="bar" label="Refreshing recommendations" />
      }

      @if (res.likedCount === 0) {
        <div class="card">
          <h3 style="margin: 0 0 0.25rem; font-size: 1.02rem;">Start with a few likes</h3>
          <p class="page-subtitle" style="margin-bottom: 1rem;">
            Like 1–3 movies below to build your taste profile and generate recommendations.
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
                  <button class="btn btn-sm btn-primary" (click)="likeSeed(film.filmId)">Like</button>
                  <button class="btn btn-sm" (click)="api.openFilmDetail(film.filmId)">Details</button>
                </div>
              </article>
            }
          </div>
        </div>
      } @else {
        <div class="pill-row" style="margin-bottom: 0.75rem;">
          <span class="pill pill-positive">Liked: {{ res.likedCount }}</span>
          <span class="pill pill-negative">Disliked: {{ res.dislikedCount }}</span>
          <span class="pill pill-accent">{{ res.serendipityMode ? 'Outside your usual genres' : 'Closest to your taste' }}</span>
        </div>

        <div class="results-grid" [class.is-loading]="loading()">
          @for (item of res.items; track item.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(item.film.filmId)">{{ item.film.title }}</h3>
                  <div class="film-meta">{{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m · \${{ (item.film.rentalRate ?? 0) | number:'1.2-2' }}</div>
                </div>
                <span class="pill" [class.pill-positive]="!item.isSerendipityPick" [class.pill-saved]="item.isSerendipityPick">
                  {{ (item.tasteScore * 100) | number:'1.0-0' }}%
                </span>
              </div>

              <div class="pill-row">
                @for (cat of item.film.categories; track cat) {
                  <span class="pill">{{ cat }}</span>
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
                <div class="btn-group" role="group" aria-label="Recommendation feedback">
                  <button class="btn btn-sm" (click)="api.toggleLike(item.film.filmId).subscribe()">Like</button>
                  <button class="btn btn-sm" (click)="api.toggleDislike(item.film.filmId).subscribe()">Dislike</button>
                  <button class="btn btn-sm" [class.btn-state-watch]="item.film.isWatchlisted" (click)="api.toggleWatchlist(item.film.filmId).subscribe()">
                    {{ item.film.isWatchlisted ? 'Saved' : 'Save' }}
                  </button>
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
  readonly loading = signal(false);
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
    this.loading.set(true);
    this.api.getRecommendations(8, this.serendipity()).subscribe({
      next: res => {
        this.data.set(res);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  likeSeed(filmId: number): void {
    this.api.toggleLike(filmId).subscribe();
  }
}
