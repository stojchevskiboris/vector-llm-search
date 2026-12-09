import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import {
  EngineStatusResponse,
  PlotTwinsResponse,
  SimdBenchmarkResponse
} from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-analytics-page',
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Catalog Insights &amp; Engine Health</h1>
        <p class="page-subtitle">
          Vector memory footprint, rating/genre distributions, Nearest Plot Twins, and hardware-accelerated SIMD benchmark
        </p>
      </div>
      <div class="chip-row">
        <button class="btn btn-primary" (click)="runBenchmark()" [disabled]="benchLoading()">
          {{ benchLoading() ? 'Running SIMD...' : 'Run SIMD Benchmark' }}
        </button>
        @if (status() && !status()!.isDemoMode) {
          <button class="btn" (click)="reembed()" [disabled]="reembedLoading()">
            {{ reembedLoading() ? 'Re-Embedding...' : 'Re-Embed SQL Catalog' }}
          </button>
        }
      </div>
    </div>

    @if (status(); as s) {
      <div class="stat-grid">
        <div class="stat-box">
          <div class="stat-label">Indexed Films</div>
          <div class="stat-value">{{ s.filmCount | number }}</div>
        </div>
        <div class="stat-box">
          <div class="stat-label">Vector Space</div>
          <div class="stat-value">{{ s.vectorDimensions }}D</div>
        </div>
        <div class="stat-box">
          <div class="stat-label">RAM Footprint</div>
          <div class="stat-value">{{ s.vectorMemoryKb | number:'1.0-1' }} KB</div>
        </div>
        <div class="stat-box">
          <div class="stat-label">Query Cache</div>
          <div class="stat-value">{{ s.queryCacheHits }} / {{ s.totalQueries }}</div>
        </div>
        @if (s.runtimeStats; as rt) {
          <div class="stat-box">
            <div class="stat-label">Avg Runtime</div>
            <div class="stat-value">{{ rt.averageMinutes }} min</div>
          </div>
        }
      </div>

      @if (benchmark(); as b) {
        <div class="card" style="margin-bottom: 1rem; border-color: rgba(52, 211, 153, 0.45);">
          <div class="stat-label" style="margin-bottom: 0.65rem; color: var(--accent-emerald);">
            SIMD TensorPrimitives.Dot Benchmark Results
          </div>
          <div class="stat-grid" style="margin-bottom: 0;">
            <div>
              <div class="film-meta">Throughput</div>
              <div style="font-size: 1.35rem; font-weight: 700; color: var(--accent-amber);">
                {{ b.queriesPerSecond | number:'1.0-0' }} QPS
              </div>
            </div>
            <div>
              <div class="film-meta">Avg Full-Catalog Latency</div>
              <div style="font-size: 1.35rem; font-weight: 700; color: var(--accent-emerald);">
                {{ b.avgLatencyMs | number:'1.4-4' }} ms
              </div>
            </div>
            <div>
              <div class="film-meta">Vectors Scanned</div>
              <div style="font-size: 1.35rem; font-weight: 700;">{{ b.vectorsScanned | number }}</div>
            </div>
          </div>
        </div>
      }

      <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(320px, 1fr)); gap: 1rem; margin-bottom: 1rem;">
        <div class="card">
          <div class="stat-label" style="margin-bottom: 0.85rem;">Rating Distribution</div>
          @for (bucket of s.ratingDistribution; track bucket.label) {
            <div class="bar-row">
              <span>{{ bucket.label }}</span>
              <div class="score-bar-track">
                <div class="score-bar-fill" [style.width.%]="barPercent(bucket.count, maxCount(s.ratingDistribution))"></div>
              </div>
              <span style="text-align: right; color: var(--text-secondary);">{{ bucket.count }}</span>
            </div>
          }
        </div>

        <div class="card">
          <div class="stat-label" style="margin-bottom: 0.85rem;">Top Genres / Categories</div>
          @for (bucket of s.genreDistribution; track bucket.label) {
            <div class="bar-row">
              <span>{{ bucket.label }}</span>
              <div class="score-bar-track">
                <div class="score-bar-fill" style="background: linear-gradient(90deg, var(--accent-indigo), var(--accent-cyan));" [style.width.%]="barPercent(bucket.count, maxCount(s.genreDistribution))"></div>
              </div>
              <span style="text-align: right; color: var(--text-secondary);">{{ bucket.count }}</span>
            </div>
          }
        </div>
      </div>
    }

    @if (plotTwins(); as twins) {
      <div class="card">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.85rem; flex-wrap: wrap; gap: 0.5rem;">
          <div>
            <div class="stat-label">Nearest Plot Twins in Catalog</div>
            <div class="film-meta">Scanned {{ twins.pairsScanned | number }} pairwise vectors in {{ twins.elapsedMs }} ms</div>
          </div>
        </div>

        <div style="display: grid; gap: 0.55rem;">
          @for (pair of twins.pairs; track $index) {
            <div style="display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; padding: 0.65rem 0.85rem; background: var(--bg-elevated); border-radius: 10px; flex-wrap: wrap;">
              <div style="display: flex; align-items: center; gap: 0.6rem; flex-wrap: wrap;">
                <span class="chip chip-emerald">{{ (pair.similarity * 100) | number:'1.1-1' }}%</span>
                <button class="btn btn-sm" (click)="api.openFilmDetail(pair.filmA.filmId)">{{ pair.filmA.title }}</button>
                <span class="film-meta">⟷</span>
                <button class="btn btn-sm" (click)="api.openFilmDetail(pair.filmB.filmId)">{{ pair.filmB.title }}</button>
              </div>
              <span class="film-meta">
                {{ pair.filmA.categories.join('/') }} · {{ pair.filmB.categories.join('/') }}
              </span>
            </div>
          }
        </div>
      </div>
    }
  `
})
export class AnalyticsPageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);

  readonly status = signal<EngineStatusResponse | null>(null);
  readonly plotTwins = signal<PlotTwinsResponse | null>(null);
  readonly benchmark = signal<SimdBenchmarkResponse | null>(null);
  readonly benchLoading = signal(false);
  readonly reembedLoading = signal(false);

  ngOnInit(): void {
    this.api.getEngineStatus().subscribe(s => this.status.set(s));
    this.api.getPlotTwins(8).subscribe(t => this.plotTwins.set(t));
  }

  runBenchmark(): void {
    this.benchLoading.set(true);
    this.api.runBenchmark(400).subscribe({
      next: res => {
        this.benchmark.set(res);
        this.benchLoading.set(false);
      },
      error: () => this.benchLoading.set(false)
    });
  }

  reembed(): void {
    this.reembedLoading.set(true);
    this.api.reembedCatalog().subscribe({
      next: res => {
        this.api.showToast(res.message);
        this.reembedLoading.set(false);
        this.api.getEngineStatus().subscribe(s => this.status.set(s));
      },
      error: err => {
        this.api.showToast(err?.error?.message || 'Re-embed failed.');
        this.reembedLoading.set(false);
      }
    });
  }

  maxCount(list: { count: number }[]): number {
    return Math.max(1, ...list.map(x => x.count));
  }

  barPercent(count: number, max: number): number {
    return Math.max(6, Math.round((count / max) * 100));
  }
}
