import { Component, inject } from '@angular/core';
import { LoginComponent } from './components/login/login.component';
import { QuotesComponent } from './components/quotes/quotes.component';
import { AuthService } from './services/auth.service';

@Component({
  selector: 'approval-root',
  imports: [LoginComponent, QuotesComponent],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css',
})
export class AppComponent {
  readonly auth = inject(AuthService);

  signOut(): void {
    this.auth.logout();
  }
}
