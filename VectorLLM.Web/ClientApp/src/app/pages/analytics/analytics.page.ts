import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { LoaderComponent } from '../../components/loader/loader.component';
import {
  EngineStatusResponse,
  PlotTwinsResponse,
  SimdBenchmarkResponse
} from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-analytics-page',
  imports: [CommonModule, LoaderComponent],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Catalog Insights</h1>
        <p class="page-subtitle">
          Index metrics, rating and genre distributions, nearest plot twins, and SIMD throughput
        </p>
      </div>
      <div class="btn-group" role="group" aria-label="Engine diagnostics">
        <button class="btn btn-sm btn-primary" (click)="runBenchmark()" [disabled]="benchLoading()">
          @if (benchLoading()) {
            <app-loader variant="inline" label="Benchmarking" />
          } @else {
            Run SIMD Benchmark
          }
        </button>
        @if (status() && !status()!.isDemoMode) {
          <button class="btn btn-sm" (click)="reembed()" [disabled]="reembedLoading()">
            @if (reembedLoading()) {
              <app-loader variant="inline" label="Re-Embedding" />
            } @else {
              Re-Embed SQL Catalog
            }
          </button>
        }
      </div>
    </div>

    @if (loading() && !status()) {
      <div class="card"><app-loader label="Loading catalog metrics..." /></div>
    } @else if (status(); as s) {
      <div class="stat-grid">
        <div class="stat-box">
          <div class="section-label">Indexed Films</div>
          <div class="stat-value">{{ s.filmCount | number }}</div>
        </div>
        <div class="stat-box">
          <div class="section-label">Vector Space</div>
          <div class="stat-value">{{ s.vectorDimensions }}D</div>
        </div>
        <div class="stat-box">
          <div class="section-label">RAM Footprint</div>
          <div class="stat-value">{{ s.vectorMemoryKb | number:'1.0-1' }} KB</div>
        </div>
        <div class="stat-box">
          <div class="section-label">Query Cache</div>
          <div class="stat-value">{{ s.queryCacheHits }} / {{ s.totalQueries }}</div>
        </div>
        @if (s.runtimeStats; as rt) {
          <div class="stat-box">
            <div class="section-label">Avg Runtime</div>
            <div class="stat-value">{{ rt.averageMinutes }} min</div>
          </div>
        }
      </div>

      @if (benchmark(); as b) {
        <div class="card" style="margin-bottom: 1rem; border-color: var(--positive-border); background: var(--positive-bg);">
          <div class="section-label" style="margin-bottom: 0.6rem; color: var(--positive-text);">
            SIMD TensorPrimitives.Dot Benchmark
          </div>
          <div class="stat-grid" style="margin-bottom: 0;">
            <div>
              <div class="film-meta">Throughput</div>
              <div class="stat-value" style="font-size: 1.25rem;">{{ b.queriesPerSecond | number:'1.0-0' }} QPS</div>
            </div>
            <div>
              <div class="film-meta">Avg Full-Catalog Latency</div>
              <div class="stat-value" style="font-size: 1.25rem;">{{ b.avgLatencyMs | number:'1.4-4' }} ms</div>
            </div>
            <div>
              <div class="film-meta">Vectors Scanned</div>
              <div class="stat-value" style="font-size: 1.25rem;">{{ b.vectorsScanned | number }}</div>
            </div>
          </div>
        </div>
      }

      <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(310px, 1fr)); gap: 0.9rem; margin-bottom: 1rem;">
        <div class="card">
          <div class="section-label" style="margin-bottom: 0.8rem;">Rating Distribution</div>
          @for (bucket of s.ratingDistribution; track bucket.label) {
            <div class="bar-row">
              <span>{{ bucket.label }}</span>
              <div class="score-track">
                <div class="score-fill" [style.width.%]="barPercent(bucket.count, maxCount(s.ratingDistribution))"></div>
              </div>
              <span class="film-meta" style="text-align: right;">{{ bucket.count }}</span>
            </div>
          }
        </div>

        <div class="card">
          <div class="section-label" style="margin-bottom: 0.8rem;">Top Genres</div>
          @for (bucket of s.genreDistribution; track bucket.label) {
            <div class="bar-row">
              <span>{{ bucket.label }}</span>
              <div class="score-track">
                <div class="score-fill score-fill-muted" [style.width.%]="barPercent(bucket.count, maxCount(s.genreDistribution))"></div>
              </div>
              <span class="film-meta" style="text-align: right;">{{ bucket.count }}</span>
            </div>
          }
        </div>
      </div>
    }

    @if (plotTwins(); as twins) {
      <div class="card">
        <div style="margin-bottom: 0.8rem;">
          <div class="section-label">Nearest Plot Twins</div>
          <div class="film-meta">Scanned {{ twins.pairsScanned | number }} pairs in {{ twins.elapsedMs }} ms</div>
        </div>

        <div style="display: grid; gap: 0.45rem;">
          @for (pair of twins.pairs; track $index) {
            <div style="display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; padding: 0.55rem 0.75rem; background: var(--bg-subtle); border: 1px solid var(--border); border-radius: var(--radius-sm); flex-wrap: wrap;">
              <div class="action-group-inline">
                <span class="pill pill-positive">{{ (pair.similarity * 100) | number:'1.1-1' }}%</span>
                <div class="btn-group" role="group" aria-label="Plot twin pair">
                  <button class="btn btn-sm" (click)="api.openFilmDetail(pair.filmA.filmId)">{{ pair.filmA.title }}</button>
                  <button class="btn btn-sm" (click)="api.openFilmDetail(pair.filmB.filmId)">{{ pair.filmB.title }}</button>
                </div>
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

  readonly loading = signal(false);
  readonly status = signal<EngineStatusResponse | null>(null);
  readonly plotTwins = signal<PlotTwinsResponse | null>(null);
  readonly benchmark = signal<SimdBenchmarkResponse | null>(null);
  readonly benchLoading = signal(false);
  readonly reembedLoading = signal(false);

  ngOnInit(): void {
    this.loading.set(true);
    this.api.getEngineStatus().subscribe({
      next: s => {
        this.status.set(s);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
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
