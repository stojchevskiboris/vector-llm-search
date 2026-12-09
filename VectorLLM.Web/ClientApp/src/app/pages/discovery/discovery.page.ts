import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import {
  FilmDto,
  GroupBlendResponse,
  GroupParticipantInput,
  SemanticBridgeResponse,
  VectorAlgebraResponse
} from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

@Component({
  selector: 'app-discovery-page',
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Vector Discovery Lab</h1>
        <p class="page-subtitle">
          Explore embedding geometry with Movie Math, Max-Min Group Movie Night Blending, and Semantic Movie Bridges
        </p>
      </div>
    </div>

    <div class="tab-bar">
      <button class="tab-btn" [class.active]="activeTab() === 'algebra'" (click)="activeTab.set('algebra')">
        Vector Algebra Studio
      </button>
      <button class="tab-btn" [class.active]="activeTab() === 'group'" (click)="activeTab.set('group')">
        Group Movie Night Blender
      </button>
      <button class="tab-btn" [class.active]="activeTab() === 'bridge'" (click)="activeTab.set('bridge')">
        Semantic Movie Bridge
      </button>
    </div>

    <!-- TAB 1: VECTOR ALGEBRA -->
    @if (activeTab() === 'algebra') {
      <div class="card">
        <form (ngSubmit)="solveAlgebra()" style="display: flex; gap: 0.6rem; flex-wrap: wrap;">
          <input
            class="input"
            style="flex: 1; min-width: 260px;"
            name="equation"
            [ngModel]="equation()"
            (ngModelChange)="equation.set($event)"
            placeholder="e.g. STARSHIP HORIZON + romantic comedy - horror"
          />
          <button class="btn btn-primary" type="submit" [disabled]="algebraLoading() || !equation().trim()">
            {{ algebraLoading() ? 'Solving...' : 'Solve Equation' }}
          </button>
        </form>

        <div class="chip-row" style="margin-top: 0.75rem;">
          <span class="film-meta" style="align-self: center;">Presets:</span>
          @for (p of algebraPresets; track p) {
            <button type="button" class="chip chip-clickable" (click)="equation.set(p); solveAlgebra()">{{ p }}</button>
          }
        </div>
      </div>

      @if (algebraResult(); as res) {
        <div class="card" style="margin-top: 1rem;">
          <div class="stat-label" style="margin-bottom: 0.5rem;">Resolved Operands</div>
          <div class="chip-row">
            @for (op of res.operands; track $index) {
              <span class="chip" [class.chip-emerald]="op.weight >= 0 && op.isFilm" [class.chip-cyan]="op.weight >= 0 && !op.isFilm" [class.chip-rose]="op.weight < 0">
                {{ op.weight >= 0 ? '+' : '-' }} [{{ op.isFilm ? 'FILM' : 'CONCEPT' }}] {{ op.label }}
              </span>
            }
          </div>
        </div>

        <div class="results-grid">
          @for (item of res.results; track item.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(item.film.filmId)">{{ item.film.title }}</h3>
                  <div class="film-meta">{{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m · {{ item.film.categories.join(', ') }}</div>
                </div>
                <span class="chip chip-emerald">{{ (item.finalScore * 100) | number:'1.0-1' }}%</span>
              </div>
              <p class="film-desc">{{ item.film.description }}</p>
              <div class="film-actions">
                <span class="film-meta">{{ item.reason }}</span>
                <button class="btn btn-sm" (click)="api.openFilmDetail(item.film.filmId)">Details</button>
              </div>
            </article>
          }
        </div>
      }
    }

    <!-- TAB 2: GROUP BLENDER -->
    @if (activeTab() === 'group') {
      <div class="card">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.85rem; flex-wrap: wrap; gap: 0.5rem;">
          <div class="film-meta">
            Optimizes Max-Min Fairness (<code>0.60 × min + 0.40 × avg</code>) across 2–5 people so nobody hates the pick.
          </div>
          <button
            class="btn btn-sm"
            type="button"
            (click)="addParticipant()"
            [disabled]="participants().length >= 5">
            + Add Person
          </button>
        </div>

        <div style="display: grid; gap: 0.65rem;">
          @for (p of participants(); track $index; let i = $index) {
            <div style="display: grid; grid-template-columns: 160px 1fr auto; gap: 0.6rem; align-items: center;">
              <input
                class="input"
                [ngModel]="p.name"
                (ngModelChange)="updateParticipant(i, 'name', $event)"
                [name]="'pname_' + i"
                placeholder="Name"
              />
              <input
                class="input"
                [ngModel]="p.preference"
                (ngModelChange)="updateParticipant(i, 'preference', $event)"
                [name]="'ppref_' + i"
                placeholder="Favorite movie title or mood (e.g. space adventure, romantic comedy)"
              />
              <button
                class="btn btn-sm"
                type="button"
                (click)="removeParticipant(i)"
                [disabled]="participants().length <= 2">
                Remove
              </button>
            </div>
          }
        </div>

        <div style="margin-top: 1rem;">
          <button class="btn btn-primary" (click)="runGroupBlend()" [disabled]="groupLoading()">
            {{ groupLoading() ? 'Blending...' : 'Find Fair Group Picks' }}
          </button>
        </div>
      </div>

      @if (groupResult(); as res) {
        <div class="results-grid">
          @for (pick of res.picks; track pick.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(pick.film.filmId)">{{ pick.film.title }}</h3>
                  <div class="film-meta">{{ pick.film.rating || 'N/A' }} · {{ pick.film.length || 0 }}m · {{ pick.film.categories.join(', ') }}</div>
                </div>
                <span class="chip chip-emerald">Fair {{ (pick.fairnessScore * 100) | number:'1.0-1' }}%</span>
              </div>

              <div class="film-meta">
                Avg {{ (pick.averageScore * 100) | number:'1.0-0' }}% · Floor {{ (pick.minParticipantScore * 100) | number:'1.0-0' }}%
              </div>

              <div style="display: grid; gap: 0.35rem;">
                @for (ps of pick.participantScores; track ps.participant) {
                  <div style="font-size: 0.8rem;">
                    <div style="display: flex; justify-content: space-between;">
                      <span>{{ ps.participant }}</span>
                      <span>{{ (ps.score * 100) | number:'1.0-0' }}%</span>
                    </div>
                    <div class="score-bar-track">
                      <div class="score-bar-fill" [style.width.%]="clampPercent(ps.score)"></div>
                    </div>
                  </div>
                }
              </div>

              <div class="film-actions">
                <span class="film-meta">\${{ (pick.film.rentalRate ?? 0) | number:'1.2-2' }}</span>
                <button class="btn btn-sm" (click)="api.openFilmDetail(pick.film.filmId)">Details</button>
              </div>
            </article>
          }
        </div>
      }
    }

    <!-- TAB 3: SEMANTIC BRIDGE -->
    @if (activeTab() === 'bridge') {
      <div class="card">
        <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 0.8rem; align-items: end;">
          <label style="display: flex; flex-direction: column; gap: 0.3rem; font-size: 0.82rem; color: var(--text-secondary);">
            Starting Movie
            <select class="select" [ngModel]="startFilmId()" (ngModelChange)="startFilmId.set(+$event)" name="startFilmId">
              @for (f of catalog(); track f.filmId) {
                <option [value]="f.filmId">{{ f.title }} ({{ f.categories.join('/') || f.rating || 'N/A' }})</option>
              }
            </select>
          </label>

          <label style="display: flex; flex-direction: column; gap: 0.3rem; font-size: 0.82rem; color: var(--text-secondary);">
            Destination Movie
            <select class="select" [ngModel]="endFilmId()" (ngModelChange)="endFilmId.set(+$event)" name="endFilmId">
              @for (f of catalog(); track f.filmId) {
                <option [value]="f.filmId">{{ f.title }} ({{ f.categories.join('/') || f.rating || 'N/A' }})</option>
              }
            </select>
          </label>

          <label style="display: flex; flex-direction: column; gap: 0.3rem; font-size: 0.82rem; color: var(--text-secondary);">
            Stepping Stones ({{ bridgeSteps() }})
            <input type="range" min="1" max="7" [ngModel]="bridgeSteps()" (ngModelChange)="bridgeSteps.set(+$event)" name="bridgeSteps" />
          </label>

          <button class="btn btn-primary" (click)="buildBridge()" [disabled]="bridgeLoading() || !startFilmId() || !endFilmId()">
            {{ bridgeLoading() ? 'Interpolating...' : 'Build Bridge' }}
          </button>
        </div>
      </div>

      @if (bridgeResult(); as res) {
        <div style="display: flex; flex-direction: column; gap: 0.65rem; margin-top: 1.15rem;">
          @for (step of res.steps; track step.stepIndex; let i = $index) {
            @if (i > 0) {
              <div style="padding-left: 1.2rem; color: var(--text-muted); font-size: 0.82rem;">
                ↓ Hop cosine similarity: <strong>{{ (step.similarityToPrevious * 100) | number:'1.0-1' }}%</strong>
                (t = {{ step.progressT | number:'1.2-2' }})
              </div>
            }
            <div class="card" style="cursor: pointer;" (click)="api.openFilmDetail(step.film.filmId)">
              <div class="film-card-header">
                <div style="display: flex; align-items: center; gap: 0.65rem; flex-wrap: wrap;">
                  <span class="chip" [class.chip-amber]="step.isEndpoint" [class.chip-cyan]="!step.isEndpoint">
                    {{ i === 0 ? 'START' : i === res.steps.length - 1 ? 'DESTINATION' : ('HOP ' + i) }}
                  </span>
                  <strong style="font-size: 1.02rem;">{{ step.film.title }}</strong>
                  <span class="film-meta">{{ step.film.categories.join(', ') }} · {{ step.film.rating || 'N/A' }} · {{ step.film.length || 0 }}m</span>
                </div>
                <button class="btn btn-sm" (click)="$event.stopPropagation(); api.openFilmDetail(step.film.filmId)">Details</button>
              </div>
              <p style="margin: 0.5rem 0 0; color: var(--text-secondary); font-size: 0.88rem;">{{ step.film.description }}</p>
            </div>
          }
        </div>
      }
    }
  `
})
export class DiscoveryPageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);
  private readonly route = inject(ActivatedRoute);

  readonly activeTab = signal<'algebra' | 'group' | 'bridge'>('algebra');

  // Vector Algebra
  readonly equation = signal('STARSHIP HORIZON + romantic comedy - horror');
  readonly algebraPresets = [
    'STARSHIP HORIZON + romantic comedy - horror',
    'HAUNTED MANOR + funny comedy - dark horror',
    'epic medieval battle + dragon - horror'
  ];
  readonly algebraLoading = signal(false);
  readonly algebraResult = signal<VectorAlgebraResponse | null>(null);

  // Group Blend
  readonly participants = signal<GroupParticipantInput[]>([
    { name: 'Alex', preference: 'space starship astronaut galaxy' },
    { name: 'Sam', preference: 'romantic love story wedding' }
  ]);
  readonly groupLoading = signal(false);
  readonly groupResult = signal<GroupBlendResponse | null>(null);

  // Bridge
  readonly catalog = signal<FilmDto[]>([]);
  readonly startFilmId = signal(1);
  readonly endFilmId = signal(4);
  readonly bridgeSteps = signal(3);
  readonly bridgeLoading = signal(false);
  readonly bridgeResult = signal<SemanticBridgeResponse | null>(null);

  ngOnInit(): void {
    const qp = this.route.snapshot.queryParamMap;
    const tab = qp.get('tab');
    if (tab === 'algebra' || tab === 'group' || tab === 'bridge') {
      this.activeTab.set(tab);
    }
    const startParam = Number(qp.get('startFilmId'));

    this.api.getFilms({ pageSize: 100 }).subscribe(res => {
      this.catalog.set(res.items);
      if (res.items.length >= 2) {
        this.startFilmId.set(startParam || res.items[0].filmId);
        const fallbackEnd = res.items.find(f => f.filmId !== this.startFilmId())?.filmId ?? res.items[1].filmId;
        this.endFilmId.set(fallbackEnd);
      }
    });
  }

  solveAlgebra(): void {
    const eq = this.equation().trim();
    if (!eq) return;
    this.algebraLoading.set(true);
    this.api.solveVectorAlgebra(eq, 8).subscribe({
      next: res => {
        this.algebraResult.set(res);
        this.algebraLoading.set(false);
      },
      error: () => this.algebraLoading.set(false)
    });
  }

  addParticipant(): void {
    if (this.participants().length >= 5) return;
    this.participants.update(list => [...list, { name: `Guest ${list.length + 1}`, preference: 'action adventure' }]);
  }

  removeParticipant(index: number): void {
    if (this.participants().length <= 2) return;
    this.participants.update(list => list.filter((_, i) => i !== index));
  }

  updateParticipant(index: number, field: 'name' | 'preference', value: string): void {
    this.participants.update(list => list.map((item, i) => (i === index ? { ...item, [field]: value } : item)));
  }

  runGroupBlend(): void {
    this.groupLoading.set(true);
    this.api.blendGroup(this.participants(), 6).subscribe({
      next: res => {
        this.groupResult.set(res);
        this.groupLoading.set(false);
      },
      error: () => this.groupLoading.set(false)
    });
  }

  buildBridge(): void {
    this.bridgeLoading.set(true);
    this.api.buildSemanticBridge(this.startFilmId(), this.endFilmId(), this.bridgeSteps()).subscribe({
      next: res => {
        this.bridgeResult.set(res);
        this.bridgeLoading.set(false);
      },
      error: () => this.bridgeLoading.set(false)
    });
  }

  clampPercent(score: number): number {
    return Math.max(4, Math.min(100, Math.round(score * 100)));
  }
}
