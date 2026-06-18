import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `<router-outlet />`,
  styles: [],
})
export class AppComponent {
  readonly title = 'QuizMaker';

  toString(): string {
    return `AppComponent(${this.title})`;
  }

  toJSON(): Record<string, unknown> {
    return { title: this.title };
  }
}
