import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import {
  ClusterDetailResponse,
  ClusterGalaxyResponse,
  ConciergeChatResponse,
  ConciergeStatusResponse,
  EngineStatusResponse,
  FilmCatalogResponse,
  FilmDto,
  GroupBlendResponse,
  GroupParticipantInput,
  ParsedQueryResponse,
  PlotTwinsResponse,
  ProfileResponse,
  ProfileToggleResponse,
  RecommendationsResponse,
  ReembedResponse,
  SearchFilterDto,
  SearchRequest,
  SearchResponse,
  SearchResultDto,
  SemanticBridgeResponse,
  SimdBenchmarkResponse,
  VectorAlgebraResponse
} from '../models/studio.models';

@Injectable({ providedIn: 'root' })
export class MovieStudioApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api';

  readonly engineStatus = signal<EngineStatusResponse | null>(null);
  readonly selectedFilmId = signal<number | null>(null);
  readonly profileVersion = signal(0);
  readonly toast = signal<string | null>(null);

  private toastTimer: ReturnType<typeof setTimeout> | null = null;

  showToast(message: string): void {
    this.toast.set(message);
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toastTimer = setTimeout(() => this.toast.set(null), 3200);
  }

  openFilmDetail(filmId: number): void {
    this.selectedFilmId.set(filmId);
  }

  closeFilmDetail(): void {
    this.selectedFilmId.set(null);
  }

  refreshStatus(): void {
    this.getEngineStatus().subscribe({
      next: status => this.engineStatus.set(status),
      error: () => {}
    });
  }

  // ---- Films ----
  getFilms(opts?: {
    query?: string;
    rating?: string;
    genre?: string;
    page?: number;
    pageSize?: number;
  }): Observable<FilmCatalogResponse> {
    let params = new HttpParams();
    if (opts?.query) params = params.set('query', opts.query);
    if (opts?.rating) params = params.set('rating', opts.rating);
    if (opts?.genre) params = params.set('genre', opts.genre);
    if (opts?.page) params = params.set('page', opts.page);
    if (opts?.pageSize) params = params.set('pageSize', opts.pageSize);
    return this.http.get<FilmCatalogResponse>(`${this.baseUrl}/films`, { params });
  }

  getFilm(id: number): Observable<FilmDto> {
    return this.http.get<FilmDto>(`${this.baseUrl}/films/${id}`);
  }

  getSimilarFilms(id: number, topK = 8): Observable<SearchResultDto[]> {
    return this.http.get<SearchResultDto[]>(`${this.baseUrl}/films/${id}/similar`, {
      params: { topK }
    });
  }

  getOppositeFilms(id: number, topK = 6): Observable<SearchResultDto[]> {
    return this.http.get<SearchResultDto[]>(`${this.baseUrl}/films/${id}/opposites`, {
      params: { topK }
    });
  }

  // ---- Search ----
  search(request: SearchRequest): Observable<SearchResponse> {
    return this.http.post<SearchResponse>(`${this.baseUrl}/search`, request).pipe(
      tap(() => this.refreshStatus())
    );
  }

  parseQuery(query: string, filter?: Partial<SearchFilterDto>): Observable<ParsedQueryResponse> {
    return this.http.post<ParsedQueryResponse>(`${this.baseUrl}/search/parse`, { query, filter });
  }

  exportSearchResults(title: string, filmIds: number[], format: 'markdown' | 'json'): Observable<Blob> {
    return this.http.post(`${this.baseUrl}/search/export`, { title, filmIds, format }, {
      responseType: 'blob'
    });
  }

  // ---- Concierge ----
  getConciergeStatus(): Observable<ConciergeStatusResponse> {
    return this.http.get<ConciergeStatusResponse>(`${this.baseUrl}/concierge/status`);
  }

  sendConciergeMessage(message: string, sessionId: string): Observable<ConciergeChatResponse> {
    return this.http.post<ConciergeChatResponse>(`${this.baseUrl}/concierge/chat`, {
      message,
      sessionId
    });
  }

  resetConcierge(sessionId: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.baseUrl}/concierge/reset`, { sessionId });
  }

  // ---- Discovery ----
  solveVectorAlgebra(equation: string, topK = 8): Observable<VectorAlgebraResponse> {
    return this.http.post<VectorAlgebraResponse>(`${this.baseUrl}/discovery/vector-algebra`, {
      equation,
      topK
    });
  }

  blendGroup(participants: GroupParticipantInput[], topK = 6): Observable<GroupBlendResponse> {
    return this.http.post<GroupBlendResponse>(`${this.baseUrl}/discovery/group-blend`, {
      participants,
      topK
    });
  }

  buildSemanticBridge(
    startFilmId: number,
    endFilmId: number,
    intermediateSteps = 3
  ): Observable<SemanticBridgeResponse> {
    return this.http.post<SemanticBridgeResponse>(`${this.baseUrl}/discovery/semantic-bridge`, {
      startFilmId,
      endFilmId,
      intermediateSteps
    });
  }

  // ---- Recommendations ----
  getRecommendations(topK = 8, serendipity = false): Observable<RecommendationsResponse> {
    return this.http.get<RecommendationsResponse>(`${this.baseUrl}/recommendations`, {
      params: { topK, serendipity }
    });
  }

  // ---- Profile ----
  getProfile(): Observable<ProfileResponse> {
    return this.http.get<ProfileResponse>(`${this.baseUrl}/profile`);
  }

  toggleLike(filmId: number): Observable<ProfileToggleResponse> {
    return this.http.post<ProfileToggleResponse>(`${this.baseUrl}/profile/likes/${filmId}/toggle`, {}).pipe(
      tap(res => {
        this.profileVersion.update(v => v + 1);
        this.refreshStatus();
        this.showToast(res.isActive ? 'Added to Likes' : 'Removed from Likes');
      })
    );
  }

  toggleDislike(filmId: number): Observable<ProfileToggleResponse> {
    return this.http.post<ProfileToggleResponse>(`${this.baseUrl}/profile/dislikes/${filmId}/toggle`, {}).pipe(
      tap(res => {
        this.profileVersion.update(v => v + 1);
        this.refreshStatus();
        this.showToast(res.isActive ? 'Marked as Disliked' : 'Cleared Dislike');
      })
    );
  }

  toggleWatchlist(filmId: number): Observable<ProfileToggleResponse> {
    return this.http.post<ProfileToggleResponse>(`${this.baseUrl}/profile/watchlist/${filmId}/toggle`, {}).pipe(
      tap(res => {
        this.profileVersion.update(v => v + 1);
        this.refreshStatus();
        this.showToast(res.isActive ? 'Saved to Watchlist' : 'Removed from Watchlist');
      })
    );
  }

  exportWatchlist(format: 'markdown' | 'json'): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/profile/watchlist/export`, {
      params: { format },
      responseType: 'blob'
    });
  }

  // ---- Analytics ----
  getEngineStatus(): Observable<EngineStatusResponse> {
    return this.http.get<EngineStatusResponse>(`${this.baseUrl}/analytics/status`);
  }

  getClusters(k?: number): Observable<ClusterGalaxyResponse> {
    const params = k ? new HttpParams().set('k', k) : undefined;
    return this.http.get<ClusterGalaxyResponse>(`${this.baseUrl}/analytics/clusters`, { params });
  }

  getClusterDetail(clusterId: number, k?: number, limit = 20): Observable<ClusterDetailResponse> {
    let params = new HttpParams().set('limit', limit);
    if (k) params = params.set('k', k);
    return this.http.get<ClusterDetailResponse>(`${this.baseUrl}/analytics/clusters/${clusterId}`, { params });
  }

  getPlotTwins(topK = 8): Observable<PlotTwinsResponse> {
    return this.http.get<PlotTwinsResponse>(`${this.baseUrl}/analytics/plot-twins`, {
      params: { topK }
    });
  }

  runBenchmark(iterations = 300): Observable<SimdBenchmarkResponse> {
    return this.http.post<SimdBenchmarkResponse>(`${this.baseUrl}/analytics/benchmark`, null, {
      params: { iterations }
    });
  }

  reembedCatalog(): Observable<ReembedResponse> {
    return this.http.post<ReembedResponse>(`${this.baseUrl}/analytics/reembed`, null).pipe(
      tap(() => this.refreshStatus())
    );
  }

  triggerDownload(blob: Blob, filename: string): void {
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    a.click();
    URL.revokeObjectURL(url);
  }
}
