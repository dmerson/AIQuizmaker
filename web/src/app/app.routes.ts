import { Routes } from '@angular/router';
import { Component } from '@angular/core';

// Placeholder home component — replace with real feature component in a later task.
@Component({
  selector: 'app-home',
  template: `<p>Welcome to QuizMaker.</p>`,
})
class HomeComponent {}

export const routes: Routes = [
  { path: '', component: HomeComponent },
];
