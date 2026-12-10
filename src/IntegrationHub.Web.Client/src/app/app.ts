import { Component, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  imports: [RouterOutlet],
  selector: 'ih-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class AppComponent {
  protected readonly title = signal('integrationhub-web-client');
}
