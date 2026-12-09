import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LoaderComponent } from '../../components/loader/loader.component';
import { ClusterDetailResponse, ClusterGalaxyResponse, GalaxyPointDto } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-galaxy-page',
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Topic Clusters</h1>
        <p class="page-subtitle">
          K-Means++ movie groupings and 2D PCA map — click any cluster to filter the map and browse its films
        </p>
      </div>
      <div class="action-group-inline">
        <span class="film-meta">Clusters:</span>
        <div class="btn-group" role="group" aria-label="Cluster count">
          @for (k of clusterPresets; track k) {
            <button
              type="button"
              class="btn btn-sm"
              [class.btn-active]="clusterCount() === k"
              (click)="onClusterCountChange(k)">
              {{ k }}
            </button>
          }
        </div>
      </div>
    </div>

    @if (loading() && !galaxy()) {
      <div class="card"><app-loader label="Computing clusters and 2D projection..." /></div>
    } @else if (galaxy(); as data) {
      <div class="card">
        <div class="action-toolbar" style="margin-bottom: 0.75rem;">
          <span class="section-label">2D PCA Map ({{ data.galaxyPoints.length }} films)</span>
          @if (hoveredPoint(); as pt) {
            <span class="pill pill-accent">
              {{ pt.title }} · {{ pt.categories.join(', ') || pt.rating || 'N/A' }} (Cluster #{{ pt.clusterId + 1 }})
            </span>
          } @else {
            <span class="film-meta">Hover a point to preview · Click to open details</span>
          }
        </div>

        @if (loading()) {
          <app-loader variant="bar" label="Recomputing clusters" />
        }

        <svg
          viewBox="0 0 800 400"
          style="width: 100%; height: auto; max-height: 400px; background: #fafaf8; border: 1px solid var(--border); border-radius: var(--radius-md); margin-top: 0.5rem;">
          <line x1="40" y1="200" x2="760" y2="200" stroke="#e4e4df" stroke-dasharray="4 4" />
          <line x1="400" y1="24" x2="400" y2="376" stroke="#e4e4df" stroke-dasharray="4 4" />
          <text x="748" y="194" fill="#71717a" font-size="11" text-anchor="end">PC1</text>
          <text x="408" y="38" fill="#71717a" font-size="11">PC2</text>

          @for (pt of data.galaxyPoints; track pt.filmId) {
            <g
              style="cursor: pointer;"
              (mouseenter)="hoveredPoint.set(pt)"
              (mouseleave)="hoveredPoint.set(null)"
              (click)="api.openFilmDetail(pt.filmId)">
              <circle
                [attr.cx]="mapX(pt.x)"
                [attr.cy]="mapY(pt.y)"
                [attr.r]="selectedClusterId() === pt.clusterId || hoveredPoint()?.filmId === pt.filmId ? 7.5 : 5.5"
                [attr.fill]="clusterColor(pt.clusterId)"
                [attr.opacity]="selectedClusterId() === null || selectedClusterId() === pt.clusterId ? 0.92 : 0.22"
                stroke="#ffffff"
                stroke-width="1.5"
              />
              @if (data.galaxyPoints.length <= 40 || hoveredPoint()?.filmId === pt.filmId) {
                <text
                  [attr.x]="mapX(pt.x) + 9"
                  [attr.y]="mapY(pt.y) + 4"
                  fill="#3f3f46"
                  font-size="10">
                  {{ pt.title }}
                </text>
              }
            </g>
          }
        </svg>
      </div>

      <div class="results-grid" style="margin-top: 1.1rem;" [class.is-loading]="loading()">
        @for (c of data.clusters; track c.clusterId) {
          <article
            class="film-card"
            style="cursor: pointer;"
            [style.border-color]="selectedClusterId() === c.clusterId ? clusterColor(c.clusterId) : null"
            (click)="selectCluster(c.clusterId)">
            <div class="film-card-header">
              <div style="display: flex; align-items: center; gap: 0.5rem;">
                <span
                  style="width: 10px; height: 10px; border-radius: 50%; display: inline-block; flex-shrink: 0;"
                  [style.background]="clusterColor(c.clusterId)"></span>
                <h3 class="film-title" style="font-size: 0.92rem;">#{{ c.clusterId + 1 }} {{ c.label }}</h3>
              </div>
              <span class="pill">{{ c.memberCount }} films</span>
            </div>

            <div class="film-meta">Cohesion: {{ (c.cohesion * 100) | number:'1.0-1' }}%</div>

            <div class="pill-row">
              @for (kw of c.topKeywords; track kw) {
                <span class="pill">{{ kw }}</span>
              }
            </div>

            <div class="film-meta">
              Sample:
              @for (f of c.representativeFilms.slice(0, 3); track f.filmId; let last = $last) {
                {{ f.title }}@if (!last) {, }
              }
            </div>
          </article>
        }
      </div>

      @if (detailLoading()) {
        <div class="card" style="margin-top: 1.1rem;"><app-loader label="Loading cluster members..." /></div>
      } @else if (clusterDetail(); as detail) {
        <div class="card" style="margin-top: 1.1rem;">
          <div class="action-toolbar" style="margin-bottom: 0.75rem;">
            <div>
              <h3 style="margin: 0; font-size: 1.02rem;">Cluster #{{ detail.cluster.clusterId + 1 }}: {{ detail.cluster.label }}</h3>
              <div class="film-meta">Showing {{ detail.members.length }} of {{ detail.cluster.memberCount }} members</div>
            </div>
            <button class="btn btn-sm" (click)="clearClusterSelection()">Show All Clusters</button>
          </div>
          <div class="results-grid">
            @for (m of detail.members; track m.film.filmId) {
              <article class="film-card">
                <div class="film-card-header">
                  <h4 class="film-title" (click)="api.openFilmDetail(m.film.filmId)">{{ m.film.title }}</h4>
                  <span class="pill pill-positive">{{ (m.finalScore * 100) | number:'1.0-0' }}%</span>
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

  // Restrained, legible editorial categorical palette for light surfaces
  private readonly palette = [
    '#2563eb', '#0d9488', '#d97706', '#dc2626', '#7c3aed',
    '#4f46e5', '#059669', '#ea580c', '#db2777', '#475569'
  ];

  readonly clusterPresets = [3, 4, 5, 6, 8, 10];
  readonly clusterCount = signal(6);
  readonly loading = signal(false);
  readonly detailLoading = signal(false);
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
    this.loading.set(true);
    this.api.getClusters(this.clusterCount()).subscribe({
      next: res => {
        this.galaxy.set(res);
        this.clusterCount.set(res.requestedK);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  selectCluster(clusterId: number): void {
    if (this.selectedClusterId() === clusterId) {
      this.clearClusterSelection();
      return;
    }
    this.selectedClusterId.set(clusterId);
    this.detailLoading.set(true);
    this.api.getClusterDetail(clusterId, this.clusterCount(), 20).subscribe({
      next: res => {
        this.clusterDetail.set(res);
        this.detailLoading.set(false);
      },
      error: () => this.detailLoading.set(false)
    });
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
    return 365 - ((y + 1) / 2) * 330;
  }
}
