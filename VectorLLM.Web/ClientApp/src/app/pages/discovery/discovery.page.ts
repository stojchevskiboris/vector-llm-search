import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { LoaderComponent } from '../../components/loader/loader.component';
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
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Discovery Tools</h1>
        <p class="page-subtitle">
          Combine movie concepts, blend preferences for a group, or step smoothly between any two titles
        </p>
      </div>
    </div>

    <div class="tab-bar" role="tablist">
      <button class="tab-btn" [class.active]="activeTab() === 'algebra'" (click)="activeTab.set('algebra')">
        Movie Math
      </button>
      <button class="tab-btn" [class.active]="activeTab() === 'group'" (click)="activeTab.set('group')">
        Group Movie Night
      </button>
      <button class="tab-btn" [class.active]="activeTab() === 'bridge'" (click)="activeTab.set('bridge')">
        Movie Bridge
      </button>
    </div>

    <!-- TAB 1: VECTOR ALGEBRA -->
    @if (activeTab() === 'algebra') {
      <div class="card">
        <form (ngSubmit)="solveAlgebra()" style="display: flex; gap: 0.5rem; flex-wrap: wrap;">
          <input
            class="input"
            style="flex: 1; min-width: 260px;"
            name="equation"
            [ngModel]="equation()"
            (ngModelChange)="equation.set($event)"
            placeholder="e.g. STARSHIP HORIZON + romantic comedy - horror"
          />
          <button class="btn btn-primary" type="submit" [disabled]="algebraLoading() || !equation().trim()">
            @if (algebraLoading()) {
              <app-loader variant="inline" label="Solving" />
            } @else {
              Solve Equation
            }
          </button>
        </form>

        <div class="filter-row" style="margin-top: 0.8rem;">
          <span class="filter-label">Presets</span>
          <div class="pill-row">
            @for (p of algebraPresets; track p) {
              <button type="button" class="pill pill-btn" (click)="equation.set(p); solveAlgebra()">{{ p }}</button>
            }
          </div>
        </div>

        @if (algebraLoading()) {
          <app-loader variant="bar" label="Solving equation" />
        }
      </div>

      @if (algebraResult(); as res) {
        <div class="card" style="margin-top: 1rem;">
          <div class="section-label" style="margin-bottom: 0.5rem;">Resolved Operands</div>
          <div class="pill-row">
            @for (op of res.operands; track $index) {
              <span
                class="pill"
                [class.pill-positive]="op.weight >= 0 && op.isFilm"
                [class.pill-accent]="op.weight >= 0 && !op.isFilm"
                [class.pill-negative]="op.weight < 0">
                {{ op.weight >= 0 ? '+' : '-' }} {{ op.isFilm ? 'Film' : 'Concept' }}: {{ op.label }}
              </span>
            }
          </div>
        </div>

        <div class="results-grid" [class.is-loading]="algebraLoading()">
          @for (item of res.results; track item.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(item.film.filmId)">{{ item.film.title }}</h3>
                  <div class="film-meta">{{ item.film.rating || 'N/A' }} · {{ item.film.length || 0 }}m · {{ item.film.categories.join(', ') }}</div>
                </div>
                <span class="pill pill-positive">{{ (item.finalScore * 100) | number:'1.0-1' }}%</span>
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
        <div class="action-toolbar" style="margin-bottom: 0.85rem;">
          <div class="film-meta">
            Balances preferences across 2–5 people using Max-Min Fairness (<code>0.60 × min + 0.40 × avg</code>).
          </div>
          <div class="action-group-inline">
            <button
              class="btn btn-sm"
              type="button"
              (click)="addParticipant()"
              [disabled]="participants().length >= 5">
              + Add Person
            </button>
            <button class="btn btn-sm btn-primary" (click)="runGroupBlend()" [disabled]="groupLoading()">
              @if (groupLoading()) {
                <app-loader variant="inline" label="Blending" />
              } @else {
                Find Fair Picks
              }
            </button>
          </div>
        </div>

        <div style="display: grid; gap: 0.55rem;">
          @for (p of participants(); track $index; let i = $index) {
            <div style="display: grid; grid-template-columns: 155px 1fr auto; gap: 0.5rem; align-items: center;">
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
                placeholder="Favorite title or mood (e.g. space adventure, romantic comedy)"
              />
              <button
                class="btn btn-sm btn-ghost"
                type="button"
                (click)="removeParticipant(i)"
                [disabled]="participants().length <= 2">
                Remove
              </button>
            </div>
          }
        </div>

        @if (groupLoading()) {
          <app-loader variant="bar" label="Blending group tastes" />
        }
      </div>

      @if (groupResult(); as res) {
        <div class="results-grid" [class.is-loading]="groupLoading()">
          @for (pick of res.picks; track pick.film.filmId) {
            <article class="film-card">
              <div class="film-card-header">
                <div>
                  <h3 class="film-title" (click)="api.openFilmDetail(pick.film.filmId)">{{ pick.film.title }}</h3>
                  <div class="film-meta">{{ pick.film.rating || 'N/A' }} · {{ pick.film.length || 0 }}m · {{ pick.film.categories.join(', ') }}</div>
                </div>
                <span class="pill pill-positive">Fair {{ (pick.fairnessScore * 100) | number:'1.0-1' }}%</span>
              </div>

              <div class="film-meta">
                Avg {{ (pick.averageScore * 100) | number:'1.0-0' }}% · Floor {{ (pick.minParticipantScore * 100) | number:'1.0-0' }}%
              </div>

              <div style="display: grid; gap: 0.35rem;">
                @for (ps of pick.participantScores; track ps.participant) {
                  <div style="font-size: 0.8rem;">
                    <div style="display: flex; justify-content: space-between;">
                      <span>{{ ps.participant }}</span>
                      <span class="film-meta">{{ (ps.score * 100) | number:'1.0-0' }}%</span>
                    </div>
                    <div class="score-track">
                      <div class="score-fill" [style.width.%]="clampPercent(ps.score)"></div>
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
        <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); gap: 0.75rem; align-items: end;">
          <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
            Starting Movie
            <select class="select" [ngModel]="startFilmId()" (ngModelChange)="startFilmId.set(+$event)" name="startFilmId">
              @for (f of catalog(); track f.filmId) {
                <option [value]="f.filmId">{{ f.title }} ({{ f.categories.join('/') || f.rating || 'N/A' }})</option>
              }
            </select>
          </label>

          <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
            Destination Movie
            <select class="select" [ngModel]="endFilmId()" (ngModelChange)="endFilmId.set(+$event)" name="endFilmId">
              @for (f of catalog(); track f.filmId) {
                <option [value]="f.filmId">{{ f.title }} ({{ f.categories.join('/') || f.rating || 'N/A' }})</option>
              }
            </select>
          </label>

          <label style="display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8rem; color: var(--text-secondary);">
            Stepping Stones ({{ bridgeSteps() }})
            <input type="range" min="1" max="7" [ngModel]="bridgeSteps()" (ngModelChange)="bridgeSteps.set(+$event)" name="bridgeSteps" />
          </label>

          <div class="action-group-inline">
            <button class="btn btn-sm" type="button" (click)="swapBridgeEndpoints()">Swap</button>
            <button class="btn btn-primary" (click)="buildBridge()" [disabled]="bridgeLoading() || !startFilmId() || !endFilmId()">
              @if (bridgeLoading()) {
                <app-loader variant="inline" label="Building" />
              } @else {
                Build Bridge
              }
            </button>
          </div>
        </div>

        @if (bridgeLoading()) {
          <app-loader variant="bar" label="Building semantic bridge" />
        }
      </div>

      @if (bridgeResult(); as res) {
        <div style="display: flex; flex-direction: column; gap: 0.55rem; margin-top: 1.1rem;">
          @for (step of res.steps; track step.stepIndex; let i = $index) {
            @if (i > 0) {
              <div class="film-meta" style="padding-left: 1rem;">
                ↓ Hop similarity: <strong>{{ (step.similarityToPrevious * 100) | number:'1.0-1' }}%</strong>
                (t = {{ step.progressT | number:'1.2-2' }})
              </div>
            }
            <div class="card" style="cursor: pointer; padding: 0.9rem 1.05rem;" (click)="api.openFilmDetail(step.film.filmId)">
              <div class="film-card-header">
                <div class="action-group-inline">
                  <span class="pill" [class.pill-saved]="step.isEndpoint" [class.pill-accent]="!step.isEndpoint">
                    {{ i === 0 ? 'Start' : i === res.steps.length - 1 ? 'Destination' : ('Step ' + i) }}
                  </span>
                  <strong style="font-size: 0.95rem;">{{ step.film.title }}</strong>
                  <span class="film-meta">{{ step.film.categories.join(', ') }} · {{ step.film.rating || 'N/A' }} · {{ step.film.length || 0 }}m</span>
                </div>
                <button class="btn btn-sm" (click)="$event.stopPropagation(); api.openFilmDetail(step.film.filmId)">Details</button>
              </div>
              <p style="margin: 0.45rem 0 0; color: var(--text-secondary); font-size: 0.85rem;">{{ step.film.description }}</p>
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

  readonly equation = signal('STARSHIP HORIZON + romantic comedy - horror');
  readonly algebraPresets = [
    'STARSHIP HORIZON + romantic comedy - horror',
    'HAUNTED MANOR + funny comedy - dark horror',
    'epic medieval battle + dragon - horror'
  ];
  readonly algebraLoading = signal(false);
  readonly algebraResult = signal<VectorAlgebraResponse | null>(null);

  readonly participants = signal<GroupParticipantInput[]>([
    { name: 'Alex', preference: 'space starship astronaut galaxy' },
    { name: 'Sam', preference: 'romantic love story wedding' }
  ]);
  readonly groupLoading = signal(false);
  readonly groupResult = signal<GroupBlendResponse | null>(null);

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

  swapBridgeEndpoints(): void {
    const start = this.startFilmId();
    this.startFilmId.set(this.endFilmId());
    this.endFilmId.set(start);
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
