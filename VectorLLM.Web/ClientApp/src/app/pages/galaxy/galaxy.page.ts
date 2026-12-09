import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ClusterDetailResponse, ClusterGalaxyResponse, GalaxyPointDto } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-galaxy-page',
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Topic Clusters &amp; 2D PCA Galaxy Map</h1>
        <p class="page-subtitle">
          Spherical K-Means++ clustering with automatic TF-IDF labeling projected into 2D space via Power-Iteration PCA
        </p>
      </div>
      <div style="display: flex; align-items: center; gap: 0.75rem;">
        <label style="font-size: 0.85rem; color: var(--text-secondary);">
          Clusters (K = {{ clusterCount() }}):
          <input
            type="range"
            min="3"
            max="10"
            [ngModel]="clusterCount()"
            (ngModelChange)="onClusterCountChange(+$event)"
            style="vertical-align: middle; margin-left: 0.4rem;"
          />
        </label>
      </div>
    </div>

    @if (galaxy(); as data) {
      <div class="card">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.75rem; flex-wrap: wrap; gap: 0.5rem;">
          <div class="stat-label">Interactive 2D PCA Semantic Galaxy ({{ data.galaxyPoints.length }} movies)</div>
          @if (hoveredPoint(); as pt) {
            <span class="chip chip-cyan">
              {{ pt.title }} · {{ pt.categories.join(', ') || pt.rating || 'N/A' }} (Cluster #{{ pt.clusterId + 1 }})
            </span>
          } @else {
            <span class="film-meta">Hover a star to preview · Click to inspect movie</span>
          }
        </div>

        <svg
          viewBox="0 0 800 420"
          style="width: 100%; height: auto; max-height: 420px; background: radial-gradient(circle at center, #131d35 0%, #090d18 85%); border: 1px solid var(--border); border-radius: 12px;">
          <!-- Crosshair axes -->
          <line x1="40" y1="210" x2="760" y2="210" stroke="#22304c" stroke-dasharray="4 4" />
          <line x1="400" y1="24" x2="400" y2="396" stroke="#22304c" stroke-dasharray="4 4" />
          <text x="748" y="204" fill="#6c7a96" font-size="11" text-anchor="end">PC1</text>
          <text x="408" y="38" fill="#6c7a96" font-size="11">PC2</text>

          @for (pt of data.galaxyPoints; track pt.filmId) {
            <g
              style="cursor: pointer;"
              (mouseenter)="hoveredPoint.set(pt)"
              (mouseleave)="hoveredPoint.set(null)"
              (click)="api.openFilmDetail(pt.filmId)">
              <circle
                [attr.cx]="mapX(pt.x)"
                [attr.cy]="mapY(pt.y)"
                [attr.r]="selectedClusterId() === pt.clusterId || hoveredPoint()?.filmId === pt.filmId ? 8 : 5.5"
                [attr.fill]="clusterColor(pt.clusterId)"
                [attr.opacity]="selectedClusterId() === null || selectedClusterId() === pt.clusterId ? 0.92 : 0.25"
                stroke="#0b0f19"
                stroke-width="1.5"
              />
              @if (data.galaxyPoints.length <= 40 || hoveredPoint()?.filmId === pt.filmId) {
                <text
                  [attr.x]="mapX(pt.x) + 9"
                  [attr.y]="mapY(pt.y) + 4"
                  fill="#cbd5e1"
                  font-size="10">
                  {{ pt.title }}
                </text>
              }
            </g>
          }
        </svg>
      </div>

      <div class="results-grid" style="margin-top: 1.25rem;">
        @for (c of data.clusters; track c.clusterId) {
          <article
            class="film-card"
            style="cursor: pointer;"
            [style.border-color]="selectedClusterId() === c.clusterId ? clusterColor(c.clusterId) : null"
            (click)="selectCluster(c.clusterId)">
            <div class="film-card-header">
              <div style="display: flex; align-items: center; gap: 0.55rem;">
                <span
                  style="width: 12px; height: 12px; border-radius: 50%; display: inline-block; flex-shrink: 0;"
                  [style.background]="clusterColor(c.clusterId)"></span>
                <h3 class="film-title" style="font-size: 0.96rem;">#{{ c.clusterId + 1 }} {{ c.label }}</h3>
              </div>
              <span class="chip">{{ c.memberCount }} films</span>
            </div>

            <div class="film-meta">Cohesion: {{ (c.cohesion * 100) | number:'1.0-1' }}%</div>

            <div class="chip-row">
              @for (kw of c.topKeywords; track kw) {
                <span class="chip chip-cyan">{{ kw }}</span>
              }
            </div>

            <div class="film-meta">
              Top picks:
              @for (f of c.representativeFilms.slice(0, 3); track f.filmId; let last = $last) {
                {{ f.title }}@if (!last) {, }
              }
            </div>
          </article>
        }
      </div>

      @if (clusterDetail(); as detail) {
        <div class="card" style="margin-top: 1.25rem;">
          <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.75rem;">
            <div>
              <h3 style="margin: 0;">Cluster #{{ detail.cluster.clusterId + 1 }}: {{ detail.cluster.label }}</h3>
              <div class="film-meta">Showing {{ detail.members.length }} of {{ detail.cluster.memberCount }} members sorted by centroid cohesion</div>
            </div>
            <button class="btn btn-sm" (click)="clearClusterSelection()">Show All Clusters</button>
          </div>
          <div class="results-grid">
            @for (m of detail.members; track m.film.filmId) {
              <article class="film-card">
                <div class="film-card-header">
                  <h4 class="film-title" (click)="api.openFilmDetail(m.film.filmId)">{{ m.film.title }}</h4>
                  <span class="chip chip-emerald">{{ (m.finalScore * 100) | number:'1.0-0' }}%</span>
                </div>
                <p class="film-desc">{{ m.film.description }}</p>
              </article>
            }
          </div>
        </div>
      }
    }
  `
})
export class GalaxyPageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);

  private readonly palette = [
    '#22d3ee', '#fbbf24', '#34d399', '#fb7185', '#a78bfa',
    '#fb923c', '#38bdf8', '#4ade80', '#f472b6', '#facc15'
  ];

  readonly clusterCount = signal(6);
  readonly galaxy = signal<ClusterGalaxyResponse | null>(null);
  readonly hoveredPoint = signal<GalaxyPointDto | null>(null);
  readonly selectedClusterId = signal<number | null>(null);
  readonly clusterDetail = signal<ClusterDetailResponse | null>(null);

  ngOnInit(): void {
    this.loadClusters();
  }

  onClusterCountChange(k: number): void {
    this.clusterCount.set(k);
    this.selectedClusterId.set(null);
    this.clusterDetail.set(null);
    this.loadClusters();
  }

  loadClusters(): void {
    this.api.getClusters(this.clusterCount()).subscribe(res => {
      this.galaxy.set(res);
      this.clusterCount.set(res.requestedK);
    });
  }

  selectCluster(clusterId: number): void {
    if (this.selectedClusterId() === clusterId) {
      this.clearClusterSelection();
      return;
    }
    this.selectedClusterId.set(clusterId);
    this.api.getClusterDetail(clusterId, this.clusterCount(), 20).subscribe(res => this.clusterDetail.set(res));
  }

  clearClusterSelection(): void {
    this.selectedClusterId.set(null);
    this.clusterDetail.set(null);
  }

  clusterColor(clusterId: number): string {
    return this.palette[clusterId % this.palette.length];
  }

  mapX(x: number): number {
    return 70 + ((x + 1) / 2) * 660;
  }

  mapY(y: number): number {
    return 385 - ((y + 1) / 2) * 350;
  }
}
