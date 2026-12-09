export type SearchMode = 'Hybrid' | 'Semantic' | 'Lexical';

export interface FilmDto {
  filmId: number;
  title: string;
  description?: string | null;
  releaseYear?: string | null;
  rating?: string | null;
  length?: number | null;
  rentalRate?: number | null;
  replacementCost?: number | null;
  rentalDuration?: number | null;
  specialFeatures?: string | null;
  language?: string | null;
  categories: string[];
  actors: string[];
  isLiked: boolean;
  isDisliked: boolean;
  isWatchlisted: boolean;
}

export interface FilmCatalogResponse {
  items: FilmDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  availableRatings: string[];
  availableGenres: string[];
}

export interface SearchFilterDto {
  rating?: string | null;
  genre?: string | null;
  minLength?: number | null;
  maxLength?: number | null;
  maxRentalRate?: number | null;
  releaseYear?: string | null;
  excludeDisliked: boolean;
  useMmrDiversity: boolean;
  mmrLambda: number;
  mode: SearchMode;
  topK: number;
}

export interface SearchRequest {
  query: string;
  filter?: Partial<SearchFilterDto>;
  recordHistory?: boolean;
}

export interface ParsedQueryResponse {
  originalQuery: string;
  cleanSemanticQuery: string;
  effectiveFilter: SearchFilterDto;
  extractedHints: string[];
}

export interface SearchResultDto {
  film: FilmDto;
  finalScore: number;
  semanticScore: number;
  lexicalScore: number;
  matchedTerms: string[];
  reason?: string | null;
}

export interface SearchResponse {
  originalQuery: string;
  cleanSemanticQuery: string;
  effectiveFilter: SearchFilterDto;
  extractedHints: string[];
  elapsedMs: number;
  results: SearchResultDto[];
}

export interface ConciergeStatusResponse {
  activeProviderDescription: string;
  hasExternalLlm: boolean;
  activeSessionCount: number;
}

export interface ConciergeChatResponse {
  sessionId: string;
  assistantReply: string;
  groundedFilms: SearchResultDto[];
  usedExternalLlm: boolean;
  modeLabel: string;
  activeSteeringNotes: string[];
}

export interface ResolvedOperandDto {
  label: string;
  weight: number;
  isFilm: boolean;
  sourceFilmId?: number | null;
}

export interface VectorAlgebraResponse {
  equationSummary: string;
  operands: ResolvedOperandDto[];
  results: SearchResultDto[];
}

export interface GroupParticipantInput {
  name: string;
  preference: string;
  filmId?: number | null;
}

export interface ParticipantScoreDto {
  participant: string;
  score: number;
}

export interface GroupMatchDto {
  film: FilmDto;
  fairnessScore: number;
  averageScore: number;
  minParticipantScore: number;
  participantScores: ParticipantScoreDto[];
}

export interface GroupBlendResponse {
  participants: string[];
  picks: GroupMatchDto[];
}

export interface BridgeStepDto {
  stepIndex: number;
  film: FilmDto;
  similarityToPrevious: number;
  progressT: number;
  isEndpoint: boolean;
}

export interface SemanticBridgeResponse {
  startFilm: FilmDto;
  endFilm: FilmDto;
  steps: BridgeStepDto[];
}

export interface TasteInfluencerDto {
  likedTitle: string;
  similarity: number;
}

export interface RecommendationDto {
  film: FilmDto;
  tasteScore: number;
  isSerendipityPick: boolean;
  influencedBy: TasteInfluencerDto[];
}

export interface RecommendationsResponse {
  serendipityMode: boolean;
  likedCount: number;
  dislikedCount: number;
  items: RecommendationDto[];
}

export interface SearchHistoryEntry {
  timestampUtc: string;
  query: string;
  mode: string;
  resultCount: number;
  topMatchTitle?: string | null;
}

export interface ProfileResponse {
  likedFilms: FilmDto[];
  dislikedFilms: FilmDto[];
  watchlistFilms: FilmDto[];
  searchHistory: SearchHistoryEntry[];
  lastUpdatedUtc: string;
}

export interface ProfileToggleResponse {
  filmId: number;
  action: string;
  isActive: boolean;
  isLiked: boolean;
  isDisliked: boolean;
  isWatchlisted: boolean;
}

export interface DistributionBucketDto {
  label: string;
  count: number;
}

export interface RuntimeStatsDto {
  averageMinutes: number;
  shortestMinutes: number;
  longestMinutes: number;
}

export interface MetadataEnrichmentStats {
  categoryLinksLoaded: number;
  actorLinksLoaded: number;
  languagesLoaded: number;
  hasAny: boolean;
}

export interface EngineStatusResponse {
  isReady: boolean;
  isDemoMode: boolean;
  modeDescription: string;
  filmCount: number;
  vectorDimensions: number;
  vectorMemoryKb: number;
  queryCacheCount: number;
  queryCacheHits: number;
  totalQueries: number;
  conciergeProvider: string;
  hasExternalLlm: boolean;
  likedCount: number;
  dislikedCount: number;
  watchlistCount: number;
  searchHistoryCount: number;
  enrichmentStats: MetadataEnrichmentStats;
  runtimeStats?: RuntimeStatsDto | null;
  ratingDistribution: DistributionBucketDto[];
  genreDistribution: DistributionBucketDto[];
}

export interface MovieClusterDto {
  clusterId: number;
  label: string;
  topKeywords: string[];
  topGenres: string[];
  memberCount: number;
  cohesion: number;
  representativeFilms: FilmDto[];
}

export interface GalaxyPointDto {
  filmId: number;
  title: string;
  rating?: string | null;
  length?: number | null;
  categories: string[];
  clusterId: number;
  x: number;
  y: number;
}

export interface ClusterGalaxyResponse {
  requestedK: number;
  clusters: MovieClusterDto[];
  galaxyPoints: GalaxyPointDto[];
}

export interface ClusterDetailResponse {
  cluster: MovieClusterDto;
  members: SearchResultDto[];
}

export interface DuplicatePairDto {
  filmA: FilmDto;
  filmB: FilmDto;
  similarity: number;
}

export interface PlotTwinsResponse {
  pairsScanned: number;
  elapsedMs: number;
  pairs: DuplicatePairDto[];
}

export interface SimdBenchmarkResponse {
  iterations: number;
  vectorsScanned: number;
  avgLatencyMs: number;
  queriesPerSecond: number;
  queryCacheHits: number;
  totalQueries: number;
}

export interface ReembedResponse {
  updatedCount: number;
  totalIndexed: number;
  elapsedMs: number;
  message: string;
}
