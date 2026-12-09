import { Routes } from '@angular/router';
import { AnalyticsPageComponent } from './pages/analytics/analytics.page';
import { ConciergePageComponent } from './pages/concierge/concierge.page';
import { DiscoveryPageComponent } from './pages/discovery/discovery.page';
import { ForYouPageComponent } from './pages/for-you/for-you.page';
import { GalaxyPageComponent } from './pages/galaxy/galaxy.page';
import { ProfilePageComponent } from './pages/profile/profile.page';
import { SearchPageComponent } from './pages/search/search.page';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'search' },
  { path: 'search', component: SearchPageComponent },
  { path: 'concierge', component: ConciergePageComponent },
  { path: 'discovery', component: DiscoveryPageComponent },
  { path: 'for-you', component: ForYouPageComponent },
  { path: 'galaxy', component: GalaxyPageComponent },
  { path: 'profile', component: ProfilePageComponent },
  { path: 'analytics', component: AnalyticsPageComponent },
  { path: '**', redirectTo: 'search' }
];
