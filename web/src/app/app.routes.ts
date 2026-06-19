import { Routes } from '@angular/router';
import { SignInComponent } from './features/auth/sign-in.component';
import { ListSourcesComponent } from './features/sources/list-sources.component';
import { CreateSourceComponent } from './features/sources/create-source.component';
import { SourceDetailComponent } from './features/sources/source-detail.component';
import { ReviewSessionComponent } from './features/reviews/review-session.component';

export const routes: Routes = [
  // Land on the sources list. If unauthenticated, the first API call 401s and
  // the auth interceptor redirects to /sign-in.
  { path: '', redirectTo: 'sources', pathMatch: 'full' },
  { path: 'sign-in', component: SignInComponent },
  { path: 'sources', component: ListSourcesComponent },
  { path: 'sources/new', component: CreateSourceComponent },
  { path: 'sources/:id', component: SourceDetailComponent },
  { path: 'reviews', component: ReviewSessionComponent },
];
