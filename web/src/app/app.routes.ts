import { Routes } from '@angular/router';
import { Component } from '@angular/core';
import { SignInComponent } from './features/auth/sign-in.component';
import { ListSourcesComponent } from './features/sources/list-sources.component';
import { CreateSourceComponent } from './features/sources/create-source.component';
import { SourceDetailComponent } from './features/sources/source-detail.component';
import { ReviewSessionComponent } from './features/reviews/review-session.component';

// Placeholder home component — replace with real feature component in a later task.
@Component({
  selector: 'app-home',
  template: `<p>Welcome to QuizMaker.</p>`,
})
class HomeComponent {}

export const routes: Routes = [
  { path: '', component: HomeComponent },
  { path: 'sign-in', component: SignInComponent },
  { path: 'sources', component: ListSourcesComponent },
  { path: 'sources/new', component: CreateSourceComponent },
  { path: 'sources/:id', component: SourceDetailComponent },
  { path: 'reviews', component: ReviewSessionComponent },
];
