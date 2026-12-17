import { Routes } from '@angular/router';
import { CadetDetailComponent } from './components/cadet-detail/cadet-detail.component';
import { CadetListComponent } from './components/cadet-list/cadet-list.component';

export const routes: Routes = [
  { path: '', redirectTo: 'cadets', pathMatch: 'full' },
  { path: 'cadets', component: CadetListComponent },
  { path: 'cadets/:id', component: CadetDetailComponent },
  { path: '**', redirectTo: 'cadets' },
];
