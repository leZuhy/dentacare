import { Component, inject } from '@angular/core';
import { UserSettingsService } from './core/services/user-settings.service';

@Component({
  selector: 'app-root',
  templateUrl: './app.component.html',
  standalone: false,
  styleUrl: './app.component.scss'
})
export class AppComponent {
  private settings = inject(UserSettingsService);

  protected readonly title = 'Market';

  constructor() {
    // theme and language: from localStorage first, then from the server when a user is logged in
    this.settings.initialize();
  }
}
